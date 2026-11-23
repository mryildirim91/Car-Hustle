//#define DEBUG_DEFERRED_ON_AWAKE

using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Sisus.Init.Internal;
using UnityEngine;
using static Sisus.Init.Internal.InitializerUtility;
using Debug = UnityEngine.Debug;
#if DEBUG
using Sisus.Init.EditorOnly;
#endif

namespace Sisus.Init
{
	/// <summary>
	/// Base class for all <see cref="MonoBehaviour{T}">MonoBehaviour{T...}</see> classes.
	/// <para>
	/// Extends the <see cref="MonoBehaviour"/> class with the ability to automatically
	/// try and retrieve services that the component depends on during the Awake event.  
	/// </para>
	/// <para>
	/// You usually want to derive from a generic MonoBehaviour{T...} class instead of this one.
	/// The exception is situations where you want to create an abstract base class, and allow types
	/// that derive from the base class implement any <see cref="IInitializable{T}">IInitializable{T...}</see>
	/// interface and receive any services they need.
	/// </para>
	/// </summary>
	public abstract class MonoBehaviourBase : MonoBehaviour, IInitializable
	#if DEBUG
		, IInitializableEditorOnly
	#endif
	{
		private const float FailInitAsyncAfterSeconds = 3f;

		internal InitState initState;

		#if !UNITY_2022_2_OR_NEWER
		private protected System.Threading.CancellationToken destroyCancellationToken => System.Threading.CancellationToken.None;
		#endif

		InitState IArgs.InitState { get => initState; set => initState = value; }
		bool IInitializable.HasInitializer => HasInitializer(this);
		bool IInitializable.Init(Context context) => InitInternal(context);
		
		/// <summary>
		/// A value against which any <see cref="object"/> can be compared to determine whether or not it is
		/// <see langword="null"/> or an <see cref="UnityEngine.Object"/> which has been <see cref="UnityEngine.Object.Destroy">destroyed</see>.
		/// </summary>
		/// <example>
		/// <code>
		/// private IEvent trigger;
		/// 
		///	private void OnDisable()
		///	{
		///		if(trigger != Null)
		///		{
		///			trigger.RemoveListener(this);
		///		}
		///	}
		/// </code>
		/// </example>
		[NotNull]
		protected static NullExtensions.NullComparer Null => NullExtensions.Null;

		/// <summary>
		/// A value against which any <see cref="object"/> can be compared to determine whether or not it is
		/// <see langword="null"/> or an <see cref="UnityEngine.Object"/> which is <see cref="GameObject.activeInHierarchy">inactive</see>
		/// or has been <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)">destroyed</see>.
		/// </summary>
		/// <example>
		/// <code>
		/// private ITrackable target;
		/// 
		/// private void Update()
		/// {
		/// 	if(target != NullOrInactive)
		/// 	{
		/// 		transform.LookAt(target.Position);
		/// 	}
		/// }
		/// </code>
		/// </example>
		[NotNull]
		protected static NullExtensions.NullOrInactiveComparer NullOrInactive => NullExtensions.NullOrInactive;

		/// <summary>
		/// Should <see cref="Init(Context)"/> wait for all services to become available before proceeding with initialization?
		/// </summary>
		/// <remarks>
		/// If the object has already been initialized before the Awake event, then <see cref="Init(Context)"/> will not be executed.
		/// </remarks>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private bool ShouldWaitForServices() => !InitAttributeUtility.TryGet(GetType(), out var attribute) || attribute.WaitForServices;

		/// <summary>
		/// <see cref="OnAwake"/> is called when the script instance is being loaded during the <see cref="Awake"/> event after the <see cref="InitInternal"/> function has finished.
		/// <para>
		/// <see cref="OnAwake"/> is called either when an active <see cref="GameObject"/> that contains the script is initialized when a <see cref="UnityEngine.SceneManagement.Scene">Scene</see> loads,
		/// or when a previously <see cref="GameObject.activeInHierarchy">inactive</see> <see cref="GameObject"/> is set active, or after a <see cref="GameObject"/> created with <see cref="UnityEngine.Object.Instantiate"/>
		/// is initialized.
		/// </para>
		/// <para>
		/// Unity calls <see cref="OnAwake"/> only once during the lifetime of the script instance. A script's lifetime lasts until the Scene that contains it is unloaded.
		/// If the Scene is loaded again, Unity loads the script instance again, so <see cref="OnAwake"/> will be called again.
		/// If the Scene is loaded multiple times additively, Unity loads several script instances, so <see cref="OnAwake"/> will be called several times (once on each instance).
		/// </para>
		/// <para>
		/// For active <see cref="GameObject">GameObjects</see> placed in a Scene, Unity calls <see cref="OnAwake"/> after all active <see cref="GameObject">GameObjects</see>
		/// in the Scene are initialized, so you can safely use methods such as <see cref="GameObject.FindWithTag"/> to query other <see cref="GameObject">GameObjects</see>.
		/// </para>
		/// <para>
		/// The order that Unity calls each <see cref="GameObject"/>'s Awake (and by extension <see cref="OnAwake"/>) is not deterministic.
		/// Because of this, you should not rely on one <see cref="GameObject"/>'s Awake being called before or after another
		/// (for example, you should not assume that a reference assigned by one GameObject's <see cref="OnAwake"/> will be usable in another GameObject's <see cref="Awake"/>).
		/// Instead, you should use <see cref="Awake"/>/<see cref="OnAwake"/> to set up references between scripts, and use Start, which is called after all <see cref="Awake"/>
		/// and <see cref="OnAwake"/> calls are finished, to pass any information back and forth.
		/// </para>
		/// <para>
		/// <see cref="OnAwake"/> is always called before any Start functions. This allows you to order initialization of scripts.
		/// <see cref="OnAwake"/> is called even if the script is a disabled component of an active GameObject.
		/// <see cref="OnAwake"/> can not act as a coroutine.
		/// </para>
		/// <para>
		/// Note: Use <see cref="OnAwake"/> instead of the constructor for initialization, as the serialized state of the <see cref="Component"/> is undefined at construction time.
		/// </para>
		/// </summary>
		protected virtual void OnAwake() { }

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private protected bool InitInternal(Context context)
		{
			// A client whose initialization has failed can still be initialized again, if something
			// attempts to do so; only one that has already been initialized, or is in the process of
			// being initialized, is left alone.
			if(initState is InitState.Initializing or InitState.Initialized)
			{
				#if UNITY_EDITOR
				if(!context.IsEditMode())
				#endif
				{
					return true;
				}
			}

			initState = InitState.Initializing;
			bool success = false;

			#if DEBUG || INIT_ARGS_SAFE_MODE
			try {
			#endif

			#if DEBUG
			ServiceDebuggerExceptionRecorder.BeginInitializing(this);
			#endif

			success = Init(context);

			#if DEBUG || INIT_ARGS_SAFE_MODE
			}
			catch(Exception exception)
			{
				#if UNITY_EDITOR
				if(context.IsEditMode())
				{
					initState = InitState.Uninitialized;
					throw;
				}
				#endif

				// An exception thrown by Init means that initialization has failed, unlike Init returning
				// false, which only means that all the dependencies were not available just yet.
				_ = OnInitFailed(exception);
				throw;
			}
			#if DEBUG
			finally
			{
				ServiceDebuggerExceptionRecorder.EndInitializing(this);
			}
			#endif
			#endif

			#if UNITY_EDITOR
			if(context.IsEditMode())
			{
				initState = InitState.Uninitialized;
			}
			else
			#endif
			{
				initState = success ? InitState.Initialized : InitState.Uninitialized;
			}

			return success;
		}

		/// <summary>
		/// Requests the object to try and acquire all the objects that it depends on and initialize itself.
		/// </summary>
		/// <param name="context"> The context from which a method is being called. <para>
		/// Many objects that implement <see cref="IInitializable"/> are only able to acquire their own dependencies
		/// when <see cref="Context.EditMode"/> or <see cref="Context.Reset"/> is used in Edit Mode. For performance and
		/// reliability reasons it is recommended to do these operations in Edit Mode only, and cache the results.
		/// </para>
		/// </param>
		/// <returns>
		/// <see langword="true"/> if was able to locate all dependencies and initialize itself, or has already
		/// successfully initialized itself previously; otherwise, <see langword="false"/>.
		/// </returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected abstract bool Init(Context context);

		/// <summary>
		/// Executed if synchronous initialization fails during the Awake event, and <see cref="ShouldWaitForServices"/> returns <see langword="true"/>.
		/// </summary>
		protected virtual async
			#if UNITY_2023_1_OR_NEWER
			Awaitable
			#else
			System.Threading.Tasks.Task
			#endif
			InitAsync()
		{
			// Default implementation just executes InitInternal every frame until it returns true.
			// This can be overridden in derived types that know the exact types of all the dependencies,
			// to actually only defer initialization until the very moment that they are all available.
			do
			{
				#if UNITY_2023_1_OR_NEWER
				await Awaitable.NextFrameAsync();
				#else
				var nextFrame = Time.frameCount + 1;
				do
				{
					await System.Threading.Tasks.Task.Yield();
				}
				while (Time.frameCount < nextFrame);
				#endif

				if(initState is not InitState.Uninitialized)
				{
					#if DEV_MODE && DEBUG_DEFERRED_ON_AWAKE
					Debug.Log($"{TypeUtility.ToString(GetType())} initState has changed to {initState}. Aborting InitAsync.", this);
					#endif
					return;
				}

				if(InitInternal(Context.Awake))
				{
					#if DEV_MODE && DEBUG_DEFERRED_ON_AWAKE
					Debug.Log($"{TypeUtility.ToString(GetType())} successfully initialized self asynchronously.", this);
					#endif
					return;
				}
			}
			while(true);
		}

		/// <summary>
		/// Gets the Init argument at the given index for use in <see cref="InitAsync"/>.
		/// <para>
		/// If the argument is required, waits for a service of the given type to become available.
		/// </para>
		/// <para>
		/// If the argument is optional (see <see cref="InitializerUtility.IsNullAllowed(Type, Type, int)"/>), waits only
		/// until either a service of the given type becomes available, or all asynchronously loaded global services
		/// have become ready. If no service is available by then, returns <see langword="default"/> instead of
		/// waiting indefinitely.
		/// </para>
		/// </summary>
		private protected
			#if UNITY_2023_1_OR_NEWER
			Awaitable<TArgument>
			#else
			System.Threading.Tasks.Task<TArgument>
			#endif
			GetArgumentAsync<TArgument>(int argumentIndex)
		{
			if(Service.TryGetFor(this, out TArgument result))
			{
				#if UNITY_2023_1_OR_NEWER
				return AwaitableUtility.FromResult(result);
				#else
				return System.Threading.Tasks.Task.FromResult(result);
				#endif
			}

			if(!IsNullAllowed(GetType(), typeof(TArgument), argumentIndex) || Service.Exists<TArgument>())
			{
				return Service.GetForAsync<TArgument>(this, destroyCancellationToken);
			}

			#if UNITY_2023_1_OR_NEWER
			return AwaitableUtility.FromResult(default(TArgument));
			#else
			return System.Threading.Tasks.Task.FromResult(default(TArgument));
			#endif
		}

		/// <summary>
		/// Allow Initializer to execute OnAwake once dependencies have been injected,
		/// </summary>
		internal void ExecuteOnAwake() => InvokeOnAwake();

		/// <summary>
		/// Executes <see cref="OnAwake"/>, letting the Service Debugger know which client it is that any messages
		/// that get logged by it concern.
		/// </summary>
		private void InvokeOnAwake()
		{
			#if DEBUG
			ServiceDebuggerExceptionRecorder.BeginInitializing(this);
			try
			{
			#endif

			OnAwake();

			#if DEBUG
			}
			catch(Exception exception)
			{
				// Awake is async void, so the exception gets logged later on, once this has finished.
				ServiceDebuggerExceptionRecorder.NoteThrownBy(exception, this);
				throw;
			}
			finally
			{
				ServiceDebuggerExceptionRecorder.EndInitializing(this);
			}
			#endif
		}

		protected async void Awake()
		{
			if(initState is InitState.Uninitialized)
			{
				if(!InitInternal(Context.Awake))
				{
					if(ShouldWaitForServices())
					{
						#if DEV_MODE && DEBUG_DEFERRED_ON_AWAKE
						Debug.Log($"{TypeUtility.ToString(GetType())} could not initialize itself synchronously during Awake. Executing InitAsync because ShouldWaitForServices returned true.", this);
						#endif

						// If self-initialization failed, try a second time next frame. This helps:
						// - Give services registered using [Service(LoadScene = "...")] time to become active.
						// - Avoid execution order related issues when services are registered manually in code.
						// - Removes the need for Initializers in these cases.

						#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
						try
						{
						#endif

						// Prevent OnEnable, Start, Update etc. from being executed until all dependencies have been acquired.
						enabled = false;

						#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
						}
						catch(Exception exception)
						{
							Debug.LogException(exception);
						}
						#endif

						initState = InitState.Initializing;

						#if UNITY_EDITOR || DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
						if(ShouldGuardAgainstMissingArgumentsDuringInit(this) && (!InitAttributeUtility.TryGet(GetType(), out var initAttribute) || !initAttribute.WaitForServices))
						{
							GuardAgainstMissingArgumentsDuringInitAsync();
						}
						#endif

						#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
						try
						{
						#endif

						#if DEBUG
						ServiceDebuggerExceptionRecorder.BeginInitializingAsync(this);
						#endif

						await InitAsync();

						#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
						}
						catch(Exception exception)
						{
							initState = InitState.Failed;
							if(exception is not OperationCanceledException)
							{
								Debug.LogException(exception);
							}

							return;
						}
						#if DEBUG
						finally
						{
							ServiceDebuggerExceptionRecorder.EndInitializingAsync(this);
						}
						#endif
						#endif

						initState = InitState.Initialized;

						#if DEV_MODE && DEBUG_DEFERRED_ON_AWAKE
						Debug.Log($"{GetType().Name} - successfully initialized self asynchronously! Executing OnAwake and setting enabled = true.", this);
						#endif

						InvokeOnAwake();
						enabled = true;
						return;
					}

					#if UNITY_EDITOR || DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
					if(ShouldGuardAgainstMissingArgumentsDuringInit(this))
					{
						throw OnInitFailed(new MissingInitArgumentsException(this));
					}
					#endif
				}
			}
			else if(initState is InitState.Initializing)
			{
				#if DEV_MODE && DEBUG_DEFERRED_ON_AWAKE
				Debug.Log($"{GetType().Name} - won't execute OnAwake yet because initialization is still in progress. Expecting Initializer to do it manually once it is safe to do so.", this);
				#endif
				return;
			}
			else if(initState is InitState.Failed)
			{
				// Initialization has failed - an Initializer has thrown an exception, for example - so the
				// client is missing some of its dependencies, and executing OnAwake would most likely just
				// result in more exceptions being thrown.
				#if DEV_MODE && DEBUG_DEFERRED_ON_AWAKE
				Debug.Log($"{GetType().Name} - won't execute OnAwake because initialization has failed.", this);
				#endif
				return;
			}

			InvokeOnAwake();
		}

		#if UNITY_EDITOR || DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private async void GuardAgainstMissingArgumentsDuringInitAsync()
		{
			#if UNITY_2023_1_OR_NEWER
			await Awaitable.WaitForSecondsAsync(FailInitAsyncAfterSeconds);
			#else
			var stopTime = Time.realtimeSinceStartup + FailInitAsyncAfterSeconds;
			while(Time.realtimeSinceStartup < stopTime)
			{
				await System.Threading.Tasks.Task.Yield();
			}
			#endif

			if(initState is InitState.Initializing && this)
			{
				#if DEV_MODE && DEBUG_DEFERRED_ON_AWAKE
				Debug.LogError($"{GetType().Name} failed to initialize self within {FailInitAsyncAfterSeconds} seconds.", this);
				#endif

				throw OnInitFailed(new MissingInitArgumentsException(this));
			}
		}
		#endif

		/// <summary>
		/// Checks if the <paramref name="argument"/> is <see langword="null"/> and throws an <see cref="System.ArgumentNullException"/> if it is.
		/// <para>
		/// This method call is ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="argument"> The argument to test. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ThrowIfNull<TArgument>(TArgument argument) => InvalidInitArgumentsException.ThrowIfNull(this, typeof(TArgument));

		/// <summary>
		/// Checks if the <paramref name="argument"/> is <see langword="null"/> and logs an assertion message to the console if it is.
		/// <para>
		/// This method call is ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="argument"> The argument to test. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void AssertNotNull<TArgument>(TArgument argument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(argument == Null) Debug.LogAssertion(InvalidInitArgumentsException.Null(this, typeof(TArgument)).Message, this);
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{T}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArgument(IInputManager inputManager)
		/// {
		///		ThrowIfNull(inputManager);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArgument(IInputManager inputManager)
		/// {
		///		AssertNotNull(inputManager);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="argument"> The received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArgument<TArgument>(TArgument argument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, argument, ref exception, 0);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			InvalidInitArgumentsException.ValidateNotNull(this, fifthArgument, ref exception, 4);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			InvalidInitArgumentsException.ValidateNotNull(this, fifthArgument, ref exception, 4);
			InvalidInitArgumentsException.ValidateNotNull(this, sixthArgument, ref exception, 5);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			InvalidInitArgumentsException.ValidateNotNull(this, fifthArgument, ref exception, 4);
			InvalidInitArgumentsException.ValidateNotNull(this, sixthArgument, ref exception, 5);
			InvalidInitArgumentsException.ValidateNotNull(this, seventhArgument, ref exception, 6);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			InvalidInitArgumentsException.ValidateNotNull(this, fifthArgument, ref exception, 4);
			InvalidInitArgumentsException.ValidateNotNull(this, sixthArgument, ref exception, 5);
			InvalidInitArgumentsException.ValidateNotNull(this, seventhArgument, ref exception, 6);
			InvalidInitArgumentsException.ValidateNotNull(this, eighthArgument, ref exception, 7);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}
		
		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="ninthArgument"> The ninth received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			InvalidInitArgumentsException.ValidateNotNull(this, fifthArgument, ref exception, 4);
			InvalidInitArgumentsException.ValidateNotNull(this, sixthArgument, ref exception, 5);
			InvalidInitArgumentsException.ValidateNotNull(this, seventhArgument, ref exception, 6);
			InvalidInitArgumentsException.ValidateNotNull(this, eighthArgument, ref exception, 7);
			InvalidInitArgumentsException.ValidateNotNull(this, ninthArgument, ref exception, 8);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}
		
		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="ninthArgument"> The ninth received argument to validate. </param>
		/// <param name="tenthArgument"> The tenth received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			InvalidInitArgumentsException.ValidateNotNull(this, fifthArgument, ref exception, 4);
			InvalidInitArgumentsException.ValidateNotNull(this, sixthArgument, ref exception, 5);
			InvalidInitArgumentsException.ValidateNotNull(this, seventhArgument, ref exception, 6);
			InvalidInitArgumentsException.ValidateNotNull(this, eighthArgument, ref exception, 7);
			InvalidInitArgumentsException.ValidateNotNull(this, ninthArgument, ref exception, 8);
			InvalidInitArgumentsException.ValidateNotNull(this, tenthArgument, ref exception, 9);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}
		
		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="ninthArgument"> The ninth received argument to validate. </param>
		/// <param name="tenthArgument"> The tenth received argument to validate. </param>
		/// <param name="eleventhArgument"> The eleventh received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			InvalidInitArgumentsException.ValidateNotNull(this, fifthArgument, ref exception, 4);
			InvalidInitArgumentsException.ValidateNotNull(this, sixthArgument, ref exception, 5);
			InvalidInitArgumentsException.ValidateNotNull(this, seventhArgument, ref exception, 6);
			InvalidInitArgumentsException.ValidateNotNull(this, eighthArgument, ref exception, 7);
			InvalidInitArgumentsException.ValidateNotNull(this, ninthArgument, ref exception, 8);
			InvalidInitArgumentsException.ValidateNotNull(this, tenthArgument, ref exception, 9);
			InvalidInitArgumentsException.ValidateNotNull(this, eleventhArgument, ref exception, 10);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}

		/// <summary>
		/// Method that can be overridden and used to validate the initialization arguments that were received by this object.
		/// <para>
		/// You can use the <see cref="ThrowIfNull{TArgument}"/> method to throw an <see cref="ArgumentNullException"/>
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		ThrowIfNull(inputManager);
		///		ThrowIfNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// You can use the <see cref="AssertNotNull{TArgument}"/> method to log an assertion to the Console
		/// if an argument is <see cref="Null">null</see>.
		/// <example>
		/// <code>
		/// protected override void ValidateArguments(IInputManager inputManager, Camera camera)
		/// {
		///		AssertNotNull(inputManager);
		///		AssertNotNull(camera);
		/// }
		/// </code>
		/// </example>
		/// </para>
		/// <para>
		/// Calls to this method are ignored in non-development builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="ninthArgument"> The ninth received argument to validate. </param>
		/// <param name="tenthArgument"> The tenth received argument to validate. </param>
		/// <param name="eleventhArgument"> The eleventh received argument to validate. </param>
		/// <param name="twelfthArgument"> The twelfth received argument to validate. </param>
		[Conditional("DEBUG"), Conditional("INIT_ARGS_SAFE_MODE"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		protected void ValidateArguments<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument, TTwelfthArgument twelfthArgument)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			InvalidInitArgumentsException exception = null;
			InvalidInitArgumentsException.ValidateNotNull(this, firstArgument, ref exception, 0);
			InvalidInitArgumentsException.ValidateNotNull(this, secondArgument, ref exception, 1);
			InvalidInitArgumentsException.ValidateNotNull(this, thirdArgument, ref exception, 2);
			InvalidInitArgumentsException.ValidateNotNull(this, fourthArgument, ref exception, 3);
			InvalidInitArgumentsException.ValidateNotNull(this, fifthArgument, ref exception, 4);
			InvalidInitArgumentsException.ValidateNotNull(this, sixthArgument, ref exception, 5);
			InvalidInitArgumentsException.ValidateNotNull(this, seventhArgument, ref exception, 6);
			InvalidInitArgumentsException.ValidateNotNull(this, eighthArgument, ref exception, 7);
			InvalidInitArgumentsException.ValidateNotNull(this, ninthArgument, ref exception, 8);
			InvalidInitArgumentsException.ValidateNotNull(this, tenthArgument, ref exception, 9);
			InvalidInitArgumentsException.ValidateNotNull(this, eleventhArgument, ref exception, 10);
			InvalidInitArgumentsException.ValidateNotNull(this, twelfthArgument, ref exception, 11);
			if(exception is not null)
			{
				#if UNITY_EDITOR
				if(this && !gameObject.IsAsset(resultIfSceneObjectInEditMode: false))
				#endif
				{
					initState = InitState.Failed;
				}

				throw exception;
			}
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization argument that was received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="argument"> The received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TArgument>(Context context, TArgument argument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(ShouldSelfGuardAgainstNull(this))
			{
				ValidateArgument(argument);
			}
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(ShouldSelfGuardAgainstNull(this))
			{
				ValidateArguments(firstArgument, secondArgument);
			}
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(ShouldSelfGuardAgainstNull(this))
			{
				ValidateArguments(firstArgument, secondArgument, thirdArgument);
			}
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(ShouldSelfGuardAgainstNull(this))
			{
				ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument);
			}
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(ShouldSelfGuardAgainstNull(this))
			{
				ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument);
			}
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(!ShouldSelfGuardAgainstNull(this))
			{
				return;
			}

			ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument);
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(ShouldSelfGuardAgainstNull(this))
			{
				ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument);
			}
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(!ShouldSelfGuardAgainstNull(this))
			{
				return;
			}

			ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument);
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="ninthArgument"> The ninth received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(!ShouldSelfGuardAgainstNull(this))
			{
				return;
			}

			ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument);
			#endif
		}
		
		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="ninthArgument"> The ninth received argument to validate. </param>
		/// <param name="tenthArgument"> The tenth received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(!ShouldSelfGuardAgainstNull(this))
			{
				return;
			}

			ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument);
			#endif
		}

		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="ninthArgument"> The ninth received argument to validate. </param>
		/// <param name="tenthArgument"> The tenth received argument to validate. </param>
		/// <param name="eleventhArgument"> The eleventh received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(!ShouldSelfGuardAgainstNull(this))
			{
				return;
			}

			ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument);
			#endif
		}

		/// <summary>
		/// Handles validating the initialization arguments that were received by this component, if Play Mode is active,
		/// and Null Argument Guard has been enabled for the component. 
		/// <para>
		/// Calls to this method are ignored in builds.
		/// </para>
		/// </summary>
		/// <param name="firstArgument"> The first received argument to validate. </param>
		/// <param name="secondArgument"> The second received argument to validate. </param>
		/// <param name="thirdArgument"> The third received argument to validate. </param>
		/// <param name="fourthArgument"> The fourth received argument to validate. </param>
		/// <param name="fifthArgument"> The fifth received argument to validate. </param>
		/// <param name="sixthArgument"> The sixth received argument to validate. </param>
		/// <param name="seventhArgument"> The seventh received argument to validate. </param>
		/// <param name="eighthArgument"> The eighth received argument to validate. </param>
		/// <param name="ninthArgument"> The ninth received argument to validate. </param>
		/// <param name="tenthArgument"> The tenth received argument to validate. </param>
		/// <param name="eleventhArgument"> The eleventh received argument to validate. </param>
		/// <param name="twelfthArgument"> The twelfth received argument to validate. </param>
		/// <param name="context"> Initialization phase during which the method is being called. </param>
		[Conditional("UNITY_EDITOR"), MethodImpl(MethodImplOptions.AggressiveInlining)]
		#if UNITY_EDITOR
		async
		#endif
		protected void HandleValidate<TFirstArgument, TSecondArgument, TThirdArgument, TFourthArgument, TFifthArgument, TSixthArgument, TSeventhArgument, TEighthArgument, TNinthArgument, TTenthArgument, TEleventhArgument, TTwelfthArgument>(Context context, TFirstArgument firstArgument, TSecondArgument secondArgument, TThirdArgument thirdArgument, TFourthArgument fourthArgument, TFifthArgument fifthArgument, TSixthArgument sixthArgument, TSeventhArgument seventhArgument, TEighthArgument eighthArgument, TNinthArgument ninthArgument, TTenthArgument tenthArgument, TEleventhArgument eleventhArgument, TTwelfthArgument twelfthArgument)
		{
			#if UNITY_EDITOR
			if(context.TryDetermineIsEditMode(out bool editMode))
			{
				if(editMode)
				{
					return;
				}

				if(!context.IsUnitySafeContext())
				{
					await Until.UnitySafeContext();
				}
			}
			else
			{
				await Until.UnitySafeContext();

				if(!Application.isPlaying)
				{
					return;
				}
			}

			if(!ShouldSelfGuardAgainstNull(this))
			{
				return;
			}

			ValidateArguments(firstArgument, secondArgument, thirdArgument, fourthArgument, fifthArgument, sixthArgument, seventhArgument, eighthArgument, ninthArgument, tenthArgument, eleventhArgument, twelfthArgument);
			#endif
		}
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private Exception OnInitFailed(Exception exception)
		{
			initState = InitState.Failed;
			#if DEBUG
			((IInitializableEditorOnly)this).NullGuardFailedMessage = GetClientInitFailedMessage(this, exception);
			#endif

			// A client whose initialization has failed is left in a broken, half-initialized state; disabling
			// it prevents Awake, OnEnable, Update etc. from executing against data that never got set up,
			// and makes the failure immediately visible in the Hierarchy and Inspector, instead of the object
			// silently continuing to run as if nothing had gone wrong.
			if(this
			#if UNITY_EDITOR
			&& !gameObject.IsAsset(resultIfSceneObjectInEditMode: false)
			#endif
			)
			{
				enabled = false;
			}

			return exception;
		}

		#if DEBUG
		IInitializer IInitializableEditorOnly.Initializer { get => TryGetInitializer(this, out IInitializer initializer) ? initializer : null; set { if(value != Null) value.Target = this; else if(TryGetInitializer(this, out IInitializer initializer)) initializer.Target = null; } }
		bool IInitializableEditorOnly.CanInitSelfWhenInactive => false;
		string IInitializableEditorOnly.NullGuardFailedMessage { get; set; } = "";
		InitState IInitializableEditorOnly.InitState => initState;
		#endif
	}
}