#pragma warning disable CS0414

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;
using static Sisus.NullExtensions;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using Sisus.Init.EditorOnly;
using System.Collections.Generic;
#endif

namespace Sisus.Init.Internal
{
	/// <summary>
	/// A base class for a component that can specify the constructor arguments used to initialize a plain old class object
	/// of type <typeparamref name="TClient"/>, which then gets wrapped by a <see cref="Wrapper{TWrapped}"/> component.
	/// <para>
	/// The arguments can be assigned using the inspector and are serialized as part of the client's scene or prefab asset.
	/// </para>
	/// <para>
	/// The <typeparamref name="TWrapped">wrapped object</typeparamref> gets created and injected to
	/// the <typeparamref name="TWrapper">wrapper component</typeparamref> during the <see cref="Awake"/> event.
	/// </para>
	/// <para>
	/// After the arguments have been injected the initializer is removed from the <see cref="GameObject"/> that holds it.
	/// </para>
	/// </summary>
	/// <typeparam name="TWrapper"> Type of the initialized wrapper component. </typeparam>
	/// <typeparam name="TWrapped"> Type of the object wrapped by the wrapper. </typeparam>
	public abstract class WrapperInitializerBaseInternal<TWrapper, TWrapped> : Initializer, IInitializer<TWrapped>, IValueProvider<TWrapped>, IValueByTypeProvider
		#if UNITY_EDITOR
		, IInitializerEditorOnly<TWrapped>
		#endif
		where TWrapper : Wrapper<TWrapped>
	{
		[SerializeField, HideInInspector, Tooltip(InitializerUtility.TargetTooltip)]
		protected TWrapper target = default;

		private protected InitState initState = InitState.Uninitialized;

		/// <summary>
		/// The task for the first <see cref="InitTarget(TWrapper)"/> or <see cref="InitTargetAsync(TWrapper)"/>
		/// execution, if initialization has been started; otherwise, <see langword="null"/>.
		/// <para>
		/// Assigned as soon as the initialization begins, so that callers that arrive while it is still in
		/// progress - which can happen when an argument is retrieved asynchronously - wait for the same
		/// initialization, instead of starting a second one, or being served a result that is not ready yet.
		/// </para>
		/// <para>
		/// This is also why InitTargetAsync(TWrapper) always returns a <see cref="Task{TResult}"/>, and never
		/// an <see cref="Awaitable{T}"/>: an awaitable can only be awaited once, while any number of callers
		/// can await the same task.
		/// </para>
		/// </summary>
		private Task<TWrapper> initTargetTask;

		/// <summary>
		/// The wrapped object that was injected to the wrapper by <see cref="InitWrapper"/> during the ongoing initialization, if any.
		/// <para>
		/// When the wrapped object is created first, and only then are its Init arguments retrieved and injected to it
		/// (see <see cref="GetOrCreateUninitializedWrappedObject"/>), this is assigned before the initialization has completed.
		/// This makes it possible to break circular dependency chains between services by handing out the wrapped object
		/// before its Init arguments have been injected to it.
		/// </para>
		/// </summary>
		private TWrapped wrappedObjectBeingInitialized;

		[SerializeField, HideInInspector, Tooltip(InitializerUtility.NullArgumentGuardTooltip)]
		private protected NullArgumentGuard nullArgumentGuard = InitializerUtility.DefaultNullArgumentGuardFlags;

		protected virtual bool IsRemovedAfterTargetInitialized => true;
		private protected virtual bool IsAsync => false;

		/// <inheritdoc/>
		TWrapped IValueProvider<TWrapped>.Value => initTargetTask is { IsCompletedSuccessfully: true, Result: { } wrapper } ? wrapper.WrappedObject : default;

		internal override Object GetTarget() => initTargetTask is { IsCompletedSuccessfully: true, Result: { } wrapper } ? wrapper : target;

		/// <inheritdoc/>
		internal override bool TryGetTargetBeingInitialized(out object result)
		{
			// The wrapped object held by the target before InitWrapper has been called can not be used, because
			// it can be a placeholder that Unity created when deserializing the wrapper, and which is going to get
			// replaced by the object that CreateWrappedObject returns once all the Init arguments are available.
			if(initState is InitState.Initializing && wrappedObjectBeingInitialized is { } wrappedObject)
			{
				result = wrappedObject;
				return true;
			}

			result = null;
			return false;
		}

		/// <inheritdoc/>
		bool IValueByTypeProvider.TryGetFor<TValue>([AllowNull] Component client, out TValue value)
		{
			if(initTargetTask is { IsCompletedSuccessfully: true, Result: { } wrapper } && wrapper.WrappedObject is TValue result)
			{
				value = result;
				return true;
			}

			value = default;
			return false;
		}

		/// <inheritdoc/>
		bool IValueByTypeProvider.IsValueTypeSupported(Type valueType) => valueType.IsAssignableFrom(typeof(TWrapped));

		/// <inheritdoc/>
		Object IInitializer.Target
		{
			get => initTargetTask is { IsCompletedSuccessfully: true, Result: { } wrapper } ? wrapper : target;
			set => target = value as TWrapper;
		}

		/// <inheritdoc/>
		bool IInitializer.TargetIsAssignableOrConvertibleToType(Type type) => type.IsAssignableFrom(typeof(TWrapper)) || type.IsAssignableFrom(typeof(TWrapped));

		/// <inheritdoc/>
		object IInitializer.InitTarget() => InitTarget();

		/// <inheritdoc/>
		#if UNITY_2023_1_OR_NEWER
		async Awaitable<object>
		#else
		async System.Threading.Tasks.Task<object>
		#endif
		IInitializer.InitTargetAsync() => await InitTargetAsync();

		/// <inheritdoc/>
		public async
		#if UNITY_2023_1_OR_NEWER
		Awaitable<TWrapped>
		#else
		System.Threading.Tasks.Task<TWrapped>
		#endif
		InitTargetAsync()
		{
			// If the initialization has already been started, wait for that one to finish, instead of
			// starting a second one. An initialization that has already failed is not waited for: its
			// exception is not rethrown to every later caller, and the initialization is attempted afresh.
			if(initTargetTask is { IsFaulted: false, IsCanceled: false })
			{
				var wrapper = await initTargetTask;
				return wrapper is null ? default : wrapper.WrappedObject;
			}

			if(!this)
			{
				return default;
			}

			try
			{
				initState = InitState.Initializing;
				wrappedObjectBeingInitialized = default;

				// Assigned before being awaited, so that callers arriving while the initialization is still
				// in progress wait for this same task. The assignment takes place only after
				// InitTargetAsync(target) has returned, so a call that re-enters from within its synchronous
				// portion still falls through to the checks above, rather than waiting for a task that it is
				// itself blocking. A cyclical dependency that re-enters after the first suspension point is
				// unresolvable either way.
				var task = initTargetTask = InitTargetAsync(target);

				bool disableUntilReady;
				if(!task.IsCompleted)
				{
					disableUntilReady = target && target.enabled && target.gameObject.activeInHierarchy;
					if(disableUntilReady)
					{
						target.enabled = false;
					}
				}
				else
				{
					disableUntilReady = false;
				}

				var result = await task;
				initState = InitState.Initialized;

				if(disableUntilReady && target)
				{
					target.enabled = true;
					
					if(!ReferenceEquals(result, target) && result)
					{
						result.enabled = true;
					}
				}

				if(IsRemovedAfterTargetInitialized && this)
				{
					Updater.InvokeAtEndOfFrame(DestroySelfIfNotAsset);
				}

				return result is null ? default : result.WrappedObject;
			}
			catch
			#if UNITY_EDITOR
			(Exception exception)
			#endif
			{
				initState = InitState.Failed;

				#if UNITY_EDITOR
				((IInitializerEditorOnly)this).NullGuardFailedMessage = InitializerUtility.GetInitializerInitFailedMessage(this, target, exception);
				#endif

				throw;
			}
		}

		/// <summary>
		/// Returns an awaitable task for initializing the wrapped object with the arguments specified by this initializer.
		/// <para>
		/// The method will wait until all dependencies of the client are ready, and only then initialize the target.
		/// For example, if one of the dependencies is an addressable asset, the method can wait until the asset
		/// has finished loading, and then pass it to the client's Init method.
		/// </para>
		/// <para>
		/// Note that if any dependency requires asynchronous loading, and the <paramref name="target"/> is a
		/// component attached to an active scene object, then initialization event functions like Awake, OnEnable
		/// and Start can get called for the target before initialization has finished.
		/// </para>
		/// <para>
		/// If <paramref name="target"/> is attached to the same <see cref="GameObject"/> as the initializer,
		/// then this method initializes the <paramref name="target"/> and returns it.
		/// </para>
		/// <para>
		/// If <paramref name="target"/> is attached to a different <see cref="GameObject"/> than the initializer, like for example a different prefab,
		/// then this method clones the <paramref name="target"/>, initializes the clone, and returns it. 
		/// </para>
		/// <para>
		/// If <paramref name="target"/> is <see langword="null"/>,
		/// then this method attaches a new component to this <see cref="GameObject"/>,
		/// initializes it, and returns it.
		/// </para>
		/// </summary>
		/// <param name="target">
		/// An object to initialize, a prefab to clone, or <see langword="null"/>.
		/// </param>
		/// <returns> The initialized object. </returns>
		private protected virtual Task<TWrapper> InitTargetAsync(TWrapper target) => Task.FromResult(InitTarget(target));

		/// <inheritdoc/>
		public TWrapped InitTarget()
		{
			// NOTE: Must not test IsFaulted/IsCanceled and then read Result. Reading Result blocks until an
			// initialization that is still in progress has finished, which on the main thread means
			// deadlocking against a continuation that needs that same thread.
			if(initTargetTask is { IsCompletedSuccessfully: true, Result: { } completedResult })
			{
				return completedResult.WrappedObject;
			}

			// An initialization that is already in progress must not be duplicated by a synchronous one.
			// Its result can not be awaited from here, so there is nothing to return but the default value.
			if(initState is InitState.Initializing)
			{
				return default;
			}

			if(!this)
			{
				return default;
			}

			try
			{
				initState = InitState.Initializing;
				wrappedObjectBeingInitialized = default;
				var result = InitTarget(target);
				initTargetTask = Task.FromResult(result);
				initState = InitState.Initialized;

				if(IsRemovedAfterTargetInitialized && this)
				{
					Updater.InvokeAtEndOfFrame(DestroySelfIfNotAsset);
				}

				return result is null ? default : result.WrappedObject;
			}
			catch(Exception
			#if UNITY_EDITOR
			exception
			#endif
			)
			{
				initState = InitState.Failed;
				#if UNITY_EDITOR
				((IInitializerEditorOnly)this).NullGuardFailedMessage = InitializerUtility.GetInitializerInitFailedMessage(this, target, exception);
				#endif
				throw;
			}
		}

		/// <summary>
		/// Resets the initializer to its default state.
		/// <para>
		/// <see cref="OnReset"/> is called when the user hits the Reset button in the Inspector's
		/// context menu or when adding the component to a GameObject the first time.
		/// </para>
		/// <para>
		/// This function is only called in the editor in edit mode.
		/// </para>
		/// </summary>
		protected virtual void OnReset() { }

		/// <summary>
		/// Creates a new instance of <see cref="TWrapped"/> initialized using the configured initialization arguments
		/// and wraps it inside the <paramref name="target"/> components.
		/// </summary>
		/// <param name="target"> The wrapper that should hold the created object. </param>
		/// <returns> The new instance of type <see cref="TClient"/>. </returns>
		[return: NotNull]
		private protected abstract TWrapper InitTarget([AllowNull] TWrapper target);

		async private protected void Awake()
		{
			#if UNITY_EDITOR
			ThreadSafe.Application.IsPlaying = Application.isPlaying;
			#endif

			#if DEBUG && UNITY_2023_1_OR_NEWER
			if(target && target.didAwake && !target.GetType().IsDefined(typeof(ExecuteAlways), false))
			{
				Debug.LogWarning($"{GetType().Name}.Awake was called after target {target.GetType().Name}.Awake has already executed! You can add the [InitAfter(typeof({GetType().Name}))] attribute to the {target.GetType().Name} class to make sure the client receives its Init arguments before it awakes.");
			}
			#endif

			if(
			#if UNITY_EDITOR
			!gameObject.IsAsset(resultIfSceneObjectInEditMode: true) &&
			#endif	
			IsAsync)
			{
				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				try
				{
				#endif
					
					await InitTargetAsync();

				#if DEV_MODE || DEBUG || INIT_ARGS_SAFE_MODE
				}
				catch(Exception e)
				{
					if(e is not OperationCanceledException)
					{
						throw;
					}
				}
				#endif

				return;
			}

			InitTarget();
		}

		/// <summary>
		/// Resolves the instance of <see cref="TWrapped"/> without any dependencies,
		/// such as using a parameterless constructor, or by retrieving an instance from
		/// <see cref="TWrapper"/> when <see cref="TWrapped"/> Has the [Serializable] attribute.
		/// </summary>
		/// <remarks>
		/// <para>
		/// If <see cref="TWrapped"/> is a serializable class, or this method is overridden to return
		/// a non-null value, and <see cref="TWrapped"/> implements <see cref="IInitializable{,}"/>,
		/// then this overload will be used to create the instance during initialization instead
		/// of <c>CreateWrappedObject</c>.
		/// The instance will be created and injected to the <see cref="TWrapper"/>
		/// component first, and only then will all the initialization arguments be retrieved and injected
		/// to the Wrapped object through its <see cref="IInitializable{,}.Init"/> function.
		/// </para>
		/// <para>
		/// The main benefit with this form of two-part initialization (first create and inject the instance,
		/// then retrieve the arguments and inject them to the instance), is that it makes it possible to
		/// have cyclical dependencies between your objects. Normally if A requires B during its initialization,
		/// and B requires A during its initialization, both will fail to initialize as the cyclical dependency
		/// is unresolvable. With two-part initialization it is possible to initialize both objects, because A
		/// can be created without its dependencies injected at first, then B can be created and initialized with A,
		/// and finally B can be injected to A.
		/// is that 
		/// </para>
		/// </remarks>
		/// <returns> Instance of the <see cref="TWrapped"/> class or <see langword="null"/>. </returns>
		[return: MaybeNull]
		protected virtual TWrapped GetOrCreateUninitializedWrappedObject() => target && ReferenceEquals(target.gameObject, gameObject) ? target.wrapped : default;

		/// <summary>
		/// Initializes the existing <see cref="target"/> or new instance of type <see cref="TWrapper"/> using the provided <paramref name="wrappedObject">wrapped object</paramref>.
		/// </summary>
		/// <param name="wrappedObject"> The <see cref="TWrapped">wrapped object</see> to pass to the <typeparamref name="TWrapper">wrapper</typeparamref>'s Init function. </param>
		/// <returns> The existing <see cref="target"/> or new instance of type <see cref="TWrapper"/>. </returns>
		[return: NotNull]
		protected virtual TWrapper InitWrapper(TWrapped wrappedObject)
		{
			wrappedObjectBeingInitialized = wrappedObject;

			if(!target)
			{
				return gameObject.AddComponent<TWrapper, TWrapped>(wrappedObject);
			}

			if(!ReferenceEquals(target.gameObject, gameObject))
			{
				return target.Instantiate(wrappedObject);
			}

			(target as IInitializable<TWrapped>).Init(wrappedObject);

			return target;
		}

		#if DEBUG || INIT_ARGS_SAFE_MODE
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
		private protected void ThrowIfMissing<TArgument>(TArgument argument, int index)
		{
			if(argument == Null && !global::Sisus.Init.Internal.InitializerUtility.IsNullAllowed(GetType(), index))
			{
				throw InitializerUtility.GetMissingInitArgumentsException(GetType(), typeof(TWrapped), typeof(TArgument));
			}
		}
		#endif

		#if DEBUG || INIT_ARGS_SAFE_MODE
		private protected bool IsRuntimeNullGuardActive => nullArgumentGuard.IsEnabled(NullArgumentGuard.RuntimeException)
			#if UNITY_EDITOR
			&& Application.isPlaying
			#endif
			;
		#endif

		private void DestroySelf()
		{
			if(this)
			{
				Destroy(this);
			}
		}

		#if UNITY_EDITOR
		bool IInitializerEditorOnly.ShowNullArgumentGuard => true;
		bool IInitializerEditorOnly.CanInitTargetWhenInactive => false;
		bool IInitializerEditorOnly.CanGuardAgainstNull => true;
		NullArgumentGuard IInitializerEditorOnly.NullArgumentGuard { get => nullArgumentGuard; set => nullArgumentGuard = value; }
		string IInitializerEditorOnly.NullGuardFailedMessage { get; set; } = "";
		InitState IInitializerEditorOnly.InitState => initState;
		void IInitializerEditorOnly.EvaluateNullGuard(List<NullGuardResult> failures) => EvaluateNullGuard(failures);
		bool IInitializerEditorOnly.MultipleInitializersPerTargetAllowed => false;
		bool IInitializerEditorOnly.WasJustReset { get; set; }
		bool IInitializerEditorOnly.IsAsync => IsAsync;
		void IInitializerEditorOnly.SetReleaseArgumentOnDestroy(Arguments argument, bool shouldRelease) => SetReleaseArgumentOnDestroy(argument, shouldRelease);
		void IInitializerEditorOnly.SetIsArgumentAsync(Arguments argument, bool isAsync) => SetIsArgumentAsync(argument, isAsync);
		private protected virtual void SetReleaseArgumentOnDestroy(Arguments argument, bool shouldRelease) { }
		private protected virtual void SetIsArgumentAsync(Arguments argument, bool isAsyncValueProvider) { }
		private protected abstract void EvaluateNullGuard(List<NullGuardResult> failures);
		private protected abstract void Reset();
		private protected abstract void OnValidate();
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private protected void EvaluateNullGuard<T>(T argument, int index, List<NullGuardResult> failures)
		{
			if(InitializerUtility.IsNull(argument) && !InitializerUtility.IsNullAllowed(GetType(), index)) failures.Add(NullGuardResult.Error($"Argument of type {TypeUtility.ToString(typeof(T))} is missing."));
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private protected void EvaluateNullGuard<T>(Any<T> argument, int index, List<NullGuardResult> failures)
		{
			if(argument.EvaluateNullGuard(this) is { Type: not NullGuardResultType.Passed } failure && !InitializerUtility.IsNullAllowed(GetType(), index)) failures.Add(failure);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private protected void EvaluateInitStateNullGuard(List<NullGuardResult> failures)
		{
			if(initState is not InitState.Failed)
			{
				return;
			}

			// NullGuardFailedMessage defaults to an empty string, not to null, so it must be tested for
			// emptiness as well; drawing a help box with an empty message results in an empty box.
			var message = ((IInitializerEditorOnly)this).NullGuardFailedMessage;
			failures.Add(NullGuardResult.ErrorBox(message is { Length: > 0 }
				? message
				: $"Failed to initialize wrapped object of type {TypeUtility.ToString(typeof(TWrapped))}."));
		}
		#endif
	}
}