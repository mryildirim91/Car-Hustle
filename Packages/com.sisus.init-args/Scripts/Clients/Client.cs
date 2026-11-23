using System;
using System.Diagnostics.CodeAnalysis;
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
	public static class Client
	{
		/// <summary>
		/// Creates a new instance of type <typeparamref name="T"/>.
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
		/// <typeparam name="T"> The concrete type of the object to create. </typeparam> 
		/// <returns>
		/// An awaitable task <see cref="Awaitable"/> that can be <see langword="await">awaited</see>
		/// to get the new instance of type <typeparamref name="T"/>.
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
			Awaitable<T>
			#else
			Task<T>
			#endif
			CreateAsync<T>(MonoBehaviour context = null, bool executeLifetimeEvents = true)
			{
				var result = (T)await ClientUtility.CreateAsync(typeof(T), context, executeLifetimeEvents: false);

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
		/// Creates a new instance of type <typeparamref name="T"/>.
		/// </summary>
		/// <remarks>
		/// If the type has constructor parameters or implements an <see cref="IInitializable{T}"/>
		/// interface, the dependencies can be automatically resolved from registered services.
		/// </remarks>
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
		/// <typeparam name="T"> The concrete type of the object to create. </typeparam> 
		/// <returns> A new instance of type <typeparamref name="T"/>. </returns>
		/// <exception cref="ClientInitFailedException">
		/// Thrown if the instance could not be created, for example because no constructor with resolvable arguments was found,
		/// or because the constructor threw an exception.
		/// </exception>
		[return: NotNull]
		public static T Create<T>(MonoBehaviour context = null, bool executeLifetimeEvents = true)
		{
			var result = (T)ClientUtility.Create(typeof(T), context, executeLifetimeEvents: false);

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
		/// Attempts to create a new instance of type <typeparamref name="T"/>.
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
		/// <typeparam name="T"> The concrete type of the object to create. </typeparam>
		/// <returns>
		/// <see langword="true"/> if the instance was successfully created; otherwise, <see langword="false"/>.
		/// </returns>
		/// <exception cref="ClientInitFailedException">
		/// Thrown if the instance could not be created, for example because no constructor with resolvable arguments was found,
		/// or because the constructor threw an exception.
		/// </exception>
		public static bool TryCreate<T>([NotNullWhen(true), MaybeNullWhen(false)] out T result, MonoBehaviour context = null, bool executeLifetimeEvents = true)
		{
			if(!ClientUtility.TryCreate(typeof(T), out var instance, context, executeLifetimeEvents: false))
			{
				result = default;
				return false;
			}

			result = (T)instance;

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
		/// <para>
		/// Executes initialization methods for the plain old C# object and subscribes it to
		/// receive callbacks during update events, based on the lifetime event interfaces it implements.
		/// </para>
		/// </summary>
		/// <param name="client"> The object to awaken. </param>
		/// <param name="lifetime"> The client will be <see cref="Dispose{T}">disposed</see> when cancellation is requested via this token. </param>
		/// <typeparam name="TClient"> The type of the client object. </typeparam>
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
		public static void Awaken<TClient>([DisallowNull] TClient client, CancellationToken lifetime)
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
		/// Executes initialization methods for the plain old C# object and subscribes it to
		/// receive callbacks during update events, based on the lifetime event interfaces it implements.
		/// </summary>
		/// <param name="client"> The object to awaken. </param>
		/// <typeparam name="TClient"> The type of the client object. </typeparam>
		/// <remarks>
		/// <list type="bullet">
		/// <item>Executes <see cref="IAwake.Awake"/> immediately.</item>
		/// <item>Executes <see cref="IOnEnable.OnEnable"/> immediately.</item>
		/// <item>Queues <see cref="IStart.Start"/> to be executed at the end of the current frame.</item>
		/// <item>Subscribes to <see cref="IUpdate"/>, <see cref="IFixedUpdate"/> and <see cref="ILateUpdate"/> callbacks.</item>
		/// </list>
		/// </remarks>
		/// <seealso cref="Dispose{TClient}"/>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void Awaken<TClient>([DisallowNull] TClient client)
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
		/// Executes shutdown methods for the plain old C# object and unsubscribes it from
		/// receiving callbacks during update events, based on the lifetime event interfaces it implements.
		/// </summary>
		/// <param name="client"> The object to dispose. </param>
		/// <typeparam name="TClient"> The type of the client object. </typeparam>
		/// <remarks>
		/// <list type="bullet">
		/// <item>Unsubscribes from <see cref="IUpdate"/>, <see cref="IFixedUpdate"/> and <see cref="ILateUpdate"/> callbacks.</item>
		/// <item>Executes <see cref="IOnDisable.OnDisable"/> immediately.</item>
		/// <item>Executes <see cref="IOnDestroy.OnDestroy"/> immediately.</item>
		/// <item>Executes <see cref="IDisposable.Dispose"/> immediately.</item>
		/// <item>Executes <see cref="IAsyncDisposable.DisposeAsync"/> immediately if the object does not implement <see cref="IDisposable"/>.</item>
		/// </list>
		/// </remarks>
		/// <seealso cref="Awaken{TClient}"/>
		public static void Dispose<TClient>([DisallowNull] TClient client)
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
					Debug.LogWarning($"Exception occurred while executing OnDisable for client {TypeUtility.ToString(client.GetType())}: " + exception);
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
					Debug.LogWarning($"Exception occurred while executing OnDestroy for client {TypeUtility.ToString(client.GetType())}: " + exception);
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
					Debug.LogWarning($"Exception occurred while executing Dispose for client {TypeUtility.ToString(client.GetType())}: " + exception);
				}
				#endif
			}
			else if(client is IAsyncDisposable asyncDisposable)
			{
				asyncDisposable.DisposeAsync().AsTask().OnFailure(t =>
					Debug.LogWarning($"Exception occurred while executing DisposeAsync for client {TypeUtility.ToString(client.GetType())}: " + t.Exception));
			}
		}

		/// <summary>
		/// Executes shutdown methods for the plain old C# object and unsubscribes it from
		/// receiving callbacks during update events, based on the lifetime event interfaces it implements.
		/// </summary>
		/// <param name="client"> The object to dispose. </param>
		/// <typeparam name="TClient"> The type of the client object. </typeparam>
		/// <remarks>
		/// <list type="bullet">
		/// <item>Unsubscribes from <see cref="IUpdate"/>, <see cref="IFixedUpdate"/> and <see cref="ILateUpdate"/> callbacks.</item>
		/// <item>Executes <see cref="IOnDisable.OnDisable"/> immediately.</item>
		/// <item>Executes <see cref="IOnDestroy.OnDestroy"/> immediately.</item>
		/// <item>Executes <see cref="IAsyncDisposable.DisposeAsync"/> immediately.</item>
		/// <item>Executes <see cref="IDisposable.Dispose"/> immediately if the object does not implement <see cref="IAsyncDisposable"/>.</item>
		/// </list>
		/// </remarks>
		/// <seealso cref="Awaken{TClient}"/>
		public static ValueTask DisposeAsync<TClient>([DisallowNull] TClient client)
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
	}
}