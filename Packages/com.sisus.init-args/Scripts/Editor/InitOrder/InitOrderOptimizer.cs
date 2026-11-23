//#define DEBUG_ENABLED
#define DEBUG_INIT_TIME

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Sisus.Init.Internal;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Sisus.Init.EditorOnly
{
	/// <summary>
	/// Responsible for automatically optimizing script execution orders for components,
	/// so that a component's dependencies get initialized before the component itself does.
	/// <para>
	/// The work is split into three phases by threading boundary: Phase A captures an immutable snapshot on
	/// the main thread (TypeCache and MonoImporter are main-thread-only); Phase B builds the dependency graph
	/// and solves the orders on a background thread (pure CPU work over immutable data); Phase C applies only
	/// the changed orders back on the main thread, coalesced into one AssetDatabase batch. In the steady state,
	/// when nothing has changed, Phase C writes nothing and touches no assets.
	/// </para>
	/// <para>
	/// Existing, still-valid execution orders are never changed, and newly assigned orders are spread as
	/// widely as possible across the available space within each category, so that future insertions rarely
	/// disturb their neighbours. Circular dependencies are resolved deterministically and silently.
	/// <see cref="UnityEngine.DefaultExecutionOrder"/> values are always treated as fixed anchors and are
	/// never modified. So are components that no category covers but that others depend on - a third-party
	/// component taken as an Init argument, say: they enter the graph as immovable anchors at whatever order
	/// they already have, so that their dependents are still placed after them. <see cref="InitAfterAttribute"/>
	/// is always honoured, even when automatic
	/// optimization is disabled in Project Settings, and even when honouring it requires assigning an
	/// execution order outside the component's category band. An automatically detected dependency on an
	/// ordinary component is honoured the same way: the dependency is initialized before its dependent even
	/// when that pushes one of the two outside its category band, and components in that band that depend on
	/// the pushed-out one follow it out, because it can no longer be pushed aside to make room for them
	/// inside the band. The one exception is a dependency on a
	/// <see cref="ServiceAttribute">service</see>: when honouring it would require leaving the band (e.g. an
	/// initializer depending on a service anchored at the default execution order of 0) it is waived silently,
	/// because the service infrastructure guarantees that services are initialized on demand regardless of
	/// script execution order. An initializer is likewise never pushed past its own band's upper edge by an
	/// automatically detected dependency, because doing so would also push it past its own client, which it
	/// must always initialize before the client awakes.
	/// </para>
	/// <para>
	/// The Phase B solver (<see cref="Solve(Snapshot)"/> and its helpers) is pure and
	/// thread-safe: it builds a dependency graph from the immutable snapshot, resolves cycles
	/// deterministically and silently, and assigns orders using a constraint-plus-largest-gap placement
	/// that is stable by construction. It never touches any Unity APIs, so all of its work can run on a
	/// background thread.
	/// </para>
	/// </summary>
	internal static class InitOrderOptimizer
	{
		private static int generation;

		[DidReloadScripts]
		private static void OnScriptsReloaded() => Optimize(InteractionMode.AutomatedAction);

		/// <summary>
		/// Schedules optimization to run once the editor is not busy compiling or updating.
		/// Any in-flight solve is invalidated, and its results will be discarded.
		/// <para>
		/// When 'Optimize Automatically' has been disabled in Project Settings, requests with
		/// <see cref="InteractionMode.AutomatedAction"/> are ignored entirely; only requests made explicitly
		/// by the user (<see cref="InteractionMode.UserAction"/>) are processed.
		/// </para>
		/// </summary>
		internal static void Optimize(InteractionMode interactionMode)
		{
			if(interactionMode is InteractionMode.AutomatedAction && !InitArgsProjectSettings.instance.optimizeAutomatically)
			{
				return;
			}

			generation++;
			EditorApplication.delayCall -= OnAfterDelay;
			EditorApplication.delayCall += OnAfterDelay;

			static void OnAfterDelay()
			{
				if(EditorApplication.isCompiling || EditorApplication.isUpdating)
				{
					EditorApplication.delayCall -= OnAfterDelay;
					EditorApplication.delayCall += OnAfterDelay;
					return;
				}

				OptimizeImmediateAsync();
			}
		}

		private static async void OptimizeImmediateAsync()
		{
			#if DEV_MODE && DEBUG_INIT_TIME
			var captureSnapshotTimer = new System.Diagnostics.Stopwatch();
			var applyTimer = new System.Diagnostics.Stopwatch();
			var totalTimer = new System.Diagnostics.Stopwatch();
			captureSnapshotTimer.Start();
			totalTimer.Start();
			#endif

			var snapshot = CaptureSnapshot(); // Phase A (main thread)

			#if DEV_MODE && DEBUG_INIT_TIME
			captureSnapshotTimer.Stop();
			#endif

			if(snapshot.Components.Length == 0)
			{
				return;
			}

			Item[] solved;
			try
			{
				// Phase B (background pool): pure CPU work over immutable data; never touches Unity APIs.
				// Awaiting resumes on the main thread via Unity's synchronization context.
				solved = await Task.Run(() => Solve(snapshot));
			}
			catch(Exception exception)
			{
				#if DEV_MODE
				Debug.LogException(exception);
				#else
				_ = exception;
				#endif
				return;
			}

			// A domain reload or asset change that landed mid-solve invalidates the in-flight plan;
			// the next reload starts fresh.
			if(snapshot.Generation != generation)
			{
				return;
			}

			#if DEV_MODE && DEBUG_INIT_TIME
			applyTimer.Start();
			#endif

			Apply(solved); // Phase C (main thread, diff only)

			#if DEV_MODE && DEBUG_INIT_TIME
			totalTimer.Stop();
			applyTimer.Stop();
			Debug.Log($"{nameof(InitOrderOptimizer)}: optimization of {snapshot.Components.Length} components took {totalTimer.Elapsed.TotalSeconds}s total, {captureSnapshotTimer.Elapsed.TotalSeconds + applyTimer.Elapsed.TotalSeconds}s on main thread.\nCapture Snapshot: {captureSnapshotTimer.Elapsed.TotalSeconds}\nApply: {applyTimer.Elapsed.TotalSeconds}");
			#endif
		}

		/// <summary>
		/// Phase A: captures an immutable snapshot of all candidate types, their current execution orders,
		/// script assets and attribute metadata, using main-thread-only Unity APIs.
		/// </summary>
		private static Snapshot CaptureSnapshot()
		{
			var settings = InitArgsProjectSettings.instance;
			var categories = IInitOrderCategory.CreateAll();
			var typesWithFixedOrder = new HashSet<Type>(TypeCache.GetTypesWithAttribute<DefaultExecutionOrder>());

			var seenTypes = new HashSet<Type>();
			var results = new List<Snapshot.Item>(128);

			var initAfterTypes = TypeCache.GetTypesWithAttribute<InitAfterAttribute>().ToDictionary(type => type, type => type.GetCustomAttribute<InitAfterAttribute>(false).types);

			foreach(var category in categories)
			{
				category.AutoOptimize = settings.IsAutoOptimizeEnabled(category.Name);
				var executionOrderRange = settings.GetExecutionOrderRange(category.Name, category.DefaultExecutionOrderRange);

				foreach(var type in category.EnumerateCandidateTypes())
				{
					if(!seenTypes.Add(type))
					{
						continue;
					}

					// [InitAfter] is always honoured, even when the category has been disabled in Project Settings.
					if(!category.AutoOptimize && !initAfterTypes.ContainsKey(type))
					{
						continue;
					}

					// Components belonging to DLLs have no script asset, and are ignored.
					var script = Find.Script(type);
					if(!script)
					{
						continue;
					}

					if(IsInReadOnlyPackage(AssetDatabase.GetAssetPath(script)))
					{
						continue;
					}

					bool isMovable = !typesWithFixedOrder.Contains(type);
					int? originalOrder;
					if(isMovable)
					{
						originalOrder = type.GetCustomAttribute<DefaultExecutionOrder>(false)?.order ?? MonoImporter.GetExecutionOrder(script);
					}
					else
					{
						int importerOrder = MonoImporter.GetExecutionOrder(script);
						originalOrder = importerOrder != 0 ? importerOrder : null;
					}

					var candidateClientType = category.GetClientType(type);
					results.Add(new
					(
						type: type,
						executionOrderRange: executionOrderRange,
						script: script,
						clientType: candidateClientType,
						initArgumentTypes: ToArray(category.GetDependencyTypes(type)),
						initAfterTypes: initAfterTypes.TryGetValue(type, out var types) ? types : Type.EmptyTypes,
						originalOrder: originalOrder,
						isMovable: isMovable,
						isService: ServiceAttributeUtility.concreteTypes.TryGetValue(candidateClientType, out var candidateServiceInfo),
						isInitializer: typeof(IInitializer).IsAssignableFrom(type),
						isSceneBasedService: candidateServiceInfo?.IsSceneBased ?? false)
					);
				}
			}

			// Services that are plain components (not clients themselves) participate in the graph only as
			// constraints on the components that depend on them; their own orders are never modified.
			var serviceExecutionOrderRange = settings.GetExecutionOrderRange(ServiceInitOrderCategory.CategoryName, Category.Service.GetDefaultExecutionOrderRange());
			foreach(var (serviceType, serviceInfo) in ServiceAttributeUtility.concreteTypes)
			{
				if(serviceType.IsAbstract
					|| serviceType.ContainsGenericParameters
					|| !typeof(Component).IsAssignableFrom(serviceType)
					|| !seenTypes.Add(serviceType)
					|| TypeUtility.IsInternal(serviceType))
				{
					continue;
				}

				var script = Find.Script(serviceType);
				if(!script)
				{
					continue;
				}

				// The importer's execution order reflects the actual, currently effective order - including any
				// value the user has set by hand, which always supersedes the attribute's compile-time default.
				// Unity keeps the two in sync automatically, so the attribute is only consulted as a fallback for
				// the ambiguous default of 0 (which can not be told apart from "never explicitly set").
				int importerOrder = MonoImporter.GetExecutionOrder(script);
				int originalOrder = importerOrder != 0 ? importerOrder : serviceType.GetCustomAttribute<DefaultExecutionOrder>(false)?.order ?? 0;

				results.Add(new(type: serviceType, executionOrderRange: serviceExecutionOrderRange, script: script, clientType: serviceType, originalOrder: originalOrder, isMovable: false, isService: true, isSceneBasedService: serviceInfo.IsSceneBased));
			}

			// Dependencies that none of the categories above covers still participate in the graph, as immovable
			// anchors, so that ordering against them is honoured even though they are plain components that are
			// neither clients nor services - a third-party component pinned by a [DefaultExecutionOrder] of its
			// own, say, or one whose order the user has set by hand. Both the targets of [InitAfter] attributes and
			// the Init argument types of the captured components are anchored; their own orders are never modified.
			// Without this, such a dependency is invisible to the solver, and its dependents are free to be placed
			// before it.
			var componentExecutionOrderRange = Category.Component.GetDefaultExecutionOrderRange();
			foreach(var targetType in Snapshot.GetDependencyTypes(results))
			{
				if(targetType.IsAbstract
					|| targetType.ContainsGenericParameters
					|| !typeof(Component).IsAssignableFrom(targetType)
					|| !seenTypes.Add(targetType)
					|| TypeUtility.IsInternal(targetType))
				{
					continue;
				}

				var script = Find.Script(targetType);
				if(!script)
				{
					continue;
				}

				// As above, the importer's actual current execution order - reflecting any manual override -
				// always takes priority over the attribute's compile-time default.
				int importerOrder = MonoImporter.GetExecutionOrder(script);
				int targetOrder = importerOrder != 0 ? importerOrder : targetType.GetCustomAttribute<DefaultExecutionOrder>(false)?.order ?? 0;
				bool targetIsService = ServiceAttributeUtility.concreteTypes.TryGetValue(targetType, out var targetServiceInfo);
				results.Add(new(type: targetType, executionOrderRange: componentExecutionOrderRange, script: script, clientType: targetType, originalOrder: targetOrder, isMovable: false, isService: targetIsService, isSceneBasedService: targetServiceInfo?.IsSceneBased ?? false));
			}

			// Precompute the concrete type options of abstract client types for the cycle resolution
			// heuristic, because enumerating derived types requires TypeCache, which is main-thread-only.
			var concreteTypeOptions = new Dictionary<Type, Type[]>();
			foreach(var componentSnapshot in results)
			{
				var clientType = componentSnapshot.ClientType;
				if(clientType is null || clientType == typeof(object) || concreteTypeOptions.ContainsKey(clientType))
				{
					continue;
				}

				if(!clientType.IsAbstract && !clientType.IsInterface)
				{
					concreteTypeOptions[clientType] = new[] { clientType };
					continue;
				}

				var derivedTypes = TypeCache.GetTypesDerivedFrom(clientType);
				var options = new List<Type>(derivedTypes.Count);
				foreach(var derivedType in derivedTypes)
				{
					if(!derivedType.IsAbstract)
					{
						options.Add(derivedType);
					}
				}

				concreteTypeOptions[clientType] = options.ToArray();
			}

			return new(components: results.ToArray(), concreteTypeOptions: concreteTypeOptions, generation: generation);

			static Type[] ToArray(IEnumerable<Type> types) => types as Type[] ?? new List<Type>(types).ToArray();
		}

		/// <summary>
		/// Phase C: applies only the changed orders, coalesced into one AssetDatabase batch.
		/// If nothing moved, no assets are touched.
		/// </summary>
		private static void Apply(Item[] solved)
		{
			List<Item> changes = null;
			foreach(var component in solved)
			{
				if(!component.IsMovable || !component.IsNewOrderResolved || !component.Script)
				{
					continue;
				}

				// Diff against the raw snapshotted order: OriginalOrder may have been discarded by the solver
				// (out-of-band stale value), but the asset on disk still holds the old order and needs updating.
				if(component.NewOrder != null && component.NewOrder.Value != (component.OriginalOrderRaw ?? 0))
				{
					(changes ??= new()).Add(component);
				}
			}

			if(changes is null)
			{
				return;
			}

			AssetDatabase.StartAssetEditing();
			try
			{
				foreach(var component in changes)
				{
					MonoImporter.SetExecutionOrder(component.Script, component.NewOrder!.Value);
				}
			}
			finally
			{
				AssetDatabase.StopAssetEditing();
			}
		}

		/// <summary>
		/// Computes, from scratch, the scripts that each category currently covers, keyed by
		/// <see cref="IInitOrderCategory.Name"/> and sorted by execution order (the order they actually
		/// initialize in), with script name as a stable tie-breaker.
		/// <para>
		/// This mirrors the candidate filtering performed by <see cref="CaptureSnapshot"/>, but is only ever
		/// needed by the Project Settings UI, so it is computed on demand rather than being maintained as a
		/// side effect of every optimization pass.
		/// </para>
		/// </summary>
		internal static Dictionary<string, List<MonoScript>> GetAffectedScripts(IReadOnlyList<IInitOrderCategory> categories)
		{
			var settings = InitArgsProjectSettings.instance;
			var initAfterTypes = new HashSet<Type>(TypeCache.GetTypesWithAttribute<InitAfterAttribute>());
			var typesWithFixedOrder = new HashSet<Type>(TypeCache.GetTypesWithAttribute<DefaultExecutionOrder>());
			var seenTypes = new HashSet<Type>();
			var result = new Dictionary<string, List<MonoScript>>(categories.Count);

			foreach(var category in categories)
			{
				bool isEnabled = settings.IsAutoOptimizeEnabled(category.Name);
				var affectedScripts = new List<MonoScript>();
				result[category.Name] = affectedScripts;

				foreach(var type in category.EnumerateCandidateTypes())
				{
					if(!seenTypes.Add(type))
					{
						continue;
					}

					// Types with [DefaultExecutionOrder] are fixed anchors the optimizer never modifies,
					// so they are not listed among the scripts a category covers.
					if(typesWithFixedOrder.Contains(type))
					{
						continue;
					}

					// [InitAfter] is always honoured, even when the category has been disabled in Project Settings.
					if(!isEnabled && !initAfterTypes.Contains(type))
					{
						continue;
					}

					// Components belonging to DLLs have no script asset, and are ignored.
					var script = Find.Script(type);
					if(!script)
					{
						continue;
					}

					if(IsInReadOnlyPackage(AssetDatabase.GetAssetPath(script)))
					{
						continue;
					}

					affectedScripts.Add(script);
				}

				affectedScripts.Sort((x, y) =>
				{
					var byExecutionOrder = MonoImporter.GetExecutionOrder(x).CompareTo(MonoImporter.GetExecutionOrder(y));
					return byExecutionOrder is not 0 ? byExecutionOrder : string.CompareOrdinal(x.name, y.name);
				});
			}

			return result;
		}

		/// <summary>
		/// The <c>executionOrder</c> entry inside the <c>MonoImporter</c> block of a script's .meta file, including
		/// its trailing line terminator. Whitespace and the line-ending style (LF or CRLF) are matched so that the
		/// rest of the file, and its formatting, are left byte-for-byte untouched.
		/// </summary>
		private static readonly Regex ExecutionOrderMetaEntry = new(@"^[ \t]*executionOrder:[ \t]*-?\d+[ \t]*\r?\n", RegexOptions.Multiline);

		/// <summary>
		/// Removes all script execution order settings that the optimizer manages, deleting the <c>executionOrder</c>
		/// entry from the .meta file of every script returned by <see cref="GetAffectedScripts"/> so that each one
		/// falls back to the default execution order of 0.
		/// <para>
		/// Unlike <see cref="Optimize"/>, this assigns no new orders. It also does not write <c>executionOrder: 0</c>
		/// (which <see cref="MonoImporter.SetExecutionOrder"/> would): the entry is stripped from the .meta text
		/// entirely, and only the affected scripts are reimported. Scripts whose .meta has no such entry are left
		/// untouched, so no assets are needlessly written.
		/// </para>
		/// </summary>
		internal static void ResetAll()
		{
			var categories = IInitOrderCategory.CreateAll();
			var affectedScripts = GetAffectedScripts(categories);

			List<string> changedAssetPaths = null;
			foreach(var scripts in affectedScripts.Values)
			{
				foreach(var script in scripts)
				{
					if(!script)
					{
						continue;
					}

					var assetPath = AssetDatabase.GetAssetPath(script);
					if(!string.IsNullOrEmpty(assetPath) && TryRemoveExecutionOrderMetaEntry(assetPath))
					{
						(changedAssetPaths ??= new()).Add(assetPath);
					}
				}
			}

			if(changedAssetPaths is null)
			{
				return;
			}

			// Reimport only the scripts whose .meta actually changed, coalesced into a single batch so the
			// project is refreshed once. Each import re-reads the edited .meta from disk.
			AssetDatabase.StartAssetEditing();
			try
			{
				foreach(var assetPath in changedAssetPaths)
				{
					AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
				}
			}
			finally
			{
				AssetDatabase.StopAssetEditing();
			}
		}

		/// <summary>
		/// Deletes the <c>executionOrder</c> entry from the .meta file of the asset at <paramref name="assetPath"/>,
		/// if present, leaving the rest of the file untouched.
		/// </summary>
		/// <returns> <see langword="true"/> if the .meta file existed and contained an entry that was removed. </returns>
		private static bool TryRemoveExecutionOrderMetaEntry(string assetPath)
		{
			var metaPath = assetPath + ".meta";
			if(!File.Exists(metaPath))
			{
				return false;
			}

			var text = File.ReadAllText(metaPath);
			var stripped = ExecutionOrderMetaEntry.Replace(text, "");
			if(ReferenceEquals(stripped, text) || stripped.Length == text.Length)
			{
				return false;
			}

			File.WriteAllText(metaPath, stripped);
			return true;
		}

		/// <summary>
		/// Components belonging to read-only packages are ignored; their import settings could not be modified anyway.
		/// </summary>
		private static bool IsInReadOnlyPackage(string assetPath)
		{
			if(string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Packages/", StringComparison.Ordinal))
			{
				return false;
			}

			var packageInfo = PackageInfo.FindForAssetPath(assetPath);
			return packageInfo is not null && packageInfo.source is not (PackageSource.Embedded or PackageSource.Local);
		}

		// --- Phase B: pure, thread-safe solver (never touches Unity APIs) ---

		/// <summary>
		/// Executes the full background phase: graph construction, cycle breaking and both optimization passes.
		/// </summary>
		public static Item[] Solve(Snapshot snapshot)
		{
			var components = ExecutionOrderGraphBuilder.Build(snapshot);
			Solve(components, snapshot.GetConcreteTypeOptions);
			return components;
		}

		/// <summary>
		/// Solves the execution orders of the given pre-built dependency graph.
		/// </summary>
		/// <param name="components"> All nodes of the graph, with <see cref="Item.Dependencies"/> populated. </param>
		/// <param name="getConcreteTypeOptions">
		/// Provides all non-abstract types that could satisfy a given client type.
		/// Used by the cycle resolution heuristic. Defaults to just the type itself, if concrete.
		/// </param>
		internal static void Solve(Item[] components, Func<Type, Type[]> getConcreteTypeOptions = null)
		{
			getConcreteTypeOptions ??= GetDefaultConcreteTypeOptions;

			Array.Sort(components, CompareStable);
			NormalizeEdges(components);
			BreakCycles(components, getConcreteTypeOptions);
			var topologicallySorted = TopologicallySort(components);
			PlaceNewComponents(topologicallySorted, components);
			ValidateAndRepair(topologicallySorted, components);
		}

		/// <summary>
		/// Picks an order at the integer midpoint of the largest gap between consecutive occupied orders
		/// inside [<paramref name="min"/>, <paramref name="max"/>], treating min and max as virtual endpoints.
		/// <para>
		/// Choosing the midpoint of the widest gap maximises the distance to the nearest neighbour, so the
		/// next item inserted into that region again finds room without displacing anyone.
		/// </para>
		/// </summary>
		/// <param name="occupiedOrders"> Occupied orders sorted in ascending order. Values outside [min, max] are ignored. </param>
		/// <returns> <see langword="false"/> if no free integer exists inside the range. </returns>
		internal static bool TryChooseOrder(int min, int max, IReadOnlyList<int> occupiedOrders, out int result)
		{
			result = 0;
			if(min > max)
			{
				return false;
			}

			int previous = min - 1; // virtual wall just below min
			int bestLo = 0, bestHi = 0, bestGap = -1;

			for(int i = 0, count = occupiedOrders.Count; i < count; i++)
			{
				int occupied = occupiedOrders[i];
				if(occupied < min)
				{
					continue;
				}

				if(occupied > max)
				{
					break;
				}

				Consider(occupied);
				previous = occupied;
			}

			Consider(max + 1); // virtual wall just above max

			if(bestGap < 2)
			{
				return false;
			}

			result = (bestLo + bestHi) / 2; // midpoint -> maximal future headroom
			return true;

			void Consider(int next)
			{
				int gap = next - previous;
				if(gap > bestGap)
				{
					bestGap = gap;
					bestLo = previous;
					bestHi = next;
				}
			}
		}

		/// <summary>
		/// Compares two types under a total, stable key (assembly name, then namespace, then full type name,
		/// then metadata token), so that results are reproducible across machines and reloads.
		/// </summary>
		private static int CompareStable(Item x, Item y) => CompareStable(x.Type, y.Type);

		private static int CompareStable(Type x, Type y)
		{
			if(ReferenceEquals(x, y))
			{
				return 0;
			}

			int result = string.CompareOrdinal(x.Assembly.GetName().Name, y.Assembly.GetName().Name);
			if(result != 0)
			{
				return result;
			}

			result = string.CompareOrdinal(x.Namespace ?? "", y.Namespace ?? "");
			if(result != 0)
			{
				return result;
			}

			result = string.CompareOrdinal(x.FullName, y.FullName);
			return result != 0 ? result : x.MetadataToken.CompareTo(y.MetadataToken);
		}

		private static Type[] GetDefaultConcreteTypeOptions(Type type) => type.IsAbstract ? Type.EmptyTypes : new[] { type };

		private static void NormalizeEdges(Item[] components)
		{
			var seen = new HashSet<Item>();
			foreach(var component in components)
			{
				var dependencies = component.Dependencies;
				if(dependencies.Length == 0)
				{
					continue;
				}

				seen.Clear();
				var results = new List<Item>(dependencies.Length);
				foreach(var dependency in dependencies)
				{
					if(!ReferenceEquals(dependency, component) && seen.Add(dependency))
					{
						results.Add(dependency);
					}
				}

				results.Sort(CompareStable);
				component.Dependencies = results.ToArray();
			}

			BuildDependents(components);
		}

		private static void BuildDependents(Item[] components)
		{
			var dependents = new Dictionary<Item, List<Item>>(components.Length);
			foreach(var component in components)
			{
				foreach(var dependency in component.Dependencies)
				{
					if(!dependents.TryGetValue(dependency, out var list))
					{
						list = new();
						dependents.Add(dependency, list);
					}

					list.Add(component);
				}
			}

			foreach(var component in components)
			{
				component.Dependents = dependents.TryGetValue(component, out var list) ? list.ToArray() : Array.Empty<Item>();
			}
		}

		/// <summary>
		/// Detects back-edges via a depth-first walk and breaks every cycle deterministically and silently -
		/// the optimizer never warns the user about them. Because components and their dependencies are always
		/// visited in a stable order, every run breaks the same edge the same way, so the resulting orders are
		/// reproducible across machines and reloads.
		/// </summary>
		private static void BreakCycles(Item[] components, Func<Type, Type[]> getConcreteTypeOptions)
		{
			var states = new Dictionary<Item, VisitState>(components.Length);
			var removedEdges = new HashSet<(Item from, Item to)>();

			foreach(var component in components)
			{
				if(!states.ContainsKey(component))
				{
					Visit(component);
				}
			}

			if(removedEdges.Count == 0)
			{
				return;
			}

			foreach(var component in components)
			{
				var dependencies = component.Dependencies;
				int removeCount = 0;
				foreach(var dependency in dependencies)
				{
					if(removedEdges.Contains((component, dependency)))
					{
						removeCount++;
					}
				}

				if(removeCount == 0)
				{
					continue;
				}

				var results = new Item[dependencies.Length - removeCount];
				int index = 0;
				foreach(var dependency in dependencies)
				{
					if(!removedEdges.Contains((component, dependency)))
					{
						results[index++] = dependency;
					}
				}

				component.Dependencies = results;
			}

			BuildDependents(components);

			void Visit(Item component)
			{
				states[component] = VisitState.InProgress;

				foreach(var dependency in component.Dependencies)
				{
					if(removedEdges.Contains((component, dependency)))
					{
						continue;
					}

					if(!states.TryGetValue(dependency, out var dependencyState))
					{
						Visit(dependency);
						continue;
					}

					if(dependencyState == VisitState.InProgress)
					{
						ResolveBackEdge(component, dependency);
					}
				}

				states[component] = VisitState.Done;
			}

			void ResolveBackEdge(Item from, Item to)
			{
				// For a direct two-component cycle, prefer to keep the edge toward the client that can not
				// be constructed without the other, before falling back to the stable lexical key, so that
				// previously well-resolved cases keep their current behaviour.
				bool hasReverseEdge = Array.IndexOf(to.Dependencies, from) != -1 && !removedEdges.Contains((to, from));
				if(hasReverseEdge)
				{
					GetCreatability(from, to, out bool fromMaybeCreatableWithoutTo, out bool fromForSureCreatableWithoutTo);
					GetCreatability(to, from, out bool toMaybeCreatableWithoutFrom, out bool toForSureCreatableWithoutFrom);

					if(!toMaybeCreatableWithoutFrom || fromForSureCreatableWithoutTo)
					{
						// 'from' should be initialized first -> drop its dependency on 'to'.
						removedEdges.Add((from, to));
						return;
					}

					if(!fromMaybeCreatableWithoutTo || toForSureCreatableWithoutFrom)
					{
						// 'to' should be initialized first -> drop its dependency on 'from'.
						removedEdges.Add((to, from));
						return;
					}

					// Ambiguous: drop the edge whose endpoint sorts last under the stable key.
					removedEdges.Add(CompareStable(to, from) >= 0 ? (from, to) : (to, from));
					return;
				}

				// Longer cycle: drop the back-edge that closed it.
				removedEdges.Add((from, to));
			}

			void GetCreatability(Item component, Item other, out bool maybeCreatableWithoutOther, out bool forSureCreatableWithoutOther)
			{
				var concreteTypeOptions = getConcreteTypeOptions(component.ClientType) ?? Type.EmptyTypes;
				if(concreteTypeOptions.Length == 0)
				{
					maybeCreatableWithoutOther = true;
					forSureCreatableWithoutOther = true;
					return;
				}

				var otherClientType = other.ClientType;
				bool maybeComponent = false, forSureComponent = true;
				bool anyHasConstructorWithoutOther = false, allHaveConstructorWithoutOther = true;
				foreach(var concreteType in concreteTypeOptions)
				{
					if(typeof(Component).IsAssignableFrom(concreteType))
					{
						maybeComponent = true;
					}
					else
					{
						forSureComponent = false;
					}

					if(HasConstructorWithoutParameterOfType(concreteType, otherClientType))
					{
						anyHasConstructorWithoutOther = true;
					}
					else
					{
						allHaveConstructorWithoutOther = false;
					}
				}

				forSureComponent &= maybeComponent;
				maybeCreatableWithoutOther = maybeComponent || anyHasConstructorWithoutOther;
				forSureCreatableWithoutOther = maybeCreatableWithoutOther && (forSureComponent || allHaveConstructorWithoutOther);
			}

			static bool HasConstructorWithoutParameterOfType(Type type, Type parameterType)
			{
				foreach(var constructor in type.GetConstructors())
				{
					bool hasParameterOfType = false;
					foreach(var parameter in constructor.GetParameters())
					{
						if(parameter.ParameterType == parameterType)
						{
							hasParameterOfType = true;
							break;
						}
					}

					if(!hasParameterOfType)
					{
						return true;
					}
				}

				return false;
			}
		}

		private static List<Item> TopologicallySort(Item[] components)
		{
			var results = new List<Item>(components.Length);
			var visited = new HashSet<Item>();

			foreach(var component in components)
			{
				Visit(component);
			}

			return results;

			void Visit(Item component)
			{
				if(!visited.Add(component))
				{
					return;
				}

				foreach(var dependency in component.Dependencies)
				{
					Visit(dependency);
				}

				results.Add(component);
			}
		}

		/// <summary>
		/// Pass 1: considers only components with no original order - newly added scripts. Existing components
		/// are left untouched so their orders - and their version control history - stay put. New components are
		/// processed in dependency order so that each one sees its dependencies' orders already settled, then
		/// placed with the largest-gap rule.
		/// </summary>
		private static void PlaceNewComponents(List<Item> topologicallySorted, Item[] components)
		{
			var movedBuffer = new List<Item>();
			foreach(var component in topologicallySorted)
			{
				if(!component.IsMovable || component.OriginalOrder.HasValue)
				{
					continue;
				}

				var band = component.ExecutionOrderRange;
				TryPlace(component, band, components, movedBuffer);
				movedBuffer.Clear();
			}
		}

		/// <summary>
		/// Pass 2: walks every component and asks whether its current order is still valid. Valid components are
		/// left exactly as they are - this is the core stability guarantee. Only invalid components are re-resolved.
		/// <para>
		/// When a component is moved, all its dependencies and dependents are flagged as dirty and re-validated,
		/// bounded by a budget counter to guarantee termination.
		/// </para>
		/// </summary>
		private static void ValidateAndRepair(List<Item> topologicallySorted, Item[] components)
		{
			var queue = new Queue<Item>(topologicallySorted);
			var queued = new HashSet<Item>(topologicallySorted);
			var movedBuffer = new List<Item>();
			int budget = Math.Max(64, components.Length * 8);

			while(queue.Count > 0)
			{
				if(budget-- <= 0)
				{
					// Bounded by the budget counter: leave the remaining components on their existing orders
					// and move on - no exception, no user warning.
					#if DEV_MODE
					Debug.Log($"{nameof(InitOrderOptimizer)} budget exhausted with {queue.Count} components still dirty.");
					#endif
					return;
				}

				var component = queue.Dequeue();
				queued.Remove(component);

				if(!component.IsMovable)
				{
					continue;
				}

				var band = component.ExecutionOrderRange;
				if(component.IsCurrentOrderValidRelativeToDependencies(band))
				{
					continue;
				}

				movedBuffer.Clear();
				if(!TryPlace(component, band, components, movedBuffer))
				{
					continue;
				}

				foreach(var movedComponent in movedBuffer)
				{
					foreach(var neighbour in movedComponent.Dependencies)
					{
						Enqueue(neighbour);
					}

					foreach(var neighbour in movedComponent.Dependents)
					{
						Enqueue(neighbour);
					}
				}
			}

			void Enqueue(Item component)
			{
				if(queued.Add(component))
				{
					queue.Enqueue(component);
				}
			}
		}

		private static bool TryPlace(Item component, Vector2Int range, Item[] components, List<Item> moved)
		{
			component.GetConstraints(range, out int min, out int max);
			if(min <= max)
			{
				var occupiedOrders = GetOccupiedOrders(component, components, min, max);
				if(TryChooseOrder(min, max, occupiedOrders, out int order))
				{
					component.SetNewOrder(order);
					moved.Add(component);
					return true;
				}
			}

			return TryMakeRoom(component, range, components, moved);
		}

		/// <summary>
		/// Collects the orders, inside [<paramref name="min"/>, <paramref name="max"/>], that are already occupied
		/// by any other component in the graph - not only ones that originally belong to the same category band.
		/// <para>
		/// Execution order is a single, global integer space: two components from different bands can both end up
		/// requiring a slot in the very same numeric region once one or both of them are forced to escape their own
		/// band (e.g. two unrelated components with no dependency between them that both depend on the same
		/// immovable anchor, and so both need to land just past it). Restricting occupancy to same-band peers
		/// would make both of them blind to each other, letting them collide on the exact same order.
		/// </para>
		/// </summary>
		private static List<int> GetOccupiedOrders(Item component, Item[] components, int min, int max)
		{
			var results = new List<int>();
			foreach(var other in components)
			{
				if(ReferenceEquals(other, component) || !HasOccupiedOrder(other))
				{
					continue;
				}

				int order = other.CurrentOrder;
				if(order >= min && order <= max)
				{
					results.Add(order);
				}
			}

			results.Sort();
			return results;
		}

		/// <summary>
		/// If a component's execution order needs to be placed between two other components, but there is no room
		/// for it, then one or both of the other components need to be moved to make room.
		/// <para>
		/// Before pushing a component out of the way, all other adjacent components that would also have to get
		/// pushed out of the way are collected into a group, and the whole group is then spread evenly across the
		/// space available in the direction that contains the most index space. This minimizes the number of times
		/// that a component needs to be pushed, compared to moving them only one index at a time.
		/// </para>
		/// </summary>
		private static bool TryMakeRoom(Item component, Vector2Int range, Item[] components, List<Item> moved)
		{
			component.GetConstraints(range, out int min, out int max);

			// The component must land strictly between these two values.
			int lowerBound = min - 1;
			int upperBound = max + 1;

			if(upperBound - 1 < lowerBound)
			{
				// The existing orders are inverted so badly that pushing can not help;
				// re-validation of the offending dependents will repair this instead.
				return false;
			}

			var occupants = GetSameBandOccupantsSorted(component, components);

			var chainDown = CollectChain(occupants, upperBound - 1, -1, range, out int wallBelow);
			var chainUp = CollectChain(occupants, lowerBound + 1, +1, range, out int wallAbove);

			int groupCountDown = chainDown is { Count: > 0 } ? chainDown.Count + 1 : -1;
			int groupCountUp = chainUp is { Count: > 0 } ? chainUp.Count + 1 : -1;

			long spaceDown = upperBound - 1 - (long)wallBelow;
			long spaceUp = wallAbove - (long)(lowerBound + 1);

			bool canPushDown = groupCountDown > 0 && upperBound - (long)wallBelow - 1 >= groupCountDown;
			bool canPushUp = groupCountUp > 0 && wallAbove - (long)lowerBound - 1 >= groupCountUp;

			bool pushDown;
			if(canPushDown && canPushUp)
			{
				pushDown = spaceDown >= spaceUp;
			}
			else if(canPushDown || canPushUp)
			{
				pushDown = canPushDown;
			}
			else
			{
				#if DEV_MODE && DEBUG_ENABLED
				Debug.Log(
					$"{nameof(InitOrderOptimizer)}: no feasible slot for {component.Type} in the [{range.x}, {range.y}] band. " +
					$"Feasible interval [min={min}, max={max}] is empty or pinned against the band edge — " +
					"a dependency or dependent likely sits at the boundary.\n" +
					$"groupCountDown:{groupCountDown}, groupCountUp:{groupCountUp}, spaceDown:{spaceDown}, spaceUp:{spaceUp}");
				#endif
				return false;
			}

			if(pushDown)
			{
				int step = (int)((upperBound - (long)wallBelow) / (groupCountDown + 1));
				Spread(component, chainDown, upperBound, -step, moved);
			}
			else
			{
				int step = (int)((wallAbove - (long)lowerBound) / (groupCountUp + 1));
				Spread(component, chainUp, lowerBound, step, moved);
			}

			return true;

			static void Spread(Item component, List<Item> chain, int start, int step, List<Item> moved)
			{
				int order = start + step;
				component.SetNewOrder(order);
				moved.Add(component);

				foreach(var pushed in chain)
				{
					order += step;
					pushed.SetNewOrder(order);
					moved.Add(pushed);
				}
			}
		}

		/// <summary>
		/// Collects the maximal run of movable components occupying consecutive orders starting from
		/// <paramref name="startOrder"/> and extending in <paramref name="direction"/>. The run ends at the
		/// first free order, at the first immovable component, or at the edge of the category band.
		/// </summary>
		/// <param name="wall">
		/// The order of the first occupied or immovable slot beyond the collected chain,
		/// or the virtual wall just outside the band if there is none.
		/// </param>
		/// <returns> The collected chain, or <see langword="null"/> if <paramref name="startOrder"/> is outside the band. </returns>
		private static List<Item> CollectChain(List<Item> occupants, int startOrder, int direction, Vector2Int range, out int wall)
		{
			wall = direction < 0 ? range.x - 1 : range.y + 1;
			if(startOrder < range.x || startOrder > range.y)
			{
				return null;
			}

			var chain = new List<Item>();
			int chainEnd = startOrder - direction;

			if(direction < 0)
			{
				for(int i = occupants.Count - 1; i >= 0; i--)
				{
					var occupant = occupants[i];
					int order = occupant.CurrentOrder;
					if(order > startOrder)
					{
						continue;
					}

					if(order < chainEnd - 1)
					{
						wall = order;
						return chain;
					}

					if(!occupant.IsMovable)
					{
						wall = order;
						return chain;
					}

					chain.Add(occupant);
					if(order < chainEnd)
					{
						chainEnd = order;
					}
				}
			}
			else
			{
				for(int i = 0, count = occupants.Count; i < count; i++)
				{
					var occupant = occupants[i];
					int order = occupant.CurrentOrder;
					if(order < startOrder)
					{
						continue;
					}

					if(order > chainEnd + 1)
					{
						wall = order;
						return chain;
					}

					if(!occupant.IsMovable)
					{
						wall = order;
						return chain;
					}

					chain.Add(occupant);
					if(order > chainEnd)
					{
						chainEnd = order;
					}
				}
			}

			return chain;
		}

		/// <summary>
		/// Returns every other occupied component in the graph, sorted by current order, regardless of which
		/// category band it originally belongs to - see <see cref="GetOccupiedOrders"/> for why occupancy must be
		/// considered globally rather than per-band once escaped orders are in play.
		/// </summary>
		private static List<Item> GetSameBandOccupantsSorted(Item component, Item[] components)
		{
			var results = new List<Item>();
			foreach(var other in components)
			{
				if(!ReferenceEquals(other, component) && HasOccupiedOrder(other))
				{
					results.Add(other);
				}
			}

			results.Sort(static (x, y) =>
			{
				int result = x.CurrentOrder.CompareTo(y.CurrentOrder);
				return result != 0 ? result : CompareStable(x, y);
			});

			return results;
		}

		private static bool HasOccupiedOrder(Item component) => !component.IsMovable || component.IsNewOrderResolved || component.OriginalOrder.HasValue;

		private enum VisitState { InProgress, Done }

		/// <summary>
		/// Builds the <see cref="Item"/> dependency graph from an <see cref="Snapshot"/>.
		/// Pure reflection over immutable data; never touches any Unity APIs, so it can run on a background thread.
		/// </summary>
		private static class ExecutionOrderGraphBuilder
		{
			public static Item[] Build(Snapshot snapshot)
			{
				var snapshots = snapshot.Components;
				int count = snapshots.Length;
				var components = new Item[count];
				for(int i = 0; i < count; i++)
				{
					var componentSnapshot = snapshots[i];
					components[i] = new(
						componentSnapshot.Type,
						componentSnapshot.ExecutionOrderRange,
						componentSnapshot.OriginalOrder,
						componentSnapshot.IsMovable,
						componentSnapshot.Script,
						componentSnapshot.ClientType,
						componentSnapshot.IsService,
						componentSnapshot.IsInitializer,
						componentSnapshot.IsSceneBasedService
					);
				}

				var dependencies = new List<Item>();
				for(int i = 0; i < count; i++)
				{
					var dependent = snapshots[i];
					dependencies.Clear();
					HashSet<Item> initAfterDependencies = null;

					for(int j = 0; j < count; j++)
					{
						if(i == j)
						{
							continue;
						}

						var dependency = snapshots[j];

						// An initializer initializes its client before the client's own Awake executes, so it can
						// never be ordered after it. An edge pointing from an initializer to its own client is a
						// contradiction and is ignored - including one declared via [InitAfter], which users are
						// tempted to add when they hit the "was called after target ... has already executed"
						// warning at runtime, and which would otherwise drag the initializer behind its client.
						if(dependent.IsInitializer && dependency.ClientType == dependent.ClientType)
						{
							continue;
						}

						// User-declared [InitAfter] edges are merged in, and always take precedence
						// over automatically detected dependencies pointing in the opposite direction.
						// They are also tracked separately, because unlike automatically detected
						// dependencies, they are honoured even when that requires assigning an
						// execution order outside the component's category band.
						if(HasInitAfterEdge(dependent, dependency))
						{
							dependencies.Add(components[j]);
							(initAfterDependencies ??= new()).Add(components[j]);
							continue;
						}

						if(!HasInitAfterEdge(dependency, dependent) && Requires(dependent, dependency))
						{
							dependencies.Add(components[j]);
						}
					}

					components[i].Dependencies = dependencies.ToArray();
					components[i].InitAfterDependencies = initAfterDependencies;
				}

				return components;
			}

			/// <summary>
			/// Determines whether <paramref name="component"/> has declared via the <see cref="InitAfterAttribute"/>
			/// that it should only be initialized after <paramref name="other"/>.
			/// </summary>
			private static bool HasInitAfterEdge(Snapshot.Item component, Snapshot.Item other)
			{
				foreach(var initAfterType in component.InitAfterTypes)
				{
					if(initAfterType == other.Type || initAfterType.IsAssignableFrom(other.ClientType))
					{
						return true;
					}
				}

				return false;
			}

			/// <summary>
			/// Determines whether <paramref name="component"/>'s client depends on <paramref name="other"/>'s client,
			/// in which case <paramref name="other"/> should be initialized first.
			/// </summary>
			private static bool Requires(Snapshot.Item component, Snapshot.Item other)
			{
				foreach(var argumentType in component.InitArgumentTypes)
				{
					if(TypeUtility.IsBaseType(argumentType))
					{
						continue;
					}

					if(argumentType.IsAssignableFrom(other.ClientType))
					{
						return true;
					}

					// The client could depend on IValueProvider<T> instead of T directly.
					if(argumentType is { IsGenericParameter: false, IsByRef: false, IsPointer: false }
						&& typeof(IValueProvider<>).MakeGenericType(argumentType).IsAssignableFrom(other.ClientType))
					{
						return true;
					}
				}

				return false;
			}
		}

		/// <summary>
		/// One node in the dependency graph processed by the <see cref="InitOrderOptimizer"/>.
		/// <para>
		/// Carries the component type's resolved dependency nodes, the snapshotted original execution order,
		/// and the order the solver assigns. <see cref="CurrentOrder"/> always reflects the best-known order
		/// (new if resolved, else original, else the category default), which is what neighbours read while solving.
		/// </para>
		/// </summary>
		internal sealed class Item
		{
			private const int InitAfterOffsetWhenOutOfCategoryMinMaxRange = 999;

			public Type Type { get; }

			/// <summary>
			/// The inclusive range of execution order values this component may occupy (its band).
			/// </summary>
			public Vector2Int ExecutionOrderRange { get; }

			public Item[] Dependencies { get; internal set; } = Array.Empty<Item>();
			public Item[] Dependents { get; internal set; } = Array.Empty<Item>();

			/// <summary>
			/// The subset of <see cref="Dependencies"/> declared explicitly by the user via
			/// <see cref="InitAfterAttribute"/>, or <see langword="null"/> if there are none.
			/// <para>
			/// These are hard ordering constraints: they are always honoured, even when doing so requires
			/// assigning an execution order outside the component's category band. Automatically detected
			/// dependencies, by contrast, are honoured only when they can be satisfied inside the band
			/// (see <see cref="GetConstraints"/>).
			/// </para>
			/// </summary>
			public HashSet<Item> InitAfterDependencies { get; internal set; }

			/// <summary>
			/// The script asset of <see cref="Type"/>, captured on the main thread during the snapshot phase.
			/// Never dereferenced on background threads.
			/// </summary>
			public MonoScript Script { get; }

			/// <summary>
			/// The type whose instances actually satisfy dependencies of other components.
			/// For an initializer this is its client type; for a MonoBehaviour&lt;T...&gt; client it is the type itself.
			/// </summary>
			public Type ClientType { get; }

			/// <summary>
			/// Snapshot of the execution order the script had when the solve started, or
			/// <see langword="null"/> if it had none (a newly added script), or if the order fell outside
			/// the category band - a stale value left behind e.g. by the user narrowing the band in
			/// Project Settings. Stale orders are discarded so that the component gets re-placed from
			/// scratch, exactly like a newly added script, instead of the solver trying to repair around
			/// a value that can no longer be valid, or letting it constrain the placement of its neighbours.
			/// </summary>
			public int? OriginalOrder { get; }

			/// <summary>
			/// The execution order the script actually had when the solve started, without the out-of-band
			/// discarding applied to <see cref="OriginalOrder"/>. Used only when applying results, to
			/// determine whether the script asset actually needs to be written to.
			/// </summary>
			public int? OriginalOrderRaw { get; }

			public int? NewOrder { get; private set; }

			public int CurrentOrder => NewOrder ?? OriginalOrder ?? ExecutionOrderRange.y;
			public bool IsNewOrderResolved => NewOrder.HasValue;

			/// <summary>
			/// <see langword="true"/> if the type can be moved by the optimizer, i.e. it does not have a fixed order
			/// and is not locked. Components that are not movable are treated as anchors and are never modified.
			/// </summary>
			public bool IsMovable { get; }

			/// <summary>
			/// <see langword="true"/> if this component is a <see cref="ServiceAttribute">service</see> whose
			/// instances are provided on demand by the service infrastructure. A dependency on a service is
			/// therefore never gated by script execution order, and cross-band constraints against it may be
			/// waived (see <see cref="ShouldWaiveConstraint"/>); a dependency on a non-service component is not.
			/// </summary>
			public bool IsService { get; }

			/// <summary>
			/// <see langword="true"/> if this component is a service located from an existing scene instance
			/// (<see cref="ServiceAttribute.FindFromScene"/> or <see cref="ServiceAttribute.LoadScene"/>), rather
			/// than one instantiated on demand. See <see cref="Snapshot.Item.IsSceneBasedService"/> for why a
			/// dependency on one of these is never waived, unlike one on an on-demand service.
			/// </summary>
			public bool IsSceneBasedService { get; }

			/// <summary>
			/// <see langword="true"/> if this component is an <see cref="IInitializer"/>, whose whole purpose is to
			/// initialize its client before the client's own Awake runs. Because that client lives in a later band,
			/// an initializer can never be pushed past its own band's upper edge without also being pushed past its
			/// client (see <see cref="ShouldWaiveConstraint"/>).
			/// </summary>
			public bool IsInitializer { get; }

			public Item(Type type, Vector2Int executionOrderRange, int? originalOrder = null, bool isMovable = false, MonoScript script = null, Type clientType = null, bool isService = false, bool isInitializer = false, bool isSceneBasedService = false)
			{
				Type = type;
				ExecutionOrderRange = executionOrderRange;
				OriginalOrderRaw = originalOrder;
				OriginalOrder = isMovable && originalOrder is int order && (order < executionOrderRange.x || order > executionOrderRange.y)
					? null
					: originalOrder;
				IsMovable = isMovable;
				Script = script;
				ClientType = clientType ?? type;
				IsService = isService;
				IsSceneBasedService = isSceneBasedService;
				IsInitializer = isInitializer;
			}

			internal void SetNewOrder(int order) => NewOrder = order;

			/// <summary>
			/// Determines whether the edge to the given dependency was declared explicitly by the user
			/// via <see cref="InitAfterAttribute"/>, making it a hard, band-trumping ordering constraint.
			/// </summary>
			private bool IsInitAfterDependency(Item dependency) => InitAfterDependencies is not null && InitAfterDependencies.Contains(dependency);

			/// <summary>
			/// Determines whether the automatically detected dependency constraint against the given dependency
			/// should be waived instead of enforced, because honouring it via script execution order is unnecessary.
			/// <para>
			/// This happens only when the dependency is a <see cref="ServiceAttribute">service</see> that is
			/// instantiated on demand by the framework itself (i.e. NOT <see cref="IsSceneBasedService"/>) and
			/// belongs to a later band and sits at or above this component's band's upper edge - e.g. an
			/// initializer depending on a plain service component anchored at its default execution order of 0. By
			/// design, script execution order does not gate the availability of such a service: the framework
			/// guarantees it is fully initialized before it is ever handed out. Waiving the constraint keeps the
			/// component inside its own band, instead of it - and transitively all of its dependents - being
			/// dragged past the band's upper edge.
			/// </para>
			/// <para>
			/// A dependency on a <see cref="IsSceneBasedService">scene-based service</see> is never waived, even
			/// though it is still a service: it is merely looked up from a pre-existing scene instance, and unless
			/// an <see cref="IInitializer"/> happens to be attached to that specific instance - which can not be
			/// known at edit time - its own Init only runs through its ordinary Awake, still gated by script
			/// execution order like any other component. Treating it as exempt would let a dependent be placed
			/// before the scene-based service has actually initialized.
			/// </para>
			/// <para>
			/// It also happens when the dependent is an <see cref="IInitializer"/> and the dependency belongs to a
			/// later band. An initializer must always run before its own client, which lives in that same later
			/// band, so it can never satisfy such a constraint by moving past its own band's upper edge - doing so
			/// would place it behind the very client it exists to initialize. The initialization order requirement
			/// is still preserved by the same-band edge to the dependency's own initializer, when it has one.
			/// </para>
			/// <para>
			/// For any other component, a dependency on a non-service component is never waived: such a component
			/// is a regular <see cref="MonoBehaviour"/> whose own initialization runs by script execution order, so
			/// it must be initialized before its dependent even when honouring that requires placing one of them
			/// outside its category band. Constraints against dependencies in the component's own band are never
			/// waived: those represent real initialization order requirements between peers, and are repaired by
			/// pushing neighbours out of the way instead. User-declared <see cref="InitAfterAttribute"/>
			/// constraints are never waived either; they always trump band containment.
			/// </para>
			/// </summary>
			private bool ShouldWaiveConstraint(Item dependency, Vector2Int range)
			{
				if(IsInitAfterDependency(dependency)
					|| dependency.ExecutionOrderRange == ExecutionOrderRange
					|| dependency.CurrentOrder < range.y)
				{
					return false;
				}

				// Script execution order never gates the availability of a service that the framework instantiates
				// on demand itself. A service merely looked up from an existing scene instance is not exempt: its
				// own initialization still runs through its ordinary Awake, gated by script execution order, unless
				// an initializer happens to be attached to it - which can not be determined at edit time.
				if(dependency.IsService && !dependency.IsSceneBasedService)
				{
					return true;
				}

				// An initializer must always run before its own client, which lives in the later band that the
				// dependency belongs to. Moving the initializer after the dependency would therefore also move it
				// after its own client, which has already awoken by that point - the exact situation the runtime
				// warns about with "Initializer.Awake was called after target Client.Awake has already executed!".
				return IsInitializer;
			}

			/// <summary>
			/// Computes the inclusive range of execution order values this component may occupy so that it runs
			/// after all its dependencies and before all its dependents, preferably within its category band.
			/// <para>
			/// User-declared ordering constraints trump band containment: if an <see cref="InitAfterAttribute"/>
			/// constraint cannot be satisfied anywhere inside the band, the range is extended past the band's
			/// upper edge (with bounded headroom) instead of being clamped to it, so that the attribute is still
			/// honoured even when its target's order lies outside the band. An automatically detected dependency
			/// extends the range upward only when it is not waived (see <see cref="ShouldWaiveConstraint"/>) and
			/// can not be satisfied inside the band: because it belongs to a different band, or because it is a
			/// same-band peer that has itself already been forced above the band, and so can no longer be pushed
			/// aside to make room. Waiving covers the rest, so that e.g. an initializer never escapes its band
			/// just because it depends on a service anchored at the default order of 0.
			/// Constraints from dependents can still extend the range downward - initializing earlier than the
			/// band prescribes is always safe.
			/// </para>
			/// <para>
			/// If the resulting <paramref name="min"/> is greater than <paramref name="max"/>,
			/// the component has no feasible slot without pushing neighbours out of the way.
			/// </para>
			/// </summary>
			public void GetConstraints(Vector2Int range, out int min, out int max)
			{
				int? requiredMin = null;
				int? bandEscapingRequiredMin = null;
				foreach(var dependency in Dependencies)
				{
					if(!dependency.NewOrder.HasValue && !dependency.OriginalOrder.HasValue)
					{
						continue;
					}

					bool isInitAfter = IsInitAfterDependency(dependency);
					if(!isInitAfter && ShouldWaiveConstraint(dependency, range))
					{
						continue;
					}

					int candidate = dependency.CurrentOrder + 1;

					// A user-declared [InitAfter] edge, or an automatically detected dependency on a component in
					// a different band, may force this component past its own band's upper edge so that it still
					// runs after the dependency (see the range extension below). So may a same-band peer that has
					// itself already been forced above the band: it can not be pushed back inside the band to make
					// room, so the only way to still run after it is to follow it out. Constraints from same-band
					// peers that are still inside the band never escape it - those are repaired by pushing
					// neighbours out of the way instead. Note that "candidate > range.y" (rather than
					// "dependency.CurrentOrder > range.y") is deliberate: when the dependency sits exactly at the
					// band's upper edge, candidate (dependency.CurrentOrder + 1) is already past it, so this must
					// escape too - an immovable anchor pinned to the very last order in the band can never be
					// pushed aside to make room inside it.
					if(isInitAfter || dependency.ExecutionOrderRange != ExecutionOrderRange || candidate > range.y)
					{
						if(bandEscapingRequiredMin is not { } currentEscapingMin || candidate > currentEscapingMin)
						{
							bandEscapingRequiredMin = candidate;
						}
					}

					if(requiredMin is not { } currentMin || candidate > currentMin)
					{
						requiredMin = candidate;
					}
				}

				int? requiredMax = null;
				foreach(var dependent in Dependents)
				{
					if(dependent.NewOrder.HasValue || dependent.OriginalOrder.HasValue)
					{
						int candidate = dependent.CurrentOrder - 1;
						if(requiredMax is not { } currentMax || candidate < currentMax)
						{
							requiredMax = candidate;
						}
					}
				}

				min = requiredMin is { } hardMin && hardMin > range.x ? hardMin : range.x;
				max = requiredMax is { } hardMax && hardMax < range.y ? hardMax : range.y;

				if(min <= max)
				{
					return;
				}

				// Constraints from [InitAfter], from a cross-band dependency, or from dependents can trump the
				// category band: when honouring them is impossible anywhere inside the band, extend the feasible
				// range past the violated band edge instead of clamping to it. Bounded headroom keeps the escaped
				// component close to the constraint that forced it out, and keeps placement deterministic across
				// reloads. Automatically detected constraints against a service are waived rather than escaping
				// the band (see ShouldWaiveConstraint), so only genuine ordering requirements reach this point.
				if(bandEscapingRequiredMin is { } forcedMin && forcedMin > range.y)
				{
					min = forcedMin;
					max = (int)Math.Min(requiredMax ?? short.MaxValue, Math.Min((long)forcedMin + InitAfterOffsetWhenOutOfCategoryMinMaxRange, short.MaxValue - 1));
				}
				else if(requiredMax is { } forcedMax && forcedMax < range.x)
				{
					max = forcedMax;
					min = (int)Math.Max(requiredMin ?? short.MinValue, Math.Max((long)forcedMax - InitAfterOffsetWhenOutOfCategoryMinMaxRange, short.MinValue + 1));
				}
			}

			/// <summary>
			/// Determines whether the existing order is strictly greater than the orders of all dependencies
			/// and sits inside the category band. Constraints from dependents are intentionally not considered:
			/// when a dependency pair is in conflict, it is always the dependent that gets repaired, which keeps
			/// the earlier, already-valid component's order - and its version control history - untouched.
			/// <para>
			/// An order above the band is also accepted when <see cref="InitAfterAttribute"/> or dependency
			/// constraints force the component past the band's upper edge, provided it sits within the bounded
			/// headroom past the tightest constraint. Automatically detected dependency constraints that could never be satisfied
			/// inside the band are waived here exactly like they are during placement
			/// (see <see cref="ShouldWaiveConstraint"/>), so that a validly placed component is not needlessly
			/// moved on every optimization pass.
			/// </para>
			/// </summary>
			internal bool IsCurrentOrderValidRelativeToDependencies(Vector2Int range)
			{
				if(!IsMovable)
				{
					return true;
				}

				int order = CurrentOrder;
				if(order < range.x)
				{
					return false;
				}

				int requiredMin = range.x;
				foreach(var dependency in Dependencies)
				{
					if(ShouldWaiveConstraint(dependency, range))
					{
						continue;
					}

					if(dependency.CurrentOrder >= order)
					{
						return false;
					}

					if((dependency.NewOrder.HasValue || dependency.OriginalOrder.HasValue) && dependency.CurrentOrder + 1 > requiredMin)
					{
						requiredMin = dependency.CurrentOrder + 1;
					}
				}

				if(order <= range.y)
				{
					return true;
				}

				return requiredMin > range.y && order - (long)requiredMin <= InitAfterOffsetWhenOutOfCategoryMinMaxRange;
			}

			public override string ToString() => $"{Type.Name} (band=[{ExecutionOrderRange.x}, {ExecutionOrderRange.y}], order={CurrentOrder})";
		}

		/// <summary>
		/// Contains all data the <see cref="InitOrderOptimizer"/> solver needs, captured on
		/// the main thread using main-thread-only Unity APIs
		/// (TypeCache, MonoImporter), so that the solver itself can run on a background thread.
		/// </summary>
		internal sealed class Snapshot
		{
			public readonly Item[] Components;

			/// <summary>
			/// All non-abstract types that could satisfy each client type, precomputed on the main thread
			/// (enumerating derived types requires TypeCache). Used by the cycle resolution heuristic.
			/// </summary>
			public readonly Dictionary<Type, Type[]> ConcreteTypeOptions = new();

			/// <summary>
			/// Value of <see cref="InitOrderOptimizer"/>'s generation counter when this snapshot was captured.
			/// An asset change that lands mid-solve invalidates the in-flight plan.
			/// </summary>
			public readonly int Generation;

			public Snapshot(params Item[] components) => Components = components;

			public Snapshot(Item[] components, Dictionary<Type, Type[]> concreteTypeOptions, int generation) : this()
			{
				Components = components;
				ConcreteTypeOptions = concreteTypeOptions;
				Generation = generation;
			}

			/// <summary>
			/// Collects every type that the given captured components declare a dependency on - via an Init
			/// argument, or via <see cref="InitAfterAttribute"/> - so that the ones that were not captured
			/// themselves can still be anchored in the graph at their existing execution orders.
			/// <para>
			/// Interfaces and abstract classes are left out: they identify no single component whose execution
			/// order could be anchored. So are base types such as <see cref="Component"/> and
			/// <see cref="MonoBehaviour"/>, which the graph builder does not treat as dependencies either.
			/// Targets of <see cref="InitAfterAttribute"/> are always included, whatever they are, because the
			/// user named them explicitly; it is up to the caller to skip the ones it can not anchor.
			/// </para>
			/// </summary>
			internal static HashSet<Type> GetDependencyTypes(IReadOnlyList<Item> captured)
			{
				var results = new HashSet<Type>();
				foreach(var component in captured)
				{
					foreach(var targetType in component.InitAfterTypes)
					{
						results.Add(targetType);
					}

					foreach(var argumentType in component.InitArgumentTypes)
					{
						if(!argumentType.IsAbstract && !TypeUtility.IsBaseType(argumentType))
						{
							results.Add(argumentType);
						}
					}
				}

				return results;
			}

			public Type[] GetConcreteTypeOptions(Type clientType)
				=> ConcreteTypeOptions.TryGetValue(clientType, out var options)
					? options
					: clientType.IsAbstract
						? Type.EmptyTypes
						: new[] { clientType };

			/// <summary>
			/// The plain-data snapshot of one candidate component.
			/// </summary>
			internal sealed class Item
			{
				public readonly Type Type;

				/// <summary>
				/// The inclusive range of execution order values this component may occupy (its band).
				/// </summary>
				public readonly Vector2Int ExecutionOrderRange;

				public readonly MonoScript Script;

				/// <summary>
				/// The type whose instances satisfy dependencies of other components. For an initializer this is its
				/// client type; for a MonoBehaviour&lt;T...&gt; client it is the type itself.
				/// </summary>
				public readonly Type ClientType;

				/// <summary>
				/// <see langword="true"/> if the component is a <see cref="ServiceAttribute">service</see>: its
				/// instances are provided on demand by the service infrastructure, so a dependency on it never
				/// needs to be honoured via script execution order (see <see cref="Item.ShouldWaiveConstraint"/>).
				/// </summary>
				public readonly bool IsService;

				/// <summary>
				/// <see langword="true"/> if the component is a service that is located from an existing instance
				/// already present in a scene (<see cref="ServiceAttribute.FindFromScene"/> or
				/// <see cref="ServiceAttribute.LoadScene"/>), as opposed to one instantiated on demand.
				/// <para>
				/// The "initialized on demand" guarantee that lets a dependency on a service be honoured regardless
				/// of script execution order (see <see cref="Item.ShouldWaiveConstraint"/>) only actually holds when
				/// the framework itself constructs the instance (in which case it always runs Init before handing it
				/// out). A scene-based service is instead a pre-existing component that the framework merely looks
				/// up: unless an <see cref="IInitializer"/> happens to be attached to it - something that can not be
				/// determined at edit time, since it depends on the specific scene/prefab content - its own Init
				/// only ever runs through its ordinary Awake, gated by script execution order like any other
				/// component. So the constraint must not be waived for these.
				/// </para>
				/// </summary>
				public readonly bool IsSceneBasedService;

				/// <summary>
				/// <see langword="true"/> if the component is an <see cref="IInitializer"/>: it initializes its
				/// client before the client's own Awake runs, so it can never be ordered after its own client,
				/// nor after any dependency that belongs to a later band (see <see cref="Item.ShouldWaiveConstraint"/>).
				/// </summary>
				public readonly bool IsInitializer;

				/// <summary>
				/// The types of the objects that this component depends on (its Init arguments).
				/// </summary>
				public readonly Type[] InitArgumentTypes;

				/// <summary>
				/// The types listed in the component's <see cref="InitAfterAttribute"/>, if any.
				/// </summary>
				public readonly Type[] InitAfterTypes;

				/// <summary>
				/// Snapshot of the script's execution order, or <see langword="null"/> if it has none.
				/// </summary>
				public readonly int? OriginalOrder;

				public readonly bool IsMovable;

				public Item(Type type, Vector2Int executionOrderRange, MonoScript script = null, Type clientType = null, Type[] initArgumentTypes = null, Type[] initAfterTypes = null, int? originalOrder = null, bool isMovable = true, bool isService = false, bool isInitializer = false, bool isSceneBasedService = false)
				{
					Type = type;
					ExecutionOrderRange = executionOrderRange;
					Script = script;
					ClientType = clientType ?? type;
					IsService = isService;
					IsSceneBasedService = isSceneBasedService;
					IsInitializer = isInitializer;
					InitArgumentTypes = initArgumentTypes ?? Type.EmptyTypes;
					InitAfterTypes = initAfterTypes ?? Type.EmptyTypes;
					OriginalOrder = originalOrder;
					IsMovable = isMovable;
				}
			}

		}
	}
}