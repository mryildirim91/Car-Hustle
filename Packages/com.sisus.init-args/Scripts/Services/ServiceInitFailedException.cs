using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using Sisus.Init.Internal;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sisus.Init
{
	/// <summary>
	/// The exception that is thrown when the initialization of a service has failed.
	/// </summary>
	public class ServiceInitFailedException : InitArgsException
	{
		internal ServiceInfo ServiceInfo { get; }
		public ServiceInitFailReason Reason { get; }

		/// <summary>
		/// Type of the object that is the service or will provide the service.
		/// </summary>
		/// <remarks>
		/// For services registered using the <see cref="ServiceAttribute"/>, this is the class which has the attribute.
		/// </remarks>
		[NotNull] public Type ClassWithAttribute => ServiceInfo.classWithAttribute;

		/// <summary>
		/// The concrete type of the registered service.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Can be null when the <see cref="ServiceAttribute"/> is attached to an initializer
		/// like a <see cref="CustomInitializer{TClient, TArgument}"/> where the generic type of the initialized object is abstract.
		/// </para>
		/// <para>
		/// Can also be a generic type definition; e.g. type Logger{T} registered using [Service(typeof(ILogger{}))].
		/// </para>
		/// </remarks>
		[MaybeNull] public Type ConcreteType => ServiceInfo.concreteType;

		/// <summary>
		/// An array containing of the defining types of the service.
		/// </summary>
		public Type[] DefiningTypes => ServiceInfo.definingTypes;

		/// <summary>
		/// Initializes a new instance of the <see cref="ServiceInitFailedException"/> class.
		/// </summary>
		/// <param name="reason"> Reason for the exception. </param>
		/// <param name="message"> The error message that explains the reason for the exception. </param>
		/// <param name="exception">
		/// The exception that is the cause of the current exception. If the innerException parameter is not a null reference, the current exception is raised in a catch block that handles the inner exception.
		/// </param>
		private protected ServiceInitFailedException(ServiceInfo serviceInfo, ServiceInitFailReason reason, string message, Exception exception = null, Object context = null) : base(message, exception, context)
		{
			ServiceInfo = serviceInfo;
			Reason = reason;
		}

		private protected ServiceInitFailedException(ServiceInfo serviceInfo, ServiceInitFailReason reason, Object asset, Object sceneObject, object initializerOrWrapper) : base(GenerateMessage(serviceInfo, reason, asset, sceneObject, initializerOrWrapper, null, null))
		{
			ServiceInfo = serviceInfo;
			Reason = reason;
		}

		private protected ServiceInitFailedException(ServiceInfo serviceInfo, ServiceInitFailReason reason, Exception exception, Type concreteType = null) : base(GenerateMessage(serviceInfo, reason, null, null, null, null, exception), exception)
		{
			ServiceInfo = serviceInfo;
			Reason = reason;
		}

		private protected ServiceInitFailedException(ServiceInfo serviceInfo, ServiceInitFailReason reason, Object asset, Object sceneObject, object initializerOrWrapper, Type concreteType, Exception exception) : base(GenerateMessage(serviceInfo, reason, asset, sceneObject, initializerOrWrapper, concreteType, exception), exception, sceneObject ? sceneObject : asset ? asset : initializerOrWrapper is Object obj && obj ? obj :
		#if UNITY_EDITOR
		Find.Script(serviceInfo.classWithAttribute)
		#else
		default
		#endif
		)
		{
			ServiceInfo = serviceInfo;
			Reason = reason;
		}

		internal static InitArgsException Create([DisallowNull] ServiceInfo serviceInfo, ServiceInitFailReason reason, Object asset = null, Object sceneObject = null, object initializerOrWrapper = null, Exception exception = null, Type concreteType = null, Type missingDependencyType = null, LocalServices localServices = null)
		{
			InitArgsException result;
			var dependencyChain = new List<ServiceInfo>();
			if(reason is ServiceInitFailReason.CircularDependencies)
			{
				#if DEV_MODE
				bool success =
				#endif
					TryGetCircularDependencyChain(dependencyChain, serviceInfo);

				result = new CircularDependenciesException(serviceInfo, dependencyChain, exception);

				#if DEV_MODE
				if(!success) { Debug.LogWarning($"Failed to get circular dependency chain for {TypeUtility.ToString(serviceInfo.ConcreteOrDefiningType)}"); }
				#endif
			}
			else if(reason is ServiceInitFailReason.MissingDependency)
			{
				if(TryGetCircularDependencyChain(dependencyChain, serviceInfo))
				{
					result = new CircularDependenciesException(serviceInfo, dependencyChain, exception);
				}
				else
				{
					result = MissingInitArgumentsException.ForService(concreteType ?? serviceInfo.ConcreteOrDefiningType, missingDependencyType, localServices);
				}
			}
			else if(reason is ServiceInitFailReason.MissingSceneObject)
			{
				// This failure has many possible causes, so the loaded scenes are examined to figure out
				// which one of them it was, and the message is built from the results.
				var sb = new StringBuilder();
				sb.Append("Service Init Failed: ");
				AppendMissingSceneObjectDetails(sb, serviceInfo, concreteType, out var sceneObjectRelatedToFailure);

				if(!sceneObject)
				{
					sceneObject = sceneObjectRelatedToFailure;
				}

				AppendServiceInfo(sb, serviceInfo, asset: asset, sceneObject: sceneObject);
				AppendMoreHelpUrl(sb);

				var context = sceneObject ? sceneObject : asset;
				#if UNITY_EDITOR
				if(!context)
				{
					context = Find.Script(serviceInfo.classWithAttribute);
				}
				#endif

				result = new ServiceInitFailedException(serviceInfo, reason, sb.ToString(), exception, context);
			}
			else
			{
				result = new ServiceInitFailedException(serviceInfo, reason, asset, sceneObject, initializerOrWrapper, concreteType, exception);
			}

			Service.HandleInitializationFailed(result, serviceInfo, reason, asset, sceneObject, initializerOrWrapper, concreteType);
			return result;
		}

		private static bool TryGetCircularDependencyChain(List<ServiceInfo> dependencyChain, ServiceInfo currentServiceInfo)
		{
			bool usesConstructorInjection = !currentServiceInfo.IsSceneBased
				&& (!currentServiceInfo.ShouldInstantiate(true)
				|| (string.IsNullOrEmpty(currentServiceInfo.ResourcePath)
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				&& string.IsNullOrEmpty(currentServiceInfo.AddressableKey)
				#endif
				));

			if(!usesConstructorInjection)
			{
				return false;
			}

			if(dependencyChain.Contains(currentServiceInfo))
			{
				return true;
			}

			int index = dependencyChain.Count;
			dependencyChain.Add(currentServiceInfo);

			foreach(var parameterTypes in ServiceInjector.GetParameterTypesForAllInitMethods(currentServiceInfo.concreteType))
			{
				foreach(var parameterType in parameterTypes)
				{
					if(ServiceInjector.TryGetServiceInfo(parameterType, out var nextServiceInfo) && TryGetCircularDependencyChain(dependencyChain, nextServiceInfo))
					{
						return true;
					}
				}
			}

			dependencyChain.RemoveAt(index);
			return false;
		}

		private static string GenerateMessage([DisallowNull] ServiceInfo serviceInfo, ServiceInitFailReason reason, [AllowNull] Object asset, [AllowNull] Object sceneObject, object initializerOrWrapper, [AllowNull] Type concreteType, Exception exception)
		{
			var sb = new StringBuilder();
			sb.Append("Service Init Failed: ");

			concreteType ??= serviceInfo.concreteType;

			// Disable non-exhaustive switch expression warnings, so that switch expressions that only handle all the members
			// defined in an enumeration type can be used. This way, if new members should ever get added to the enum, the
			// compiler can help make sure that all the switch expression in this class are updated accordingly.
			#pragma warning disable CS8524

			sb.Append(reason switch
			{
				ServiceInitFailReason.None => "Unable to initialize service.",
				ServiceInitFailReason.MissingSceneObject => $"{TypeUtility.ToString(concreteType ?? serviceInfo.ConcreteOrDefiningType)} was not found in the loaded scene(s) {GetLoadedSceneNames()}, but the service is configured to be found from a scene.",
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				ServiceInitFailReason.MissingAddressable => $"No asset was found in the Addressable registry under the address '{serviceInfo.AddressableKey}', but the service class has the {nameof(ServiceAttribute)} with {nameof(ServiceAttribute.AddressableKey)} set to the aforementioned address. Either make sure an instance with the address exists in the project, or don't specify a {nameof(ServiceAttribute.AddressableKey)}, to have a new instance be created automatically instead.",
				#endif
				ServiceInitFailReason.MissingResource => $"No asset was found at the resource path 'Resources/{serviceInfo.ResourcePath}', but the service class has the {nameof(ServiceAttribute)} with {nameof(ServiceAttribute.ResourcePath)} set to the aforementioned path. Either make sure an asset exists in the project at the specified path, or don't specify a {nameof(ServiceAttribute.ResourcePath)}, to have a new instance be created automatically instead.",
				ServiceInitFailReason.MissingComponent => $"No component matching all specified service defining types was found on '{(sceneObject ?? asset).name}'.",
				ServiceInitFailReason.AssetNotConvertible => $"Asset '{(sceneObject ?? asset).name}' of type {TypeUtility.ToString((sceneObject ?? asset)?.GetType())} was not convertible to all the defining types specified for the service.",
				ServiceInitFailReason.CreatingServiceProviderFailed => $"An exception occurred while trying to create service initializer {TypeUtility.ToString(serviceInfo.classWithAttribute)}:\n{exception}",
				ServiceInitFailReason.ServiceProviderThrewException => $"An exception was thrown by {TypeUtility.ToString(initializerOrWrapper?.GetType())}:\n{exception}",
				ServiceInitFailReason.ServiceProviderResultNull => $"Service provider {TypeUtility.ToString(initializerOrWrapper?.GetType())} returned a Null result.",
				ServiceInitFailReason.ServiceProviderResultNotConvertible => $"{TypeUtility.ToString(initializerOrWrapper?.GetType())} result of type {TypeUtility.ToString(concreteType)} was not convertible to all the defining types specified for the service.",
				ServiceInitFailReason.InitializerThrewException => $"An exception was thrown by {TypeUtility.ToString(initializerOrWrapper?.GetType())}:\n{exception}",
				ServiceInitFailReason.InitializerReturnedNull => $"{TypeUtility.ToString(initializerOrWrapper?.GetType())} returned a Null result.",
				ServiceInitFailReason.WrapperReturnedNull => $"{TypeUtility.ToString(initializerOrWrapper?.GetType())}.{nameof(IWrapper.WrappedObject)} was Null.",
				ServiceInitFailReason.InvalidDefiningType => $"Service '{concreteType?.Name}' is a scriptable object type but has the {nameof(ServiceAttribute)} with {nameof(ServiceAttribute.FindFromScene)} set to true. Scriptable objects can not exist in scenes and as such can't be retrieved using this method.",
				ServiceInitFailReason.ScriptableObjectWithFindFromScene => $"Service '{concreteType?.Name}' is a scriptable object type but has the {nameof(ServiceAttribute)} with {nameof(ServiceAttribute.FindFromScene)} set to true. Scriptable objects can not exist in scenes and as such can't be retrieved using this method.",
				ServiceInitFailReason.UnresolveableConcreteType when serviceInfo.concreteType?.IsGenericTypeDefinition ?? false => "Unable to determine closed generic type to use for creating the service instance.",
				ServiceInitFailReason.UnresolveableConcreteType => "Unable to determine concrete type to use for creating the service instance.",
				ServiceInitFailReason.ExceptionWasThrown => "An exception was thrown during service initialization.",
				ServiceInitFailReason.CircularDependencies => CircularDependenciesException.GenerateMessage(serviceInfo, new()),
				ServiceInitFailReason.MissingDependency => new MissingInitArgumentsException(concreteType),
				ServiceInitFailReason.ServiceAlreadyExists => $"Can not register global service of type {TypeUtility.ToString(concreteType)} with defining types {TypeUtility.ToString(serviceInfo.definingTypes)} because a global service with a conflicting defining type already exists. If you want to replace the global service use {nameof(Service)}.{nameof(Service.Replace)} instead."
			});

			AppendServiceInfo(sb, serviceInfo, asset:asset, sceneObject:sceneObject);
			AppendMoreHelpUrl(sb);
			return sb.ToString();
		}

		internal static void AppendServiceInfo([DisallowNull] StringBuilder sb, [DisallowNull] ServiceInfo serviceInfo, [AllowNull] Object asset = null, [AllowNull] Object sceneObject = null)
		{
			sb.Append("\n\nService Info:");

			if(serviceInfo.concreteType != null)
			{
				sb.Append("\nConcrete Type: ");
				sb.Append(TypeUtility.ToString(serviceInfo.concreteType));
				sb.Append(".");
			}

			if(serviceInfo.definingTypes.Length > 0)
			{
				sb.Append("\nDefining Types: ");
				sb.Append(string.Join(", ", serviceInfo.definingTypes.Select(t => TypeUtility.ToString(t))));
				sb.Append(".");
			}

			if(serviceInfo.classWithAttribute != null && serviceInfo.concreteType != serviceInfo.classWithAttribute)
			{
				if(ServiceAttributeUtility.definingTypes.ContainsValue(serviceInfo))
				{
					sb.Append("\nClass with [Service] attribute: ");
				}
				else
				{
					sb.Append("\nService provider type: ");
				}

				sb.Append(TypeUtility.ToString(serviceInfo.classWithAttribute));
				sb.Append(".");
			}

			#if UNITY_EDITOR
			if(asset)
			{
				sb.Append("\nAsset: '");
				sb.Append(AssetDatabase.GetAssetPath(asset));
				sb.Append("'.");
			}
			#endif

			if(sceneObject)
			{
				sb.Append("\nScene Object: ");
				AddHierarchyPath(sceneObject is Component component ? component.transform : ((GameObject)sceneObject).transform);
				sb.Append(".");
			}

			void AddHierarchyPath(Transform transform)
			{
				sb.Append(transform.name);
				sb.Append('\'');

				while(transform.parent)
				{
					transform = transform.parent;
					sb.Insert(0, '/');
					sb.Insert(0, transform.name);
				}

				sb.Insert(0, " > '");
				sb.Insert(0, transform.gameObject.scene.name);
			}
		}

		/// <summary>
		/// Appends a detailed explanation of why a service that should have been located from a scene could
		/// not be found from one, along with a list of the possible solutions to the problem.
		/// <para>
		/// The loaded scenes are searched for objects that were close to being able to provide the service -
		/// a <see cref="Wrapper{TWrapped}"/> that does not hold a wrapped object, or an
		/// <see cref="IInitializer">Initializer</see> whose <see cref="IInitializer.Target"/> has not been
		/// assigned, for example - so that the message can pinpoint the actual cause of the failure, instead
		/// of just stating that no instance was found.
		/// </para>
		/// </summary>
		/// <param name="sb"> The string builder to append the explanation to. </param>
		/// <param name="serviceInfo"> Information about the service that could not be found. </param>
		/// <param name="concreteType"> The closed concrete type of the service, if known; otherwise, <see langword="null"/>. </param>
		/// <param name="sceneObjectRelatedToFailure">
		/// When this method returns, contains the object in a loaded scene that is the most likely cause of
		/// the failure, if one was found; otherwise, <see langword="null"/>.
		/// </param>
		private static void AppendMissingSceneObjectDetails([DisallowNull] StringBuilder sb, [DisallowNull] ServiceInfo serviceInfo, [AllowNull] Type concreteType, [MaybeNull] out Object sceneObjectRelatedToFailure)
		{
			var serviceType = concreteType ?? serviceInfo.ConcreteOrDefiningType;
			var serviceTypeName = TypeUtility.ToString(serviceType);
			var solutions = new List<string>();
			sceneObjectRelatedToFailure = null;

			sb.Append(serviceTypeName);
			sb.Append(" was not found in the loaded scene(s) ");
			sb.Append(GetLoadedSceneNames());
			sb.Append(", but ");
			sb.Append(TypeUtility.ToString(serviceInfo.classWithAttribute));
			sb.Append(" has the ");
			sb.Append(nameof(ServiceAttribute));
			sb.Append(" with ");
			sb.Append(GetSceneBasedAttributeUsage(serviceInfo, " set to "));
			sb.Append('.');

			// If the service should be found from a specific scene, then the most likely cause for the
			// failure is that the scene in question has not been loaded.
			//if(serviceInfo.SceneName is { Length: > 0 } sceneName && !SceneManager.GetSceneByName(sceneName).IsValid())
			if(serviceInfo.SceneName is { Length: > 0 } sceneName && !SceneManager.GetSceneByName(sceneName).isLoaded)
			{
				sb.Append("\n\nThe scene '");
				sb.Append(sceneName);
				sb.Append("' that should contain the service is not loaded");
				#if UNITY_EDITOR
				sb.Append(serviceInfo.IsSceneIncludedInBuild
					? "."
					: ", and was not found in the scene list of the active build profile, which is why it could not be loaded automatically.");
				#else
				sb.Append('.');
				#endif

				solutions.Add($"Add the scene '{sceneName}' to the scene list in Build Settings, so that Init(args) is able to load it automatically.");
				solutions.Add($"Make sure that the scene '{sceneName}' has been loaded before the service is first requested.");
			}
			else if(serviceInfo.SceneBuildIndex is var sceneBuildIndex and not -1 && !SceneManager.GetSceneByBuildIndex(sceneBuildIndex).isLoaded)
			{
				sb.Append("\n\nThe scene #");
				sb.Append(sceneBuildIndex);
				sb.Append(" that should contain the service is not loaded, which usually means that no scene with that build index exists in the scene list in Build Settings.");
				solutions.Add($"Make sure that a scene with the build index {sceneBuildIndex} exists in the scene list in Build Settings, and that it has been loaded before the service is first requested.");
			}

			var wrapperTypesThatCanProvideService = GetWrapperTypesThatCanProvideService(serviceInfo, concreteType);

			// Search the loaded scenes for objects that were nearly able to provide the service.
			List<IWrapper> wrappersUnableToProvideService = null;
			List<IInitializer> initializersWithoutTarget = null;

			foreach(var monoBehaviour in
				#if UNITY_6000_4_OR_NEWER
				Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)
				#elif UNITY_2023_1_OR_NEWER
				Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
				#else
				Object.FindObjectsOfType<MonoBehaviour>(true)
				#endif
				)
			{
				if(monoBehaviour is IWrapper wrapper)
				{
					if(IsInstanceOfAnyType(wrapperTypesThatCanProvideService, monoBehaviour))
					{
						(wrappersUnableToProvideService ??= new()).Add(wrapper);
					}
				}
				else if(monoBehaviour is IInitializer { Target: null } initializer
					&& ServiceInjector.TargetIsAssignableOrConvertibleToType(initializer, serviceInfo))
				{
					(initializersWithoutTarget ??= new()).Add(initializer);
				}
			}

			if(wrappersUnableToProvideService is not null)
			{
				// sb.Append(wrappersUnableToProvideService.Count is 1
				// 	? "\n\nA wrapper that should be able to provide the service was found in a loaded scene, but the service could not be acquired from it:"
				// 	: "\n\nWrappers that should be able to provide the service were found in loaded scenes, but the service could not be acquired from any of them:");

				var anyWrappedObjectWasNull = false;
				var anyWrapperWasOnInactiveGameObject = false;
				var anyWrapperHadNoInitializer = false;
				var anyWrapperInitializerHadNoTarget = false;
				var firstWrapperTypeName = TypeUtility.ToString(wrappersUnableToProvideService[0].GetType());

				foreach(var wrapper in wrappersUnableToProvideService)
				{
					var wrapperComponent = wrapper.AsMonoBehaviour;
					sceneObjectRelatedToFailure = sceneObjectRelatedToFailure ? sceneObjectRelatedToFailure : wrapperComponent;

					sb.Append("\n\n");
					sb.Append(TypeUtility.ToString(wrapper.GetType()));
					sb.Append(" was found in scene '");
					sb.Append(wrapperComponent.gameObject.scene.name);
					sb.Append("'");
					sb.Append(", but ");
					sb.Append(nameof(IWrapper.WrappedObject));

					var wrappedObject = wrapper.WrappedObject;
					if(wrappedObject is null)
					{
						anyWrappedObjectWasNull = true;
						sb.Append(" returned null.");
					}
					else
					{
						sb.Append(" was of type ");
						sb.Append(TypeUtility.ToString(wrappedObject.GetType()));
						sb.Append(", which is not assignable to all the defining types of the service (");
						sb.Append(TypeUtility.ToString(serviceInfo.definingTypes));
						sb.Append(").");
					}

					if(!wrapperComponent)
					{
						continue;
					}

					if(!wrapperComponent.gameObject.activeInHierarchy)
					{
						anyWrapperWasOnInactiveGameObject = true;
						sb.Append(" The GameObject is inactive, which means that the Awake event of the wrapper has not been executed.");
					}

					// An initializer is only matched to its target by its Target property, which means that
					// an initializer whose target reference has not been serialized can not be located.
					IInitializer initializerOnSameGameObject = null;
					bool initializerTargetsWrapper = false;
					foreach(var candidate in wrapperComponent.GetComponents<IInitializer>())
					{
						if(ReferenceEquals(candidate.Target, wrapperComponent))
						{
							initializerOnSameGameObject = candidate;
							initializerTargetsWrapper = true;
							break;
						}

						initializerOnSameGameObject ??= candidate;
					}

					if(initializerTargetsWrapper)
					{
						sb.Append(" An initializer (");
						sb.Append(TypeUtility.ToString(initializerOnSameGameObject.GetType()));
						sb.Append(") that targets the wrapper is attached to the same GameObject, but it was not executed, because the service injector only executes it when it locates the wrapper itself - which it only does when the wrapper is what has been registered as the service.");
					}
					else if(initializerOnSameGameObject is not null)
					{
						anyWrapperInitializerHadNoTarget = true;
						sb.Append(" An initializer (");
						sb.Append(TypeUtility.ToString(initializerOnSameGameObject.GetType()));
						sb.Append(") is attached to the same GameObject, but its Target field does not point to the wrapper, which prevents the initializer from being located and executed on demand.");
						initializersWithoutTarget?.Remove(initializerOnSameGameObject);
					}
					else
					{
						anyWrapperHadNoInitializer = true;
						sb.Append(" No initializer that could create the wrapped object is attached to the same GameObject.");
					}
				}

				if(anyWrappedObjectWasNull)
				{
					if(anyWrapperInitializerHadNoTarget)
					{
						solutions.Add($"Assign the Target field of the initializer that is attached to {firstWrapperTypeName}, so that the service injector is able to locate the initializer and execute it on demand.");
					}

					if(!typeof(Component).IsAssignableFrom(serviceInfo.classWithAttribute))
					{
						solutions.Add($"Move the {nameof(ServiceAttribute)} from {TypeUtility.ToString(serviceInfo.classWithAttribute)} to {firstWrapperTypeName}: [Service(typeof({serviceTypeName}), {GetSceneBasedAttributeUsage(serviceInfo, " = ")})]. This registers the wrapper itself as the service, which lets the service injector locate the wrapper in the scene and execute its initializer on demand, before extracting the wrapped object from it.");
					}

					solutions.Add($"Add the [Serializable] attribute to {serviceTypeName}, to have Unity create an instance of it into the serialized field of the wrapper while it deserializes the scene.");

					if(anyWrapperHadNoInitializer)
					{
						solutions.Add($"Attach an initializer to {firstWrapperTypeName} and create the wrapped object in its CreateWrappedObject method. Make sure that the Target field of the initializer points to the wrapper - an initializer whose Target reference has not been serialized can not be located by the service injector.");
					}

					solutions.Add($"Define a parameterless constructor in {firstWrapperTypeName} that creates the wrapped object and passes it to the base constructor.");
				}

				if(anyWrapperWasOnInactiveGameObject)
				{
					solutions.Add("Activate the GameObject that contains the wrapper, so that the Awake event of the wrapper gets executed.");
				}
			}

			if(initializersWithoutTarget is { Count: > 0 })
			{
				foreach(var initializer in initializersWithoutTarget)
				{
					sb.Append("\n\n");
					sb.Append(TypeUtility.ToString(initializer.GetType()));
					sb.Append(" was found in scene '");
					sb.Append(((Component)initializer).gameObject.scene.name);
					sb.Append("'");
					sb.Append('.');
					sceneObjectRelatedToFailure = sceneObjectRelatedToFailure ? sceneObjectRelatedToFailure : initializer as Object;
				}

				solutions.Add("Assign the Target field of the initializer, so that the service injector is able to locate the initializer and execute it on demand.");
			}

			// A plain old class object can only be found from a scene if some wrapper component holds it.
			if(wrapperTypesThatCanProvideService is null
				&& !typeof(Object).IsAssignableFrom(serviceType)
				&& !Find.typesToFindableTypes.ContainsKey(serviceType))
			{
				sb.Append("\n\nNo Wrapper<");
				sb.Append(serviceTypeName);
				sb.Append("> class exists in the project, and ");
				sb.Append(serviceTypeName);
				sb.Append(" does not derive from Component, which means that no object in a scene is able to provide the service: only components, and plain old class objects held by a Wrapper<TWrapped> component, can be found from scenes.");

				solutions.Add($"Create a class that derives from Wrapper<{serviceTypeName}>, attach it to a GameObject in a scene, and let it hold the service instance.");
			}

			#if UNITY_EDITOR
			// An instance existing in a prefab asset, but not in any loaded scene, is a common mistake.
			if(typeof(Object).IsAssignableFrom(serviceType))
			{
				foreach(var loadedObject in Resources.FindObjectsOfTypeAll(serviceType))
				{
					if(loadedObject is Component componentInAsset
						&& !componentInAsset.gameObject.scene.IsValid()
						&& AssetDatabase.GetAssetPath(componentInAsset) is { Length: > 0 } assetPath)
					{
						sb.Append("\n\nAn instance of ");
						sb.Append(serviceTypeName);
						sb.Append(" was found in the asset at '");
						sb.Append(assetPath);
						sb.Append("', but not in any loaded scene. Objects in prefab assets can not be found using ");
						sb.Append(nameof(ServiceAttribute.FindFromScene));
						sb.Append('.');

						solutions.Add($"Drag the prefab '{assetPath}' into a scene that is loaded before the service is first requested.");
						solutions.Add($"Use {nameof(ServiceAttribute.ResourcePath)} or AddressableKey instead of {GetSceneBasedAttributeUsage(serviceInfo, " = ")}, to have the service be loaded from the asset instead of being searched for in a scene.");
						break;
					}
				}
			}
			#endif

			// Solutions that apply regardless of what exactly caused the service not to be found.
			if(wrappersUnableToProvideService is null)
			{
				solutions.Add($"Add an instance of {serviceTypeName} to a scene that is loaded before the service is first requested.");
			}

			if(!serviceInfo.LazyInit)
			{
				solutions.Add($"Set {nameof(ServiceAttribute.LazyInit)} to true, so that the service is only searched for when a client first requests it, instead of before the first scene has been loaded.");
			}

			solutions.Add(serviceInfo.loadMethod is LoadMethod.LoadScene
				? $"Don't specify {nameof(ServiceAttribute.LoadScene)}, to have a new instance be created automatically instead."
				: $"Don't set {nameof(ServiceAttribute.FindFromScene)} true, to have a new instance be created automatically instead.");

			solutions.Add($"Register the instance manually using a Services component, a {nameof(ServiceTag)}, or {nameof(Service)}.{nameof(Service.Set)}, instead of using the {nameof(ServiceAttribute)}.");

			sb.Append("\n\nTo fix the issue, perform one of the actions listed below:");

			for(int i = 0; i < solutions.Count; i++)
			{
				sb.Append('\n');
				sb.Append(i + 1);
				sb.Append(". ");
				sb.Append(solutions[i]);
			}

		}

		/// <summary>
		/// Gets a description of how the <see cref="ServiceAttribute"/> of a scene-based service has been
		/// configured; for example, 'FindFromScene set to true' or 'LoadScene = "Preload"'.
		/// </summary>
		/// <param name="serviceInfo"> Information about the service. </param>
		/// <param name="separator"> Separator to insert between the name of the property and its value. </param>
		private static string GetSceneBasedAttributeUsage([DisallowNull] ServiceInfo serviceInfo, [DisallowNull] string separator)
		{
			var propertyName = serviceInfo.loadMethod is LoadMethod.LoadScene
				? nameof(ServiceAttribute.LoadScene)
				: nameof(ServiceAttribute.FindFromScene);

			if(serviceInfo.SceneName is { Length: > 0 } sceneName)
			{
				return propertyName + separator + '"' + sceneName + '"';
			}

			if(serviceInfo.SceneBuildIndex is var sceneBuildIndex and not -1)
			{
				return propertyName + separator + sceneBuildIndex;
			}

			return propertyName + separator + "true";
		}

		/// <summary>
		/// Gets the <see cref="Wrapper{TWrapped}"/> types that are able to provide the service that
		/// <paramref name="serviceInfo"/> describes, according to the same wrapped-type-to-wrapper-type
		/// links that <see cref="Find"/> uses when locating the service from a scene.
		/// </summary>
		/// <param name="serviceInfo"> Information about the service. </param>
		/// <param name="concreteType"> The closed concrete type of the service, if known; otherwise, <see langword="null"/>. </param>
		/// <returns> Wrapper types, if any exist in the project; otherwise, <see langword="null"/>. </returns>
		[return: MaybeNull]
		private static List<Type> GetWrapperTypesThatCanProvideService([DisallowNull] ServiceInfo serviceInfo, [AllowNull] Type concreteType)
		{
			List<Type> results = null;

			AddWrapperTypesFor(concreteType);
			AddWrapperTypesFor(serviceInfo.concreteType);
			AddWrapperTypesFor(serviceInfo.classWithAttribute);
			foreach(var definingType in serviceInfo.definingTypes)
			{
				AddWrapperTypesFor(definingType);
			}

			return results;

			void AddWrapperTypesFor(Type serviceType)
			{
				if(serviceType is null || !Find.typesToWrapperTypes.TryGetValue(serviceType, out var wrapperTypes))
				{
					return;
				}

				foreach(var wrapperType in wrapperTypes)
				{
					results ??= new();

					if(!results.Contains(wrapperType))
					{
						results.Add(wrapperType);
					}
				}
			}
		}

		/// <summary>
		/// Gets a value indicating whether the given <paramref name="instance"/> is an instance of any of
		/// the given <paramref name="types"/>.
		/// </summary>
		private static bool IsInstanceOfAnyType([AllowNull] List<Type> types, [DisallowNull] object instance)
		{
			if(types is null)
			{
				return false;
			}

			foreach(var type in types)
			{
				if(type.IsInstanceOfType(instance))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Appends the name of the scene and the hierarchy path of the given <paramref name="component"/>
		/// to the <paramref name="sb">string builder</paramref>; e.g. " at 'Main > Managers/SaveManager'".
		/// </summary>
		private static void AppendSceneObjectPath([DisallowNull] StringBuilder sb, [AllowNull] Component component)
		{
			if(!component)
			{
				return;
			}

			//var transform = component.transform;
			// var path = transform.name;
			// while(transform.parent)
			// {
			// 	transform = transform.parent;
			// 	path = transform.name + "/" + path;
			// }

			sb.Append(" was found in scene '");
			sb.Append(component.gameObject.scene.name);
			sb.Append("'");
			//sb.Append("' > ");
			// sb.Append(path);
			// sb.Append('\'');
		}
		private static string GetLoadedSceneNames()
		{
			var sb = new StringBuilder();


			int count =
				#if UNITY_2022_2_OR_NEWER
				SceneManager.loadedSceneCount;
				#else
				SceneManager.sceneCount;
				#endif

			if(count == 0)
			{
				return "None";
			}

			sb.Append(SceneManager.GetSceneAt(0).name);

			for(int i = 1; i < count; i++)
			{
				sb.Append(", ");
				sb.Append(SceneManager.GetSceneAt(i).name);
			}

			return sb.ToString();
		}
	}
}