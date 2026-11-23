#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using Sisus.Init.EditorOnly;
using Sisus.Init.ValueProviders;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Sisus.NullExtensions;
using Object = UnityEngine.Object;

namespace Sisus.Init.Internal
{
	/// <summary>
	/// Builds a <see cref="ServiceDebuggerSnapshot"/> of the services and clients of the running game.
	/// <para>
	/// This is the counterpart of what the Service Debugger window does for the objects of the Editor, and the
	/// texts of the rows come from the same <see cref="ServiceDebuggerDescriptions"/>, so that a service looks
	/// the same wherever it is running. The one thing that this can not read is anything that only the Editor
	/// knows: the scenes that are not loaded, and the Null Argument Guard settings that are stored in the
	/// project.
	/// </para>
	/// </summary>
	internal sealed class ServiceDebuggerSnapshotBuilder
	{
		private readonly ServiceDebuggerElapsedTracker pendingServiceTracker = new();
		private readonly ServiceDebuggerElapsedTracker initializingClientTracker = new();
		private readonly List<Service.ActiveServiceInfo> activeServicesTemp = new();
		private int sequence;

		/// <summary>
		/// Takes note of the services that are being created, so that it is known for how long they have been.
		/// Cheap enough to be called every now and then even when nobody is watching.
		/// </summary>
		public void SamplePendingServices()
		{
			pendingServiceTracker.Begin();
			var now = ServiceDebuggerClock.Now;
			foreach(var pendingService in ServiceInjector.GetPendingServicesEditorOnly())
			{
				if(pendingService.State is not ServiceInjector.PendingServiceState.Lazy)
				{
					pendingServiceTracker.Touch(GetPendingKey(pendingService.ServiceInfo), now);
				}
			}

			pendingServiceTracker.End();
		}

		public ServiceDebuggerSnapshot Build()
		{
			var snapshot = new ServiceDebuggerSnapshot
			{
				sequence = ++sequence,
				productName = Application.productName,
				platform = Application.platform.ToString(),
				realtimeSinceStartup = ServiceDebuggerClock.Now
			};

			var now = snapshot.realtimeSinceStartup;
			var listedTypes = new HashSet<Type>();

			activeServicesTemp.Clear();
			Service.UsingActiveInstancesEditorOnly((active, inactive) => activeServicesTemp.AddRange(active));
			foreach(var serviceInfo in activeServicesTemp)
			{
				AddService(snapshot.rows, serviceInfo, listedTypes);
			}

			activeServicesTemp.Clear();

			AddPendingServices(snapshot.rows, listedTypes, now);
			AddUninitializedServices(snapshot.rows, listedTypes);
			AddClients(snapshot.rows, now);
			ServiceDebuggerExceptionRecorder.CopyTo(snapshot.exceptions);
			return snapshot;
		}

		private void AddService(List<ServiceDebuggerRow> rows, Service.ActiveServiceInfo serviceInfo, HashSet<Type> listedTypes)
		{
			if(serviceInfo.IsAsset)
			{
				return;
			}

			var service = serviceInfo.ServiceOrProvider;
			var isNull = service == Null;
			var registerer = serviceInfo.Registerer;
			if(isNull && serviceInfo.InitFailReason is ServiceInitFailReason.None && !registerer)
			{
				return;
			}

			var definingTypes = GetDefiningTypes(serviceInfo);
			if(!serviceInfo.IsSetupDone && (serviceInfo.ConcreteType is not null || definingTypes.Length > 0))
			{
				serviceInfo.Setup(definingTypes);
			}

			var presentedType = ServiceDebuggerDescriptions.GetPresentedType(serviceInfo);
			var isWrapped = presentedType != serviceInfo.ConcreteType;
			var labelText = isWrapped ? ServiceDebuggerDescriptions.BuildServiceLabel(presentedType, definingTypes) : ServiceDebuggerDescriptions.GetServiceLabelText(serviceInfo);

			Object unityObject = null;
			var isUnityObject = !isNull && TryGetUnityObject(service, out unityObject);
			var registererIsInactive = registerer && registerer is Behaviour { isActiveAndEnabled: false };
			var isActive = !isNull && !registererIsInactive && (!isUnityObject || (unityObject && unityObject is not Behaviour { isActiveAndEnabled: false }));

			var hasInitFailed = serviceInfo.InitFailReason is not ServiceInitFailReason.None;
			var serviceIsMissing = isNull && !hasInitFailed;
			var initFailDetails = hasInitFailed ? ServiceDebuggerDescriptions.GetInitFailDetails(serviceInfo, summarizeExceptions: false) : "";
			var initFailSummary = hasInitFailed ? ServiceDebuggerDescriptions.GetInitFailDetails(serviceInfo, summarizeExceptions: true) : "";
			var via = ServiceDebuggerDescriptions.GetVia(serviceInfo);

			string dependencies = "";
			string dependenciesTooltip = "The service does not receive any Init arguments.";
			if(service is IInitializableEditorOnly initializableService && isUnityObject)
			{
				var info = GetClientDependencyInfo(initializableService);
				dependencies = ServiceDebuggerDescriptions.GetClientDependencies(info.names, info.available, false, initializableService.InitState, isActive);
				dependenciesTooltip = ServiceDebuggerDescriptions.GetClientDependenciesTooltip(info.names, info.available, false, initializableService.InitState, isActive);
			}

			var row = new ServiceDebuggerRow
			{
				isClient = false,
				key = "service:" + GetTargetId(service) + ":" + (serviceInfo.definingType?.FullName ?? serviceInfo.ConcreteType?.FullName ?? "") + ":" + (registerer ? GetEntityIdString(registerer) : "0"),
				name = labelText,
				sortName = StripRichText(labelText),
				tooltip = serviceInfo.Label.tooltip,
				isActive = isActive,
				via = via.Label,
				viaTooltip = via.Tooltip,
				status = hasInitFailed ? Nicify(serviceInfo.InitFailReason.ToString()) : serviceIsMissing ? "Service Missing" : isActive ? "Active" : "Inactive",
				statusTooltip = hasInitFailed
					? ServiceDebuggerDescriptions.GetInitFailTooltip(initFailSummary)
					: serviceIsMissing ? "The " + (serviceInfo.RegistererType is Service.RegistererType.ServiceTag ? "Service Tag" : "Services component") + " has no service to register: either none was assigned to it, or the object that was has been destroyed."
					: isActive ? "The service is registered and its registerer is active." : "The service, or the object that registered it, is inactive.",
				statusCopyText = initFailDetails,
				statusKind = hasInitFailed || serviceIsMissing ? ServiceDebuggerStatusKind.Error : isActive ? ServiceDebuggerStatusKind.Active : ServiceDebuggerStatusKind.Inactive,
				statusIsError = hasInitFailed || serviceIsMissing,
				availability = Nicify(serviceInfo.ClientsText),
				availabilityTooltip = ServiceDebuggerDescriptions.GetAvailabilityTooltip(serviceInfo.ToClients),
				dependencies = dependencies,
				dependenciesTooltip = dependenciesTooltip,
				typeName = GetTypeName(presentedType ?? serviceInfo.definingType),
				hasNoObject = isNull
			};

			// A Service Tag or a Services component lives on a GameObject, and that is where it belongs in the
			// tree no matter how far its services reach; only a service that no scene object registered is a
			// global one.
			var registeredLocally = serviceInfo.RegistererType is Service.RegistererType.ServiceTag or Service.RegistererType.ServicesComponent;
			var scene = serviceInfo.Scene;
			var transform = serviceInfo.Transform;
			if(registeredLocally && registerer)
			{
				if(!scene.IsValid())
				{
					scene = registerer.gameObject.scene;
				}

				if(!transform)
				{
					transform = registerer.transform;
				}
			}

			if(registeredLocally || serviceInfo.ToClients is not Clients.Everywhere)
			{
				SetLocation(row, scene, transform);
			}

			rows.Add(row);

			if(serviceInfo.definingType is { } listedDefiningType)
			{
				listedTypes.Add(listedDefiningType);
			}

			if(serviceInfo.ConcreteType is { } listedConcreteType)
			{
				listedTypes.Add(listedConcreteType);
			}
		}

		private void AddPendingServices(List<ServiceDebuggerRow> rows, HashSet<Type> listedTypes, double now)
		{
			var pendingServices = ServiceInjector.GetPendingServicesEditorOnly();
			var pendingServiceStatesByType = ServiceDebuggerDescriptions.BuildPendingServiceStateLookup(pendingServices);

			pendingServiceTracker.Begin();
			foreach(var pendingService in pendingServices)
			{
				var serviceInfo = pendingService.ServiceInfo;
				var seconds = pendingService.State is ServiceInjector.PendingServiceState.Lazy ? 0d : pendingServiceTracker.Touch(GetPendingKey(serviceInfo), now);
				if(IsAlreadyListed(serviceInfo, listedTypes))
				{
					continue;
				}

				var labelText = ServiceDebuggerDescriptions.GetPendingServiceLabelText(serviceInfo);
				var via = ServiceDebuggerDescriptions.GetServiceAttributeVia(serviceInfo);
				var status = ServiceDebuggerDescriptions.GetPendingServiceStatus(pendingService, seconds, out var statusTooltip, out var isStalled);
				var dependencies = ServiceDebuggerDescriptions.GetPendingServiceDependencies(pendingService, pendingServiceStatesByType, out var dependenciesTooltip);

				rows.Add(new ServiceDebuggerRow
				{
					key = "pending:" + GetPendingKey(serviceInfo),
					name = labelText,
					sortName = StripRichText(labelText),
					tooltip = "The service has not been created yet.",
					isActive = false,
					via = via.Label,
					viaTooltip = via.Tooltip,
					status = status,
					statusTooltip = statusTooltip,
					statusKind = isStalled ? ServiceDebuggerStatusKind.Stalled : ServiceDebuggerStatusKind.Pending,
					isStalled = isStalled,
					availability = Nicify(ServiceDebuggerDescriptions.EverywhereClientsText),
					availabilityTooltip = ServiceDebuggerDescriptions.GetAvailabilityTooltip(Clients.Everywhere),
					dependencies = dependencies,
					dependenciesTooltip = dependenciesTooltip,
					typeName = GetTypeName(serviceInfo.ConcreteOrDefiningType ?? serviceInfo.classWithAttribute),
					hasNoObject = true
				});

				MarkListed(serviceInfo, listedTypes);
			}

			pendingServiceTracker.End();
		}

		private static void AddUninitializedServices(List<ServiceDebuggerRow> rows, HashSet<Type> listedTypes)
		{
			var handled = new HashSet<ServiceInfo>();
			foreach(var serviceInfo in ServiceAttributeUtility.concreteTypes.Values.Concat(ServiceAttributeUtility.definingTypes.Values))
			{
				if(!handled.Add(serviceInfo)
					|| (serviceInfo.concreteType is null && serviceInfo.definingTypes.Length is 0)
					|| IsAlreadyListed(serviceInfo, listedTypes))
				{
					continue;
				}

				var labelText = ServiceDebuggerDescriptions.GetPendingServiceLabelText(serviceInfo);
				var via = ServiceDebuggerDescriptions.GetServiceAttributeVia(serviceInfo);
				var dependencies = ServiceDebuggerDescriptions.GetInitParameterTypes(serviceInfo.concreteType, out var dependenciesTooltip);

				rows.Add(new ServiceDebuggerRow
				{
					key = "uninitialized:" + GetPendingKey(serviceInfo),
					name = labelText,
					sortName = StripRichText(labelText),
					tooltip = "The service has not been created yet.",
					isActive = false,
					via = via.Label,
					viaTooltip = via.Tooltip,
					status = "Uninitialized",
					statusTooltip = ServiceDebuggerDescriptions.UninitializedServiceTooltip,
					statusKind = ServiceDebuggerStatusKind.Pending,
					availability = Nicify(ServiceDebuggerDescriptions.EverywhereClientsText),
					availabilityTooltip = ServiceDebuggerDescriptions.GetAvailabilityTooltip(Clients.Everywhere),
					dependencies = dependencies,
					dependenciesTooltip = dependenciesTooltip,
					typeName = GetTypeName(serviceInfo.ConcreteOrDefiningType ?? serviceInfo.classWithAttribute),
					hasNoObject = true
				});

				MarkListed(serviceInfo, listedTypes);
			}
		}

		private void AddClients(List<ServiceDebuggerRow> rows, double now)
		{
			initializingClientTracker.Begin();

			foreach(var client in Find.All<IInitializableEditorOnly>(true))
			{
				TryGetUnityObject(client, out var unityObject);
				var isUnityObject = (bool)unityObject;
				if(unityObject is not null && !isUnityObject)
				{
					continue;
				}

				// Value provider ScriptableObjects are not clients that anyone is interested in seeing.
				if(unityObject is ScriptableObject && ValueProviderUtility.IsValueProvider(unityObject))
				{
					continue;
				}

				var isActive = !isUnityObject || (unityObject && (unityObject is not Behaviour behaviour || behaviour.isActiveAndEnabled));
				var key = "client:" + GetTargetId(client);
				var initState = client.InitState;
				var initializingSeconds = initState is InitState.Initializing ? initializingClientTracker.Touch(key, now) : 0d;
				var info = GetClientDependencyInfo(client);
				var hasInitFailed = initState is InitState.Failed;
				var clientIsInitialized = initState is InitState.Initialized;
				var initFailDetails = hasInitFailed ? client.NullGuardFailedMessage ?? "" : "";
				var initializer = client.Initializer;
				var initializerTypeName = initializer is not null ? TypeUtility.ToString(initializer.GetType()) : null;
				var waitForServices = unityObject is not null && InitAttributeUtility.TryGet(unityObject.GetType(), out var initAttribute) && initAttribute.WaitForServices;
				var guardKnown = TryGetNullArgumentGuard(client, unityObject, out var nullArgumentGuard);
				var guardDisabled = guardKnown && !nullArgumentGuard.IsEnabled(NullArgumentGuard.RuntimeException);
				var via = ServiceDebuggerDescriptions.GetClientVia(client.HasInitializer, initializerTypeName, info.names.Length, info.allServices, initState, guardDisabled, waitForServices);
				var status = ServiceDebuggerDescriptions.GetClientStatus(initState, initializingSeconds, out var isStalled);
				var labelText = TypeUtility.ToString(client.GetType());

				var row = new ServiceDebuggerRow
				{
					isClient = true,
					key = key,
					name = labelText,
					sortName = StripRichText(labelText),
					isActive = isActive,
					via = via.Label,
					viaTooltip = via.Tooltip,
					status = status,
					statusTooltip = !hasInitFailed
						? ServiceDebuggerDescriptions.GetClientStatusTooltip(isStalled, initializingSeconds)
						: initFailDetails.Length > 0
							? "Client initialization failed!\n\n" + initFailDetails
							: "Client initialization failed!\n\n" + ServiceDebuggerDescriptions.GetUnrecordedInitFailDetails(client),
					statusCopyText = initFailDetails,
					statusKind = hasInitFailed ? ServiceDebuggerStatusKind.Error : clientIsInitialized ? ServiceDebuggerStatusKind.Active : isStalled ? ServiceDebuggerStatusKind.Stalled : ServiceDebuggerStatusKind.Pending,
					statusIsError = hasInitFailed,
					isStalled = isStalled,
					dependencies = ServiceDebuggerDescriptions.GetClientDependencies(info.names, info.available, guardDisabled, initState, clientIsInitialized),
					dependenciesTooltip = ServiceDebuggerDescriptions.GetClientDependenciesTooltip(info.names, info.available, guardDisabled, initState, clientIsInitialized),
					guardKnown = guardKnown,
					guardDisabled = guardDisabled,
					dependencyNames = info.names,
					dependencyAvailable = info.available,
					allDependenciesAreServices = info.allServices,
					hasInitializer = client.HasInitializer,
					initializerTypeName = initializerTypeName ?? "",
					initState = (int)initState,
					waitForServices = waitForServices,
					typeName = GetTypeName(client.GetType())
				};

				if(unityObject is Component component)
				{
					SetLocation(row, component.gameObject.scene, component.transform);
				}

				rows.Add(row);
			}

			initializingClientTracker.End();
		}

		/// <summary>
		/// Resolves the Null Argument Guard flags of the client the way the Editor does: the initializer's setting
		/// first, then [Init(NullArgumentGuard = ...)]. The last fallback, the setting that is stored in the
		/// script's user data, only exists in the project, so in that case <see langword="false"/> is returned
		/// and the Editor works it out.
		/// </summary>
		private static bool TryGetNullArgumentGuard(IInitializableEditorOnly client, [AllowNull] object unityObject, out NullArgumentGuard result)
		{
			if(client.Initializer is { } initializer)
			{
				// IInitializerEditorOnly doesn't exist in builds, but the serialized field does.
				for(var type = initializer.GetType(); type is not null; type = type.BaseType)
				{
					var field = type.GetField("nullArgumentGuard", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
					if(field is not null && field.FieldType == typeof(NullArgumentGuard))
					{
						result = (NullArgumentGuard)field.GetValue(initializer);
						return true;
					}
				}

				result = InitializerUtility.DefaultNullArgumentGuardFlags;
				return true;
			}

			if(unityObject is not null && InitAttributeUtility.TryGet(unityObject.GetType(), out var initAttribute) && initAttribute.nullArgumentGuard is { } fromAttribute)
			{
				result = fromAttribute;
				return true;
			}

			result = default;
			return false;
		}

		private static void SetLocation(ServiceDebuggerRow row, Scene scene, [AllowNull] Transform transform)
		{
			if(!scene.IsValid())
			{
				return;
			}

			row.scene = scene.name is { Length: > 0 } sceneName ? sceneName : "Untitled Scene";
			row.scenePath = scene.path ?? "";
			row.sceneIsLoaded = scene.isLoaded;

			if(!transform)
			{
				return;
			}

			var names = new List<string>();
			var active = new List<bool>();
			var ids = new List<string>();
			for(var current = transform; current; current = current.parent)
			{
				names.Add(current.name);
				ids.Add(GetTargetId(current.gameObject));
				active.Add(current.gameObject.activeInHierarchy);
			}

			names.Reverse();
			active.Reverse();
			ids.Reverse();
			row.hierarchyIds = ids.ToArray();
			row.hierarchy = names.ToArray();
			row.hierarchyActive = active.ToArray();
		}

		private struct ClientDependencyInfo
		{
			public string[] names;
			public bool[] available;
			public bool allServices;
		}

		private static ClientDependencyInfo GetClientDependencyInfo(IInitializableEditorOnly client)
		{
			var parameterTypes = GetInitParameterTypes(client);
			var result = new ClientDependencyInfo
			{
				names = new string[parameterTypes.Length],
				available = new bool[parameterTypes.Length],
				allServices = parameterTypes.Length > 0
			};

			for(int i = 0; i < parameterTypes.Length; i++)
			{
				result.names[i] = TypeUtility.ToString(parameterTypes[i]);

				// An initializer assigns every Init argument itself; what it would provide is not something that can be
				// evaluated without the Editor, so the arguments are given the benefit of the doubt.
				result.available[i] = client.HasInitializer || IsService(client, parameterTypes[i]);
				result.allServices &= ServiceUtility.IsServiceDefiningType(parameterTypes[i]);
			}

			return result;
		}

		/// <summary>
		/// Gets the types of the Init arguments of the client.
		/// </summary>
		/// <remarks>
		/// The Editor reads them from <c>InitializerEditorUtility</c>, which a build does not have. They are the
		/// type arguments of the <c>IInitializer&lt;TClient, ...&gt;</c> interface of the client's initializer, or else
		/// of the <c>IInitializable&lt;...&gt;</c> interface that the client implements.
		/// </remarks>
		private static Type[] GetInitParameterTypes(IInitializableEditorOnly client)
		{
			if(client.Initializer is { } initializer)
			{
				var initializerArguments = GetGenericArguments(initializer.GetType(), "IInitializer`");
				if(initializerArguments.Length > 1)
				{
					return initializerArguments.Skip(1).ToArray();
				}
			}

			return GetGenericArguments(client.GetType(), "IInitializable`");
		}

		private static Type[] GetGenericArguments(Type type, string interfaceNamePrefix)
		{
			Type[] result = Type.EmptyTypes;
			foreach(var interfaceType in type.GetInterfaces())
			{
				if(interfaceType.IsGenericType
					&& interfaceType.Namespace is "Sisus.Init"
					&& interfaceType.Name.StartsWith(interfaceNamePrefix, StringComparison.Ordinal))
				{
					var arguments = interfaceType.GetGenericArguments();
					if(arguments.Length > result.Length)
					{
						result = arguments;
					}
				}
			}

			return result;
		}

		/// <summary>
		/// The part of <c>EditorServiceTagUtility.IsService</c> that applies while the game is running.
		/// </summary>
		private static bool IsService(object client, Type dependencyType)
		{
			if(ServiceAttributeUtility.ContainsDefiningType(dependencyType)
				|| ServiceInjector.services.ContainsKey(dependencyType)
				|| ServiceInjector.TryGetUninitializedServiceInfo(dependencyType, out _))
			{
				return true;
			}

			Find.In(client, out Transform clientTransform);

			var activeInstances = Service.ActiveInstancesEditorOnly;
			lock(activeInstances)
			{
				foreach(var activeInstance in activeInstances)
				{
					if(activeInstance.definingType != dependencyType)
					{
						continue;
					}

					var clients = activeInstance.ToClients;
					if(clients is Clients.Everywhere || (clientTransform && activeInstance.Registerer && Service.IsAccessibleTo(clientTransform, activeInstance.Registerer, clients)))
					{
						return true;
					}
				}
			}

			return false;
		}

		private static Type[] GetDefiningTypes(Service.ActiveServiceInfo serviceInfo)
		{
			var service = serviceInfo.ServiceOrProvider;
			if(service == Null)
			{
				return serviceInfo.definingType is { } definingTypeOfNullService ? new[] { definingTypeOfNullService } : Array.Empty<Type>();
			}

			if(serviceInfo.Registerer is Services services)
			{
				return services.providesServices.Where(IsDefinitionForService).Select(x => x.DefiningType).Where(x => x is not null).ToArray();

				bool IsDefinitionForService(ServiceDefinition definition)
				{
					if(ReferenceEquals(definition.service, service))
					{
						return true;
					}

					if(definition.service is IWrapper wrapper)
					{
						return ReferenceEquals(wrapper.WrappedObject, service);
					}

					if(definition.service is IInitializer initializer)
					{
						return ReferenceEquals(initializer.Target, service);
					}

					return false;
				}
			}

			if(serviceInfo.Registerer is ServiceTag serviceTag)
			{
				return serviceTag.DefiningType is { } definingTypeOfServiceTag ? new[] { definingTypeOfServiceTag } : Array.Empty<Type>();
			}

			// The Editor can look up every type that the service is defined as; a build only knows the one that it was registered as.
			return serviceInfo.definingType is { } definingType ? new[] { definingType } : Array.Empty<Type>();
		}

		private static bool TryGetUnityObject(object obj, out Object unityObject)
		{
			unityObject = obj as Object;
			if(unityObject is not null)
			{
				return true;
			}

			if(obj is not null && Find.WrapperOf(obj, out IWrapper wrapper))
			{
				unityObject = wrapper as Object;
				return unityObject is not null;
			}

			return false;
		}

		private static bool IsAlreadyListed(ServiceInfo serviceInfo, HashSet<Type> listedTypes)
		{
			if(serviceInfo.concreteType is { } concreteType && listedTypes.Contains(concreteType))
			{
				return true;
			}

			foreach(var definingType in serviceInfo.definingTypes)
			{
				if(listedTypes.Contains(definingType))
				{
					return true;
				}
			}

			return false;
		}

		private static void MarkListed(ServiceInfo serviceInfo, HashSet<Type> listedTypes)
		{
			if(serviceInfo.concreteType is { } concreteType)
			{
				listedTypes.Add(concreteType);
			}

			foreach(var definingType in serviceInfo.definingTypes)
			{
				listedTypes.Add(definingType);
			}
		}

		private static string GetPendingKey(ServiceInfo serviceInfo) => serviceInfo.ConcreteOrDefiningType?.FullName ?? serviceInfo.classWithAttribute.FullName;

		/// <summary>
		/// The name that the types in a stack trace are matched against.
		/// </summary>
		internal static string GetTypeName([AllowNull] Type type)
			=> type is null ? "" : (type.IsGenericType ? type.GetGenericTypeDefinition() : type).FullName ?? "";

		internal static string GetTargetId([AllowNull] object target) => target switch
		{
			null => "null",
			Object unityObject => GetEntityIdString(unityObject),
			_ => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(target).ToString()
		};

		internal static string GetEntityIdString(Object unityObject)
		{
			#if UNITY_6000_4_OR_NEWER
			return unityObject.GetEntityId().ToString();
			#else
			return unityObject.GetInstanceID().ToString();
			#endif
		}

		/// <summary>
		/// A stand-in for <c>ObjectNames.NicifyVariableName</c>, which a build does not have.
		/// </summary>
		internal static string Nicify(string name)
		{
			if(string.IsNullOrEmpty(name))
			{
				return "";
			}

			var builder = new StringBuilder(name.Length + 4);
			builder.Append(char.ToUpperInvariant(name[0]));
			for(int i = 1; i < name.Length; i++)
			{
				var c = name[i];
				if(char.IsUpper(c) && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]) && char.IsUpper(name[i - 1]))))
				{
					builder.Append(' ');
				}

				builder.Append(c);
			}

			return builder.ToString();
		}

		internal static string StripRichText(string text)
		{
			if(string.IsNullOrEmpty(text) || text.IndexOf('<') < 0)
			{
				return text ?? "";
			}

			var builder = new StringBuilder(text.Length);
			bool inTag = false;
			foreach(var c in text)
			{
				if(c == '<')
				{
					inTag = true;
				}
				else if(c == '>' && inTag)
				{
					inTag = false;
				}
				else if(!inTag)
				{
					builder.Append(c);
				}
			}

			return builder.ToString();
		}
	}
}
#endif