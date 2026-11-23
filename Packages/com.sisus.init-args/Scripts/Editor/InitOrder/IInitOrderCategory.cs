using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Sisus.Init.EditorOnly
{
	/// <summary>
	/// A component category handled by the <see cref="InitOrderOptimizer"/>.
	/// <para>
	/// Each provider knows how to enumerate its candidate types via TypeCache, report the execution order
	/// band it lives in, and extract each type's dependency types. This is the single extension point for adding
	/// coverage for more component categories: every non-abstract implementation is discovered via TypeCache,
	/// instantiated by <see cref="DependentCategories.CreateAll"/>, and drawn in Project Settings automatically.
	/// </para>
	/// <para>
	/// Implementations must define a public parameterless constructor.
	/// </para>
	/// </summary>
	internal interface IInitOrderCategory
	{
		/// <summary>
		/// Creates an instance of every non-abstract <see cref="IInitOrderCategory"/> implementation.
		/// <para>
		/// Implementations must define a public parameterless constructor; types without one are skipped.
		/// </para>
		/// </summary>
		internal static IInitOrderCategory[] CreateAll()
		{
			var results = new List<IInitOrderCategory>();
			foreach(var type in TypeCache.GetTypesDerivedFrom<IInitOrderCategory>())
			{
				if(type.IsAbstract || type.ContainsGenericParameters)
				{
					continue;
				}

				try
				{
					if(type.GetConstructor(Type.EmptyTypes) is not null)
					{
						results.Add((IInitOrderCategory)Activator.CreateInstance(type));
					}
					#if DEV_MODE
					else
					{
						Debug.LogWarning($"{type.Name} implements {nameof(IInitOrderCategory)} but does not define a public parameterless constructor, and will be ignored.");
					}
					#endif
				}
				catch(Exception exception)
				{
					#if DEV_MODE
					Debug.LogException(exception);
					#else
					_ = exception;
					#endif
				}
			}

			results.Sort((a, b) => a.DefaultExecutionOrderRange.y.CompareTo(b.DefaultExecutionOrderRange.y));

			#if DEV_MODE
			for(int i = 1; i < results.Count; i++)
			{
				if(string.Equals(results[i].Name, results[i - 1].Name))
				{
					Debug.LogWarning($"{results[i].GetType().Name} and {results[i - 1].GetType().Name} both use the name \"{results[i].Name}\". Each {nameof(IInitOrderCategory)} should have a unique name.");
				}
			}
			#endif

			return results.ToArray();
		}
		
		/// <summary>
		/// Display name of this category, shown in Project Settings &gt; Init(args).
		/// <para>
		/// Must be unique across all categories: it is also used as the persistent key identifying
		/// this category in <see cref="InitArgsProjectSettings.initOrderSettings"/>.
		/// </para>
		/// </summary>
		string Name { get; }

		/// <summary>
		/// The default inclusive range of execution order values that components of this category may occupy.
		/// <para>
		/// Categories with an identical range share one band; the optimizer never assigns components of
		/// one band an order inside another band.
		/// </para>
		/// <para>
		/// The user can narrow this range in Project Settings &gt; Init(args); the customized value is stored in
		/// <see cref="InitArgsProjectSettings"/> and takes precedence over this default during optimization.
		/// </para>
		/// </summary>
		Vector2Int DefaultExecutionOrderRange { get; }

		/// <summary>
		/// <see langword="false"/> if the user has disabled optimization of this category in Project Settings.
		/// <para>
		/// A disabled category is skipped during normal optimization, with one exception: any type carrying
		/// the <see cref="InitAfterAttribute"/> is always included, so its declared ordering is enforced
		/// regardless of settings.
		/// </para>
		/// </summary>
		bool AutoOptimize { get; set; }

		/// <summary>
		/// Enumerates all candidate types of this category. Main thread: cheap TypeCache enumeration only.
		/// </summary>
		IEnumerable<Type> EnumerateCandidateTypes();

		/// <summary>
		/// Gets the types of the objects that the given candidate type depends on.
		/// Pure reflection over <see cref="System.Type"/>; no Unity APIs.
		/// </summary>
		IEnumerable<Type> GetDependencyTypes(Type type);

		/// <summary>
		/// Gets the type whose instances satisfy dependencies of other components. For an initializer this is
		/// its client type; for a MonoBehaviour&lt;T...&gt; client it is the type itself.
		/// </summary>
		Type GetClientType(Type type);
	}
}