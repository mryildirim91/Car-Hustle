using System;
using System.Diagnostics.CodeAnalysis;
#if (DEBUG || INIT_ARGS_SAFE_MODE) && UNITY_2023_1_OR_NEWER
using System.Reflection;
#endif
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using System.Collections.Generic;
using Sisus.Init.EditorOnly;
#endif

namespace Sisus.Init.Internal
{
	#pragma warning disable CS0414
	/// <summary>
	/// A base class for a component that can specify the arguments used to initialize a client of type <typeparamref name="TClient"/>.
	/// <para>
	/// The arguments can be assigned using the inspector and are serialized as part of the client's scene or prefab asset.
	/// </para>
	/// <para>
	/// After the arguments have been injected the initializer is removed from the <see cref="GameObject"/> that holds it.
	/// </para>
	/// </summary>
	/// <typeparam name="TClient"> Type of the initialized client component. </typeparam>
	public abstract class InitializerBaseInternal<TClient> : Initializer, IInitializer<TClient>, IValueProvider<TClient>, IValueByTypeProvider
		#if UNITY_EDITOR
		, IInitializerEditorOnly<TClient>
		#endif
	where TClient : Object
	{
		[SerializeField, HideInInspector, Tooltip(InitializerUtility.TargetTooltip)]
		protected TClient target = default;

		[SerializeField, HideInInspector, Tooltip(InitializerUtility.NullArgumentGuardTooltip)]
		private protected NullArgumentGuard nullArgumentGuard = InitializerUtility.DefaultNullArgumentGuardFlags;

		private protected InitState initState = InitState.Uninitialized;

		/// <summary>
		/// The result of the first <see cref="InitTarget(TClient)"/> or <see cref="InitTargetAsync(TClient)"/> execution,
		/// if initialization has been started; otherwise, <see langword="null"/>.
		/// </summary>
		private Task<TClient> initTargetTask;

		protected virtual bool IsRemovedAfterTargetInitialized => true;
		private protected virtual bool IsAsync => false;

		/// <inheritdoc/>
		TClient IValueProvider<TClient>.Value => initTargetTask is { IsCompletedSuccessfully: true, Result: { } result } ? result : null;

		/// <inheritdoc/>
		bool IValueByTypeProvider.TryGetFor<TValue>([AllowNull] Component client, out TValue value)
		{
			if(initTargetTask is { IsCompletedSuccessfully: true, Result: TValue result })
			{
				value = result;
				return true;
			}

			value = default;
			return false;
		}

		bool IValueByTypeProvider.IsValueTypeSupported(Type valueType) => valueType.IsAssignableFrom(typeof(TClient));

		/// <inheritdoc/>
		Object IInitializer.Target
		{
			get => initTargetTask is { IsCompletedSuccessfully: true, Result: { } result } ? result : target;
			set => target = value as TClient;
		}

		internal override Object GetTarget() => target;

		/// <inheritdoc/>
		internal override bool TryGetTargetBeingInitialized(out object result)
		{
			// A target that is attached to the same GameObject as the initializer is initialized in place, so it already
			// is the object that the initialization is going to result in. A target attached to a different GameObject
			// gets cloned, and a missing target gets added, so the resulting object is not known in advance in those cases.
			if(initState is InitState.Initializing && target is Component component && component && ReferenceEquals(component.gameObject, gameObject))
			{
				result = target;
				return true;
			}

			result = null;
			return false;
		}

		/// <inheritdoc/>
		bool IInitializer.TargetIsAssignableOrConvertibleToType(Type type) => type.IsAssignableFrom(typeof(TClient));

		/// <inheritdoc/>
		object IInitializer.InitTarget() => InitTarget();

		/// <inheritdoc/>
		async
		#if UNITY_2023_1_OR_NEWER
			Awaitable<object>
		#else
		Task<object>
		#endif
			IInitializer.InitTargetAsync() => await InitTargetAsync();

		/// <inheritdoc/>
		public async
		#if UNITY_2023_1_OR_NEWER
			Awaitable<TClient>
		#else
		Task<TClient>
		#endif
			InitTargetAsync()
		{
			// If the initialization has already been started, wait for that one to finish, instead of
			// starting a second one. An initialization that has already failed is not waited for: its
			// exception is not rethrown to every later caller, and the initialization is attempted afresh.
			if(initTargetTask is { IsFaulted: false, IsCanceled: false })
			{
				return await initTargetTask;
			}

			if(!this)
			{
				return null;
			}

			try
			{
				initState = InitState.Initializing;

				#if DEBUG
				ServiceDebuggerExceptionRecorder.BeginInitializingAsync(this);
				#endif

				// Assigned before being awaited, so that callers arriving while the initialization is still
				// in progress wait for this same task. The assignment takes place only after
				// InitTargetAsync(target) has returned, so a call that re-enters from within its synchronous
				// portion still falls through to the checks above, rather than waiting for a task that it is
				// itself blocking. A cyclical dependency that re-enters after the first suspension point is
				// unresolvable either way.
				var task = initTargetTask = InitTargetAsync(target);

				bool initializableDisabledTemporarily;
				MonoBehaviourBase initializable;
				if(!task.IsCompleted)
				{
					initializable = target as MonoBehaviourBase;
					if(initializable && initializable.enabled)
					{
						var targetGameObject = initializable.gameObject;
						if(targetGameObject.activeInHierarchy && ReferenceEquals(initializable.gameObject, gameObject))
						{
							initializable.initState = InitState.Initializing;
							initializableDisabledTemporarily = true;
							initializable.enabled = false;
						}
						else
						{
							initializableDisabledTemporarily = false;
						}
					}
					else
					{
						initializableDisabledTemporarily = false;
					}
				}
				else
				{
					initializableDisabledTemporarily = false;
					initializable = null;
				}

				var result = await task;
				initState = InitState.Initialized;

				if(initializableDisabledTemporarily && result)
				{
					initializable.initState = InitState.Initialized;

					// InitializableBaseInternal has handling to avoid calling OnAwake if initState is still Initializing,
					// enabling the initializer to defer execution until now.
					initializable.ExecuteOnAwake();
					
					// After OnAwake has been executed, enable the target to execute OnEnable and Start as well.
					initializable.enabled = true;
				}

				if(IsRemovedAfterTargetInitialized && this)
				{
					Updater.InvokeAtEndOfFrame(DestroySelfIfNotAsset);
				}

				return result;
			}
			catch(Exception exception)
			{
				initState = InitState.Failed;
				InitializerUtility.OnClientInitFailed(target, exception);

				#if UNITY_EDITOR
				((IInitializerEditorOnly)this).NullGuardFailedMessage = InitializerUtility.GetInitializerInitFailedMessage(this, target, exception);
				#endif

				throw;
			}
			#if DEBUG
			finally
			{
				ServiceDebuggerExceptionRecorder.EndInitializingAsync(this);
			}
			#endif
		}

		/// <summary>
		/// Returns an awaitable task for initializing the client object of type <see cref="TClient"/>
		/// with the arguments specified by this initializer.
		/// <para>
		/// The method will wait until all dependencies of the client are ready, and only then initialize the target.
		/// For example, if one of the dependencies is an addressable asset, the method can wait until the asset
		/// has finished loading, and then pass it to the client's Init method.
		/// </para>
		/// <para>
		/// Note that if any dependency requires asynchronous loading, and the <paramref name="client"/> is a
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
		/// then this method attaches a new component of type <see cref="TClient"/> to this <see cref="GameObject"/>,
		/// initializes it, and returns it.
		/// </para>
		/// </summary>
		/// <param name="target">
		/// An object to initialize, a prefab to clone, or <see langword="null"/>.
		/// </param>
		/// <returns> The initialized object. </returns>
		private protected virtual Task<TClient> InitTargetAsync([AllowNull] TClient target) => Task.FromResult(InitTarget(target));

		/// <inheritdoc/>
		public TClient InitTarget()
		{
			// NOTE: Must not test IsFaulted/IsCanceled and then read Result. Reading Result blocks until an
			// initialization that is still in progress has finished, which on the main thread means
			// deadlocking against a continuation that needs that same thread.
			if(initTargetTask is { IsCompletedSuccessfully: true, Result: { } result })
			{
				return result;
			}

			// An initialization that is already in progress must not be duplicated by a synchronous one.
			// Its result can not be awaited from here, so there is nothing to return but null.
			if(initState is InitState.Initializing)
			{
				return null;
			}

			if(!this)
			{
				return null;
			}

			try
			{
				initState = InitState.Initializing;

				#if DEBUG
				ServiceDebuggerExceptionRecorder.BeginInitializing(this);
				#endif

				result = InitTarget(target);
				initTargetTask = Task.FromResult(result);
				initState = InitState.Initialized;

				if(IsRemovedAfterTargetInitialized && this)
				{
					Updater.InvokeAtEndOfFrame(DestroySelfIfNotAsset);
				}

				return result;
			}
			catch(Exception exception)
			{
				initState = InitState.Failed;
				InitializerUtility.OnClientInitFailed(target, exception);
				#if UNITY_EDITOR
				((IInitializerEditorOnly)this).NullGuardFailedMessage = InitializerUtility.GetInitializerInitFailedMessage(this, target, exception);
				#endif
				throw;
			}
			#if DEBUG
			finally
			{
				ServiceDebuggerExceptionRecorder.EndInitializing(this);
			}
			#endif
		}

		#if DEBUG || INIT_ARGS_SAFE_MODE
		private protected bool IsRuntimeNullGuardActive
		{
			get
			{
				if(!nullArgumentGuard.IsEnabled(NullArgumentGuard.RuntimeException))
				{
					return false;
				}

				#if UNITY_EDITOR
				if(gameObject.IsAsset(resultIfSceneObjectInEditMode: true))
				{
					return false;
				}
				#endif

				return true;
			}
		}
		#endif

		/// <summary>
		/// Initializes the client object of type <see cref="TClient"/> with the arguments specified by this initializer.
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
		/// then this method attaches a new component of type <see cref="TClient"/> to this <see cref="GameObject"/>,
		/// initializes it, and returns it.
		/// </para>
		/// </summary>
		/// <param name="target">
		/// An object to initialize, a prefab to clone, or <see langword="null"/>.
		/// </param>
		/// <returns> The initialized object. </returns>
		[return: NotNull]
		private protected abstract TClient InitTarget([AllowNull] TClient target);

		async private protected void Awake()
		{
			#if UNITY_EDITOR
			ThreadSafe.Application.IsPlaying = Application.isPlaying;
			#endif

			#if (DEBUG || INIT_ARGS_SAFE_MODE) && UNITY_2023_1_OR_NEWER
			if(target is MonoBehaviour targetMonoBehaviour && targetMonoBehaviour && targetMonoBehaviour.didAwake && targetMonoBehaviour.GetType().GetCustomAttribute<ExecuteAlways>() is null)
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

		#if DEBUG || INIT_ARGS_SAFE_MODE
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		#else
		[System.Diagnostics.Conditional("FALSE")]
		#endif
		private protected void ThrowIfMissing<TArgument>(TArgument argument, int index)
		{
			#if DEBUG || INIT_ARGS_SAFE_MODE
			if(argument == NullExtensions.Null && !InitializerUtility.IsNullAllowed(GetType(), index))
			{
				throw InitializerUtility.GetMissingInitArgumentsException(this, typeof(TArgument));
			}
			#endif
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
		private protected virtual void SetIsArgumentAsync(Arguments argument, bool isAsync) { }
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
				: $"{TypeUtility.ToString(GetType())} failed to initialize client of type {TypeUtility.ToString(typeof(TClient))}."));
		}
		#endif
	}
}