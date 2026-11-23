//#define DEBUG_TEST_MODE

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using Sisus.Init.Internal;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
using static Sisus.NullExtensions;

#if DEV_MODE && DEBUG && !INIT_ARGS_DISABLE_PROFILING
using Unity.Profiling;
#endif

namespace Sisus.Init
{
	/// <summary>
	/// Utility class responsible for providing information about <see cref="ServiceAttribute">services</see>.
	/// </summary>
	public static class ServiceUtility
	{
		static readonly Dictionary<Type, GlobalServiceGetter> globalServiceGetters = new();
		static readonly Dictionary<Type, GlobalServiceSetter> globalServiceSetters = new();
		static readonly Dictionary<Type, GlobalServiceSilentSetter> globalServiceSilentSetters = new();
		static readonly Dictionary<LocalServiceAdder.Key, LocalServiceAdder> localServiceAdders = new();
		static readonly Dictionary<Type, LocalServiceGetter> localServiceGetters = new();
		static readonly Dictionary<LocalServiceRemover.Key, LocalServiceRemover> localServiceRemovers = new();
		#if !UNITY_EDITOR
		static readonly Dictionary<Type, LocalServicesFromProviderRemover> localServicesFromProviderRemovers = new();
		#endif
		static readonly Dictionary<Type, ServiceClientsGetter> serviceClientsGetters = new();
		private static MethodInfo serviceUnsetMethodDefinition;
		private static MethodInfo serviceDisposeMethodDefinition;

		/// <summary>
		/// <see langword="true"/> if all global services that are loaded synchronously during game initialization
		/// have been created, initialized and are ready to be used by clients; otherwise, <see langword="false"/>.
		/// <para>
		/// This only takes into consideration services that are initialized synchronously during game initialization.
		/// To determine if all asynchronously initialized services are also ready to be used,
		/// use <see cref="AsyncServicesAreReady"/> instead.
		/// </para>
		/// <para>
		/// This only takes into consideration services defined using the <see cref="ServiceAttribute"/>
		/// (<see cref="EditorServiceAttribute"/> in Edit Mode).
		/// Services set up in scenes and prefabs using <see cref="ServiceTag"/> and <see cref="Services"/>
		/// components are not guaranteed to be yet loaded even if this is <see langword="true"/>.
		/// Services that are registered manually using <see cref="Service.Set{TService}"/> are also not
		/// guaranteed to be loaded even if this is <see langword="true"/>.
		/// </para>
		/// </summary>
		public static bool ServicesAreReady
		{
			get
			{
				#if INIT_ARGS_DISABLE_SERVICE_INJECTION
				return true;
				#else

				#if UNITY_EDITOR
				if(!EditorOnly.ThreadSafe.Application.IsPlaying)
				{
					return false;
				}
				#endif


				return ServiceInjector.ServicesAreReady;
				#endif
			}
		}

		/// <summary>
		/// <see langword="true"/> if all global services that are loaded asynchronously during game initialization
		/// have been created, initialized and are ready to be used by clients; otherwise, <see langword="false"/>.
		/// <para>
		/// This only takes into consideration services defined using the <see cref="ServiceAttribute"/>.
		/// </para>
		/// <para>
		/// Services set up in scenes and prefabs using <see cref="ServiceTag"/> and <see cref="Services"/>
		/// components are not guaranteed to be yet loaded even if this is <see langword="true"/>.
		/// Services that are registered manually using <see cref="Service.Set{TService}"/> are also not
		/// guaranteed to be loaded even if this is <see langword="true"/>.
		/// </para>
		/// </summary>
		public static bool AsyncServicesAreReady
		{
			get
			{
				#if INIT_ARGS_DISABLE_SERVICE_INJECTION
				return true;
				#else

				#if UNITY_EDITOR
				if(!EditorOnly.ThreadSafe.Application.IsPlaying)
				{
					return EditorServiceInjector.ServicesAreReady;
				}
				#endif

				return ServiceInjector.AsyncServicesAreReady;
				#endif
			}
		}

		/// <summary>
		/// <see langword="true"/> if initialization of global services has started; otherwise, <see langword="false"/>.
		/// </summary>
		public static bool ServiceInitializationHasStarted
		{
			get
			{
				#if INIT_ARGS_DISABLE_SERVICE_INJECTION
				return true;
				#else
				return ServiceInjector.ServiceInitializationHasStarted;
				#endif
			}
		}

		/// <summary>
		/// <para>
		/// Event that is raised just before initialization of global services is starts.
		/// </para>
		/// <para>
		/// If initialization of global services has already begun when an event handler subscribes to the event,
		/// then the event handler will be executed immediately.
		/// </para>
		/// </summary>
		/// <remarks>
		/// Service initialization begins during the <c>[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]</c> event.
		/// </remarks>
		public static event Action ServiceInitializationStarting
		{
			add
			{
				#if INIT_ARGS_DISABLE_SERVICE_INJECTION
				value?.Invoke();
				#else
				if(ServiceInjector.ServiceInitializationHasStarted)
				{
					value?.Invoke();
				}

				ServiceInjector.ServiceInitializationStarting += value;
				#endif
			}

			remove
			{
				#if !INIT_ARGS_DISABLE_SERVICE_INJECTION
				ServiceInjector.ServiceInitializationStarting -= value;
				#endif
			}
		}

		/// <summary>
		/// <para>
		/// Event that is raised when all non-lazy global services have been created,
		/// initialized and are ready to be used by clients.
		/// </para>
		/// <para>
		/// If global service initialization has already completed when an event handler subscribes to the event,
		/// then the event handler will be executed immediately.
		/// </para>
		/// </summary>
		public static event Action ServicesBecameReady
		{
			add
			{
				#if INIT_ARGS_DISABLE_SERVICE_INJECTION
				value?.Invoke();
				#else
				if(ServiceInjector.ServicesAreReady)
				{
					value?.Invoke();
				}

				ServiceInjector.ServicesBecameReady += value;
				#endif
			}

			remove
			{
				#if !INIT_ARGS_DISABLE_SERVICE_INJECTION
				ServiceInjector.ServicesBecameReady -= value;
				#endif
			}
		}

		/// <summary>
		/// <para>
		/// Event that is raised when all non-lazy global services that are initialized asynchronously
		/// have been created, initialized and are ready to be used by clients.
		/// </para>
		/// <para>
		/// If asynchronous global service initialization has already completed when an event handler subscribes to the event,
		/// then the event handler will be executed immediately.
		/// </para>
		/// </summary>
		public static event Action AsyncServicesBecameReady
		{
			add
			{
				#if INIT_ARGS_DISABLE_SERVICE_INJECTION
				value?.Invoke();
				#else
				if(ServiceInjector.AsyncServicesAreReady)
				{
					value?.Invoke();
				}

				ServiceInjector.AsyncServicesBecameReady += value;
				#endif
			}

			remove
			{
				#if !INIT_ARGS_DISABLE_SERVICE_INJECTION
				ServiceInjector.AsyncServicesBecameReady -= value;
				#endif
			}
		}

		/// <summary>
		/// Gets the global service instance of the given <paramref name="definingType"/>.
		/// <para>
		/// The returned object's class will match the provided <paramref name="definingType"/>,
		/// derive from it or implement an interface of the type.
		/// </para>
		/// </summary>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <returns></returns>
		/// <exception cref="NullReferenceException"> Thrown if no globally accessible service of type  <paramref name="definingType"/> is found. </exception>
		public static object Get([DisallowNull] Type definingType)
		{
			if(!globalServiceGetters.TryGetValue(definingType, out var getter))
			{
				getter = new(definingType);
				globalServiceGetters.Add(definingType, getter);
			}

			return getter.TryGet(out var service) ? service : throw new NullReferenceException($"No globally accessible Service of type {TypeUtility.ToString(definingType)} was found.");
		}

		/// <summary>
		/// Gets the global service instance of the given <paramref name="definingType"/>.
		/// <para>
		/// The returned object's class will match the provided <paramref name="definingType"/>,
		/// derive from it or implement an interface of the type.
		/// </para>
		/// </summary>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <param name="service">
		/// When this method returns, contains service of type <paramref name="definingType"/>, if found; otherwise, <see langword="null"/>. This parameter is passed uninitialized.
		/// </param>
		/// <returns> <see langword="true"/> if service was found; otherwise, <see langword="false"/>. </returns>
		/// <exception cref="NullReferenceException"> Thrown if no service of type <paramref name="definingType"/> is found that is globally accessible to any client. </exception>
		public static bool TryGet([DisallowNull] Type definingType, [NotNullWhen(true), MaybeNullWhen(false)] out object service)
		{
			if(!globalServiceGetters.TryGetValue(definingType, out var getter))
			{
				getter = new(definingType);
				globalServiceGetters.Add(definingType, getter);
			}

			return getter.TryGet(out service);
		}

		/// <summary>
		/// Gets the global service instance of the given <paramref name="definingType"/>.
		/// <para>
		/// The returned object's class will match the provided <paramref name="definingType"/>,
		/// derive from it or implement an interface of the type.
		/// </para>
		/// <para>
		/// If no such service has been registered then <see langword="null"/> is returned.
		/// </para>
		/// </summary>
		/// <exception cref="NullReferenceException"> Thrown if no service of type <paramref name="definingType"/> is found that is accessible to the <paramref name="client"/>. </exception>
		/// <param name="client"> The client that needs the service. </param>
		/// <param name="definingType"> The defining type of the service. </param>
		/// <returns> Globally shared instance of the service of the given type. </returns>
		[return: NotNull]
		[Obsolete("This method is obsolete. Use GetFor instead.")]
		public static object Get(object client, [DisallowNull] Type definingType)
		{
			if(!localServiceGetters.TryGetValue(definingType, out var getter))
			{
				getter = new(definingType);
				localServiceGetters.Add(definingType, getter);
			}

			return getter.TryGetFor(client, out var service) ? service : throw new NullReferenceException($"No service of type {definingType.Name} was found that was accessible to client {(client is null ? "null" : client.GetType().Name)}.");
		}

		/// <summary>
		/// Gets the global service instance of the given <paramref name="definingType"/>.
		/// <para>
		/// The returned object's class will match the provided <paramref name="definingType"/>,
		/// derive from it or implement an interface of the type.
		/// </para>
		/// <para>
		/// If no such service has been registered then <see langword="null"/> is returned.
		/// </para>
		/// </summary>
		/// <exception cref="NullReferenceException"> Thrown if no service of type <paramref name="definingType"/> is found that is accessible to the <paramref name="client"/>. </exception>
		/// <param name="client"> The client that needs the service. </param>
		/// <param name="definingType"> The defining type of the service. </param>
		/// <returns> Globally shared instance of the service of the given type. </returns>
		[return: NotNull]
		public static object GetFor(object client, [DisallowNull] Type definingType)
		{
			if(!localServiceGetters.TryGetValue(definingType, out var getter))
			{
				getter = new(definingType);
				localServiceGetters.Add(definingType, getter);
			}

			return getter.TryGetFor(client, out var service) ? service : throw new NullReferenceException($"No service of type {definingType.Name} was found that was accessible to client {(client is null ? "null" : client.GetType().Name)}.");
		}

		/// <summary>
		/// Gets the global service instance of the given <paramref name="definingType"/>.
		/// <para>
		/// The returned object's class will match the provided <paramref name="definingType"/>,
		/// derive from it or implement an interface of the type.
		/// </para>
		/// </summary>
		/// <exception cref="NullReferenceException"> Thrown if no service of type <paramref name="definingType"/> is found that is accessible to the <paramref name="client"/>. </exception>
		/// <param name="client"> The client that needs the service. </param>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <param name="service">
		/// When this method returns, contains service of type <paramref name="definingType"/>
		/// if found; otherwise, <see langword="null"/>. This parameter is passed uninitialized.
		/// </param>
		/// <returns> Globally shared instance of the service of the given type. </returns>
		public static bool TryGetFor(object client, [DisallowNull] Type definingType, [NotNullWhen(true), MaybeNullWhen(false)] out object service)
		{
			#if DEV_MODE && DEBUG && !INIT_ARGS_DISABLE_PROFILING
			using var x = tryGetForMarker.Auto();
			#endif

			if(!localServiceGetters.TryGetValue(definingType, out var getter))
			{
				getter = new(definingType);
				localServiceGetters.Add(definingType, getter);
			}

			return getter.TryGetFor(client, out service);
		}

		internal static bool IsValidDefiningTypeFor(Type definingType, Type concreteType)
		{
			if(definingType.IsAssignableFrom(concreteType))
			{
				return true;
			}

			if(!concreteType.IsGenericTypeDefinition || !definingType.IsGenericTypeDefinition)
			{
				return false;
			}

			foreach(var interfaceType in concreteType.GetInterfaces())
			{
				if(interfaceType.IsGenericType && interfaceType.GetGenericTypeDefinition() == definingType)
				{
					return true;
				}
			}

			for(var type = concreteType; type is not null; type = type.BaseType)
			{
				if(type.IsGenericType && type.GetGenericTypeDefinition() == definingType)
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Determines whether service of type <paramref name="definingType"/>
		/// is available for the <paramref name="client"/>.
		/// <para>
		/// The service can be located from <see cref="Services"/> components in the active scenes,
		/// or failing that, from the globally shared <see cref="Service{TService}.Instance"/>.
		/// </para>
		/// <para>
		/// This method can only be called from the main thread.
		/// </para>
		/// </summary>
		/// <param name="client"> The client that needs the service. </param>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if service of the given type exists for the client; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool ExistsFor([DisallowNull] object client, [DisallowNull] Type definingType) => TryGetFor(client, definingType, out _);

		public static bool Exists([DisallowNull] Type definingType) => TryGet(definingType, out _);

		public static bool TryGetClients([DisallowNull] Component serviceOrServiceProvider, [DisallowNull] Type definingType, out Clients clients)
		{
			if(!definingType.IsInstanceOfType(serviceOrServiceProvider))
			{
				clients = Clients.Everywhere;
				return true;
			}

			if(!serviceClientsGetters.TryGetValue(definingType, out var getter))
			{
				getter = new(definingType);
				serviceClientsGetters.Add(definingType, getter);
			}

			return getter.TryGetFor(null, out clients);
		}

		public static bool TryGetClients([DisallowNull] Component serviceOrServiceProvider, out Clients clients)
		{
			foreach(var serviceTag in serviceOrServiceProvider.gameObject.GetComponentsNonAlloc<ServiceTag>())
			{
				if(serviceTag == serviceOrServiceProvider)
				{
					clients = serviceTag.ToClients;
					return true;
				}
			}

			foreach(var services in Find.All<Services>())
			{
				if(services == serviceOrServiceProvider)
				{
					clients = services.toClients;
					return true;
				}
			}

			if(ServiceAttributeUtility.concreteTypes.TryGetValue(serviceOrServiceProvider.GetType(), out var serviceInfo))
			{
				clients = serviceInfo.Clients;
				return true;
			}
			
			foreach(var someServiceInfo in ServiceAttributeUtility.definingTypes.Values)
			{
				if(someServiceInfo.classWithAttribute.IsInstanceOfType(serviceOrServiceProvider))
				{
					clients = someServiceInfo.Clients;
					return true;
				}
			}

			clients = Clients.Everywhere;
			return false;
		}

		/// <summary>
		/// Sets the global service of the <paramref name="definingType">provided type</paramref> to the given value.
		/// <para>
		/// If the provided instance is not equal to the old <see cref="Service{T}.Instance"/>
		/// then <see cref="Service.AddInstanceChangedListener{T}"/> listeners will be notified.
		/// </para>
		/// </summary>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <param name="instance"> The new instance of the service. </param>
		#if UNITY_2022_3_OR_NEWER
		[HideInCallstack]
		#endif
		public static void SetInstanceSilently([DisallowNull] Type definingType, [AllowNull] object instance)
		{
			Debug.Assert(definingType is not null);

			if(instance is not null && !definingType.IsInstanceOfType(instance))
			{
				Object context = instance as Object;

				if(definingType.IsInterface)
				{
					Debug.LogAssertion($"Invalid Service Definition: Class of the registered instance '{TypeUtility.ToString(instance.GetType())}' does not implement the defining interface type of the service '{definingType.Name}'.", context);
				}
				else
				{
					Debug.LogAssertion($"Invalid Service Definition: Class of the registered instance '{TypeUtility.ToString(instance.GetType())}' does not derive from the defining type of the service '{definingType.Name}'.", context);
				}

				return;
			}

			if(!globalServiceSilentSetters.TryGetValue(definingType, out var serviceSetter))
			{
				serviceSetter = new(definingType);
				globalServiceSilentSetters.Add(definingType, serviceSetter);
			}

			serviceSetter.SetInstanceSilently(instance);
		}

		/// <summary>
		/// Sets the global service of the <paramref name="definingType">provided type</paramref> to the given value.
		/// <para>
		/// If the provided instance is not equal to the current <see cref="Service{T}.Instance"/>
		/// then <see cref="Service.AddInstanceChangedListener{T}"/> listeners will be notified.
		/// </para>
		/// </summary>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <param name="instance"> The new instance of the service. </param>
		/// <exception cref="TargetInvocationException">
		/// Thrown if an exception is thrown during execution of <see cref="Service.Set{TInstance}"/>.
		/// This can happen if an exception occurs in an event handler listening to the
		/// <see cref="ServiceChanged{T}.listeners"/> event.
		/// </exception>
		#if UNITY_2022_3_OR_NEWER
		[HideInCallstack]
		#endif
		public static void Set([DisallowNull] Type definingType, [AllowNull] object instance)
		{
			#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
			if(definingType is null)
			{
				Debug.LogAssertion($"Invalid Service Operation: Tried to register instance '{TypeUtility.ToString(instance.GetType())}' using a null defining type.");
				return;
			}
			
			if(instance is not null && !definingType.IsInstanceOfType(instance) && !definingType.IsGenericTypeDefinition)
			{
				if(definingType.IsInterface)
				{
					Debug.LogAssertion($"Invalid Service Definition: Class of the registered instance '{TypeUtility.ToString(instance.GetType())}' does not implement the defining interface type of the service '{TypeUtility.ToString(definingType)}'.");
				}
				else
				{
					Debug.LogAssertion($"Invalid Service Definition: Class of the registered instance '{TypeUtility.ToString(instance.GetType())}' does not derive from the defining type of the service '{TypeUtility.ToString(definingType)}'.");
				}

				return;
			}
			#endif

			if(!globalServiceSetters.TryGetValue(definingType, out var serviceSetter))
			{
				serviceSetter = new(definingType);
				globalServiceSetters.Add(definingType, serviceSetter);
			}

			serviceSetter.SetInstance(instance);
		}

		/// <summary>
		/// Removes a previously <see cref="Service.Create{TService}">created</see> global service of type <typeparamref name="TService"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The service will no longer be returned to any clients via <see cref="Service.Get{TService}"/> or <see cref="Service.TryGet{TService}"/>.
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
		/// <item><see cref="IDisposable"/> instances are <see cref="IDisposable.Dispose">disposed</see>.</item>
		/// <item><see cref="IAsyncDisposable"/> instances are <see cref="IAsyncDisposable.DisposeAsync">asynchronously disposed</see>, if the object does not also implement <see cref="IDisposable"/>.</item>
		/// </list>
		/// </para>
		/// </remarks>
		/// <param name="definingType">The defining type of the global service to remove.</param>
		/// <returns>
		/// <see langword="true"/> if a service registration or instance was removed; otherwise, <see langword="false"/>.
		/// </returns>
		public static bool Dispose(Type definingType)
		{
			#if DEV_MODE
			Debug.Assert(definingType is not null);
			#endif

			serviceDisposeMethodDefinition ??= Array.Find(typeof(Service).GetMethods(BindingFlags.Static | BindingFlags.Public),
				method => string.Equals(method.Name, nameof(Service.Dispose)) && method.GetParameters().Length is 0);

			return (bool)serviceDisposeMethodDefinition.MakeGenericMethod(definingType).Invoke(null, Array.Empty<object>());
		}

		/// <summary>
		/// Unregisters the provided global service of type <see paramref="definingType"/>.
		/// </summary>
		/// <remarks>
		/// If <see cref="Service{T}.Instance"/> contains <see paramref="instance"/> then it will be
		/// set to <see langword="null"/>, and the <see cref="ServiceChanged{T}.listeners"/>
		/// event will be raised.
		/// </remarks>
		/// <param name="definingType"> The defining type of the global service to unregister. </param>
		/// <param name="instance"> The global service to unregister. </param>
		/// <returns>
		/// <see langword="true"/> if the provided <paramref name="instance"/> was the current global service of type <see paramref="definingType"/>;
		/// </returns>
		public static bool Unset([DisallowNull] Type definingType, [DisallowNull] object instance)
		{
			#if DEV_MODE
			Debug.Assert(definingType is not null);
			Debug.Assert(instance is not null);
			#endif

			serviceUnsetMethodDefinition ??= Array.Find(typeof(Service).GetMethods(BindingFlags.Static | BindingFlags.Public),
				method => string.Equals(method.Name, nameof(Service.Unset)) && method.GetParameters().Length is 1);

			return (bool)serviceUnsetMethodDefinition.MakeGenericMethod(definingType).Invoke(null, new[] { instance });
		}

		/// <summary>
		/// Adds a local service of the provided <paramref name="definingType">type</paramref> with the given availability to clients.
		/// </summary>
		/// <param name="serviceOrProvider"> The service instance to add. </param>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <param name="clients">
		/// Specifies which client objects can receive the service instance in their Init function
		/// during their initialization.
		/// </param>
		/// <param name="registerer">
		/// Component that is registering the service. This can also be the service itself, if it is a component.
		/// <para>
		/// This same argument should be passed when <see cref="RemoveFrom">removing the instance</see>.
		/// </para>
		/// </param>
		[Obsolete("Use AddFor(Clients, Type, object, Component) instead.")]
		public static void AddFor([AllowNull] object serviceOrProvider, [DisallowNull] Type definingType, Clients clients, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(definingType is not null, serviceOrProvider?.GetType().Name ?? "defining type null", serviceOrProvider as Object);
			Debug.Assert(serviceOrProvider != Null, definingType?.Name ?? "service null", serviceOrProvider as Object);
			#endif

			if(definingType.IsInstanceOfType(serviceOrProvider))
			{
				AddFor(clients, definingType, serviceOrProvider, ServiceProviderType.None, registerer);
				return;
			}

			if(TryExtractServiceOrProvider(serviceOrProvider, definingType, registerer, out var serviceProviderOrProvidedService, out var serviceProviderType))
			{
				AddFor(clients, definingType, serviceProviderOrProvidedService, serviceProviderType, registerer);
				return;
			}

			LogInvalidServiceDefinitionError(serviceOrProvider?.GetType(), definingType, registerer);
		}

		/// <summary>
		/// Adds a local service of the provided <paramref name="definingType">type</paramref> with the given availability to clients.
		/// </summary>
		/// <param name="serviceOrProvider"> The local service to add. </param>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <param name="clients">
		/// Specifies which client objects can receive the service instance in their Init function
		/// during their initialization.
		/// </param>
		/// <param name="registerer">
		/// Component that is registering the service. This can also be the service itself, if it is a component.
		/// <para>
		/// This same argument should be passed when <see cref="RemoveFrom">removing the instance</see>.
		/// </para>
		/// </param>
		public static void AddFor(Clients clients, [DisallowNull] Type definingType, [AllowNull] object serviceOrProvider, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(definingType is not null, serviceOrProvider?.GetType().Name ?? "defining type null", serviceOrProvider as Object);
			Debug.Assert(serviceOrProvider != Null, definingType?.Name ?? "service null", serviceOrProvider as Object);
			#endif

			if(definingType.IsInstanceOfType(serviceOrProvider))
			{
				AddFor(clients, definingType, serviceOrProvider, ServiceProviderType.None, registerer);
				return;
			}

			if(TryExtractServiceOrProvider(serviceOrProvider, definingType, registerer, out var serviceProviderOrProvidedService, out var serviceProviderType))
			{
				AddFor(clients, definingType, serviceProviderOrProvidedService, serviceProviderType, registerer);
				return;
			}

			LogInvalidServiceDefinitionError(serviceOrProvider?.GetType(), definingType, registerer);
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		internal static void AddFor(Clients clients, [DisallowNull] Type definingType, [AllowNull] object serviceOrProvider, ServiceProviderType serviceProviderType, [DisallowNull] Component registerer)
		{
			#if DEV_MODE && UNITY_ASSERTIONS
			Debug.Assert(definingType is not null, serviceOrProvider?.GetType().Name ?? "defining type null", serviceOrProvider as Object);
			Debug.Assert(serviceOrProvider != Null, definingType?.Name ?? "service null", serviceOrProvider as Object);
			if(!definingType.IsInstanceOfType(serviceOrProvider))
			{
				Debug.Assert(serviceProviderType is not ServiceProviderType.None and not ServiceProviderType.ServiceInitializer and not ServiceProviderType.ServiceInitializerAsync, serviceProviderType);
			}
			#endif

			var key = new LocalServiceAdder.Key(definingType, serviceProviderType);
			if(!localServiceAdders.TryGetValue(key, out var adder))
			{
				adder = new(definingType, serviceProviderType);
				localServiceAdders.Add(key, adder);
			}

			adder.AddFor(serviceOrProvider, clients, registerer);
		}

		/// <summary>
		/// Sets the <see cref="Service{T}.Instance">service instance</see> of the provided
		/// <paramref name="definingType">type</paramref> that is shared across clients
		/// to the given value.
		/// </summary>
		/// <param name="serviceOrProvider"> The service instance to remove. </param>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <param name="clients"> The availability of the service being removed.
		/// </param>
		/// <param name="registerer">
		/// Component that registered the service. This can also be the service itself, if it is a component.
		/// </param>
		[Obsolete("Use RemoveFrom(Clients, Type, object, Component) instead.")]
		public static void RemoveFrom([DisallowNull] object serviceOrProvider, [DisallowNull] Type definingType, Clients clients, [DisallowNull] Component registerer)
		{
			#if DEV_MODE
			Debug.Assert(definingType is not null, serviceOrProvider?.GetType().Name ?? "defining type null", serviceOrProvider as Object);
			Debug.Assert(serviceOrProvider is not null, definingType?.Name ?? "serviceOrProvider null", serviceOrProvider as Object);
			#endif

			if(definingType.IsInstanceOfType(serviceOrProvider))
			{
				RemoveFrom(clients, definingType, serviceOrProvider, ServiceProviderType.None, registerer);
				return;
			}

			if(TryExtractServiceOrProvider(serviceOrProvider, definingType, registerer, out var serviceProviderOrProvidedService, out var serviceProviderType))
			{
				RemoveFrom(clients, definingType, serviceProviderOrProvidedService, serviceProviderType, registerer);
				return;
			}

			#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
			if(!CanPotentiallyProvideServiceOfType(serviceOrProvider, definingType))
			{
				LogInvalidServiceDefinitionError(serviceOrProvider?.GetType(), definingType, registerer);
			}
			#endif
		}

		/// <summary>
		/// Sets the <see cref="Service{T}.Instance">service instance</see> of the provided
		/// <paramref name="definingType">type</paramref> that is shared across clients
		/// to the given value.
		/// </summary>
		/// <param name="serviceOrProvider"> The service instance to remove. </param>
		/// <param name="definingType">
		/// The defining type of the service; the class or interface type that uniquely defines
		/// the service and can be used to retrieve an instance of it.
		/// <para>
		/// This must be an interface that the service implement, a base type that the service derives from,
		/// or the exact type of the service.
		/// </para>
		/// </param>
		/// <param name="clients"> The availability of the service being removed.
		/// </param>
		/// <param name="registerer">
		/// Component that registered the service. This can also be the service itself, if it is a component.
		/// </param>
		public static void RemoveFrom(Clients clients, [DisallowNull] Type definingType, [DisallowNull] object serviceOrProvider, [DisallowNull] Component registerer)
		{
			#if DEV_MODE && UNITY_ASSERTIONS
			Debug.Assert(definingType is not null, serviceOrProvider?.GetType().Name ?? "defining type null", serviceOrProvider as Object);
			Debug.Assert(serviceOrProvider is not null, definingType?.Name ?? "serviceOrProvider null", serviceOrProvider as Object);
			#endif

			if(definingType.IsInstanceOfType(serviceOrProvider))
			{
				RemoveFrom(clients, definingType, serviceOrProvider, ServiceProviderType.None, registerer);
				return;
			}

			if(TryExtractServiceOrProvider(serviceOrProvider, definingType, registerer, out var serviceProviderOrProvidedService, out var serviceProviderType))
			{
				RemoveFrom(clients, definingType, serviceProviderOrProvidedService, serviceProviderType, registerer);
				return;
			}

			#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
			if(!CanPotentiallyProvideServiceOfType(serviceOrProvider, definingType))
			{
				LogInvalidServiceDefinitionError(serviceOrProvider?.GetType(), definingType, registerer);
			}
			#endif
		}

		internal static void RemoveFrom(Clients clients, [DisallowNull] Type definingType, [DisallowNull] object serviceOrProvider, ServiceProviderType serviceProviderType, [DisallowNull] Component registerer)
		{
			#if DEV_MODE && UNITY_ASSERTIONS
			Debug.Assert(definingType is not null, serviceOrProvider?.GetType().Name ?? "defining type null", serviceOrProvider as Object);
			Debug.Assert(serviceOrProvider is not null, definingType?.Name ?? "service null", serviceOrProvider as Object);
			#endif

			var key = new LocalServiceRemover.Key(definingType, serviceProviderType);
			if(!localServiceRemovers.TryGetValue(key, out var remover))
			{
				remover = new(definingType, serviceProviderType);
				localServiceRemovers.Add(key, remover);
			}

			remover.RemoveFrom(serviceOrProvider, clients, registerer);
		}

		/// <summary>
		/// Gets a value indicating whether or not <typeparamref name="T"/> is the defining type of a service.
		/// </summary>
		/// <typeparam name="T"> Type to test. </typeparam>
		/// <returns>
		/// <see langword="true"/> if <typeparamref name="T"/> is the defining type of a service;
		/// otherwise, <see langword="false"/>.
		/// </returns>
		public static bool IsServiceDefiningType<T>()
		{
			#if UNITY_EDITOR && !INIT_ARGS_DISABLE_SERVICE_INJECTION
			return (!typeof(T).IsValueType && Service<T>.Instance != Null)
					|| LocalService<T>.ExistsForAllClients()
					|| ServiceAttributeUtility.ContainsDefiningType(typeof(T))
					|| (!ServicesAreReady && EditorServiceAttributeUtility.definingTypes.ContainsKey(typeof(T)));
			#else
			return (!typeof(T).IsValueType && Service<T>.Instance is not null) || LocalService<T>.ExistsForAllClients();
			#endif
		}

		/// <summary>
		/// Gets a value indicating whether the provided <paramref name="type"/> is the defining type of a service.
		/// <para>
		/// By default, the defining type of a class that has the <see cref="ServiceAttribute"/> is the type of the class itself,
		/// however it is possible provide a different defining type, which can be any type as long as it is assignable from the
		/// type of the class with the attribute.
		/// </para>
		/// </summary>
		/// <param name="type"> Type to test. </param>
		/// <returns> <see langword="true"/> if type is the defining type of a service; otherwise, <see langword="false"/>. </returns>
		public static bool IsServiceDefiningType([DisallowNull] Type type)
		{
			#if DEV_MODE && DEBUG && !INIT_ARGS_DISABLE_PROFILING
			using var x = isServiceDefiningTypeMarker.Auto();
			#endif

			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(type is null)
			{
				throw new ArgumentNullException(nameof(type));
			}
			#endif

			#if UNITY_EDITOR
			foreach(var activeInstance in Service.ActiveInstancesEditorOnly)
			{
				if(activeInstance.definingType == type)
				{
					return true;
				}
			}
			#endif
			
			return ServiceAttributeUtility.ContainsDefiningType(type)
				|| ServiceInjector.services.ContainsKey(type)
				|| ServiceInjector.TryGetUninitializedServiceInfo(type, out _);
		}

		/// <summary>
		/// A method that can be referenced with particular service types, to ensure that
		/// instance of said service can be registered using reflection on ahead-of-time compiled
		/// platforms without errors occurring.
		/// <para>
		/// Note that this method never needs to be actually called; simply referencing it in your code is enough.
		/// </para>
		/// <para>
		/// For more information see <see href="https://docs.unity3d.com/Manual/ScriptingRestrictions.html"/>.
		/// </para>
		/// </summary>
		/// <typeparam name="TService"> The defining type of a service that should be supported on AOT platforms. </typeparam>
		#if !ENABLE_BURST_AOT && !ENABLE_IL2CPP
		[System.Diagnostics.Conditional("FALSE")]
		#endif
		[UnityEngine.Scripting.Preserve]
		public static void EnsureAOTPlatformSupportForService<TService>()
		{
			#if (ENABLE_BURST_AOT || ENABLE_IL2CPP) && !INIT_ARGS_DISABLE_AUTOMATIC_AOT_SUPPORT
			if(Application.isEditor || !Application.isEditor)
			{
				return;
			}

			// Closed generic type references — required so that IL2CPP / Burst-AOT
			// generate the code for the closed types that are instantiated at
			// runtime through Type.MakeGenericType.
			_ = Service<TService>.Instance;
			_ = new ServiceProvider<TService>(default(IValueProvider)).TryGetFor(null, out _);
			_ = LocalService<TService>.Instances;
			_ = default(IValueProvider<TService>);
			_ = default(IValueProviderAsync<TService>);

			// Closed generic method references — required so that IL2CPP / Burst-AOT
			// generate the code for the generic methods that are closed at runtime
			// through MethodInfo.MakeGenericMethod (used by GlobalServiceGetter,
			// GlobalServiceSetter, GlobalServiceSilentSetter, LocalServiceAdder,
			// LocalServiceRemover, ServiceUtility.Unset, ServiceUtility.Dispose etc.).
			Service.Set<TService>(default);
			Service.SetSilently<TService>(default);
			Service.SetInstance<TService>(default);
			_ = Service.TryGet<TService>(out _);
			_ = Service.TryGetFor<TService>(default(object), out _);
			_ = Service.TryGetFor<TService>(default(Component), out _);
			_ = Service.TryGetFor<TService>(default(GameObject), out _);
			_ = Service.Exists<TService>();
			_ = Service.ExistsFor<TService>(default(object));
			_ = Service.ExistsFor<TService>(default(Component));
			_ = Service.ExistsFor<TService>(default(GameObject));
			_ = Service.Get<TService>();
			_ = Service.GetFor<TService>(default(Component));
			_ = Service.GetFor<TService>(default(GameObject));
			_ = Service.GetAll<TService>();
			_ = Service.GetAllFor<TService>(default(Component));
			_ = Service.Unset<TService>();
			_ = Service.Unset<TService>(default);
			_ = Service.Dispose<TService>();
			ServiceChanged<TService>.listeners += (_, _, _) => { };

			// All 7 AddFor<TService> overloads.
			Service.AddFor(Clients.Everywhere, new GameObject().GetComponent<TService>(), new GameObject().GetComponent<Transform>());
			Service.AddFor(Clients.Everywhere, default(IValueProvider<TService>), default(Component));
			Service.AddFor(Clients.Everywhere, default(IValueProviderAsync<TService>), default(Component));
			Service.AddFor<TService>(Clients.Everywhere, default(IValueProvider), default(Component));
			Service.AddFor<TService>(Clients.Everywhere, default(IValueProviderAsync), default(Component));
			Service.AddFor<TService>(Clients.Everywhere, default(IValueByTypeProvider), default(Component));
			Service.AddFor<TService>(Clients.Everywhere, default(IValueByTypeProviderAsync), default(Component));

			// All 7 RemoveFrom<TService> overloads that take a service/provider.
			Service.RemoveFrom(Clients.Everywhere, new GameObject().GetComponent<TService>(), new GameObject().GetComponent<Transform>());
			Service.RemoveFrom(Clients.Everywhere, default(IValueProvider<TService>), default(Component));
			Service.RemoveFrom(Clients.Everywhere, default(IValueProviderAsync<TService>), default(Component));
			Service.RemoveFrom<TService>(Clients.Everywhere, default(IValueProvider), default(Component));
			Service.RemoveFrom<TService>(Clients.Everywhere, default(IValueProviderAsync), default(Component));
			Service.RemoveFrom<TService>(Clients.Everywhere, default(IValueByTypeProvider), default(Component));
			Service.RemoveFrom<TService>(Clients.Everywhere, default(IValueByTypeProviderAsync), default(Component));
			Service.RemoveFrom<TService>(Clients.Everywhere, default(Component));

			Service.TryGetClients<TService>(default, out _);

			// Closed generic delegate types constructed at runtime via Type.MakeGenericType
			// and used with Delegate.CreateDelegate.
			_ = (SetInstanceHandler<TService>)null;
			_ = (GlobalServiceGetter.TryGetHandler<TService>)null;
			LocalServiceAdder.EnsureAOTPlatformSupport<TService>();
			LocalServiceRemover.EnsureAOTPlatformSupport<TService>();
			#endif
		}
		
		internal static void RemoveServiceProvidedBy(ServiceTag serviceProvider)
		{
			#if UNITY_EDITOR
			foreach(var serviceInfo in Service.ActiveInstancesEditorOnly.ToArray())
			{
				if(ReferenceEquals(serviceInfo.Registerer, serviceProvider))
				{
					RemoveFrom(serviceProvider.ToClients, serviceInfo.definingType, serviceInfo.ServiceOrProvider, serviceProvider);
				}
			}
			#else
			if(serviceProvider.DefiningType is not { } definingType)
			{
				return;
			}

			if(!localServicesFromProviderRemovers.TryGetValue(definingType, out var remover))
			{
				remover = new(definingType);
				localServicesFromProviderRemovers.Add(definingType, remover);
			}

			remover.RemoveFrom(serviceProvider.ToClients, serviceProvider);
			#endif
		}

		internal static void RemoveAllServicesProvidedBy(Services serviceProvider)
		{
			#if UNITY_EDITOR
			foreach(var serviceInfo in Service.ActiveInstancesEditorOnly.ToArray())
			{
				if(ReferenceEquals(serviceInfo.Registerer, serviceProvider))
				{
					RemoveFrom(serviceProvider.toClients, serviceInfo.definingType, serviceInfo.ServiceOrProvider, serviceProvider);
				}
			}
			#else
			foreach(var providedService in serviceProvider.providesServices)
			{
				if(providedService.definingType.Value is not { } definingType)
				{
					continue;
				}

				if(!localServicesFromProviderRemovers.TryGetValue(definingType, out var remover))
				{
					remover = new(definingType);
					localServicesFromProviderRemovers.Add(definingType, remover);
				}

				remover.RemoveFrom(serviceProvider.toClients, serviceProvider);
			}
			#endif
		}

		private static bool TryExtractServiceOrProvider(object serviceProvider, Type definingType, Component registerer, out object result, out ServiceProviderType serviceProviderType)
		{
			if(serviceProvider is IInitializer initializer)
			{
				#if UNITY_EDITOR
				if(!Application.isPlaying)
				{
					result = initializer.Target;

					#if DEV_MODE && DEBUG_ENABLED
					if(result is null)
					{
						Debug.Log("Can't register {TypeUtility.ToString(service.GetType())} as {TypeUtility.ToString(definingType)}, but won't log an error, because it is an initializer, and this is edit mode.");
						serviceProviderType = ServiceProviderType.Initializer;
						return false;
					}
					#endif

					serviceProviderType = ServiceProviderType.Initializer;
					return true;
				}
				#endif

				var initialized = initializer.InitTarget();
				if(!definingType.IsInstanceOfType(initialized))
				{
					result = null;
					serviceProviderType = ServiceProviderType.None;
					return false;
				}

				result = initialized;
				serviceProviderType = ServiceProviderType.None;
				return true;
			}

			if(serviceProvider is IWrapper wrapper)
			{
				#if UNITY_EDITOR
				if(!Application.isPlaying)
				{
					result = wrapper.WrappedObject;

					if(result is null)
					{
						#if DEV_MODE // && DEBUG_ENABLED
						Debug.Log($"Can't register wrapper {TypeUtility.ToString(wrapper.GetType())} as {TypeUtility.ToString(definingType)} because WrappedObject is null, but won't log an error, because this is Edit Mode, and wrapped might become available at runtime.");
						#endif
						serviceProviderType = ServiceProviderType.Wrapper;
						return false;
					}

					serviceProviderType = ServiceProviderType.None;
					if(!definingType.IsInstanceOfType(result))
					{
						result = null;
						serviceProviderType = ServiceProviderType.None;
						return false;
					}

					serviceProviderType = ServiceProviderType.None;
					return true;
				}
				#endif

				if(wrapper is Object unityObject
					&& InitializerUtility.TryGetInitializer(unityObject, out initializer)
					&& initializer.InitTarget() is { } initialized)
				{
					result = initialized;
					serviceProviderType = ServiceProviderType.None;
					return true;
				}

				if(wrapper.WrappedObject is { } wrappedObject)
				{
					result = wrappedObject;
					serviceProviderType = ServiceProviderType.None;
					return true;
				}

				result = null;
				serviceProviderType = ServiceProviderType.None;
				return false;
			}

			if(serviceProvider is IValueProvider)
			{
				if(typeof(IValueProvider<>).MakeGenericType(definingType) is { } valueProviderTType
					&& valueProviderTType.IsInstanceOfType(serviceProvider))
				{
					result = serviceProvider;
					serviceProviderType = ServiceProviderType.IValueProviderT;
					return true;
				}

				serviceProviderType = ServiceProviderType.IValueProvider;
			}
			else
			{
				serviceProviderType = ServiceProviderType.None;
			}

			if(serviceProvider is IValueProviderAsync)
			{
				if(typeof(IValueProviderAsync<>).MakeGenericType(definingType) is { } valueProviderAsyncTType
				&& valueProviderAsyncTType.IsInstanceOfType(serviceProvider))
				{
					result = serviceProvider;
					serviceProviderType = ServiceProviderType.IValueProviderAsyncT;
					return true;
				}

				if(serviceProviderType == ServiceProviderType.None)
				{
					serviceProviderType = ServiceProviderType.IValueProviderAsync;
				}
			}

			if(serviceProvider is IValueByTypeProvider)
			{
				result = serviceProvider;
				serviceProviderType = ServiceProviderType.IValueByTypeProvider;
				return true;
			}

			if(serviceProvider is IValueByTypeProviderAsync)
			{
				result = serviceProvider;
				serviceProviderType = ServiceProviderType.IValueByTypeProviderAsync;
				return true;
			}

			if(serviceProviderType != ServiceProviderType.None)
			{
				result = serviceProvider;
				return true;
			}

			result = null;
			return false;
		}
		
		private static void LogInvalidServiceDefinitionError(Type concreteType, Type definingType, Component container)
		{
			#if UNITY_EDITOR
			// Don't log warnings if the container is a selected asset, as that probably means it's still being actively configured.
			if(Array.IndexOf(UnityEditor.Selection.gameObjects, container.gameObject) != -1 && container.gameObject.IsAsset(true))
			{
				return;
			}
			#endif

			if(definingType.IsInterface)
			{
				Debug.LogWarning($"Invalid Service Definition: {TypeUtility.ToString(concreteType)} has been configured as a service with the defining type {TypeUtility.ToString(definingType)}, but {TypeUtility.ToString(concreteType)} does not implement {TypeUtility.ToString(definingType)}.");
				return;
			}

			Debug.LogWarning($"Invalid Service Definition: {TypeUtility.ToString(concreteType)} has been configured as a service with the defining type {TypeUtility.ToString(definingType)}, but {TypeUtility.ToString(concreteType)} does not derive from {TypeUtility.ToString(definingType)}.");
		}
		
		#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
		/// <summary>
		/// Gets a value indicating whether the object can potentially provide a service of the specified type, based on the value provider interfaces that it implements.
		/// </summary>
		/// <param name="potentialServiceProvider"> The object to check. </param>
		/// <param name="definingType"> The defining type of the service it would need to provide. </param>
		/// <returns> <see langword="true"/> if the object can potentially provide a service with the specified defining type; <see langword="false"/> if it is impossible. </returns>
		private static bool CanPotentiallyProvideServiceOfType([AllowNull] object potentialServiceProvider, [DisallowNull] Type definingType)
		{
			#if DEV_MODE && UNITY_ASSERTIONS
			Debug.Assert(potentialServiceProvider is not Type);
			Debug.Assert(potentialServiceProvider is not System.Threading.Tasks.Task);
			Debug.Assert(potentialServiceProvider is not Awaitable<object>);
			#endif

			Type[] interfaces = null;
			if(potentialServiceProvider is IValueProvider)
			{
				interfaces = potentialServiceProvider.GetType().GetInterfaces();
				foreach(var interfaceType in interfaces)
				{
					if(interfaceType.IsGenericType && interfaceType.GetGenericTypeDefinition() == typeof(IValueProvider<>)
					                               && interfaceType.GetGenericArguments()[0].IsAssignableFrom(definingType))
					{
						return true;
					}
				}
			}

			if(potentialServiceProvider is IValueProviderAsync)
			{
				interfaces ??= potentialServiceProvider.GetType().GetInterfaces();
				foreach(var interfaceType in interfaces)
				{
					if(interfaceType.IsGenericType
						&& interfaceType.GetGenericTypeDefinition() == typeof(IValueProviderAsync<>)
						&& interfaceType.GetGenericArguments()[0].IsAssignableFrom(definingType))
					{
						return true;
					}
				}
			}

			if(potentialServiceProvider is IValueByTypeProvider valueByTypeProvider)
			{
				return valueByTypeProvider.IsValueTypeSupported(definingType);
			}

			if(potentialServiceProvider is IValueByTypeProviderAsync valueByTypeProviderAsync)
			{
				return valueByTypeProviderAsync.IsValueTypeSupported(definingType);
			}
			
			if(potentialServiceProvider is IWrapper)
			{
				interfaces = potentialServiceProvider.GetType().GetInterfaces();
				foreach(var interfaceType in interfaces)
				{
					if(interfaceType.IsGenericType && interfaceType.GetGenericTypeDefinition() == typeof(IWrapper<>)
					                               && interfaceType.GetGenericArguments()[0].IsAssignableFrom(definingType))
					{
						return true;
					}
				}
			}
			
			if(potentialServiceProvider is IInitializer)
			{
				interfaces = potentialServiceProvider.GetType().GetInterfaces();
				foreach(var interfaceType in interfaces)
				{
					if(interfaceType.IsGenericType && interfaceType.GetGenericTypeDefinition() == typeof(IInitializer<>)
					                               && interfaceType.GetGenericArguments()[0].IsAssignableFrom(definingType))
					{
						return true;
					}
				}
			}

			return false;
		}
		#endif

		#if DEV_MODE && DEBUG && !INIT_ARGS_DISABLE_PROFILING
		private static readonly ProfilerMarker tryGetForMarker = new(ProfilerCategory.Gui, "ServiceUtility.TryGetFor");
		private static readonly ProfilerMarker isServiceDefiningTypeMarker = new(ProfilerCategory.Gui, "ServiceUtility.IsServiceDefiningType");
		#endif

		#if DEBUG || UNITY_INCLUDE_TESTS || INIT_ARGS_ENABLE_FALLBACK_SERVICE_PROVIDER
		internal static IValueByTypeProvider fallbackServiceProvider;
		#endif

		#if UNITY_EDITOR
		private const string TestModeEditorPrefsKey = "InitArgs.TestMode";

		/// <summary>
		/// <see langword="true"/> if services have been restricted to a <see cref="serviceWhitelist">whitelist</see>
		/// using <see cref="PrepareEnterTestMode"/>; otherwise, <see langword="false"/>.
		/// <para>
		/// While this is <see langword="true"/>, <see cref="ServiceInjector"/> will not create instances of any
		/// services that are not on the whitelist - neither eagerly during initialization, nor lazily on demand -
		/// and <see cref="Service.Exists{TService}"/> will return <see langword="false"/> for them.
		/// </para>
		/// <para>
		/// This is backed by <see cref="UnityEditor.EditorPrefs"/>, so that the state survives the assembly reloads
		/// that occur when entering and exiting Play Mode in the middle of a test.
		/// </para>
		/// </summary>
		internal static bool TestMode => UnityEditor.SessionState.GetBool(TestModeEditorPrefsKey, false); 

		/// <summary>
		/// The types that are allowed to be created while <see cref="TestMode"/> is <see langword="true"/>.
		/// <para>
		/// Rebuilt from <see cref="UnityEditor.EditorPrefs"/> on demand, if it has not been cached yet during
		/// the current assembly load.
		/// </para>
		/// </summary>
		[MaybeNull]
		private static Predicate<Type> serviceFilter;

		/// <summary>
		/// Determines whether an instance of the service described by <paramref name="serviceInfo"/> is allowed
		/// to be created.
		/// <para>
		/// This is always <see langword="true"/>, unless <see cref="TestMode"/> has been enabled, in which case
		/// only services on the <see cref="serviceWhitelist"/> are allowed.
		/// </para>
		/// </summary>
		internal static bool CanCreateEagerlyInTestMode(ServiceInfo serviceInfo) => CanCreateEagerlyInTestMode(serviceInfo, serviceFilter);

		private static bool CanCreateEagerlyInTestMode(ServiceInfo serviceInfo, Predicate<Type> predicate)
		{
			if(predicate is null)
			{
				return false;
			}

			return (serviceInfo.classWithAttribute is { } classWithAttribute && predicate(classWithAttribute))
			|| (serviceInfo.concreteType is { } concreteType && predicate(concreteType))
			|| Array.Exists(serviceInfo.definingTypes, predicate);
		}

		/// <summary>
		/// Prepares the editor for entering Play Mode in test mode.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Disables eager initialization of all global services, except for those that are explicitly enabled via
		/// <see cref="SetTestModeServices(Predicate{Type})"/> or <see cref="SetTestModeServices(System.Collections.Generic.IEnumerable{System.Type})"/>
		/// </para>
		/// <para>
		/// This should be called before entering Play Mode - for example via IPrebuildSetup.Setup or inside Edit Mode tests before using UnityEngine.TestTools.EnterPlayMode.
		/// </para>
		/// <para>
		/// Test mode will remain active until <see cref="DisableTestMode"/> is called, or the editor is restarted.
		/// </para>
		/// <para>
		/// This method only exists in the editor, and has no effect in builds.
		/// </para>
		/// </remarks>
		public static void PrepareEnterTestMode()
		{
			Debug.Assert(!Application.isPlaying, "ServiceUtility.PrepareEnterTestMode should be called before before entering Play Mode - for example via IPrebuildSetup.Setup in a Unity Test Framework test.");

			#if DEV_MODE && DEBUG_TEST_MODE
			Debug.Log($"ServiceUtility.{nameof(PrepareEnterTestMode)} with isPlaying:{Application.isPlaying}");
			#endif

			UnityEditor.SessionState.SetBool(TestModeEditorPrefsKey, true);
		}

		/// <summary>
		/// Specifies all the global services that are allowed to be eagerly created in <see cref="PrepareEnterTestMode">test mode</see>.
		/// </summary>
		/// <param name="serviceFilter">
		/// Delegate that returns true for the types of services that are allowed to be eagerly created during the test, and false for all other types.
		/// </param>
		/// <remarks>
		/// <para>
		/// All global services registered with the <see cref="ServiceAttribute"/> that pass the filter and have LazyInit set to false will be created immediately.
		/// </para>
		/// <para>
		/// All previously created global services that do not pass the filter will be disposed of.
		/// </para>
		/// </remarks>
		public static void SetTestModeServices([MaybeNull] Predicate<Type> serviceFilter)
		{
			#if DEV_MODE && DEBUG_TEST_MODE
			Debug.Log($"ServiceUtility.{nameof(SetTestModeServices)}({serviceFilter?.Method.Name ?? "null"})");
			#endif

			var serviceDefinitions = ServiceAttributeUtility.concreteTypes.Values
				.Concat(ServiceAttributeUtility.definingTypes.Values.Where(d => d.concreteType is null));

			if(ServiceUtility.serviceFilter is not null && ServicesAreReady)
			{
				if(serviceFilter is not null)
				{
					foreach(var service in serviceDefinitions.Where(serviceInfo => !serviceInfo.LazyInit && !CanCreateEagerlyInTestMode(serviceInfo, serviceFilter)))
					{
						ServiceInjector.RemoveService(service.definingTypes[0], out _);
					}
				}
				else
				{
					foreach(var service in serviceDefinitions.Where(serviceInfo => !serviceInfo.LazyInit))
					{
						ServiceInjector.RemoveService(service.definingTypes[0], out _);
					}
				}
			}

			ServiceUtility.serviceFilter = serviceFilter;

			if(ServicesAreReady && serviceFilter is not null)
			{
				ServiceInjector.InitializeServices(serviceDefinitions.Where(CanCreateEagerlyInTestMode).ToList(), new(), new());
			}
		}

		/// <summary>
		/// Specifies all the global services that are allowed to be eagerly created in <see cref="PrepareEnterTestMode">test mode</see>.
		/// </summary>
		/// <param name="enabledServiceTypes"> List of types of services that are allowed to be eagerly created during the test. </param>
		/// <remarks>
		/// <para>
		/// All global services registered with the <see cref="ServiceAttribute"/> that are found in the list and have LazyInit set to false will be created immediately.
		/// </para>
		/// <para>
		/// All previously created global services that are not found in the list will be disposed of.
		/// </para>
		/// <para>
		/// This method only exists in the editor.
		/// </para>
		/// </remarks>
		public static void SetTestModeServices(IEnumerable<Type> enabledServiceTypes)
		{
			#if DEV_MODE && DEBUG_TEST_MODE
			Debug.Log($"ServiceUtility.{nameof(SetTestModeServices)}({string.Join(", ", enabledServiceTypes.Select(t => t.Name))})");
			#endif

			var hashSet = new HashSet<Type>(enabledServiceTypes);
			if(hashSet.Count is 0)
			{
				SetTestModeServices(default(Predicate<Type>));
			}
			else
			{
				SetTestModeServices(ServiceFilterByType.Create(hashSet));
			}
		}

		/// <summary>
		/// Disables test mode, allowing all global services to be eagerly created again when Play Mode is entered the next time.
		/// </summary>
		/// <remarks> This method only exists in the editor. </remarks>
		public static void DisableTestMode()
		{
			#if DEV_MODE && DEBUG_TEST_MODE
			Debug.Log($"ServiceUtility.{nameof(DisableTestMode)}()");
			#endif

			serviceFilter = null;
			UnityEditor.SessionState.EraseBool(TestModeEditorPrefsKey);
		}

		private sealed class ServiceFilterByType
		{
			private readonly HashSet<Type> allowedTypes;
			private ServiceFilterByType(HashSet<Type> allowedTypes) => this.allowedTypes = allowedTypes;

			public static Predicate<Type> Create(HashSet<Type> allowedTypes)
			{
				var filter = new ServiceFilterByType(allowedTypes);
				return filter.IsServiceAllowed;
			}

			private bool IsServiceAllowed(Type serviceType) => allowedTypes.Contains(serviceType);
		}
		#endif
	}
}