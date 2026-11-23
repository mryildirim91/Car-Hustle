//#define DEBUG_SERVICE_PROVIDERS
//#define DEBUG_SERVICE_CHANGED
//#define DEBUG_LAZY_INIT

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Sisus.Init.Internal;
using UnityEngine;
using UnityEngine.Scripting;
using static Sisus.NullExtensions;
using Component = UnityEngine.Component;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
using UnityEngine.ResourceManagement.ResourceLocations;
#endif

namespace Sisus.Init
{
	/// <summary>
	/// Utility class that clients can use to retrieve services that are accessible to them.
	/// <para>
	/// <see cref="Get{TService}"/> and <see cref="TryGet{TService}"/> can be used to acquire global services,
	/// while <see cref="GetFor{TService}(UnityEngine.Component)"/> and <see cref="TryGetFor{TService}(UnityEngine.Component, out TService)"/>
	/// can be used to acquire local services specific to a particular client.
	/// </para>
	/// <para>
	/// Services can be registered automatically using the <see cref="ServiceAttribute"/>, or manually using the
	/// <see cref="Set{TService}"/> and <see cref="AddFor{TService}(Clients, TService, UnityEngine.Component)"/> methods.
	/// </para>
	/// <para>
	/// Services can also be registered using the Inspector by selecting the "Make Service Of Type..." context menu item,
	/// or by dragging and dropping components onto a <see cref="Services"/> component. 
	/// </para>
	/// </summary>
	public static class Service
	{
		internal static Type nowSettingInstance;

		#if DEBUG
		private static bool batchEditingServices;
		internal static bool BatchEditingServices
		{
			set
			{
				if(batchEditingServices == value)
				{
					return;
				}

				batchEditingServices = value;
				if(!value)
				{
					AnyChangedEditorOnly?.Invoke();
				}
			}
		}

		internal static event Action AnyChangedEditorOnly;
		private static readonly List<ActiveServiceInfo> activeInstancesEditorOnlyEditMode = new(64);
		private static readonly List<ActiveServiceInfo> activeInstancesEditorOnlyPlayMode = new(64);
		private static readonly ServiceInfoOrderer serviceInfoOrdererEditorOnly = new();
		internal static List<ActiveServiceInfo> ActiveInstancesEditorOnly => Application.isPlaying ? activeInstancesEditorOnlyPlayMode : activeInstancesEditorOnlyEditMode;
		private static readonly List<ActiveServiceInfo> inactiveInstancesTemp = new(0);

		internal static void UsingActiveInstancesEditorOnly(Action<List<ActiveServiceInfo>, IEnumerable<ActiveServiceInfo>> action)
		{
			#if UNITY_EDITOR
			foreach(var services in Services.GetAllEditorOnly(includeInactive: true))
			{
				var providerIsInactive = !services.isActiveAndEnabled;
				foreach(var definition in services.providesServices)
				{
					if(definition.DefiningType is not { } definingType)
					{
						var service = definition.service;
						if(service)
						{
							inactiveInstancesTemp.Add(new(null, services.toClients, service, services, RegistererType.ServicesComponent));
						}
					}
					else
					{
						var service = definition.service;
						if(providerIsInactive || !service || service is Behaviour { isActiveAndEnabled: false })
						{
							inactiveInstancesTemp.Add(new(definingType, services.toClients, service, services, RegistererType.ServicesComponent));
						}
					}
				}
			}

			foreach(var serviceTag in ServiceTag.GetAllEditorOnly(includeInactive: true))
			{
				if(serviceTag.DefiningType is not { } definingType)
				{
					var service = serviceTag.Service;
					if(service)
					{
						inactiveInstancesTemp.Add(new(null, serviceTag.ToClients, service, serviceTag, RegistererType.ServiceTag));
					}
				}
				else
				{
					var service = serviceTag.Service;
					if(!serviceTag.isActiveAndEnabled || !service || service is Behaviour { isActiveAndEnabled: false })
					{
						inactiveInstancesTemp.Add(new(definingType, serviceTag.ToClients, service, serviceTag, RegistererType.ServiceTag));
					}
				}
			}

			#endif

			var activeInstances = ActiveInstancesEditorOnly;
			lock(activeInstances)
			{
				action(activeInstances, inactiveInstancesTemp);
			}

			inactiveInstancesTemp.Clear();
		}

		/// <summary>
		/// Adds the info to the list, or replaces the info that already describes the same service registration.
		/// </summary>
		/// <remarks>
		/// The list is kept sorted by the labels of the infos, but those are only generated lazily, when the
		/// Service Debugger window draws them; so <see cref="List{T}.BinarySearch(T, IComparer{T})"/> can fail to
		/// locate an existing info for the service. A linear search is what decides whether this is a new
		/// registration, and the binary search only picks the position that a new one is inserted at.
		/// </remarks>
		private static void AddOrReplaceEditorOnly([DisallowNull] List<ActiveServiceInfo> activeInstances, ActiveServiceInfo serviceInfo)
		{
			for(int i = activeInstances.Count - 1; i >= 0; i--)
			{
				if(activeInstances[i].Equals(serviceInfo))
				{
					activeInstances[i] = serviceInfo;
					return;
				}
			}

			var index = activeInstances.BinarySearch(serviceInfo, serviceInfoOrdererEditorOnly);
			activeInstances.Insert(index >= 0 ? index : ~index, serviceInfo);
		}

		/// <summary>
		/// Forgets all the services that were registered during the previous Play Mode session.
		/// <para>
		/// This is called when entering Play Mode, so that infos left over from an earlier session can not linger
		/// in the Service Debugger window. It matters when Reload Domain has been disabled in Enter Play Mode
		/// Settings, because then static state survives from one Play Mode session to the next one.
		/// </para>
		/// </summary>
		internal static void ResetPlayModeStateEditorOnly()
		{
			lock(activeInstancesEditorOnlyPlayMode)
			{
				activeInstancesEditorOnlyPlayMode.Clear();
			}
		}
		#endif

		/// <summary>
		/// Determines whether service of type <typeparamref name="TService"/>
		/// is available for the <paramref name="client"/>.
		/// <para>
		/// The service can be a local service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component in an active scene, or a global service registered using
		/// a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client that needs the service. </param>
		/// <returns>
		/// <see langword="true"/> if service exists for the client; otherwise, <see langword="false"/>.
		/// </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		public static bool ExistsFor<TService>([DisallowNull] object client)
			=> TryGetComponent(client, out var component)
				? ExistsFor<TService>(component)
				: Exists<TService>();

		/// <summary>
		/// Gets a value indicating whether service of type <typeparamref name="TService"/> is available for the <paramref name="client"/>.
		/// <para>
		/// The service can be a local service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component in an active scene, or a global service registered using
		/// a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client that needs the service. </param>
		/// <returns>
		/// <see langword="true"/> if service is available for the client; otherwise, <see langword="false"/>.
		/// </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		public static bool ExistsFor<TService>([DisallowNull] Component client)
		{
			if(ServiceInjector.CanProvideService<TService>())
			{
				return true;
			}

			if(LocalService<TService>.ExistsFor(client))
			{
				return true;
			}

			#if UNITY_EDITOR
			// In Edit Mode it's possible that the dependency is registered via a value provider in a Service Tag
			// or Services component, but it will only become available at runtime.
			if(!Application.isPlaying)
			{
				var serviceType = typeof(TService);
				if(ServiceAttributeUtility.ContainsDefiningType(serviceType))
				{
					return true;
				}

				var clientIsInactive = !client.gameObject.activeInHierarchy;

				var all = ServiceTag.GetAllEditorOnly(clientIsInactive);
				foreach(var serviceTag in all)
				{
					if(serviceTag.DefiningType == serviceType && serviceTag.Service && IsAccessibleTo(client, serviceTag, serviceTag.ToClients))
					{
						return true;
					}
				}

				foreach(var servicesComponent in Services.GetAllEditorOnly(clientIsInactive))
				{
					if(!IsAccessibleTo(client, servicesComponent, servicesComponent.toClients))
					{
						continue;
					}

					foreach(var definition in servicesComponent.providesServices)
					{
						if(definition.definingType.Value == serviceType && definition.service)
						{
							return true;
						}
					}
				}
			}
			#endif

			return false;
		}

		/// <summary>
		/// Determines whether service of type <typeparamref name="TService"/> is available
		/// for the <paramref name="client"/>.
		/// <para>
		/// The service can be a local service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component in an active scene, or a global service registered using
		/// a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client that needs the service. </param>
		/// <returns>
		/// <see langword="true"/> if service exists for the client; otherwise, <see langword="false"/>.
		/// </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		public static bool ExistsFor<TService>([DisallowNull] GameObject client) => ExistsFor<TService>(client.transform);

		/// <summary>
		/// Determines whether a global service of type <typeparamref name="TService"/> is available.
		/// <para>
		/// The service can be a service registered using the <see cref="ServiceAttribute"/>, manually using <see cref="Set{TService}"/>
		/// or one registered using a <see cref="ServiceTag"/> or a <see cref="Services"/> component with availability set to
		/// <see cref="Clients.Everywhere"/>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <returns>
		/// <see langword="true"/> if service exists for the client; otherwise, <see langword="false"/>.
		/// </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		public static bool Exists<TService>()
		{
			if(ServiceInjector.CanProvideService<TService>())
			{
				return true;
			}

			if(LocalService<TService>.ExistsForAllClients())
			{
				return true;
			}

			#if UNITY_EDITOR
			// In Edit Mode it's possible that the dependency is registered via a value provider in a Service Tag
			// or Services component, but it will only become available at runtime.
			if(!Application.isPlaying)
			{
				var serviceType = typeof(TService);

				if(ServiceAttributeUtility.ContainsDefiningType(serviceType))
				{
					return true;
				}
				
				foreach(var serviceTag in ServiceTag.GetAllEditorOnly())
				{
					if(serviceTag.DefiningType == serviceType && serviceTag.Service && serviceTag.ToClients is Clients.Everywhere)
					{
						return true;
					}
				}

				foreach(var servicesComponent in Services.GetAllEditorOnly())
				{
					if(servicesComponent.toClients is not Clients.Everywhere)
					{
						continue;
					}

					foreach(var definition in servicesComponent.providesServices)
					{
						if(definition.definingType.Value == serviceType && definition.service)
						{
							return true;
						}
					}
				}
			}
			#endif

			return false;
		}

		/// <summary>
		/// Determines whether a global or local service of type <typeparamref name="TService"/>
		/// is currently available anywhere for any clients.
		/// </summary>
		internal static bool AnyExist<TService>()
		{
			if(ServiceInjector.CanProvideService<TService>())
			{
				return true;
			}

			if(LocalService<TService>.Instances.Any())
			{
				return true;
			}

			#if UNITY_EDITOR
			// In Edit Mode it's possible that the dependency is registered via a value provider in a Service Tag
			// or Services component, but it will only become available at runtime.
			if(!Application.isPlaying)
			{
				var serviceType = typeof(TService);
				if(ServiceAttributeUtility.ContainsDefiningType(serviceType))
				{
					return true;
				}

				foreach(var serviceTag in ServiceTag.GetAllEditorOnly())
				{
					if(serviceTag.DefiningType == serviceType && serviceTag.Service)
					{
						return true;
					}
				}

				foreach(var servicesComponent in Services.GetAllEditorOnly())
				{
					foreach(var definition in servicesComponent.providesServices)
					{
						if(definition.definingType.Value == serviceType && definition.service)
						{
							return true;
						}
					}
				}
			}
			#endif

			return false;
		}

		/// <summary>
		/// Determines whether the given <paramref name="object"/> is a service accessible by the <paramref name="client"/>.
		/// <para>
		/// Services are components that have the <see cref="ServiceTag"/> attached to them,
		/// have been defined as a service in a <see cref="Services"/> component,
		/// have the <see cref="ServiceAttribute"/> on their class,
		/// or have been <see cref="Set{TService}">manually registered</see> as a service in code.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client that has to be able to access the service. </param>
		/// <param name="object"> The object to test. </param>
		/// <returns>
		/// <see langword="true"/> if the <paramref name="object"/> is a service accessible by the <paramref name="client"/>;
		/// otherwise, <see langword="false"/>.
		/// </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		internal static bool ForEquals<TService>([DisallowNull] GameObject client, TService @object)
			=> TryGetFor(client, out TService service) && ReferenceEquals(service, @object);

		internal static bool TryGetClients<TService>([AllowNull] TService service, out Clients clients)
		{
			if(service is null)
			{
				if(ServiceAttributeUtility.ContainsDefiningType(typeof(TService)))
				{
					clients = Clients.Everywhere;
					return true;
				}

				clients = default;
				return false;
			}

			if(!typeof(TService).IsValueType && ReferenceEquals(Service<TService>.Instance, service))
			{
				clients = Clients.Everywhere;
				return true;
			}

			foreach(var instance in LocalService<TService>.Instances)
			{
				#if UNITY_EDITOR
				if(!instance.registerer)
				{
					continue;
				}
				#endif

				if(ReferenceEquals(instance.service, service))
				{
					clients = instance.clients;
					return true;
				}
			}

			clients = default;
			return false;
		}

		/// <summary>
		/// Tries to get <paramref name="service"/> of type <typeparamref name="TService"/>
		/// for the <paramref name="client"/>.
		/// <para>
		/// The returned service can be a local service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component in an active scene, or if one is not found, a global service
		/// registered using a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client that needs the service. </param>
		/// <param name="service">
		/// When this method returns, contains service of type <typeparamref name="TService"/>,
		/// if found; otherwise, <see langword="null"/>. This parameter is passed uninitialized.
		/// </param>
		/// <returns> <see langword="true"/> if service was found; otherwise, <see langword="false"/>. </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		public static bool TryGetFor<TService>([DisallowNull] object client, [NotNullWhen(true), MaybeNullWhen(false)] out TService service)
			=> TryGetComponent(client, out Component component) ? TryGetFor(component, out service) : TryGet(out service);

		/// <summary>
		/// Tries to get <paramref name="service"/> of type <typeparamref name="TService"/>
		/// for <paramref name="client"/>.
		/// <para>
		/// The returned service can be a local service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component in an active scene, or if one is not found, a global service
		/// registered using a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client <see cref="Component"/> that needs the service. </param>
		/// <param name="service">
		/// When this method returns, contains service of type <typeparamref name="TService"/>, if found; otherwise, <see langword="null"/>. This parameter is passed uninitialized.
		/// </param>
		/// <returns> <see langword="true"/> if service was found; otherwise, <see langword="false"/>. </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		public static bool TryGetFor<TService>([DisallowNull] Component client, [NotNullWhen(true), MaybeNullWhen(false)] out TService service)
		{
			#if DEV_MODE
			Debug.Assert(client);
			#endif

			LocalService<TService>.Instance? nearestInstance = default;
			foreach(var instance in LocalService<TService>.Instances)
			{
				#if UNITY_EDITOR
				if(!instance.registerer)
				{
					continue;
				}
				#endif

				if(!IsAccessibleTo(instance, client.transform))
				{
					continue;
				}

				if(nearestInstance is not { } nearest)
				{
					#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
					Debug.Log($"Service.TryGetFor<{TypeUtility.ToString(typeof(TService))}> - nearestInstance = {TypeUtility.ToString(((object)instance.service ?? instance.serviceProvider).GetType())} (registerer: '{instance.registerer.name}')");
					#endif
					nearestInstance = instance;
					continue;
				}

				var clientScene = client.gameObject.scene;
				if(instance.Scene != clientScene)
				{
					#if DEBUG || INIT_ARGS_SAFE_MODE && !INIT_ARGS_DISABLE_WARNINGS
					if(nearest.Scene == clientScene)
					{
						continue;
					}

					#if UNITY_EDITOR
					// Prioritize scene objects over uninstantiated prefabs
					var prefabStage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
					var prefabStageScene = prefabStage ? prefabStage.scene : default;
					if(!instance.Scene.IsValid() || (prefabStage && instance.Scene == prefabStageScene))
					{
						continue;
					}

					if(!nearest.Scene.IsValid() || (prefabStage && nearest.Scene == prefabStageScene))
					{
						continue;
					}

					// Don't spam warnings when services are requested in edit mode, for example in Inspector code.
					if(!Application.isPlaying || !clientScene.IsValid() || clientScene == prefabStageScene)
					{
						continue;
					}
					#endif

					#if DEV_MODE
					Debug.Assert(!EqualityComparer<TService>.Default.Equals(instance.service, nearest.service) || !ReferenceEquals(instance.serviceProvider, nearest.serviceProvider));
					#endif

					#if DEBUG
					ServiceDebuggerExceptionRecorder.OnBeforeLogWarningOrError(client);
					#endif

					Debug.LogWarning($"AmbiguousMatchWarning: Client on GameObject \"{client.name}\" has access to both services {TypeUtility.ToString(instance.service.GetType())} and {TypeUtility.ToString(nearest.service.GetType())} via {nameof(Services)}s and unable to determine which one should be prioritized." +
					$"\nFirst option: {nearest.service}\nprovider:{TypeUtility.ToString(nearest.serviceProvider?.GetType())}\nregisterer:{nearest.registerer}\nclients:{nearest.clients}\nscene:{(nearest.Scene.IsValid() ? nearest.Scene.name : "n/a")}." +
					$"\n\nSecond option {instance.service}\nprovider:{TypeUtility.ToString(instance.serviceProvider?.GetType())}\nregisterer:{instance.registerer}\nclients:{instance.clients}\nscene:{(instance.Scene.IsValid() ? instance.Scene.name : "n/a")}", client);
					#endif

					continue;
				}

				if(nearest.Scene != clientScene)
				{
					#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
					Debug.Log($"Service.TryGetFor<{TypeUtility.ToString(typeof(TService))}> - nearestInstance = {TypeUtility.ToString(((object)instance.service ?? instance.serviceProvider).GetType())} (registerer: '{instance.registerer.name}')");
					#endif

					nearestInstance = instance;
					continue;
				}

				var instanceTransform = instance.Transform;
				var nearestTransform = nearest.Transform;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				bool betterMatchFound = false;
				#endif

				for(var clientParent = client.transform; clientParent; clientParent = clientParent.parent)
				{
					if(clientParent == instanceTransform)
					{
						#if DEBUG || INIT_ARGS_SAFE_MODE
						if(clientParent == nearestTransform)
						{
							break;
						}

						betterMatchFound = true;
						#endif

						#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
						Debug.Log($"Service.TryGetFor<{TypeUtility.ToString(typeof(TService))}> - nearestInstance = {TypeUtility.ToString(((object)instance.service ?? instance.serviceProvider).GetType())} (registerer: '{instance.registerer.name}'))");
						#endif

						nearestInstance = instance;
						break;
					}

					if(clientParent == nearestTransform)
					{
						#if DEBUG || INIT_ARGS_SAFE_MODE
						betterMatchFound = true;
						#endif
						break;
					}
				}

				#if DEBUG || INIT_ARGS_SAFE_MODE && !INIT_ARGS_DISABLE_WARNINGS
				if(!betterMatchFound)
				{
					#if UNITY_EDITOR
					// Don't spam warnings when services are requested in edit mode, for example in Inspector code.
					if(!Application.isPlaying || !clientScene.IsValid())
					{
						continue;
					}

					var prefabStage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
					if(prefabStage && clientScene == prefabStage.scene)
					{
						continue;
					}
					#endif

					#if DEBUG
					ServiceDebuggerExceptionRecorder.OnBeforeLogWarningOrError(client);
					#endif

					Debug.LogWarning($"AmbiguousMatchWarning: Client on GameObject \"{client.name}\" has access to both services \"{instance.Transform.name}\"/{TypeUtility.ToString(instance.service.GetType())} and \"{nearest.Transform.name}\"/{TypeUtility.ToString(nearest.service.GetType())} via {nameof(Services)} and unable to determine which one should be prioritized.", client);
				}
				#endif
			}

			if(nearestInstance.HasValue)
			{
				if(nearestInstance.Value.serviceProvider is { } serviceProvider)
				{
					if(serviceProvider.TryGetFor(client, out service))
					{
						#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
						Debug.Log($"Service.TryGetFor => {TypeUtility.ToString(serviceProvider.GetType())}.TryGetFor: {TypeUtility.ToString(service?.GetType())} (registerer: '{(nearestInstance.Value.registerer ? nearestInstance.Value.registerer.name : "null")}')");
						#endif
						return true;
					}
					#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
					Debug.Log($"Service.TryGetFor => {TypeUtility.ToString(serviceProvider.GetType())}.TryGetFor: false");
					#endif
				}
				else if((service = nearestInstance.Value.service) != Null)
				{
					return true;
				}
			}

			#if !INIT_ARGS_DISABLE_SERVICE_INJECTION
			bool isUninitializedLazyOrTransientService = ServiceInjector.TryGetUninitializedServiceInfo(typeof(TService), out var serviceInfo);
			if(isUninitializedLazyOrTransientService)
			{
				// A service that is still registered as uninitialized has not been created yet, so it should
				// be created now, on demand. This also covers services whose LazyInit is False but which have
				// not been initialized yet, because ServiceInjector registers all the global services before
				// it starts initializing any of them.
				#if UNITY_EDITOR
				if(Application.isPlaying)
				#endif
				{
					var task = ServiceInjector.LazyInit(serviceInfo, typeof(TService), client);
					if(task.IsCompletedSuccessfully)
					{
						if(task.Result is TService taskResult)
						{
							service = taskResult;
							return true;
						}

						if(task.Result is Task nestedTask && nestedTask.GetResult() is { IsCompletedSuccessfully: true, Result: TService nestedTaskResult })
						{
							service = nestedTaskResult;
							return true;
						}

						#if DEV_MODE && DEBUG_LAZY_INIT
						Debug.Log($"Service.TryGetFor<{TypeUtility.ToString(typeof(TService))}>: false because LazyInit result {TypeUtility.ToString(task.Result?.GetType())} is not of type {TypeUtility.ToString(typeof(TService))}");
						#endif
					}
					#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
					else
					{
						#if DEV_MODE && DEBUG_LAZY_INIT
						Debug.Log($"Service.TryGetFor<{TypeUtility.ToString(typeof(TService))}>: false because LazyInit result task status {task.Status}");
						#endif
						task.OnFailure(ServiceInjector.HandleLogException);
					}
					#endif
				}
			}
			#endif

			if(!typeof(TService).IsValueType)
			{
				var globalService = Service<TService>.Instance;
				if(globalService != Null)
				{
					service = globalService;
					return true;
				}

				#if UNITY_EDITOR
				if(!Application.isPlaying
					&& ServiceAttributeUtility.TryGetInfoForDefiningType(typeof(TService), out ServiceInfo info)
					&& info.IsSceneBased
					&& Find.Any(out service))
				{
					return true;
				}
				#endif
			}

			#if !INIT_ARGS_DISABLE_SERVICE_INJECTION
			// If the client is an initializer that is initializing a service on demand, and the requested service is itself
			// still being initialized, waiting for it on account of depending on the client's service, then waiting for the
			// requested service would result in a deadlock. Break the circular dependency chain by providing the object
			// that is still being initialized instead.
			if(ServiceInjector.TryGetServiceBeingInitializedForCircularDependency(typeof(TService), client, out object serviceBeingInitialized)
				&& serviceBeingInitialized is TService serviceBeingInitializedAsTService)
			{
				service = serviceBeingInitializedAsTService;
				return true;
			}
			#endif

			#if DEBUG || UNITY_INCLUDE_TESTS || INIT_ARGS_ENABLE_FALLBACK_SERVICE_PROVIDER
			if(ServiceUtility.fallbackServiceProvider is not null
				&& ServiceUtility.fallbackServiceProvider.TryGetFor(client, out service))
			{
				return true;
			}
			#endif

			service = default;
			return false;
		}

		/// <summary>
		/// Gets all services of type <typeparamref name="TService"/> accessible to <paramref name="client"/>.
		/// <para>
		/// Returned services can include local services registered using <see cref="ServiceTag"/> and
		/// <see cref="Services"/> components in active scenes, as well as global services
		/// registered using <see cref="ServiceAttribute"/> and <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the services. </typeparam>
		/// <param name="client"> The client <see cref="Component"/> that needs the services. </param>
		/// <returns>
		/// A collection containing zero or more services of type <typeparamref name="TService"/>
		/// accessible to the <see cref="client"/>.
		/// </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		[return: NotNull]
		public static IEnumerable<TService> GetAllFor<TService>([DisallowNull] Component client)
		{
			#if DEV_MODE
			Debug.Assert(client);
			#endif

			foreach(var instance in LocalService<TService>.Instances)
			{
				#if UNITY_EDITOR
				if(!instance.registerer)
				{
					continue;
				}
				#endif

				if(!IsAccessibleTo(instance, client.transform))
				{
					continue;
				}

				if(instance.serviceProvider is { } serviceProvider)
				{
					if(serviceProvider.TryGetFor(client, out var service))
					{
						#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
						Debug.Log($"Service.GetAllFor => {TypeUtility.ToString(serviceProvider.GetType())}.TryGetFor: {TypeUtility.ToString(service?.GetType())}");
						#endif
						yield return service;
					}
					#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
					else { Debug.Log($"Service.GetAllFor => {TypeUtility.ToString(serviceProvider.GetType())}.TryGetFor: false"); }
					#endif
				}
				else if(instance.service != Null)
				{
					yield return instance.service;
				}
			}

			#if !INIT_ARGS_DISABLE_SERVICE_INJECTION
			bool isUninitializedLazyOrTransientService = ServiceInjector.TryGetUninitializedServiceInfo(typeof(TService), out var serviceInfo);
			if(isUninitializedLazyOrTransientService)
			{
				// A service that is still registered as uninitialized has not been created yet, so it should
				// be created now, on demand. This also covers services whose LazyInit is False but which have
				// not been initialized yet, because ServiceInjector registers all the global services before
				// it starts initializing any of them.
				#if UNITY_EDITOR
				if(Application.isPlaying)
				#endif
				{
					var task = ServiceInjector.LazyInit(serviceInfo, typeof(TService), client);
					if(task.IsCompletedSuccessfully)
					{
						if(task.Result is TService taskResult)
						{
							yield return taskResult;
						}
						else if(task.Result is Task nestedTask && nestedTask.GetResult() is { IsCompletedSuccessfully: true, Result: TService nestedTaskResult })
						{
							yield return nestedTaskResult;
						}
						#if DEV_MODE && DEBUG_LAZY_INIT
						else { Debug.Log($"Service.GetAllFor<{TypeUtility.ToString(typeof(TService))}>: LazyInit result {TypeUtility.ToString(task.Result?.GetType())} is not of type {TypeUtility.ToString(typeof(TService))}"); }
						#endif
					}
					#if DEV_MODE && DEBUG_LAZY_INIT
					else
					{
						Debug.Log($"Service.GetAllFor<{TypeUtility.ToString(typeof(TService))}>: LazyInit result task status {task.Status}");
						task.OnFailure(ServiceInjector.HandleLogException);
					}
					#endif
				}
			}
			#endif

			if(!typeof(TService).IsValueType)
			{
				var globalService = Service<TService>.Instance;
				if(globalService != Null)
				{
					yield return globalService;
				}
				#if UNITY_EDITOR
				else if(!Application.isPlaying
					&& ServiceAttributeUtility.TryGetInfoForDefiningType(typeof(TService), out ServiceInfo info)
					&& info.IsSceneBased
					&& Find.Any(out globalService))
				{
					yield return globalService;
				}
				#endif
			}
		}

		/// <summary>
		/// Gets all global services of type <typeparamref name="TService"/>.
		/// <para>
		/// The returned services can include services registered using <see cref="ServiceTag"/> and
		/// <see cref="Services"/> components with availability set to <see cref="Clients.Everywhere"/>, and services
		/// registered using <see cref="ServiceAttribute"/> and <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the services. </typeparam>
		/// <returns> A collection containing zero or more global services of type <typeparamref name="TService"/>. </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		[return: NotNull]
		public static IEnumerable<TService> GetAll<TService>()
		{
			foreach(var instance in LocalService<TService>.Instances)
			{
				#if UNITY_EDITOR
				if(!instance.registerer)
				{
					continue;
				}
				#endif

				if(instance.clients != Clients.Everywhere)
				{
					continue;
				}

				if(instance.serviceProvider is not null)
				{
					if(instance.serviceProvider.TryGetFor(null, out var service))
					{
						#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
						Debug.Log($"Service.GetAll => {TypeUtility.ToString(instance.serviceProvider.GetType())}.TryGetFor: {TypeUtility.ToString(service?.GetType())}");
						#endif
						yield return service;
					}
					#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
					else { Debug.Log($"Service.GetAll => {TypeUtility.ToString(instance.serviceProvider.GetType())}.TryGetFor: false"); }
					#endif
				}
				else if(instance.service != Null)
				{
					yield return instance.service;
				}
			}

			#if !INIT_ARGS_DISABLE_SERVICE_INJECTION
			// A service that is still registered as uninitialized has not been created yet, so it should
			// be created now, on demand. This also covers services whose LazyInit is False but which have
			// not been initialized yet, because ServiceInjector registers all the global services before
			// it starts initializing any of them.
			if(ServiceInjector.TryGetUninitializedServiceInfo(typeof(TService), out var serviceInfo)
				#if UNITY_EDITOR
				&& Application.isPlaying
				#endif
			)
			{
				var task = ServiceInjector.LazyInit(serviceInfo, typeof(TService), client: null);
				if(task.IsCompletedSuccessfully)
				{
					if(task.Result is TService taskResult)
					{
						yield return taskResult;
					}
					else if(task.Result is Task nestedTask && nestedTask.GetResult() is { IsCompletedSuccessfully: true, Result: TService nestedTaskResult })
					{
						yield return nestedTaskResult;
					}
					#if DEV_MODE && DEBUG_LAZY_INIT
					else { Debug.Log($"Service.GetAll<{TypeUtility.ToString(typeof(TService))}>: LazyInit result {TypeUtility.ToString(task.Result?.GetType())} it is not of type {TypeUtility.ToString(typeof(TService))}"); }
					#endif
				}
				#if DEV_MODE && DEBUG_LAZY_INIT
				else
				{
					Debug.Log($"Service.GetAll<{TypeUtility.ToString(typeof(TService))}>: LazyInit result task status {task.Status}");
					task.OnFailure(ServiceInjector.HandleLogException);
				}
				#endif
			}
			#endif

			if(!typeof(TService).IsValueType)
			{
				var globalService = Service<TService>.Instance;
				if(globalService != Null)
				{
					yield return globalService;
				}
				#if UNITY_EDITOR
				else if(!Application.isPlaying
					&& ServiceAttributeUtility.TryGetInfoForDefiningType(typeof(TService), out ServiceInfo info)
					&& info.IsSceneBased
					&& Find.Any(out globalService))
				{
					yield return globalService;
				}
				#endif
			}
		}

		/// <summary>
		/// Tries to get <paramref name="service"/> of type <typeparamref name="TService"/>
		/// for <paramref name="client"/>.
		/// <para>
		/// The returned service can be a local service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component in an active scene, or if one is not found, a global service
		/// registered using a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client <see cref="GameObject"/> that needs the service. </param>
		/// <param name="service">
		/// When this method returns, contains service of type <typeparamref name="TService"/>, if found; otherwise, <see langword="null"/>. This parameter is passed uninitialized.
		/// </param>
		/// <returns> <see langword="true"/> if service was found; otherwise, <see langword="false"/>. </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		public static bool TryGetFor<TService>([DisallowNull] GameObject client, [NotNullWhen(true), MaybeNullWhen(false)] out TService service)
			=> TryGetFor(client.transform, out service);

		/// <summary>
		/// Tries to get a global <paramref name="service"/> of type <typeparamref name="TService"/>.
		/// <para>
		/// The returned service can be a service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component with availability set to <see cref="Clients.Everywhere"/>, or a service
		/// registered using a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="service">
		/// When this method returns, contains service of type <typeparamref name="TService"/>, if found; otherwise, <see langword="null"/>. This parameter is passed uninitialized.
		/// </param>
		/// <returns> <see langword="true"/> if service was found; otherwise, <see langword="false"/>. </returns>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		public static bool TryGet<TService>([NotNullWhen(true), MaybeNullWhen(false)] out TService service)
		{
			bool foundResult = false;
			LocalService<TService>.Instance nearest = default;

			foreach(var instance in LocalService<TService>.Instances)
			{
				#if UNITY_EDITOR
				if(!instance.registerer)
				{
					continue;
				}
				#endif

				if(instance.clients != Clients.Everywhere)
				{
					continue;
				}

				#if DEBUG || INIT_ARGS_SAFE_MODE && !INIT_ARGS_DISABLE_WARNINGS

				#if UNITY_EDITOR
				// Prioritize scene objects over uninstantiated prefabs
				var prefabStage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
				if(!instance.Scene.IsValid() || (prefabStage && instance.Scene == prefabStage.scene))
				{
					continue;
				}

				if(!nearest.Scene.IsValid() || (prefabStage && nearest.Scene == prefabStage.scene))
				{
					nearest = instance;
					foundResult = true;
					continue;
				}

				// Don't spam warnings when services are requested in edit mode, for example in Inspector code.
				if(!Application.isPlaying)
				{
					continue;
				}
				#endif

				if(!EqualityComparer<TService>.Default.Equals(nearest.service, instance.service) && nearest.service != Null && instance.service != Null)
				{
					Debug.LogWarning($"AmbiguousMatchWarning: All clients have access to both services \"{nearest.Transform.name}\"/{TypeUtility.ToString(nearest.service.GetType())} and \"{instance.Transform.name}\"/{TypeUtility.ToString(instance.service.GetType())} and unable to determine which one should be prioritized.");
				}
				#endif

				nearest = instance;
				foundResult = true;

				#if !DEBUG
				break;
				#endif
			}

			if(foundResult)
			{
				if(nearest.serviceProvider is not null)
				{
					if(nearest.serviceProvider.TryGetFor(null, out service))
					{
						#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
						Debug.Log($"Service.TryGet => {TypeUtility.ToString(nearest.serviceProvider.GetType())}.TryGetFor: {TypeUtility.ToString(service?.GetType())}");
						#endif
						return true;
					}
					#if DEV_MODE && DEBUG_SERVICE_PROVIDERS
					else { Debug.Log($"Service.TryGet => {TypeUtility.ToString(nearest.serviceProvider.GetType())}.TryGetFor: false"); }
					#endif
				}
				else if(nearest.service != Null)
				{
					service = nearest.service;
					return true;
				}
			}

			#if !INIT_ARGS_DISABLE_SERVICE_INJECTION
			// A service that is still registered as uninitialized has not been created yet, so it should
			// be created now, on demand. This also covers services whose LazyInit is False but which have
			// not been initialized yet, because ServiceInjector registers all the global services before
			// it starts initializing any of them.
			if(ServiceInjector.TryGetUninitializedServiceInfo(typeof(TService), out var serviceInfo)
				#if UNITY_EDITOR
				&& Application.isPlaying
				#endif
			)
			{
				var task = ServiceInjector.LazyInit(serviceInfo, typeof(TService), client: null);
				if(task.IsCompletedSuccessfully)
				{
					if(task.Result is TService taskResult)
					{
						service = taskResult;
						return true;
					}

					if(task.Result is Task nestedTask && nestedTask.GetResult() is { IsCompletedSuccessfully: true, Result: TService nestedTaskResult })
					{
						service = nestedTaskResult;
						return true;
					}

					#if DEV_MODE && DEBUG_LAZY_INIT
					Debug.Log($"Service.TryGet<{TypeUtility.ToString(typeof(TService))}>: false because LazyInit result {TypeUtility.ToString(task.Result?.GetType())} is not of type {TypeUtility.ToString(typeof(TService))}");
					#endif
				}
				else
				{
					#if DEV_MODE && DEBUG_LAZY_INIT
					Debug.Log($"Service.TryGet<{TypeUtility.ToString(typeof(TService))}>: false because LazyInit result task status {task.Status}");
					#endif
					task.OnFailure(ServiceInjector.HandleLogException);
				}
				
			}
			#endif

			if(!typeof(TService).IsValueType)
			{
				service = Service<TService>.Instance;
				if(service != Null)
				{
					return true;
				}

				#if UNITY_EDITOR
				if(!Application.isPlaying
					&& ServiceAttributeUtility.TryGetInfoForDefiningType(typeof(TService), out ServiceInfo info)
					&& info.IsSceneBased
					&& Find.Any(out service))
				{
					return true;
				}
				#endif
			}

			service = default;
			return false;
		}

		/// <summary>
		/// Gets service of type <typeparamref name="TService"/> for <paramref name="client"/>.
		/// <para>
		/// The returned service can be a local service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component in an active scene, or if one is not found, a global service
		/// registered using a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// <para>
		/// This method can only be called from the main thread.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client that needs the service. </param>
		/// <returns> Service of type <typeparamref name="TService"/>. </returns>
		/// <exception cref="NullReferenceException"> Thrown if no service of type <typeparamref name="TService"/> is found that is accessible to the <paramref name="client"/>. </exception>
		[return: NotNull]
		public static TService GetFor<TService>([DisallowNull] Component client)
			=> TryGetFor(client.gameObject, out TService result)
			? result
			: throw new NullReferenceException($"No service of type {typeof(TService).Name} was found that was accessible to client {TypeUtility.ToString(client.GetType())}.");

		/// <summary>
		/// Gets service of type <typeparamref name="TService"/> for <paramref name="client"/> asynchronously.
		/// <para>
		/// The returned service can be a local service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component in an active scene, or if one is not found, a global service
		/// registered using a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// <para>
		/// This will suspend the execution of the calling async method until a service of type <see typeparamref="TService"/>
		/// becomes available for the <paramref name="client"/>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client that needs the service. </param>
		/// <param name="cancellationToken">
		/// Token that can be used to cancel the asynchronous operation (e.g. if the client gets destroyed while waiting for the value).
		/// </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <returns> Service of type <typeparamref name="TService"/>. </returns>
		/// <remarks>
		/// This method can be called from any thread. If it is called from a non-main thread, it will
		/// switch to the main thread before trying to acquire the service.
		/// </remarks>
		public static async
		#if UNITY_2023_1_OR_NEWER
		Awaitable<TService>
		#else
		System.Threading.Tasks.Task<TService>
		#endif
		GetForAsync<TService>([DisallowNull] Component client, CancellationToken cancellationToken = default, Context context = Context.MainThread)
		{
			if(!context.IsUnitySafeContext())
			{
				await Until.UnitySafeContext();
			}

			if(TryGetFor(client, out TService result))
			{
				return result;
			}

			#if UNITY_2023_1_OR_NEWER
			AwaitableCompletionSource<TService> completionSource = new();
			ServiceChanged<TService>.listeners += OnServiceChanged;
			await using var registration = cancellationToken.Register(() => completionSource.TrySetCanceled());
			return await completionSource.Awaitable;
			#else
			TaskCompletionSource<TService> completionSource = new();
			ServiceChanged<TService>.listeners += OnServiceChanged;
			await using var registration = cancellationToken.Register(() => completionSource.TrySetCanceled());
			return await completionSource.Task;
			#endif

			void OnServiceChanged(Clients clients, TService oldInstance, TService newInstance)
			{
				if(!client)
				{
					ServiceChanged<TService>.listeners -= OnServiceChanged;
					completionSource.TrySetCanceled();
					return;
				}

				if(TryGetFor(client, out TService result))
				{
					ServiceChanged<TService>.listeners -= OnServiceChanged;
					completionSource.TrySetResult(result);
				}
			}
		}

		/// <remarks>
		/// This method exists for backwards compatibility, it just forwards the call to <see cref="GetForAsync{TService}(Component, CancellationToken, Context)"/>.
		/// </remarks>
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static
		#if UNITY_2023_1_OR_NEWER
		Awaitable<TService>
		#else
		System.Threading.Tasks.Task<TService>
		#endif
		GetForAsync<TService>([DisallowNull] Component client, Context context)
			=> GetForAsync<TService>(client, CancellationToken.None, context);

		/// <summary>
		/// Gets service of type <typeparamref name="TService"/> asynchrounously.
		/// <para>
		/// The returned service can be a service registered using a <see cref="ServiceTag"/> or a
		/// <see cref="Services"/> component with availability set to <see cref="Clients.Everywhere"/>, or a service
		/// registered using a <see cref="ServiceAttribute"/> or <see cref="Set{TService}">manually</see>.
		/// </para>
		/// <para>
		/// This will suspend the execution of the calling async method until a service of type <see typeparamref="TService"/>
		/// becomes available.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="cancellationToken">
		/// Token that can be used to cancel the asynchronous operation (e.g. if the client gets destroyed while waiting for the value).
		/// </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		/// <returns> Service of type <typeparamref name="TService"/>. </returns>
		/// <remarks>
		/// This method can be called from any thread. If it is called from a non-main thread, it will
		/// switch to the main thread before trying to acquire the service.
		/// </remarks>
		public static async
		#if UNITY_2023_1_OR_NEWER
		Awaitable<TService>
		#else
		System.Threading.Tasks.Task<TService>
		#endif
		GetAsync<TService>(CancellationToken cancellationToken = default, Context context = Context.MainThread)
		{
			if(!context.IsUnitySafeContext())
			{
				await Until.UnitySafeContext();
				cancellationToken.ThrowIfCancellationRequested();
			}

			if(TryGet(out TService result))
			{
				return result;
			}

			#if UNITY_2023_1_OR_NEWER
			AwaitableCompletionSource<TService>
			#else
			TaskCompletionSource<TService>
			#endif
				completionSource = new();

			ServiceChanged<TService>.listeners += OnServiceChanged;
			await using var registration = cancellationToken.Register(OnCanceled);

			return await completionSource.
				#if UNITY_2023_1_OR_NEWER
				Awaitable;
				#else
				Task;
				#endif

			void OnServiceChanged(Clients clients, TService oldInstance, TService newInstance)
			{
				if(TryGet(out TService result))
				{
					ServiceChanged<TService>.listeners -= OnServiceChanged;
					completionSource.TrySetResult(result);
				}
			}

			void OnCanceled()
			{
				ServiceChanged<TService>.listeners -= OnServiceChanged;
				completionSource.TrySetCanceled();
			}
		}

		/// <summary>
		/// Gets service of type <typeparamref name="TService"/> for <paramref name="client"/>.
		/// <para>
		/// The service can be retrieved from <see cref="Services"/> components in the active scenes, or failing that,
		/// from the globally shared <see cref="Service{TService}.Instance"/>.
		/// </para>
		/// <para>
		/// This method can only be called from the main thread.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="client"> The client <see cref="GameObject"/> that needs the service. </param>
		/// <returns> Service of type <typeparamref name="TService"/>. </returns>
		/// <exception cref="NullReferenceException"> Thrown if no service of type <typeparamref name="TService"/> is found that is accessible to the <paramref name="client"/>. </exception>
		[return: NotNull]
		public static TService GetFor<TService>([DisallowNull] GameObject client) => TryGetFor(client, out TService service) ? service : throw new NullReferenceException($"No service of type {typeof(TService).Name} was found that was accessible to client {client.GetType().Name}.");

		/// <summary>
		/// Gets service of type <typeparamref name="TService"/> for any client.
		/// <para>
		/// The service can be retrieved from <see cref="Services"/> components in the active scenes, or failing that,
		/// from the globally shared <see cref="Service{TService}.Instance"/>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <returns> Service of type <typeparamref name="TService"/>. </returns>
		/// <exception cref="NullReferenceException"> Thrown if no service of type <typeparamref name="TService"/> is found that is globally accessible to any client. </exception>
		/// <remarks>
		/// This method can only be called from the main thread.
		/// </remarks>
		[return: NotNull]
		public static TService Get<TService>() => TryGet(out TService service) ? service : throw new NullReferenceException($"No globally accessible Service of type {typeof(TService).Name} was found.");

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static bool TryGetComponent([DisallowNull] object client, [NotNullWhen(true), MaybeNullWhen(false)] out Component component)
		{
			component = client as Component;
			if(component)
			{
				return true;
			}

			var gameObject = client as GameObject;
			if(gameObject)
			{
				component = gameObject.transform;
				return true;
			}

			if(!Find.WrapperOf(client, out var wrapper))
			{
				component = null;
				return false;
			}

			component = wrapper as Component;
			return component;
		}

		/// <summary>
		/// Registers the given object as a global service of type <typeparamref name="TService"/>.
		/// </summary>
		/// <remarks>
		/// If the provided instance is not equal to the old <see cref="Service{TService}.Instance"/>
		/// then the <see cref="ServiceChanged{TService}.listeners"/> event will be raised.
		/// </remarks>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="newInstance"> The new instance of the service. </param>
		public static void Set<TService>([DisallowNull] TService newInstance)
		{
			#if DEBUG
			if(typeof(TService).IsValueType)
			{
				Debug.LogError("Service.Set<TService>(TService) does not support value type services. Service.AddFor<TService>(Clients, IValueProvider<TService>, Component) can be used instead."
				#if UNITY_EDITOR
				, Find.Script(typeof(TService))
				#endif
				);
				return;
			}
			#endif

			Debug.Assert(newInstance != null, typeof(TService).Name);

			nowSettingInstance = typeof(TService);

			var oldInstance = Service<TService>.Instance;

			if(ReferenceEquals(oldInstance, newInstance))
			{
				nowSettingInstance = null;
				return;
			}

			Service<TService>.Instance = newInstance;

			nowSettingInstance = null;

			HandleInstanceChanged(Clients.Everywhere, oldInstance, newInstance
			#if DEBUG
			, null, GetRegistererType()
			#endif
			);
		}

		/// <summary>
		/// Unregisters the current global service of type <typeparamref name="TService"/>.
		/// </summary>
		/// <remarks>
		/// If <see cref="Service{TService}.Instance"/> contains a non-null value,
		/// it will be set to <see langword="null"/>, and the <see cref="ServiceChanged{TService}.listeners"/>
		/// event will be raised.
		/// </remarks>
		/// <typeparam name="TService"> The defining type of the global service to unset. </typeparam>
		/// <returns>
		/// The global service of type <typeparamref name="TService"/> that was unset, if any; otherwise,
		/// the <see langword="default"/> value of <typeparamref name="TService"/>.
		/// </returns>
		public static TService Unset<TService>()
		{
			#if DEV_MODE
			Debug.Assert(!typeof(TService).IsValueType);
			#endif

			nowSettingInstance = typeof(TService);

			var currentInstance = Service<TService>.Instance;
			if(currentInstance is null)
			{
				nowSettingInstance = null;
				return currentInstance;
			}

			Service<TService>.Instance = default;
			nowSettingInstance = null;
			HandleInstanceChanged(Clients.Everywhere, currentInstance, default
			#if DEBUG
			, null, GetRegistererType()
			#endif
			);
			return currentInstance;
		}

		/// <summary>
		/// Unregisters the provided global service of type <typeparamref name="TService"/>.
		/// </summary>
		/// <remarks>
		/// If <see cref="Service{TService}.Instance"/> contains <see paramref="instance"/> then it will be
		/// set to <see langword="null"/>, and the <see cref="ServiceChanged{TService}.listeners"/>
		/// event will be raised.
		/// </remarks>
		/// <typeparam name="TService"> The defining type of the global service to unregister. </typeparam>
		/// <param name="instance"> The global service to unregister. </param>
		/// <returns>
		/// <see langword="true"/> if the provided <paramref name="instance"/> was the current global service of type <typeparamref name="TService"/>;
		/// </returns>
		public static bool Unset<TService>([DisallowNull] TService instance)
		{
			#if DEV_MODE
			Debug.Assert(!typeof(TService).IsValueType);
			#endif

			var currentInstance = Service<TService>.Instance;
			if(!ReferenceEquals(currentInstance, instance))
			{
				return false;
			}

			nowSettingInstance = typeof(TService);
			Service<TService>.Instance = default;
			nowSettingInstance = null;

			HandleInstanceChanged(Clients.Everywhere, currentInstance, default
			#if DEBUG
			, null, GetRegistererType()
			#endif
			);
			return true;
		}

		/// <summary>
		/// Create a new global service of type <typeparam name="TService"/>. 
		/// </summary>
		/// <param name="lazyInit">
		/// <para>
		/// If set to <see langword="true"/> then an instance of the service will only
		/// be created on demand when the first client requests an instance.
		/// </para>
		/// <para>
		/// Otherwise, the instance will be created immediately when the game loads,
		/// before the Awake event method is executed for any components in the first scene.
		/// </para>
		/// </param>
		/// <param name="loadAsync">
		/// <para>
		/// If set to <see langword="true"/> then the service will be loaded asynchronously if possible.
		/// </para>
		/// <para>
		/// When set to <see langword="true"/> and <see paramref="resourcePath"/> is given a non-empty value,
		/// then <see cref="UnityEngine.Resources.LoadAsync{TService}"/> will be used to load the resource.
		/// </para>
		/// <para>
		/// When set to <see langword="true"/> and <see paramref="addressableKey"/> is given a non-empty value,
		/// then <see cref="Addressables.LoadAssetAsync"/> will be used to load the asset.
		/// </para>
		/// </param>
		/// <param name="instantiate">
		/// <para>
		/// If <see langword="false"/>, then service instance will be a direct reference to an asset that is loaded using a resource path or an addressable key.
		/// </para>
		/// <para>
		/// If <see langword="true"/>, then service instance will be a clone instantiated from an asset that is loaded using a resource path or an addressable key.
		/// </para>
		/// </param>
		/// <param name="resourcePath"> Resources path from which an instance of the service should be loaded. </param>
		/// <param name="addressableKey"> Addressable key using which an instance of the service should be loaded. </param>
		/// <typeparam name="TService"> The concrete and defining type of the service. </typeparam>
		public static void Create<TService>
		(
			bool lazyInit = false,
			bool loadAsync = false,
			string resourcePath = null,
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			string addressableKey = null,
			#endif
			bool? instantiate = null
		)
		{
			var attribute = new ServiceAttribute(typeof(TService))
			{
				LazyInit = lazyInit,
				LoadAsync = loadAsync,
				ResourcePath = resourcePath,
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				AddressableKey = addressableKey
				#endif
			};

			if(instantiate.HasValue)
			{
				attribute.Instantiate = instantiate.Value;
			}

			Create<TService>(attribute);
		}

		/// <summary>
		/// Create a new global service of type <typeparam name="TConcrete"/>. 
		/// </summary>
		/// <param name="lazyInit">
		/// <para>
		/// If set to <see langword="true"/> then an instance of the service will only
		/// be created on demand when the first client requests an instance.
		/// </para>
		/// <para>
		/// Otherwise, the instance will be created immediately when the game loads,
		/// before the Awake event method is executed for any components in the first scene.
		/// </para>
		/// </param>
		/// <param name="loadAsync">
		/// <para>
		/// If set to <see langword="true"/> then the service will be loaded asynchronously if possible.
		/// </para>
		/// <para>
		/// When set to <see langword="true"/> and <see paramref="resourcePath"/> is given a non-empty value,
		/// then <see cref="UnityEngine.Resources.LoadAsync{TService}"/> will be used to load the resource.
		/// </para>
		/// <para>
		/// When set to <see langword="true"/> and <see paramref="addressableKey"/> is given a non-empty value,
		/// then <see cref="Addressables.LoadAssetAsync"/> will be used to load the asset.
		/// </para>
		/// </param>
		/// <param name="instantiate">
		/// <para>
		/// If <see langword="false"/>, then service instance will be a direct reference to an asset that is loaded using a resource path or an addressable key.
		/// </para>
		/// <para>
		/// If <see langword="true"/>, then service instance will be a clone instantiated from an asset that is loaded using a resource path or an addressable key.
		/// </para>
		/// </param>
		/// <param name="resourcePath"> Resources path from which an instance of the service should be loaded. </param>
		/// <param name="addressableKey"> Addressable key using which an instance of the service should be loaded. </param>
		/// <typeparam name="TConcrete"> The concrete type of the service to create, or the service provider user to create the service. </typeparam>
		/// <typeparam name="TDefining">
		/// <para>
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// </para>
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </typeparam>
		public static void Create<TConcrete, TDefining>
		(
			bool lazyInit = false,
			bool loadAsync = false,
			bool? instantiate = null,
			string resourcePath = null
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			, string addressableKey = null
			#endif
		)
		{
			var attribute = new ServiceAttribute(typeof(TDefining))
			{
				LazyInit = lazyInit,
				LoadAsync = loadAsync,
				ResourcePath = resourcePath,
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				AddressableKey = addressableKey
				#endif
			};

			if(instantiate.HasValue)
			{
				attribute.Instantiate = instantiate.Value;
			}

			Create<TConcrete>(attribute);
		}

		/// <summary>
		/// Create a new global service of type <typeparam name="TService"/>. 
		/// </summary>
		/// <param name="lazyInit">
		/// <para>
		/// If set to <see langword="true"/> then an instance of the service will only
		/// be created on demand when the first client requests an instance.
		/// </para>
		/// <para>
		/// Otherwise, the instance will be created immediately when the game loads,
		/// before the Awake event method is executed for any components in the first scene.
		/// </para>
		/// </param>
		/// <param name="loadAsync">
		/// <para>
		/// If set to <see langword="true"/> then the service will be loaded asynchronously if possible.
		/// </para>
		/// <para>
		/// When set to <see langword="true"/> and <see paramref="resourcePath"/> is given a non-empty value,
		/// then <see cref="UnityEngine.Resources.LoadAsync{TService}"/> will be used to load the resource.
		/// </para>
		/// <para>
		/// When set to <see langword="true"/> and <see paramref="addressableKey"/> is given a non-empty value,
		/// then <see cref="Addressables.LoadAssetAsync"/> will be used to load the asset.
		/// </para>
		/// </param>
		/// <param name="instantiate">
		/// <para>
		/// If <see langword="false"/>, then service instance will be a direct reference to an asset that is loaded using a resource path or an addressable key.
		/// </para>
		/// <para>
		/// If <see langword="true"/>, then service instance will be a clone instantiated from an asset that is loaded using a resource path or an addressable key.
		/// </para>
		/// </param>
		/// <param name="resourcePath"> Resources path from which an instance of the service should be loaded. </param>
		/// <param name="addressableKey"> Addressable key using which an instance of the service should be loaded. </param>
		/// <typeparam name="TConcrete"> The concrete type of the service to instantiate. </typeparam>
		/// <typeparam name="TDefining1"> The first defining type of the service. </typeparam>
		/// <typeparam name="TDefining2"> The second defining type of the service. </typeparam>
		public static void Create<TConcrete, TDefining1, TDefining2>
		(
			bool lazyInit = false,
			bool loadAsync = false,
			bool? instantiate = null,
			string resourcePath = null
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			, string addressableKey = null
			#endif
		)
			where TConcrete : TDefining1, TDefining2
		{
			var attribute = new ServiceAttribute(typeof(TDefining1), typeof(TDefining2))
			{
				LazyInit = lazyInit,
				LoadAsync = loadAsync,
				ResourcePath = resourcePath,
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				AddressableKey = addressableKey
				#endif
			};

			if(instantiate.HasValue)
			{
				attribute.Instantiate = instantiate.Value;
			}

			Create<TConcrete>(attribute);
		}

		/// <summary>
		/// Create a new global service of type <typeparam name="TService"/>. 
		/// </summary>
		/// <param name="lazyInit">
		/// <para>
		/// If set to <see langword="true"/> then an instance of the service will only
		/// be created on demand when the first client requests an instance.
		/// </para>
		/// <para>
		/// Otherwise, the instance will be created immediately when the game loads,
		/// before the Awake event method is executed for any components in the first scene.
		/// </para>
		/// </param>
		/// <param name="loadAsync">
		/// <para>
		/// If set to <see langword="true"/> then the service will be loaded asynchronously if possible.
		/// </para>
		/// <para>
		/// When set to <see langword="true"/> and <see paramref="resourcePath"/> is given a non-empty value,
		/// then <see cref="UnityEngine.Resources.LoadAsync{TService}"/> will be used to load the resource.
		/// </para>
		/// <para>
		/// When set to <see langword="true"/> and <see paramref="addressableKey"/> is given a non-empty value,
		/// then <see cref="Addressables.LoadAssetAsync"/> will be used to load the asset.
		/// </para>
		/// </param>
		/// <param name="instantiate">
		/// <para>
		/// If <see langword="false"/>, then service instance will be a direct reference to an asset that is loaded using a resource path or an addressable key.
		/// </para>
		/// <para>
		/// If <see langword="true"/>, then service instance will be a clone instantiated from an asset that is loaded using a resource path or an addressable key.
		/// </para>
		/// </param>
		/// <param name="resourcePath"> Resources path from which an instance of the service should be loaded. </param>
		/// <param name="addressableKey"> Addressable key using which an instance of the service should be loaded. </param>
		/// <typeparam name="TConcrete"> The concrete type of the service to instantiate. </typeparam>
		/// <typeparam name="TDefining1"> The first defining type of the service. </typeparam>
		/// <typeparam name="TDefining2"> The second defining type of the service. </typeparam>
		/// <typeparam name="TDefining3"> The third defining type of the service. </typeparam>
		public static void Create<TConcrete, TDefining1, TDefining2, TDefining3>
		(
			bool lazyInit = false,
			bool loadAsync = false,
			bool? instantiate = null,
			string resourcePath = null
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			, string addressableKey = null
			#endif
		)
			where TConcrete : TDefining1, TDefining2, TDefining3
		{
			var attribute = new ServiceAttribute(typeof(TDefining1), typeof(TDefining2), typeof(TDefining3))
			{
				LazyInit = lazyInit,
				LoadAsync = loadAsync,
				ResourcePath = resourcePath,
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				AddressableKey = addressableKey
				#endif
			};

			if(instantiate.HasValue)
			{
				attribute.Instantiate = instantiate.Value;
			}

			Create<TConcrete>(attribute);
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		internal static void Create<TConcrete>(ServiceAttribute serviceAttribute)
		{
			Debug.Assert(!typeof(TConcrete).IsAbstract, $"{nameof(Service)}.{nameof(Create)}<{TypeUtility.ToString(typeof(TConcrete))}, {TypeUtility.ToString(serviceAttribute.definingTypes)}> an abstract concrete type: {TypeUtility.ToString(typeof(TConcrete))}.");
			Debug.Assert(!typeof(TConcrete).IsValueType, $"{nameof(Service)}.{nameof(Create)}<{TypeUtility.ToString(typeof(TConcrete))}, {TypeUtility.ToString(serviceAttribute.definingTypes)}> was with a concrete type that was a struct: {TypeUtility.ToString(typeof(TConcrete))}.");
			Debug.Assert(serviceAttribute.definingTypes.Length > 0, $"{nameof(Service)}.{nameof(Create)}<{TypeUtility.ToString(typeof(TConcrete))}, {TypeUtility.ToString(serviceAttribute.definingTypes)}> was called without any defining types.");
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			Debug.Assert(string.IsNullOrEmpty(serviceAttribute.ResourcePath) || string.IsNullOrEmpty(serviceAttribute.AddressableKey), $"{nameof(Service)}.{nameof(Set)} was called with both a resourcePath (\"{serviceAttribute.ResourcePath}\") and an addressableKey (\"{serviceAttribute.AddressableKey}\"). A service can't be loaded using two different methods simultaneously.");
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			var any = false;
			#endif

			foreach(var serviceInfo in ServiceInfo.From(typeWithAttribute: typeof(TConcrete), new[] { serviceAttribute }))
			{
				ThrowIfServiceAlreadyExists(serviceInfo);

				ServiceInjector.Create(serviceInfo)
					#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
					.OnFailure(task => ServiceInjector.OnGetOrInitializeServiceFailed(task.Exception, serviceInfo))
					#endif
					;

				#if DEBUG || INIT_ARGS_SAFE_MODE
				any = true;
				#endif
			}

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if (!any)
			{
				ServiceInitFailedException.Create(serviceInfo: new(classWithAttribute: typeof(TConcrete), new[] { serviceAttribute }, concreteType: null, definingTypes: serviceAttribute.definingTypes), ServiceInitFailReason.UnresolveableConcreteType);
			}
			#endif
		}

		private static void ThrowIfServiceAlreadyExists([DisallowNull] ServiceInfo serviceInfo)
		{
			foreach(var definingType in serviceInfo.definingTypes)
			{
				if(!ServiceInjector.CanProvideService(definingType))
				{
					continue;
				}

				throw ServiceInitFailedException.Create(serviceInfo, ServiceInitFailReason.ServiceAlreadyExists);
			}
		}

		/// <summary>
		/// Replaces the global service of type <typeparamref name="TService"/> with a newly created instance.
		/// <para>
		/// Unlike <see cref="Create{TService}"/>, this does not throw if a service of the type already exists.
		/// Instead, any existing service is disposed of - but only if it was created by the service injector.
		/// Services that were located from a scene (using <see cref="ServiceAttribute.FindFromScene"/>) are left
		/// intact, because they are not owned by the injector.
		/// </para>
		/// <para>
		/// If no service of type <typeparamref name="TService"/> exists yet, this simply creates one, behaving
		/// identically to <see cref="Create{TService}"/>.
		/// </para>
		/// </summary>
		/// <param name="lazyInit"> If <see langword="true"/>, the replacement instance is only created on demand when first requested. </param>
		/// <param name="loadAsync"> If <see langword="true"/>, the service is loaded asynchronously if possible. </param>
		/// <param name="resourcePath"> Resources path from which an instance of the service should be loaded. </param>
		/// <param name="addressableKey"> Addressable key using which an instance of the service should be loaded. </param>
		/// <param name="instantiate"> If <see langword="true"/>, the service instance is a clone instantiated from the loaded asset rather than a direct reference to it. </param>
		/// <typeparam name="TService"> The concrete and defining type of the service. </typeparam>
		public static void Replace<TService>
		(
			bool lazyInit = false,
			bool loadAsync = false,
			string resourcePath = null,
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			string addressableKey = null,
			#endif
			bool? instantiate = null
		)
		{
			ClearForReplacement<TService>();

			Create<TService>
			(
				lazyInit: lazyInit,
				loadAsync: loadAsync,
				resourcePath: resourcePath,
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				addressableKey: addressableKey,
				#endif
				instantiate: instantiate
			);
		}

		/// <summary>
		/// Replaces the global service of type <typeparamref name="TDefining"/> with a newly created instance
		/// of type <typeparamref name="TConcrete"/>.
		/// <para>
		/// Unlike <see cref="Create{TConcrete, TDefining}"/>, this does not throw if a service of the defining type
		/// already exists. Instead, any existing service created by the service injector is disposed of; services
		/// located from a scene (using <see cref="ServiceAttribute.FindFromScene"/>) are left intact. If no service
		/// of the type exists yet, this simply creates one.
		/// </para>
		/// </summary>
		/// <param name="lazyInit"> If <see langword="true"/>, the replacement instance is only created on demand when first requested. </param>
		/// <param name="loadAsync"> If <see langword="true"/>, the service is loaded asynchronously if possible. </param>
		/// <param name="instantiate"> If <see langword="true"/>, the service instance is a clone instantiated from the loaded asset rather than a direct reference to it. </param>
		/// <param name="resourcePath"> Resources path from which an instance of the service should be loaded. </param>
		/// <param name="addressableKey"> Addressable key using which an instance of the service should be loaded. </param>
		/// <typeparam name="TConcrete"> The concrete type of the service to create, or the service provider used to create the service. </typeparam>
		/// <typeparam name="TDefining"> The defining type of the service. </typeparam>
		public static void Replace<TConcrete, TDefining>
		(
			bool lazyInit = false,
			bool loadAsync = false,
			bool? instantiate = null,
			string resourcePath = null
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			, string addressableKey = null
			#endif
		)
		{
			ClearForReplacement<TDefining>();

			Create<TConcrete, TDefining>
			(
				lazyInit: lazyInit,
				loadAsync: loadAsync,
				instantiate: instantiate,
				resourcePath: resourcePath
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				, addressableKey: addressableKey
				#endif
			);
		}

		/// <summary>
		/// Replaces the global service defined by <typeparamref name="TDefining1"/> and <typeparamref name="TDefining2"/>
		/// with a newly created instance of type <typeparamref name="TConcrete"/>.
		/// <para>
		/// Unlike <see cref="Create{TConcrete, TDefining1, TDefining2}"/>, this does not throw if a service of any of the
		/// defining types already exists. Instead, any existing service created by the service injector is disposed of;
		/// services located from a scene (using <see cref="ServiceAttribute.FindFromScene"/>) are left intact. If no
		/// service of the type exists yet, this simply creates one.
		/// </para>
		/// </summary>
		/// <param name="lazyInit"> If <see langword="true"/>, the replacement instance is only created on demand when first requested. </param>
		/// <param name="loadAsync"> If <see langword="true"/>, the service is loaded asynchronously if possible. </param>
		/// <param name="instantiate"> If <see langword="true"/>, the service instance is a clone instantiated from the loaded asset rather than a direct reference to it. </param>
		/// <param name="resourcePath"> Resources path from which an instance of the service should be loaded. </param>
		/// <param name="addressableKey"> Addressable key using which an instance of the service should be loaded. </param>
		/// <typeparam name="TConcrete"> The concrete type of the service to instantiate. </typeparam>
		/// <typeparam name="TDefining1"> The first defining type of the service. </typeparam>
		/// <typeparam name="TDefining2"> The second defining type of the service. </typeparam>
		public static void Replace<TConcrete, TDefining1, TDefining2>
		(
			bool lazyInit = false,
			bool loadAsync = false,
			bool? instantiate = null,
			string resourcePath = null
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			, string addressableKey = null
			#endif
		)
			where TConcrete : TDefining1, TDefining2
		{
			ClearForReplacement<TDefining1>();
			ClearForReplacement<TDefining2>();

			Create<TConcrete, TDefining1, TDefining2>
			(
				lazyInit: lazyInit,
				loadAsync: loadAsync,
				instantiate: instantiate,
				resourcePath: resourcePath
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				, addressableKey: addressableKey
				#endif
			);
		}

		/// <summary>
		/// Replaces the global service defined by <typeparamref name="TDefining1"/>, <typeparamref name="TDefining2"/>
		/// and <typeparamref name="TDefining3"/> with a newly created instance of type <typeparamref name="TConcrete"/>.
		/// <para>
		/// Unlike <see cref="Create{TConcrete, TDefining1, TDefining2, TDefining3}"/>, this does not throw if a service
		/// of any of the defining types already exists. Instead, any existing service created by the service injector is
		/// disposed of; services located from a scene (using <see cref="ServiceAttribute.FindFromScene"/>) are left
		/// intact. If no service of the type exists yet, this simply creates one.
		/// </para>
		/// </summary>
		/// <param name="lazyInit"> If <see langword="true"/>, the replacement instance is only created on demand when first requested. </param>
		/// <param name="loadAsync"> If <see langword="true"/>, the service is loaded asynchronously if possible. </param>
		/// <param name="instantiate"> If <see langword="true"/>, the service instance is a clone instantiated from the loaded asset rather than a direct reference to it. </param>
		/// <param name="resourcePath"> Resources path from which an instance of the service should be loaded. </param>
		/// <param name="addressableKey"> Addressable key using which an instance of the service should be loaded. </param>
		/// <typeparam name="TConcrete"> The concrete type of the service to instantiate. </typeparam>
		/// <typeparam name="TDefining1"> The first defining type of the service. </typeparam>
		/// <typeparam name="TDefining2"> The second defining type of the service. </typeparam>
		/// <typeparam name="TDefining3"> The third defining type of the service. </typeparam>
		public static void Replace<TConcrete, TDefining1, TDefining2, TDefining3>
		(
			bool lazyInit = false,
			bool loadAsync = false,
			bool? instantiate = null,
			string resourcePath = null
			#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
			, string addressableKey = null
			#endif
		)
			where TConcrete : TDefining1, TDefining2, TDefining3
		{
			ClearForReplacement<TDefining1>();
			ClearForReplacement<TDefining2>();
			ClearForReplacement<TDefining3>();

			Create<TConcrete, TDefining1, TDefining2, TDefining3>
			(
				lazyInit: lazyInit,
				loadAsync: loadAsync,
				instantiate: instantiate,
				resourcePath: resourcePath
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				, addressableKey: addressableKey
				#endif
			);
		}

		/// <summary>
		/// Removes the current global service of type <typeparamref name="TService"/> (if any) in preparation for it
		/// being replaced. Any instance the service injector created is disposed of; instances located from a scene
		/// are left intact. The fast-path <see cref="Service{TService}.Instance"/> is cleared so that a lazily
		/// re-registered service is (re)created on demand.
		/// </summary>
		private static void ClearForReplacement<TService>()
		{
			#if DEV_MODE
			Debug.Assert(!typeof(TService).IsValueType);
			#endif

			// Set this before reading Service<TService>.Instance: the static constructor of Service<TService>
			// could lazily initialize the service unless nowSettingInstance is set to its type.
			nowSettingInstance = typeof(TService);

			var oldInstance = Service<TService>.Instance;

			// Capture scene-ownership before removal, because removal stops the scene tracking.
			bool oldFromScene = ServiceInjector.IsFoundFromSceneService(oldInstance);

			ServiceInjector.RemoveServiceForReplacement(typeof(TService), out var cachedInstance, out bool cachedFromScene);

			if(oldInstance is not null)
			{
				Service<TService>.Instance = default;
			}

			nowSettingInstance = null;

			// Only dispose of instances the injector created; never dispose of objects located from a scene.
			if(cachedInstance is not null && !cachedFromScene)
			{
				#if !DEV_MODE && !INIT_ARGS_SAFE_MODE
				_ =
				#endif
				ServiceInjector.DestroyAsync(cachedInstance)
					#if DEV_MODE || INIT_ARGS_SAFE_MODE
					.OnFailure(ServiceInjector.HandleLogException);
					#endif
					;
			}

			if(oldInstance is not null && !ReferenceEquals(oldInstance, cachedInstance) && !oldFromScene)
			{
				#if !DEV_MODE && !INIT_ARGS_SAFE_MODE
				_ =
				#endif
				ServiceInjector.DestroyAsync(oldInstance)
					#if DEV_MODE || INIT_ARGS_SAFE_MODE
					.OnFailure(ServiceInjector.HandleLogException);
					#endif
					;
			}

			if(oldInstance is not null)
			{
				HandleInstanceChanged(Clients.Everywhere, oldInstance, default
				#if DEBUG
				, null, GetRegistererType()
				#endif
				);
			}
		}

		/// <summary>
		/// Removes a previously <see cref="Create{TService}">created</see> global service of type <typeparamref name="TService"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The service will no longer be returned to any clients via <see cref="Get{TService}"/> or <see cref="TryGet{TService}"/>.
		/// </para>
		/// <para>
		/// If <see cref="Service{TService}.Instance"/> contained a value, it is set to <see langword="null"/>, and the <see cref="ServiceChanged{TService}.listeners"/> event is raised.
		/// </para>
		/// <para>
		/// If an instance of the service has already been created, it is disposed of:
		/// <list type="bullet">
		/// <item><see cref="Object"/> instances are <see cref="Object.Destroy(Object)">destroyed</see>.</item>
		/// <item><see cref="IOnDisable"/> instances are <see cref="IOnDisable.OnDisable">disabled</see>.</item>
		/// <item><see cref="IOnDestroy"/> instances are <see cref="IOnDestroy.OnDestroy">destroyed</see>.</item>
		/// /// <item><see cref="IDisposable"/> instances are <see cref="IDisposable.Dispose">disposed</see>.</item>
		/// <item><see cref="IAsyncDisposable"/> instances are <see cref="IAsyncDisposable.DisposeAsync">asynchronously disposed</see>, if the object does not also implement <see cref="IDisposable"/>.</item>
		/// </list>
		/// </para>
		/// </remarks>
		/// <typeparam name="TService"> The defining type of the global service to remove. </typeparam>
		/// <returns>
		/// <see langword="true"/> if a service registration or instance was removed; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Dispose<TService>()
		{
			#if DEV_MODE
			Debug.Assert(!typeof(TService).IsValueType);
			#endif

			// Set this before reading Service<TService>.Instance: the static constructor of Service<TService>
			// could lazily initialize the service unless nowSettingInstance is set to its type.
			nowSettingInstance = typeof(TService);

			var oldInstance = Service<TService>.Instance;
			var removed = ServiceInjector.RemoveService(typeof(TService), out var cachedInstance);

			if(oldInstance is not null)
			{
				Service<TService>.Instance = default;
				removed = true;
			}

			nowSettingInstance = null;

			// Dispose of the instance(s) that the service injector created for this service, if any.
			// `cachedInstance` may be the actual service instance, or it may be a value provider whose
			// runtime value was assigned to Service<TService>.Instance - in both cases the injector-owned
			// object is the one that needs to be disposed/destroyed.
			#if !DEV_MODE && !INIT_ARGS_SAFE_MODE
			_ =
			#endif
			ServiceInjector.DestroyAsync(cachedInstance)
				#if DEV_MODE || INIT_ARGS_SAFE_MODE
				.OnFailure(ServiceInjector.HandleLogException);
				#endif
				;

			if(oldInstance is not null && !ReferenceEquals(oldInstance, cachedInstance))
			{
				#if !DEV_MODE && !INIT_ARGS_SAFE_MODE
				_ =
				#endif
				ServiceInjector.DestroyAsync(oldInstance)
					#if DEV_MODE || INIT_ARGS_SAFE_MODE
					.OnFailure(ServiceInjector.HandleLogException);
					#endif
					;
			}

			if(oldInstance is not null)
			{
				HandleInstanceChanged(Clients.Everywhere, oldInstance, default
				#if DEBUG
				, null, GetRegistererType()
				#endif
				);
			}

			return removed;
		}

		/// <summary>
		/// <para>
		/// Obsolete. Use <see cref="Set{TService}"/> instead.
		/// </para>
		/// </summary>
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static void SetInstance<TService>([DisallowNull] TService newInstance) => Set(newInstance);

		internal static void SetSilently<TService>([AllowNull] TService newInstance)
		{
			Debug.Assert(newInstance != null, typeof(TService).Name);

			nowSettingInstance = typeof(TService);

			var oldInstance = Service<TService>.Instance;

			if(ReferenceEquals(oldInstance, newInstance))
			{
				nowSettingInstance = null;
				return;
			}

			Service<TService>.Instance = newInstance;

			nowSettingInstance = null;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static void HandleInstanceChanged<TService>(Clients clients, TService oldInstance, TService newInstance
			#if DEBUG
			, [MaybeNull] Component registerer
			, RegistererType registererType
			#endif
			)
		{
			#if DEV_MODE && DEBUG_SERVICE_CHANGED
			Debug.Log($"Service {TypeUtility.ToString(typeof(TService))} Changed: {TypeUtility.ToString(oldInstance?.GetType())} -> {TypeUtility.ToString(newInstance?.GetType())})");
			#endif

			#if DEBUG
			var activeInstances = ActiveInstancesEditorOnly;
			if(oldInstance is not null)
			{
				lock(activeInstances)
				{
					#if DEV_MODE && DEBUG_SERVICE_CHANGED
					bool removed =
					#endif

					activeInstances.Remove(new(typeof(TService), clients, oldInstance, registerer: registerer, registererType));

					#if DEV_MODE && DEBUG_SERVICE_CHANGED
					Debug.Log($"activeInstances.Remove(new({TypeUtility.ToString(typeof(TService))}, {clients}, {TypeUtility.ToString(oldInstance?.GetType())})): {removed}\nactiveInstances:" +
								string.Join("\n", activeInstances.Select(x => $"({TypeUtility.ToString(x.definingType)}, {x.ClientsText}, {TypeUtility.ToString(x.ServiceOrProvider?.GetType())})")));
					#endif
				}
			}

			if(newInstance is not null)
			{
				var serviceInfo = new ActiveServiceInfo(typeof(TService), clients, newInstance, registerer: registerer, registererType);
				lock(activeInstances)
				{
					AddOrReplaceEditorOnly(activeInstances, serviceInfo);
				}
			}
			#endif

			ServiceChanged<TService>.listeners?.Invoke(clients, oldInstance, newInstance);

			#if DEBUG
			if(!batchEditingServices)
			{
				AnyChangedEditorOnly?.Invoke();
			}
			#endif
		}
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static void HandleProviderChanged<TService>(Clients clients, ServiceProvider<TService> removed, ServiceProvider<TService> added
			#if DEBUG
			, [MaybeNull] Component registerer
			, RegistererType registererType
			#endif
			)
		{
			#if DEV_MODE && DEBUG_SERVICE_CHANGED
			Debug.Log($"Service {TypeUtility.ToString(typeof(TService))} Provider Changed: {TypeUtility.ToString(removed?.GetValueProvider()?.GetType())} -> {TypeUtility.ToString(added?.GetValueProvider()?.GetType())})");
			#endif

			ServiceProviderChanged<TService>.listeners?.Invoke(clients, removed, added);

			#if DEBUG
			var activeInstances = ActiveInstancesEditorOnly;
			if(removed is not null)
			{
				lock(activeInstances)
				{
					#if DEV_MODE && DEBUG_SERVICE_CHANGED
					bool wasRemoved =
					#endif

					activeInstances.Remove(new(typeof(TService), clients, removed.GetValueProvider(), registerer: registerer, registererType));

					#if DEV_MODE && DEBUG_SERVICE_CHANGED
					Debug.Log($"activeInstances.Remove(new({TypeUtility.ToString(typeof(TService))}, {clients}, {TypeUtility.ToString(removed?.GetValueProvider()?.GetType())})): {wasRemoved}\nactiveInstances:" +
								string.Join("\n", activeInstances.Select(x => $"({TypeUtility.ToString(x.definingType)}, {x.ClientsText}, {TypeUtility.ToString(x.ServiceOrProvider?.GetType())})")));
					#endif
				}
			}

			if(added is not null)
			{
				var serviceInfo = new ActiveServiceInfo(typeof(TService), clients, added.GetValueProvider(), registerer: registerer, registererType);
				lock(activeInstances)
				{
					AddOrReplaceEditorOnly(activeInstances, serviceInfo);
				}
			}
			#endif

			ServiceProviderChanged<TService>.listeners?.Invoke(clients, removed, added);

			#if DEBUG
			if(!batchEditingServices)
			{
				AnyChangedEditorOnly?.Invoke();
			}
			#endif
		}

		[Conditional("DEBUG")]
		internal static void HandleInitializationFailed(InitArgsException exception, [DisallowNull] ServiceInfo globalServiceInfo, ServiceInitFailReason reason, Object asset, Object sceneObject, object initializerOrWrapper, Type concreteType)
		{
			#if DEBUG
			var serviceInfo = new ActiveServiceInfo(globalServiceInfo.definingTypes.FirstOrDefault() ?? concreteType, Clients.Everywhere, sceneObject ?? asset ?? initializerOrWrapper, sceneObject as Component ?? asset as Component, RegistererType.ServiceAttribute, exception.Message, reason, exception, concreteType);

			var activeInstances = ActiveInstancesEditorOnly;
			lock(activeInstances)
			{
				// Initialization failing a second time - after entering Play Mode again, for example - replaces
				// the earlier info for the service, instead of a duplicate one being added for it.
				AddOrReplaceEditorOnly(activeInstances, serviceInfo);
			}
			#endif
		}

		/// <summary>
		/// Registers a local service with the defining type <typeparamref name="TService"/>
		/// available to a limited set of clients.
		/// <para>
		/// If the provided instance is available to clients <see cref="Clients.Everywhere"/>
		/// then the <see cref="ServiceChanged{TService}.listeners"/> event will be raised.
		/// </para>
		/// </summary>
		/// <typeparam name="TService">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </typeparam>
		/// <param name="clients">
		/// Specifies which client objects can receive the service instance in their Init function
		/// during their initialization.
		/// </param>
		/// <param name="service"> The service instance to add. </param>
		/// <param name="registerer">
		/// Component that is registering the service. This can also be the service itself, if it is a component.
		/// <para>
		/// This same argument should be passed when <see cref="RemoveFrom{TService}(Clients, TService)">removing the instance</see>.
		/// </para>
		/// </param>
		[Preserve]
		public static void AddFor<TService>(Clients clients, [DisallowNull] TService service, Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(service != Null);
			Debug.Assert(registerer);
			#endif

			if(LocalService<TService>.Add(service, clients, registerer))
			{
				HandleInstanceChanged(clients, default, service
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Registers a transient local service provider with the defining type <typeparamref name="TService"/>
		/// available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void AddFor<TService>(Clients clients, [DisallowNull] IValueProvider<TService> serviceProvider, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(serviceProvider != Null);
			Debug.Assert(registerer);
			#endif

			var adding = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Add(adding, clients, registerer))
			{
				HandleProviderChanged(clients, default, adding
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Registers an asynchronous transient local service provider with the defining type <typeparamref name="TService"/>
		/// available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void AddFor<TService>(Clients clients, [DisallowNull] IValueProviderAsync<TService> serviceProvider, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(serviceProvider != Null);
			Debug.Assert(registerer);
			#endif

			var adding = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Add(adding, clients, registerer))
			{
				HandleProviderChanged(clients, default, adding
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Registers a transient local service provider with the defining type <typeparamref name="TService"/>
		/// available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void AddFor<TService>(Clients clients, [DisallowNull] IValueProvider serviceProvider, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(serviceProvider != Null);
			Debug.Assert(registerer);
			#endif

			var adding = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Add(adding, clients, registerer))
			{
				HandleProviderChanged(clients, default, adding
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Registers a transient asynchronous local service provider with the defining type <typeparamref name="TService"/>
		/// available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void AddFor<TService>(Clients clients, [DisallowNull] IValueProviderAsync serviceProvider, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(serviceProvider != Null);
			Debug.Assert(registerer);
			#endif

			var adding = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Add(adding, clients, registerer))
			{
				HandleProviderChanged(clients, default, adding
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Registers a transient by-type local service provider with the defining type <typeparamref name="TService"/>
		/// available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void AddFor<TService>(Clients clients, [DisallowNull] IValueByTypeProvider serviceProvider, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(serviceProvider != Null);
			Debug.Assert(registerer);
			#endif

			var adding = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Add(adding, clients, registerer))
			{
				HandleProviderChanged(clients, default, adding
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Registers an asynchronous, by-type transient local service provider with the defining type <typeparamref name="TService"/>
		/// available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void AddFor<TService>(Clients clients, [DisallowNull] IValueByTypeProviderAsync serviceProvider, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(serviceProvider != Null);
			Debug.Assert(registerer);
			#endif

			var adding = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Add(adding, clients, registerer))
			{
				HandleProviderChanged(clients, default, adding
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters a transient local service provider with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] IValueProvider<TService> serviceProvider, [DisallowNull] Component registerer)
		{
			var removing = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Remove(removing, registerer))
			{
				HandleProviderChanged(clients, removing, default
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters an synchronous transient local service provider with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] IValueProviderAsync<TService> serviceProvider, [DisallowNull] Component registerer)
		{
			var removing = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Remove(removing, registerer))
			{
				HandleProviderChanged(clients, removing, default
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters a transient local service provider with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] IValueProvider serviceProvider, [DisallowNull] Component registerer)
		{
			var removing = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Remove(removing, registerer))
			{
				HandleProviderChanged(clients, removing, default
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters an asynchronous transient local service provider with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] IValueProviderAsync serviceProvider, [DisallowNull] Component registerer)
		{
			var removing = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Remove(removing, registerer))
			{
				HandleProviderChanged(clients, removing, default
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters a by-type transient local service provider with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] IValueByTypeProvider serviceProvider, [DisallowNull] Component registerer)
		{
			var removing = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Remove(removing, registerer))
			{
				HandleProviderChanged(clients, removing, default
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters an asynchronous, by-type, transient local service provider with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// </summary>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] IValueByTypeProviderAsync serviceProvider, [DisallowNull] Component registerer)
		{
			var removing = new ServiceProvider<TService>(serviceProvider);
			if(LocalService<TService>.Remove(removing, registerer))
			{
				HandleProviderChanged(clients, removing, default
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Registers a local service with the defining type <typeparamref name="TService"/>
		/// available to a limited set of clients.
		/// <para>
		/// If the provided instance is available to clients <see cref="Clients.Everywhere"/>
		/// then the <see cref="ServiceChanged{TService}.listeners"/> event will be raised.
		/// </para>
		/// </summary>
		/// <typeparam name="TService">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be a base type that the service derives from, or the exact type of the service.
		/// </para>
		/// <para>
		/// This must also be a component type. If you want to register a service that is not a component,
		/// or want to register a component service using an interface that it implements, you can use
		/// the <see cref="AddFor{TService}(Clients, TService, Component)"> overload</see> that
		/// lets you provide a <see cref="Component"/> type reference separately.
		/// </para>
		/// </typeparam>
		/// <param name="clients">
		/// Specifies which client objects can receive the service instance in their Init function
		/// during their initialization.
		/// </param>
		/// <param name="service"> The service component to add. </param>
		[Preserve]
		public static void AddFor<TService>(Clients clients, [DisallowNull] TService service) where TService : Component
		{
			#if DEV_MODE
			Debug.Assert(service);
			#endif

			if(LocalService<TService>.Add(service, clients, service))
			{
				HandleInstanceChanged(clients, null, service
				#if DEBUG
				, service, GetRegistererType()
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters a local service with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// <para>
		/// If the provided instance is available to clients <see cref="Clients.Everywhere"/>
		/// then the <see cref="ServiceChanged{TService}.listeners"/> event will be raised.
		/// </para>
		/// </summary>
		/// <typeparam name="TService">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </typeparam>
		/// <param name="clients"> The availability of the service being removed. </param>
		/// <param name="service"> The service instance to remove. </param>
		/// <param name="serviceProvider"> Component that registered the service. </param>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] TService service, [DisallowNull] Component registerer)
		{
			if(LocalService<TService>.Remove(service, registerer))
			{
				HandleInstanceChanged(clients, service, default
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters a service with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// <para>
		/// If the provided instance is available to clients <see cref="Clients.Everywhere"/>
		/// then the <see cref="ServiceChanged{TService}.listeners"/> event will be raised.
		/// </para>
		/// </summary>
		/// <typeparam name="TService">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </typeparam>
		/// <param name="clients"> The availability of the service being removed. </param>
		/// <param name="registerer"> Component that registered the service. </param>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] Component registerer)
		{
			if(LocalService<TService>.RemoveFrom(registerer, out TService service, out _))
			{
				HandleInstanceChanged(clients, service, default
				#if DEBUG
				, registerer, GetRegistererType(registerer)
				#endif
				);
			}
		}

		/// <summary>
		/// Unregisters a service with the defining type <typeparamref name="TService"/>
		/// that has been available to a limited set of clients.
		/// <para>
		/// If the provided instance is available to clients <see cref="Clients.Everywhere"/>
		/// then the <see cref="ServiceChanged{TService}.listeners"/> event will be raised.
		/// </para>
		/// </summary>
		/// <typeparam name="TService">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// <para>
		/// This must also be a component type. If you want to unregister a service that is not a component,
		/// or want to unregister a component service using an interface that it implements, you can use
		/// the <see cref="RemoveFrom{TService}(Clients, TService, Component)"> overload</see> that
		/// lets you provide a <see cref="Component"/> type reference separately.
		/// </para>
		/// </typeparam>
		/// <param name="clients"> The availability of the service being removed. </param>
		/// <param name="service"> The service component to remove. </param>
		[Preserve]
		public static void RemoveFrom<TService>(Clients clients, [DisallowNull] TService service) where TService : Component
		{
			if(LocalService<TService>.Remove(service, service))
			{
				HandleInstanceChanged(clients, service, default
				#if DEBUG
				, service, GetRegistererType()
				#endif
				);
			}
		}

		/// <summary>
		/// Subscribes the provided <paramref name="method"/> to listen for changes made to the shared instance of service of type <typeparamref name="TService"/>.
		/// <para>
		/// The method will only be called when in reaction to services that are accessible by all <see cref="Clients"/> changing.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="method">
		/// Method to call when the shared instance of service of type <typeparamref name="TService"/> has changed to a different one.
		/// </param>
		[Preserve]
		public static void AddInstanceChangedListener<TService>(ServiceChangedHandler<TService> method) => ServiceChanged<TService>.listeners += method;

		[Preserve]
		public static void AddChangedListener<TService>(Action method)
		{
			ServiceChangedHandler<TService> serviceHandler = (_, _, _) => method();
			ServiceChanged<TService>.handlers[method] = serviceHandler;
			ServiceChanged<TService>.listeners += serviceHandler;

			ServiceProviderChangedHandler<TService> providerHandler = (_, _, _) => method();
			ServiceProviderChanged<TService>.handlers[method] = providerHandler;
			ServiceProviderChanged<TService>.listeners += providerHandler;
		}

		[Preserve]
		public static void RemoveChangedListener<TService>(Action method)
		{
			if(ServiceChanged<TService>.handlers.TryGetValue(method, out var serviceHandler))
			{
				ServiceChanged<TService>.listeners -= serviceHandler;
				ServiceChanged<TService>.handlers.Remove(method);
			}

			if(ServiceProviderChanged<TService>.handlers.TryGetValue(method, out var providerHandler))
			{
				ServiceProviderChanged<TService>.listeners -= providerHandler;
				ServiceProviderChanged<TService>.handlers.Remove(method);
			}
		}

		/// <summary>
		/// Unsubscribes the provided <paramref name="method"/> from listening for changes made to the shared instance of service of type <typeparamref name="TService"/>.
		/// </summary>
		/// <typeparam name="TService"> The defining type of the service. </typeparam>
		/// <param name="method">
		/// Method that should no longer be called when the shared instance of service of type <typeparamref name="TService"/> has changed to a different one.
		/// </param>
		[Preserve]
		public static void RemoveInstanceChangedListener<TService>(ServiceChangedHandler<TService> method) => ServiceChanged<TService>.listeners -= method;

		internal static bool IsAccessibleTo<TService>(LocalService<TService>.Instance instance, [DisallowNull] Transform clientTransform)
		{
			#if DEV_MODE
			Debug.Assert(clientTransform);
			Debug.Assert(instance.registerer);
			#endif

			#if UNITY_EDITOR
			// Skip services from prefabs - this can help avoid AmbiguousMatchWarning issues.
			// However, if both objects are part of the same prefab, then it's important to not return false,
			// as otherwise Service tags would never get drawn inside prefabs being Inspected.
			if(clientTransform.gameObject.scene != instance.Scene && instance.Scene.IsInvalidOrPrefabStage())
			{
				return false;
			}
			#endif

			switch(instance.clients)
			{
				case Clients.InGameObject:
					return instance.Transform == clientTransform;
				case Clients.InChildren:
					for(var parent = clientTransform.transform; parent; parent = parent.parent)
					{
						if(parent == instance.Transform)
						{
							return true;
						}
					}
					return false;
				case Clients.InParents:
					for(var parent = instance.Transform; parent; parent = parent.parent)
					{
						if(parent == clientTransform)
						{
							return true;
						}
					}
					return false;
				case Clients.InHierarchyRootChildren:
					return instance.Transform.root == clientTransform.root;
				case Clients.InScene:
					return clientTransform.gameObject.scene == instance.Scene;
				case Clients.InAllScenes:
				case Clients.Everywhere:
					return true;
				default:
					Debug.LogError($"Unrecognized {nameof(Clients)} value: {instance.clients}.", instance.Transform);
					return false;
			}
		}

		internal static bool IsAccessibleTo([AllowNull] Component client, [DisallowNull] Component registerer, Clients accessibility)
		{
			if(!client)
			{
				return accessibility == Clients.Everywhere;
			}

			#if UNITY_EDITOR
			// Skip services from prefabs. This can help avoid AmbiguousMatchWarning issues.
			if(client.gameObject.scene.IsValid() && (!registerer.gameObject.scene.IsValid() || (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() is var prefabStage && prefabStage && registerer.gameObject.scene == prefabStage.scene)))
			{
				return false;
			}
			#endif

			switch(accessibility)
			{
				case Clients.InGameObject:
					return registerer.transform == client.transform;
				case Clients.InChildren:
					var serviceTransform = registerer.transform;
					for(var t = client.transform; t; t = t.parent)
					{
						if(ReferenceEquals(t, serviceTransform))
						{
							return true;
						}
					}

					return false;
				case Clients.InParents:
					var clientTransform = registerer.transform;
					for(var t = registerer.transform; t; t = t.parent)
					{
						if(ReferenceEquals(t, clientTransform))
						{
							return true;
						}
					}

					return false;
				case Clients.InHierarchyRootChildren:
					return ReferenceEquals(registerer.transform.root, client.transform.root);
				case Clients.InScene:
					return client.gameObject.scene.handle == registerer.gameObject.scene.handle;
				case Clients.InAllScenes:
				case Clients.Everywhere:
					return true;
				default:
					Debug.LogError($"Unrecognized {nameof(Clients)} value: {accessibility}.", registerer);
					return false;
			}
		}

		#if DEBUG
		private static RegistererType GetRegistererType(Component registerer)
		{
			return registerer switch
			{
				ServiceTag => RegistererType.ServiceTag,
				Services => RegistererType.ServicesComponent,
				_ when ServiceInjector.ServiceInitializationInProgressEditorOnly => RegistererType.ServiceAttribute,
				#if UNITY_EDITOR
				_ when EditorServiceInjector.ServiceInitializationInProgress => RegistererType.EditorServiceAttribute,
				#endif
				_ => RegistererType.Manual
			};
		}
		
		private static RegistererType GetRegistererType()
		{
			if(ServiceInjector.ServiceInitializationInProgressEditorOnly)
			{
				return RegistererType.ServiceAttribute;
			}

			#if UNITY_EDITOR
			if(EditorServiceInjector.ServiceInitializationInProgress)
			{
				return RegistererType.EditorServiceAttribute;
			}
			#endif

			return RegistererType.Manual;
		}

		internal enum RegistererType
		{
			Manual,
			ServicesComponent,
			ServiceTag,
			ServiceAttribute,
			EditorServiceAttribute
		}

		[StructLayout(LayoutKind.Auto)]
		internal struct ActiveServiceInfo : IEquatable<ActiveServiceInfo>
		{
			[MaybeNull]
			public readonly Type ConcreteType;
			public readonly Clients ToClients;
			[MaybeNull]
			public readonly object ServiceOrProvider;
			public readonly Component Registerer;
			public readonly string ClientsText;
			private bool? isAsset;
			public readonly Type definingType;

			public readonly GUIContent Label; // text will be empty until Setup has been called
			public bool IsAsset => isAsset ??= IsPrefabAsset(ServiceOrProvider);
			public UnityEngine.SceneManagement.Scene Scene => ServiceOrProvider is not null && Find.GameObjectOf(ServiceOrProvider, out var gameObject) ? gameObject.scene : default;
			public Transform Transform => ServiceOrProvider is not null && Find.In<Transform>(ServiceOrProvider, out var transform) ? transform : null;
			public readonly ServiceInitFailReason InitFailReason;
			public readonly RegistererType RegistererType;

			/// <summary>
			/// The exception that was thrown when initialization of the service failed, if any.
			/// <para>
			/// <see cref="Label"/> only holds its <see cref="Exception.Message"/>, which for
			/// <see cref="ServiceInitFailReason.ExceptionWasThrown"/> says nothing about the exception that
			/// actually caused the failure; that one is the <see cref="Exception.InnerException"/> of this.
			/// </para>
			/// </summary>
			[MaybeNull]
			public readonly InitArgsException InitFailException;

			public bool IsSetupDone => Label.text.Length > 0;

			public ActiveServiceInfo(Type definingType, Clients toClients, [AllowNull] object serviceOrProvider, [AllowNull] Component registerer, RegistererType registererType, string tooltip = "", ServiceInitFailReason initFailReason = ServiceInitFailReason.None, [AllowNull] InitArgsException initFailException = null, [AllowNull] Type concreteType = null)
			{
				Label = new("", tooltip);
				ToClients = toClients;
				ServiceOrProvider = serviceOrProvider;
				Registerer = registerer;
				RegistererType = registererType;
				InitFailReason = initFailReason;
				InitFailException = initFailException;

				// When initialization of a service fails, there can be no instance at all; the concrete type of
				// the service that was being created is then passed in explicitly, so that the service can still
				// be identified - and so that an info describing it can be told apart from all the other ones.
				ConcreteType = serviceOrProvider?.GetType() ?? concreteType;
				if(ConcreteType?.IsGenericType ?? false)
				{
					var typeDefinition = ConcreteType.GetGenericTypeDefinition();
					if(typeDefinition == typeof(ValueTask<>) || typeDefinition == typeof(Task<>) || typeDefinition == typeof(Lazy<>))
					{
						ConcreteType = ConcreteType.GetGenericArguments()[0];
					}
				}

				ClientsText = ToClients.ToString();
				isAsset = null;
				this.definingType = definingType;
			}

			public void Setup(Span<Type> definingTypes)
			{
				var sb = new StringBuilder();
				if(ConcreteType is not null)
				{
					sb.Append(TypeUtility.ToString(ConcreteType));

					int count = definingTypes.Length;
					if(count == 0 || (count == 1 && definingTypes[0] == ConcreteType))
					{
						Label.text = sb.ToString();
						return;
					}

					sb.Append(" <color=grey>(as ");
					AddDefiningtypes(sb, definingTypes);
					sb.Append(")</color>");
				}
				else
				{
					AddDefiningtypes(sb, definingTypes);
				}

				Label.text = sb.ToString();

				if(Label.tooltip.Length is 0)
				{
					Label.tooltip = RegistererType switch
					{
						RegistererType.ServicesComponent when (bool)Registerer => $"Registered via Services component on '{Registerer.name}'",
						RegistererType.ServicesComponent => "Registered via Services component",
						RegistererType.ServiceTag when (bool)Registerer => $"Registered via Service Tag on '{Registerer.name}'",
						RegistererType.ServiceTag => "Registered via Service Tag.",
						RegistererType.ServiceAttribute => "Registered via [Service] attribute",
						RegistererType.EditorServiceAttribute => "Registered via [EditorService] attribute",
						RegistererType.Manual when (bool)Registerer => $"Registered manually by '{Registerer.name}'.",
						RegistererType.Manual => "Registered manually.",
						_ => "Registered using unknown method"
					};
				}

				[MethodImpl(MethodImplOptions.AggressiveInlining)]
				static void AddDefiningtypes(StringBuilder sb, Span<Type> definingTypes)
				{
					sb.Append(TypeUtility.ToString(definingTypes[0]));
					for(int i = 1, count = definingTypes.Length; i < count; i++)
					{
						sb.Append(", ");
						sb.Append(TypeUtility.ToString(definingTypes[i]));
					}
				}
			}

			/// <summary>
			/// Gets whether the two infos describe the same service registration.
			/// </summary>
			/// <remarks>
			/// What identifies a registration is the object that was registered and the component that registered it -
			/// not the type of the object. Two <see cref="Services"/> components that register services of the same
			/// type are two separate registrations.
			/// <para>
			/// The registerer is part of it so that the same object registered by two different components still
			/// counts as two registrations.
			/// </para>
			/// </remarks>
			public bool Equals(ActiveServiceInfo other)
			{
				// An info recorded for a service whose initialization failed describes the same service as the one
				// that a later attempt at creating it records, even though the object that failed to initialize is
				// not the instance that a successful attempt ends up with - and can be missing entirely, there being
				// nothing at all to point at. A service registered with the [Service] attribute has no registerer to
				// tell it apart by either, so its types are what is left to recognize it by.
				if(InitFailReason is not ServiceInitFailReason.None || other.InitFailReason is not ServiceInitFailReason.None)
				{
					if(IsRegisteredWithAttribute(this) && IsRegisteredWithAttribute(other))
					{
						return definingType is not null ? definingType == other.definingType : ConcreteType == other.ConcreteType;
					}
				}

				if(!ReferenceEquals(Registerer, other.Registerer))
				{
					return false;
				}

				// An info for a service whose initialization failed can have no instance, and no concrete type either,
				// if the concrete type could not be determined; then the defining type is all there is to identify it by.
				if(ServiceOrProvider is null || other.ServiceOrProvider is null)
				{
					return ReferenceEquals(ServiceOrProvider, other.ServiceOrProvider)
						&& ConcreteType == other.ConcreteType
						&& definingType == other.definingType;
				}

				return ReferenceEquals(ServiceOrProvider, other.ServiceOrProvider);

				static bool IsRegisteredWithAttribute(ActiveServiceInfo serviceInfo)
					=> serviceInfo.RegistererType is RegistererType.ServiceAttribute or RegistererType.EditorServiceAttribute;
			}
			
			public override bool Equals(object obj) => obj is ActiveServiceInfo serviceInfo && Equals(serviceInfo);
			public override int GetHashCode() => ServiceOrProvider is { } serviceOrProvider
													? RuntimeHelpers.GetHashCode(serviceOrProvider)
													: (ConcreteType?.GetHashCode() ?? 0) ^ (definingType?.GetHashCode() ?? 0);
			private static bool IsPrefabAsset([AllowNull] object obj) => obj != NullExtensions.Null && Find.In(obj, out Transform transform) && !transform.gameObject.scene.IsValid();
		}

		private sealed class ServiceInfoOrderer : IComparer<ActiveServiceInfo>
		{
			public int Compare(ActiveServiceInfo x, ActiveServiceInfo y)
			{
				// Only two infos that describe the same registration are the same item in the list. Two different
				// objects of the same type - what two Services components that register services of the same type
				// hold - are two items, and both of them belong in the list.
				if(x.Equals(y))
				{
					return 0;
				}

				if(x.IsSetupDone && y.IsSetupDone)
				{
					int compareLabels = string.CompareOrdinal(x.Label.text, y.Label.text);
					return compareLabels != 0 ? compareLabels : -1;
				}

				int compareTypeNames = string.CompareOrdinal(GetSortName(x), GetSortName(y));
				return compareTypeNames != 0 ? compareTypeNames : -1;

				static string GetSortName(ActiveServiceInfo serviceInfo)
					=> (serviceInfo.definingType ?? serviceInfo.ConcreteType)?.Name ?? "";
			}
		}
		#endif
	}
}