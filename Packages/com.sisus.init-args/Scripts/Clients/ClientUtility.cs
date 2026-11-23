using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Sisus.Init.Internal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sisus.Init
{
	/// <summary>
	/// Utility class that can be used to create instances of objects
	/// which depend on zero or more <see cref="Service">services</see>.
	/// </summary>
	/// <remarks>
	/// If a client class has constructor parameters or implements an <see cref="IInitializable{T}"/>
	/// interface, the dependencies can be automatically resolved from registered services.
	/// </remarks>
	public static class ClientUtility
	{
		/// <summary>
		/// Used for detecting cyclic dependencies.
		/// </summary>
		private static readonly HashSet<Type> initialized = new();

		/// <summary>
		/// Creates a new instance of type <paramref name="concreteType"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// If the type has constructor parameters or implements an <see cref="IInitializable{T}"/>
		/// interface, the dependencies can be automatically resolved from registered services.
		/// </para>
		/// <para>
		/// Unlike <see cref="Create"/>, this method supports waiting for asynchronously initialized
		/// services the created object depends on to be initialized. 
		/// </para>
		/// </remarks>
		/// <param name="concreteType"> The concrete type of the object to create. </param>
		/// <param name="context">
		/// (Optional) Component that determines which local services will be accessible to the instantiated object,
		/// as well as its lifetime if <paramref name="executeLifetimeEvents"/> is <see langword="true"/>.
		/// </param>
		/// <param name="executeLifetimeEvents">
		/// Specifies whether to execute the following lifetime event methods on the client:
		/// <list type="bullet">
		/// <item><see cref="IAwake.Awake"/> immediately.</item>
		/// <item><see cref="IOnEnable.OnEnable"/> immediately.</item>
		/// <item><see cref="IStart.Start"/> at the end of the current frame.</item>
		/// <item><see cref="IUpdate.Update"/>, <see cref="IFixedUpdate.FixedUpdate"/> and <see cref="ILateUpdate.LateUpdate"/> every tick for the duration of the component's lifetime.</item>
		/// <item><see cref="IOnDisable.OnDisable"/> when the component is destroyed (Unity doesn't provide the necessary callbacks to execute this when the component is disabled).</item>
		/// <item><see cref="IOnDestroy.OnDestroy"/> when the component is destroyed.</item>
		/// <item><see cref="IDisposable.Dispose"/> when the component is destroyed.</item>
		/// <item><see cref="IAsyncDisposable.DisposeAsync"/> when the component is destroyed, if the object does not also implement <see cref="IDisposable"/>.</item>
		/// </list>
		/// </param>
		/// <returns>
		/// An awaitable task <see cref="Awaitable"/> that can be <see langword="await">awaited</see>
		/// to get the new instance of type <paramref name="concreteType"/>.
		/// </returns>
		/// <exception cref="OperationCanceledException">
		/// Thrown if the <see cref="context"/> component is destroyed while the client
		/// object's dependencies are being resolved or the client is being initialized.
		/// </exception>
		/// <exception cref="ClientInitFailedException">
		/// Thrown if the instance could not be created, for example because no constructor with resolvable arguments was found,
		/// or because the constructor threw an exception.
		/// </exception>
		public static async
			#if UNITY_2023_1_OR_NEWER
			Awaitable<object>
			#else
			Task<object>
			#endif
			CreateAsync([DisallowNull] Type concreteType, MonoBehaviour context = null, bool executeLifetimeEvents = true)
		{
			#if UNITY_EDITOR
			if(!Application.isPlaying)
			{
				return Activator.CreateInstance(concreteType);
			}
			#endif

			var hadContext = (bool)context;

			ConstructorInfo constructor;
			object[] arguments;

			#if DEV_MODE || DEBUG
			try
			{
			#endif

			(constructor, arguments) = await ServiceInjector.GetConstructorAndArgumentsAsync(concreteType, serviceInfo: null, initialized: initialized, localServices: null, client: context);

			#if DEV_MODE || DEBUG
			}
			catch(Exception e)
			{
				initialized.Clear();
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. An exception was thrown while resolving constructor arguments.", e);
			}
			#endif

			initialized.Clear();

			#if UNITY_EDITOR
			if(!Application.isPlaying)
			{
				throw new OperationCanceledException($"Abort async initialization of client {TypeUtility.ToString(concreteType)} because no longer in Play Mode.");
			}
			#endif

			if(hadContext && !context)
			{
				throw new OperationCanceledException($"Abort async initialization of client {TypeUtility.ToString(concreteType)} because requesting object of type {TypeUtility.ToString(context.GetType())} has been destroyed.");
			}

			#if DEV_MODE || DEBUG
			if(constructor is null)
			{
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. No constructor with all arguments being resolvable from available services were found.\ncontext:{TypeUtility.ToString(context ? context.GetType() : null)}");
			}
			#endif

			object result;
			try
			{
				result = constructor.Invoke(arguments);
			}
			catch
			{
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. An exception was thrown while executing the constructor {constructor}.");
			}

			#if DEV_MODE || DEBUG
			try
			{
			#endif

			result = await ServiceInjector.InjectCrossServiceDependencies(result, serviceInfo: null, initialized, localServices: null);

			#if DEV_MODE || DEBUG
			}
			catch(Exception e)
			{
				initialized.Clear();
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. An exception was thrown while injecting services to Init method.", e, context);
			}
			#endif

			initialized.Clear();

			if(!executeLifetimeEvents)
			{
				return result;
			}

			#if UNITY_2022_2_OR_NEWER
			if(context)
			{
				Awaken(result, context.destroyCancellationToken);
				return result;
			}
			#endif

			Awaken(result
				#if UNITY_2022_2_OR_NEWER
				, Application.exitCancellationToken
				#endif
				);

			return result;
		}

		/// <summary>
		/// Creates a new instance of type <paramref name="concreteType"/>.
		/// </summary>
		/// <remarks>
		/// If the type has constructor parameters or implements an <see cref="IInitializable{T}"/>
		/// interface, the dependencies can be automatically resolved from registered services.
		/// </remarks>
		/// <param name="concreteType"> The concrete type of the object to create. </param>
		/// <param name="context">
		/// (Optional) Component that determines which local services will be accessible to the instantiated object,
		/// as well as its lifetime if <paramref name="executeLifetimeEvents"/> is <see langword="true"/>.
		/// </param>
		/// <param name="executeLifetimeEvents">
		/// Specifies whether to execute the following lifetime event methods on the client:
		/// <list type="bullet">
		/// <item><see cref="IAwake.Awake"/> immediately.</item>
		/// <item><see cref="IOnEnable.OnEnable"/> immediately.</item>
		/// <item><see cref="IStart.Start"/> at the end of the current frame.</item>
		/// <item><see cref="IUpdate.Update"/>, <see cref="IFixedUpdate.FixedUpdate"/> and <see cref="ILateUpdate.LateUpdate"/> every tick for the duration of the component's lifetime.</item>
		/// <item><see cref="IOnDisable.OnDisable"/> when the component is destroyed (Unity doesn't provide the necessary callbacks to execute this when the component is disabled).</item>
		/// <item><see cref="IOnDestroy.OnDestroy"/> when the component is destroyed.</item>
		/// <item><see cref="IDisposable.Dispose"/> when the component is destroyed.</item>
		/// <item><see cref="IAsyncDisposable.DisposeAsync"/> when the component is destroyed, if the object does not also implement <see cref="IDisposable"/>.</item>
		/// </list>
		/// </param>
		/// <returns> A new instance of type <paramref name="concreteType"/>. </returns>
		/// <exception cref="ClientInitFailedException">
		/// Thrown if the instance could not be created, for example because no constructor with resolvable arguments was found,
		/// or because the constructor threw an exception.
		/// </exception>
		[return: NotNull]
		public static object Create([DisallowNull] Type concreteType, MonoBehaviour context = null, bool executeLifetimeEvents = true)
		{
			#if UNITY_EDITOR
			if(!Application.isPlaying)
			{
				try
				{
					return Activator.CreateInstance(concreteType);
				}
				catch(Exception exception)
				{
					throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)} in Edit Mode. Does the type have a parameterless constructor?", exception, context);
				}
			}
			#endif

			ConstructorInfo constructor;
			object[] arguments;

			#if DEV_MODE || DEBUG
			try
			{
			#endif

			if(!ServiceInjector.TryGetConstructorAndArguments(concreteType, serviceInfo: null, initialized: initialized, localServices: null, client: context, out constructor, out arguments))
			{
				initialized.Clear();
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. No constructor with all arguments being resolvable from available services were found.\ncontext:{TypeUtility.ToString(context ? context.GetType() : null)}");
			}

			#if DEV_MODE || DEBUG
			}
			catch(Exception e)
			{
				initialized.Clear();
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. An exception was thrown while resolving constructor arguments.", e);
			}
			#endif

			initialized.Clear();

			object result;
			try
			{
				result = constructor.Invoke(arguments);
			}
			catch(Exception e)
			{
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. An exception was thrown while executing the constructor {constructor}.", e, context);
			}

			#if DEV_MODE || DEBUG
			try
			{
			#endif

			result = InjectCrossServiceDependenciesSync(concreteType, result);
			initialized.Clear();

			#if DEV_MODE || DEBUG
			}
			catch(Exception e)
			{
				initialized.Clear();
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. An exception was thrown while injecting services to Init method.", e, context);
			}
			#endif

			if(!executeLifetimeEvents)
			{
				return result;
			}

			#if UNITY_2022_2_OR_NEWER
			if(context)
			{
				Awaken(result, context.destroyCancellationToken);
				return result;
			}
			#endif

			Awaken(result
				#if UNITY_2022_2_OR_NEWER
				, Application.exitCancellationToken
				#endif
				);

			return result;
		}

		/// <summary>
		/// Attempts to create a new instance of type <paramref name="concreteType"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// If the type has constructor parameters or implements an <see cref="IInitializable{T}"/>
		/// interface, the dependencies can be automatically resolved from registered services.
		/// </para>
		/// <para>
		/// Unlike <see cref="Create"/>, this method does not throw exceptions if the instance cannot be created for whatever reason
		/// (for example, because some of the services it depends on are missing).
		/// </para>
		/// </remarks>
		/// <param name="concreteType"> The concrete type of the object to create. </param>
		/// <param name="result">
		/// When this method returns, contains the created instance if successful; otherwise, <see langword="null"/>.
		/// </param>
		/// <param name="context">
		/// (Optional) Component that determines which local services will be accessible to the instantiated object,
		/// as well as its lifetime if <paramref name="executeLifetimeEvents"/> is <see langword="true"/>.
		/// </param>
		/// <param name="executeLifetimeEvents">
		/// Specifies whether to execute the following lifetime event methods on the client:
		/// <list type="bullet">
		/// <item><see cref="IAwake.Awake"/> immediately.</item>
		/// <item><see cref="IOnEnable.OnEnable"/> immediately.</item>
		/// <item><see cref="IStart.Start"/> at the end of the current frame.</item>
		/// <item><see cref="IUpdate.Update"/>, <see cref="IFixedUpdate.FixedUpdate"/> and <see cref="ILateUpdate.LateUpdate"/> every tick for the duration of the component's lifetime.</item>
		/// <item><see cref="IOnDisable.OnDisable"/> when the component is destroyed (Unity doesn't provide the necessary callbacks to execute this when the component is disabled).</item>
		/// <item><see cref="IOnDestroy.OnDestroy"/> when the component is destroyed.</item>
		/// <item><see cref="IDisposable.Dispose"/> when the component is destroyed.</item>
		/// <item><see cref="IAsyncDisposable.DisposeAsync"/> when the component is destroyed, if the object does not also implement <see cref="IDisposable"/>.</item>
		/// </list>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if the instance was successfully created; otherwise, <see langword="false"/>.
		/// </returns>
		/// <exception cref="ClientInitFailedException">
		/// Thrown if the instance could not be created, for example because no constructor with resolvable arguments was found,
		/// or because the constructor threw an exception.
		/// </exception> 
		public static bool TryCreate([DisallowNull] Type concreteType, [NotNullWhen(true), MaybeNullWhen(false)] out object result, MonoBehaviour context = null, bool executeLifetimeEvents = true)
		{
			#if UNITY_EDITOR
			if(!Application.isPlaying)
			{
				try
				{
					result = Activator.CreateInstance(concreteType);
					return true;
				}
				catch
				{
					result = null;
					return false;
				}
			}
			#endif

			ConstructorInfo constructor;
			object[] arguments;

			#if DEV_MODE || DEBUG
			try
			{
			#endif

			if(!ServiceInjector.TryGetConstructorAndArguments(concreteType, serviceInfo: null, initialized: initialized, localServices: null, client: context, out constructor, out arguments))
			{
				initialized.Clear();
				result = null;
				return false;
			}

			initialized.Clear();

			#if DEV_MODE || DEBUG
			}
			catch(Exception e)
			{
				initialized.Clear();
				throw new ClientInitFailedException(concreteType, $"Failed to create instance of type {TypeUtility.ToString(concreteType)}. An exception was thrown while resolving constructor arguments.", e);
			}
			#endif

			try
			{
				result = constructor.Invoke(arguments);
			}
			catch
			{
				result = null;
				return false;
			}

			try
			{
				result = InjectCrossServiceDependenciesSync(concreteType, result);
				initialized.Clear();
			}
			catch
			{
				initialized.Clear();
				result = null;
				return false;
			}

			if(!executeLifetimeEvents)
			{
				return true;
			}

			#if UNITY_2022_2_OR_NEWER
			if(context)
			{
				Awaken(result, context.destroyCancellationToken);
				return true;
			}
			#endif

			Awaken(result
				#if UNITY_2022_2_OR_NEWER
				, Application.exitCancellationToken
				#endif
				);
			return true;
		}

		/// <summary>
		/// Executes initialization methods for the plain old C# object and subscribes it to
		/// receive callbacks during update events, based on the lifetime event interfaces it implements.
		/// </summary>
		/// <param name="client"> The object to awaken. </param>
		/// <remarks>
		/// <list type="bullet">
		/// <item>Executes <see cref="IAwake.Awake"/> immediately.</item>
		/// <item>Executes <see cref="IOnEnable.OnEnable"/> immediately.</item>
		/// <item>Queues <see cref="IStart.Start"/> to be executed at the end of the current frame.</item>
		/// <item>Subscribes to <see cref="IUpdate"/>, <see cref="IFixedUpdate"/> and <see cref="ILateUpdate"/> callbacks.</item>
		/// </list>
		/// </remarks>
		/// <seealso cref="Dispose"/>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void Awaken([DisallowNull] object client)
		{
			if(client is IUpdate updatable)
			{
				Updater.Subscribe(updatable);
			}

			if(client is ILateUpdate lateUpdateable)
			{
				Updater.Subscribe(lateUpdateable);
			}

			if(client is IFixedUpdate fixedUpdateable)
			{
				Updater.Subscribe(fixedUpdateable);
			}

			if(client is IAwake awake)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif

				awake.Awake();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception ex)
				{
					Debug.LogError(ex);
				}
				#endif
			}

			if(client is IOnEnable onEnable)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif

				onEnable.OnEnable();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception ex)
				{
					Debug.LogError(ex);
				}
				#endif
			}

			if(client is IStart start)
			{
				Updater.InvokeAtEndOfFrame(start.Start);
			}
		}

		/// <summary>
		/// <para>
		/// Executes initialization methods for the plain old C# object and subscribes it to
		/// receive callbacks during update events, based on the lifetime event interfaces it implements.
		/// </para>
		/// </summary>
		/// <param name="client"> The object to awaken. </param>
		/// <param name="lifetime"> The client will be <see cref="Dispose">disposed</see> when cancellation is requested via this token. </param>
		/// <remarks>
		/// <list type="bullet">
		/// <item>Executes <see cref="IAwake.Awake"/> immediately.</item>
		/// <item>Executes <see cref="IOnEnable.OnEnable"/> immediately.</item>
		/// <item>Queues <see cref="IStart.Start"/> to be executed at the end of the current frame.</item>
		/// <item>Subscribes to <see cref="IUpdate"/>, <see cref="IFixedUpdate"/> and <see cref="ILateUpdate"/> callbacks until cancellation is requested.</item>
		/// <item>Executes <see cref="IOnDisable.OnDisable"/> when cancellation is requested.</item>
		/// <item>Executes <see cref="IOnDestroy.OnDestroy"/> when cancellation is requested.</item>
		/// <item>Executes <see cref="IDisposable.Dispose"/> when cancellation is requested.</item>
		/// <item>Executes <see cref="IAsyncDisposable.DisposeAsync"/> when cancellation is requested, if the object does not implement <see cref="IDisposable"/>.</item>
		/// </list>
		/// </remarks>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void Awaken([DisallowNull] object client, CancellationToken lifetime)
		{
			Awaken(client);

			if(!lifetime.CanBeCanceled)
			{
				return;
			}

			lifetime.Register(OnDestroyed);
			void OnDestroyed() => Dispose(client);
		}

		/// <summary>
		/// Executes shutdown methods for the plain old C# object and unsubscribes it from
		/// receiving callbacks during update events, based on the lifetime event interfaces it implements.
		/// </summary>
		/// <param name="client"> The object to dispose. </param>
		/// <remarks>
		/// <list type="bullet">
		/// <item>Unsubscribes from <see cref="IUpdate"/>, <see cref="IFixedUpdate"/> and <see cref="ILateUpdate"/> callbacks.</item>
		/// <item>Executes <see cref="IOnDisable.OnDisable"/> immediately.</item>
		/// <item>Executes <see cref="IOnDestroy.OnDestroy"/> immediately.</item>
		/// <item>Executes <see cref="IDisposable.Dispose"/> immediately.</item>
		/// <item>Executes <see cref="IAsyncDisposable.DisposeAsync"/> immediately, if the object does not implement <see cref="IDisposable"/>.</item>
		/// </list>
		/// </remarks>
		/// <seealso cref="Awaken(object)"/>
		public static void Dispose([DisallowNull] object client)
		{
			#if DEBUG
			Debug.Assert(client is not Object, $"Dispose was called for object of type {TypeUtility.ToString(client.GetType())}, but it derives from UnityEngine.Object. Use Object.Destroy instead to destroy UnityEngine.Objects.");
			#endif

			if(client is IUpdate updatable)
			{
				Updater.Unsubscribe(updatable);
			}

			if(client is ILateUpdate lateUpdateable)
			{
				Updater.Unsubscribe(lateUpdateable);
			}

			if(client is IFixedUpdate fixedUpdateable)
			{
				Updater.Unsubscribe(fixedUpdateable);
			}

			if(client is IOnDisable onDisable)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif

				onDisable.OnDisable();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					Debug.LogWarning($"Exception occurred while executing OnDisable for object of type {TypeUtility.ToString(client.GetType())}: " + exception);
				}
				#endif
			}

			if(client is IOnDestroy onDestroy)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif

				onDestroy.OnDestroy();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					Debug.LogWarning($"Exception occurred while executing OnDestroy for object of type {TypeUtility.ToString(client.GetType())}: " + exception);
				}
				#endif
			}

			if(client is IDisposable disposable)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif

				disposable.Dispose();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception exception)
				{
					Debug.LogWarning($"Exception occurred while executing Dispose for object of type {TypeUtility.ToString(client.GetType())}: " + exception);
				}
				#endif
			}
			else if(client is IAsyncDisposable asyncDisposable)
			{
				asyncDisposable.DisposeAsync().AsTask().OnFailure(t =>
					Debug.LogWarning($"Exception occurred while executing DisposeAsync for object of type {TypeUtility.ToString(client.GetType())}: " + t.Exception));
			}
		}

		/// <summary>
		/// Executes shutdown methods for the plain old C# object and unsubscribes it from
		/// receiving callbacks during update events, based on the lifetime event interfaces it implements.
		/// </summary>
		/// <param name="client"> The object to dispose. </param>
		/// <remarks>
		/// <list type="bullet">
		/// <item>Unsubscribes from <see cref="IUpdate"/>, <see cref="IFixedUpdate"/> and <see cref="ILateUpdate"/> callbacks.</item>
		/// <item>Executes <see cref="IOnDisable.OnDisable"/> immediately.</item>
		/// <item>Executes <see cref="IOnDestroy.OnDestroy"/> immediately.</item>
		/// <item>Executes <see cref="IAsyncDisposable.DisposeAsync"/> immediately.</item>
		/// <item>Executes <see cref="IDisposable.Dispose"/> immediately, if the object does not implement <see cref="IAsyncDisposable"/>.</item>
		/// </list>
		/// </remarks>
		/// <seealso cref="Awaken(object)"/>
		public static ValueTask DisposeAsync([DisallowNull] object client)
		{
			#if DEBUG
			Debug.Assert(client is not Object, $"DisposeAsync was called for object of type {TypeUtility.ToString(client.GetType())}, but it derives from UnityEngine.Object. Use Object.Destroy instead to destroy UnityEngine.Objects.");
			#endif

			if(client is IUpdate updatable)
			{
				Updater.Unsubscribe(updatable);
			}

			if(client is ILateUpdate lateUpdateable)
			{
				Updater.Unsubscribe(lateUpdateable);
			}

			if(client is IFixedUpdate fixedUpdateable)
			{
				Updater.Unsubscribe(fixedUpdateable);
			}

			if(client is IOnDisable onDisable)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif

				onDisable.OnDisable();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception ex)
				{
					Debug.LogWarning($"Exception occurred while executing OnDisable for client {TypeUtility.ToString(client.GetType())}: " + ex);
				}
				#endif
			}

			if(client is IOnDestroy onDestroy)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif

				onDestroy.OnDestroy();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception ex)
				{
					Debug.LogWarning($"Exception occurred while executing OnDestroy for client {TypeUtility.ToString(client.GetType())}: " + ex);
				}
				#endif
			}

			if(client is IAsyncDisposable asyncDisposable)
			{
				return asyncDisposable.DisposeAsync();
			}

			if(client is IDisposable disposable)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif

				disposable.Dispose();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception ex)
				{
					Debug.LogWarning($"Exception occurred while executing Dispose for client {TypeUtility.ToString(client.GetType())}: " + ex);
				}
				#endif
			}

			return default;
		}

		/// <summary>
		/// Injects services into <paramref name="client"/> via its <see cref="IInitializable{T}"/>
		/// interface implementations, synchronously where possible.
		/// </summary>
		/// <remarks>
		/// If all required services are already initialized, this completes synchronously and returns
		/// the (possibly unwrapped) client instance. Otherwise the work continues in the background
		/// and any exceptions are logged.
		/// </remarks>
		private static object InjectCrossServiceDependenciesSync([DisallowNull] Type concreteType, [DisallowNull] object client)
		{
			var injectTask = ServiceInjector.InjectCrossServiceDependencies(client, serviceInfo: null, initialized, localServices: null);
			if(injectTask.IsCompleted)
			{
				// Rethrows on failure.
				return injectTask.GetAwaiter().GetResult();
			}

			#if DEV_MODE
			Debug.Log($"Cross-service dependency injection for {TypeUtility.ToString(concreteType)} did not complete synchronously and will continue in the background.");
			#endif

			injectTask.OnFailure(ServiceInjector.HandleLogException);
			return client;
		}
	}
}