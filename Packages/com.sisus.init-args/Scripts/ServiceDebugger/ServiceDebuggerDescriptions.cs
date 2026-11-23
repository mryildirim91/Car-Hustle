#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using static Sisus.NullExtensions;

namespace Sisus.Init.Internal
{
	/// <summary>
	/// Builds the texts that the Service Debugger window displays for services and clients.
	/// <para>
	/// The window builds them for the objects of the Editor itself, and the <see cref="ServiceDebuggerSnapshotBuilder"/>
	/// builds them for the objects of a Development Build, which are then sent to the window over the player
	/// connection. Both do so using the methods of this class, so that a service looks exactly the same whether
	/// it is running inside the Editor or inside a build.
	/// </para>
	/// </summary>
	internal static class ServiceDebuggerDescriptions
	{
		/// <summary>
		/// The number of seconds that creation of a service, or initialization of a client, can be in progress
		/// before it is considered to be stalled.
		/// </summary>
		public const double StalledAfterSeconds = 10d;

		/// <summary>
		/// The number of seconds after which the time spent waiting is added to the status text.
		/// </summary>
		public const double ShowElapsedTimeAfterSeconds = 2d;

		public const string UninitializedServiceTooltip =
			"No instance of the service exists yet.\n\n"
			+ "Services defined using the [Service] attribute are created when the application starts, so in Edit Mode none of them have been created.";

		public const string EverywhereClientsText = nameof(Clients.Everywhere);

		public const string ClientStatusTooltip =
			"The current initialization state of the client.\n\n" +
			"Uninitialized: no services have been injected to the client.\n\n" +
			"Initializing: client is currently in the process of being initialized.\n\n" +
			"Initialized: client has successfully received all services.\n\n" +
			"Failed: an exception was thrown during initialization, or an Initializer was unable to provide the client with all of its Init arguments.";

		public static readonly Color ActiveStatusColor = new(0.45f, 0.85f, 0.45f);
		public static readonly Color LazyDependencyTint = new(0.65f, 0.65f, 0.65f);
		public static readonly string MissingDependencyColorTag = "<color=#" + ColorUtility.ToHtmlStringRGB(Color.red) + ">";
		public static readonly string AvailableDependencyColorTag = "<color=#" + ColorUtility.ToHtmlStringRGB(ActiveStatusColor) + ">";
		public static readonly string AmbiguousDependencyColorTag = "<color=#" + ColorUtility.ToHtmlStringRGB(new Color(1f, 0.82f, 0f)) + ">";
		public static readonly string LazyDependencyColorTag = "<color=#" + ColorUtility.ToHtmlStringRGB(LazyDependencyTint) + ">";

		/// <summary>
		/// Builds the "ConcreteType (as DefiningTypes)" label that services are named by, the same way that
		/// <see cref="Service.ActiveServiceInfo.Setup"/> builds it for the ones that have an instance.
		/// </summary>
		internal static string BuildServiceLabel([AllowNull] Type concreteType, [DisallowNull] Type[] definingTypes)
		{
			if(concreteType is null)
			{
				return definingTypes.Length > 0 ? JoinTypeNames(definingTypes) : "Unknown Service";
			}

			var concreteTypeName = TypeUtility.ToString(concreteType);
			if(definingTypes.Length is 0 || (definingTypes.Length is 1 && definingTypes[0] == concreteType))
			{
				return concreteTypeName;
			}

			return concreteTypeName + " <color=#808080>(as " + JoinTypeNames(definingTypes) + ")</color>";
		}

		internal static string JoinTypeNames(Type[] types)
		{
			var stringBuilder = new StringBuilder();
			for(int i = 0; i < types.Length; i++)
			{
				if(i > 0)
				{
					stringBuilder.Append(", ");
				}

				stringBuilder.Append(TypeUtility.ToString(types[i]));
			}

			return stringBuilder.ToString();
		}

		/// <summary>
		/// Gets the text to display for the service, falling back to its type name if
		/// <see cref="Service.ActiveServiceInfo.Setup"/> had nothing to build a label out of.
		/// </summary>
		internal static string GetServiceLabelText(Service.ActiveServiceInfo serviceInfo)
			=> serviceInfo.Label.text is { Length: > 0 } labelText ? labelText
			: (serviceInfo.definingType ?? serviceInfo.ConcreteType) is { } type ? TypeUtility.ToString(type)
			: "Unknown Service";

		/// <summary>
		/// Gets the type that the service should be presented as.
		/// </summary>
		/// <remarks>
		/// A <see cref="ServiceWrapper"/> is the component that a <see cref="Services"/> component adds to hold
		/// a service which is a plain C# object. It is hidden in the Inspector because it is an implementation
		/// detail, so naming a row after it would only be confusing; what the row is about is the object it
		/// holds. Wrappers that the user wrote are left alone - those are components they chose and can see.
		/// </remarks>
		[return: MaybeNull]
		internal static Type GetPresentedType(Service.ActiveServiceInfo serviceInfo)
			=> serviceInfo.ServiceOrProvider is ServiceWrapper serviceWrapper && serviceWrapper
			? serviceWrapper.WrappedObjectType ?? serviceWrapper.WrappedObject?.GetType() ?? serviceInfo.ConcreteType
			: serviceInfo.ConcreteType;

		/// <summary>
		/// Gets the text describing why initialization of the service failed.
		/// </summary>
		/// <param name="serviceInfo"> Information about the service whose initialization failed. </param>
		/// <param name="summarizeExceptions">
		/// If <see langword="true"/>, the exception that caused the failure is described by its type and its
		/// message only; if <see langword="false"/>, it is included in full, stack trace and all.
		/// <para>
		/// A stack trace is of no use in a tooltip - it just pushes everything that explains the failure out
		/// of view - but it is exactly what is wanted when the details get copied to the clipboard.
		/// </para>
		/// </param>
		internal static string GetInitFailDetails(Service.ActiveServiceInfo serviceInfo, bool summarizeExceptions)
		{
			if(serviceInfo.InitFailException is not { } exception)
			{
				return serviceInfo.Label.tooltip;
			}

			var message = exception.Message;
			if(exception.InnerException is not { } innerException)
			{
				return message;
			}

			// The messages generated for InitializerThrewException and its kind embed the exception that caused
			// the failure in full; only its summary is substituted in its place, when one was asked for.
			var exceptionInFull = innerException.ToString();
			if(message.Contains(exceptionInFull))
			{
				return summarizeExceptions ? message.Replace(exceptionInFull, InitializerUtility.GetExceptionSummary(innerException)) : message;
			}

			// The message generated for ExceptionWasThrown, on the other hand, only states that an exception was
			// thrown, without saying anything about it, so the exception itself is the only thing that explains
			// the failure, and it goes first. Appending it left it below the service info and the help URL, out
			// of view in a tooltip - and in Play Mode the overlay is clipped to the window, cutting it off.
			var cause = GetCause(innerException);
			return (summarizeExceptions ? InitializerUtility.GetExceptionSummary(cause) : cause.ToString()) + "\n\n" + message;
		}

		/// <summary>
		/// Peels off the exceptions that the runtime wraps around the one that actually caused a failure.
		/// </summary>
		/// <remarks>
		/// A service whose constructor throws reaches us as a <see cref="TargetInvocationException"/>, because the
		/// constructor is executed via reflection, and awaiting a faulted task can wrap that in an
		/// <see cref="AggregateException"/> in turn. Neither says anything about what went wrong - the first one
		/// only that an invocation target threw - so neither is worth the first line of a tooltip.
		/// </remarks>
		/// <param name="exception"> The exception that was recorded when initialization failed. </param>
		/// <returns> The innermost exception that is not just a wrapper; never <see langword="null"/>. </returns>
		internal static Exception GetCause([DisallowNull] Exception exception)
		{
			for(var wrapped = GetWrappedException(exception); wrapped is not null; wrapped = GetWrappedException(exception))
			{
				exception = wrapped;
			}

			return exception;

			// Returns null once nothing is left to unwrap. An AggregateException that holds more than one
			// exception is not a wrapper around a single cause, so it is left alone; GetExceptionSummary still
			// names it, and the innermost exception under it.
			static Exception GetWrappedException(Exception wrapper) => wrapper switch
			{
				TargetInvocationException { InnerException: { } wrappedByReflection } => wrappedByReflection,
				AggregateException aggregateException when aggregateException.InnerExceptions.Count is 1 => aggregateException.InnerExceptions[0],
				_ => null
			};
		}

		/// <summary>
		/// Gets the tooltip shown in the Status column for a service whose initialization has failed.
		/// </summary>
		/// <remarks>
		/// The column itself only names the reason - "Exception Was Thrown", say - so the details begin with
		/// the exception that caused the failure, and the service info and the help URL follow it.
		/// </remarks>
		/// <param name="initFailDetails"> Text describing why initialization of the service failed. </param>
		internal static string GetInitFailTooltip(string initFailDetails)
			=> initFailDetails.Length > 0 ? initFailDetails : "Service initialization failed.";

		/// <summary>
		/// Gets the text shown in place of the reason for a client's initialization failure, in the rare case
		/// that no reason has been recorded for it.
		/// </summary>
		/// <remarks>
		/// The reason is recorded by the client, or by its initializer, at the moment initialization fails,
		/// so it can be missing if the failure took place before either of them had a chance to record it -
		/// after a domain reload, say. The Inspector's init failed help box falls back to the same explanation.
		/// </remarks>
		internal static string GetUnrecordedInitFailDetails([AllowNull] object client)
			=> "Initialization of " + TypeUtility.ToString(client?.GetType()) + " failed. See the Console for more information.";

		/// <summary>
		/// Gets the label and the tooltip for the Via column, describing how the service was registered.
		/// </summary>
		internal static (string Label, string Tooltip) GetVia(Service.ActiveServiceInfo serviceInfo)
		{
			var registerer = serviceInfo.Registerer;

			switch(serviceInfo.RegistererType)
			{
				case Service.RegistererType.ServicesComponent:
					return ("Services", registerer ? $"Registered via a Services component on '{registerer.name}'." : "Registered via a Services component.");
				case Service.RegistererType.ServiceTag:
					return ("Service Tag", registerer ? $"Registered via a Service Tag on '{registerer.name}'." : "Registered via a Service Tag.");
				case Service.RegistererType.ServiceAttribute:
					if(TryGetServiceAttributeInfo(serviceInfo, out var serviceAttributeInfo))
					{
						return GetServiceAttributeVia(serviceAttributeInfo);
					}

					return ("[Service]", "Registered via the [Service] attribute.");
				case Service.RegistererType.EditorServiceAttribute:
					return ("[EditorService]", "Registered via the [EditorService] attribute.");
			}

			// RegistererType is only ServiceAttribute for services that the service injector creates during its
			// initialization pass. Services with LazyInit, and ones that are loaded from a scene, get registered
			// after that pass has finished, and are reported as Manual even though a [Service] attribute is what
			// set them up; so ask the attribute registry before taking Manual at face value.
			if(TryGetServiceAttributeInfo(serviceInfo, out var lateRegisteredServiceInfo))
			{
				return GetServiceAttributeVia(lateRegisteredServiceInfo);
			}

			return ("Manual", registerer ? $"Registered manually by '{registerer.name}'." : "Registered manually.");
		}

		internal static bool TryGetServiceAttributeInfo(Service.ActiveServiceInfo activeServiceInfo, out ServiceInfo serviceInfo)
		{
			if(activeServiceInfo.definingType is { } definingType && ServiceAttributeUtility.TryGetInfoForDefiningType(definingType, out serviceInfo))
			{
				return true;
			}

			if(activeServiceInfo.ConcreteType is { } concreteType)
			{
				if(ServiceAttributeUtility.concreteTypes.TryGetValue(concreteType, out serviceInfo))
				{
					return true;
				}

				if(concreteType.IsGenericType && ServiceAttributeUtility.concreteTypes.TryGetValue(concreteType.GetGenericTypeDefinition(), out serviceInfo))
				{
					return true;
				}
			}

			serviceInfo = null;
			return false;
		}

		/// <summary>
		/// Gets the label and the tooltip describing where a service registered using the <see cref="ServiceAttribute"/>
		/// gets its instance from - which is decided by the options given to the attribute, and by the type of service
		/// provider that the class with the attribute is, rather than by the attribute itself.
		/// </summary>
		internal static (string Label, string Tooltip) GetServiceAttributeVia(ServiceInfo serviceInfo)
		{
			var via = GetServiceAttributeViaWithoutLifetime(serviceInfo);

			if(serviceInfo.IsTransient)
			{
				return (via.Label, via.Tooltip + "\n\nA separate instance is created for each client (transient).");
			}

			if(serviceInfo.LazyInit)
			{
				return (via.Label, via.Tooltip + "\n\nThe service is only created once something first requests it (LazyInit).");
			}

			return via;
		}

		internal static (string Label, string Tooltip) GetServiceAttributeViaWithoutLifetime(ServiceInfo serviceInfo)
		{
			// Where the instance comes from is decided first by the load method, then by the kind of reference that
			// was given to the attribute, and only then by what the class with the attribute is.
			switch(serviceInfo.loadMethod)
			{
				case LoadMethod.FindFromScene:
					return ("Find From Scene", "[Service(FindFromScene = true)]\n\nThe instance is located from the loaded scenes.");
				case LoadMethod.LoadScene:
					return ("Load Scene", serviceInfo.SceneName is { Length: > 0 } sceneName
						? $"[Service(LoadScene = \"{sceneName}\")]\n\nThe scene is loaded if it is not loaded already, and the instance is located from it."
						: "[Service(LoadScene = ...)]\n\nThe scene is loaded if it is not loaded already, and the instance is located from it.");
			}

			switch(serviceInfo.referenceType)
			{
				case ReferenceType.ResourcePath:
					return ("Resource Path", $"[Service(ResourcePath = \"{serviceInfo.ResourcePath}\")]\n\nThe asset is loaded from Resources.");
				#if UNITY_ADDRESSABLES_1_17_4_OR_NEWER
				case ReferenceType.AddressableKey:
					return ("Addressable", $"[Service(AddressableKey = \"{serviceInfo.AddressableKey}\")]\n\nThe asset is loaded from the Addressable registry.");
				#endif
				#if UNITY_ENTITIES && !INIT_ARGS_DISABLE_ECS_SUPPORT
				case ReferenceType.World:
					return ("ECS World", "[Service]\n\nThe service is an ECS world, or a system belonging to one.");
				#endif
				case ReferenceType.DirectReference:
					return ("Direct Reference", "[Service]\n\nThe instance comes from a reference that was assigned to the attribute.");
			}

			var classWithAttribute = TypeUtility.ToString(serviceInfo.classWithAttribute);

			switch(serviceInfo.serviceProviderType)
			{
				case ServiceProviderType.ServiceInitializer:
					return ("Service Initializer", $"The instance is created by {classWithAttribute}.");
				case ServiceProviderType.ServiceInitializerAsync:
					return ("Service Initializer (Async)", $"The instance is created asynchronously by {classWithAttribute}.");
				case ServiceProviderType.Initializer:
					return ("Initializer", $"The instance is created by the initializer {classWithAttribute}.");
				case ServiceProviderType.Wrapper:
					return ("Wrapper", $"The instance is the object wrapped by {classWithAttribute}.");
				case ServiceProviderType.IValueProviderT:
				case ServiceProviderType.IValueByTypeProvider:
				case ServiceProviderType.IValueProvider:
					return ("Value Provider", $"The instance is provided by {classWithAttribute}.");
				case ServiceProviderType.IValueProviderAsyncT:
				case ServiceProviderType.IValueByTypeProviderAsync:
				case ServiceProviderType.IValueProviderAsync:
					return ("Value Provider (Async)", $"The instance is provided asynchronously by {classWithAttribute}.");
			}

			switch(serviceInfo.loadMethod)
			{
				case LoadMethod.Instantiate:
					return ("Instantiate", "[Service]\n\nThe instance is created by cloning an asset.");
				case LoadMethod.Load:
					return ("Load Asset", "[Service]\n\nThe asset is loaded and registered as the service directly.");
			}

			// Nothing above applies, so the service injector creates the instance itself.
			return ("New Instance", "[Service]\n\n" + GetNewInstanceDescription(serviceInfo.concreteType));
		}

		internal static string GetNewInstanceDescription([AllowNull] Type concreteType)
		{
			if(concreteType is null)
			{
				return "A new instance is created automatically.";
			}

			if(typeof(Component).IsAssignableFrom(concreteType))
			{
				return "A new instance is added as a component on the 'Global Services' GameObject.";
			}

			if(typeof(ScriptableObject).IsAssignableFrom(concreteType))
			{
				return "A new instance is created using ScriptableObject.CreateInstance.";
			}

			return "A new instance is created by calling its constructor.";
		}

		/// <summary>
		/// Builds the same "ConcreteType (DefiningTypes)" label that
		/// <see cref="Service.ActiveServiceInfo.Setup"/> builds for services that do have an instance.
		/// </summary>
		internal static string GetPendingServiceLabelText(ServiceInfo serviceInfo)
			=> serviceInfo.concreteType is null && serviceInfo.definingTypes.Length is 0
			? TypeUtility.ToString(serviceInfo.classWithAttribute)
			: BuildServiceLabel(serviceInfo.concreteType, serviceInfo.definingTypes);

		internal static string GetPendingServiceStatus(ServiceInjector.PendingServiceInfo pendingService, out string tooltip)
		{
			// An instance created without its constructor having been executed is the shape a service takes while
			// it waits for constructor arguments, so say so rather than leaving "no instance" implied.
			var instanceNote = pendingService.HasUninitializedInstance
				? "\n\nAn instance of the service exists, but its constructor has not been executed yet."
				: "";

			switch(pendingService.State)
			{
				case ServiceInjector.PendingServiceState.ResolvingDependencies:
					tooltip = "Creation of the service has started, but it is waiting for services it depends on:\n"
						+ JoinTypeNames(pendingService.UnresolvedDependencies)
						+ "\n\nIf this never changes, one of those never finishes being created." + instanceNote;
					return "Resolving Dependencies";
				case ServiceInjector.PendingServiceState.Initializing:
					tooltip = "Creation of the service has started, but has not finished.\n\nIf this never changes, whatever creates the service never completes - an asynchronous service initializer whose task is never resolved, for example." + instanceNote;
					return "Initializing";
				default:
					tooltip = "Nothing has requested the service yet, so it has not been created.\n\nServices with LazyInit, transient services and open generic services are only created on demand." + instanceNote;
					return "Lazy Init";
			}
		}

		internal static string GetPendingServiceDependencies(ServiceInjector.PendingServiceInfo pendingService, IReadOnlyDictionary<Type, ServiceInjector.PendingServiceState> pendingServiceStatesByType, out string tooltip)
		{
			var dependencies = pendingService.Dependencies;
			if(dependencies.Length is 0)
			{
				tooltip = "The service does not receive any Init arguments.";
				return "";
			}

			var text = new StringBuilder();
			var tooltipBuilder = new StringBuilder();

			for(int i = 0; i < dependencies.Length; i++)
			{
				var dependency = dependencies[i];
				var name = TypeUtility.ToString(dependency);
				bool unresolved = Array.IndexOf(pendingService.UnresolvedDependencies, dependency) is not -1;

				// A dependency that is merely waiting to be requested - LazyInit, transient or open generic, and
				// not yet asked for by anything - is not "being created" at all, so it would be misleading to tint
				// it the same red as a dependency whose creation has actually started but not finished.
				bool isLazy = unresolved && pendingServiceStatesByType.TryGetValue(dependency, out var dependencyState)
					&& dependencyState is ServiceInjector.PendingServiceState.Lazy;

				if(i > 0)
				{
					text.Append(", ");
					tooltipBuilder.Append('\n');
				}

				if(isLazy)
				{
					text.Append(LazyDependencyColorTag).Append(name).Append("</color>");
				}
				else if(unresolved)
				{
					text.Append(MissingDependencyColorTag).Append(name).Append("</color>");
				}
				else
				{
					text.Append(name);
				}

				tooltipBuilder.Append(name).Append(": ").Append(isLazy ? "Lazy Init (not created yet, nothing has requested it)" : unresolved ? "Still being created" : "Available");
			}

			tooltip = tooltipBuilder.ToString();
			return text.ToString();
		}

		/// <summary>
		/// Builds a lookup that maps every type a pending service is known by to the <see cref="ServiceInjector.PendingServiceState"/>
		/// of that service, so that a dependency listed in another service's <see cref="GetPendingServiceDependencies"/>
		/// can be told apart as either merely lazy (not yet requested by anything) or actually in the process of being created.
		/// </summary>
		internal static Dictionary<Type, ServiceInjector.PendingServiceState> BuildPendingServiceStateLookup(List<ServiceInjector.PendingServiceInfo> pendingServices)
		{
			var lookup = new Dictionary<Type, ServiceInjector.PendingServiceState>();
			foreach(var pendingService in pendingServices)
			{
				var serviceInfo = pendingService.ServiceInfo;
				if(serviceInfo.concreteType is { } concreteType)
				{
					lookup[concreteType] = pendingService.State;
				}

				foreach(var definingType in serviceInfo.definingTypes)
				{
					lookup[definingType] = pendingService.State;
				}
			}

			return lookup;
		}

		internal static string GetAvailabilityTooltip(Clients toClients) => toClients switch
		{
			Clients.InGameObject => "Available to clients on the same GameObject.",
			Clients.InChildren => "Available to clients on the same GameObject, or any of its children.",
			Clients.InParents => "Available to clients on the same GameObject, or any of its parents.",
			Clients.InHierarchyRootChildren => "Available to clients under the root of the same hierarchy.",
			Clients.InScene => "Available to clients in the same scene.",
			Clients.InAllScenes => "Available to clients in all scenes.",
			Clients.Everywhere => "Available to all clients, including ones that do not belong to any scene.",
			_ => "Unknown availability."
		};

		/// <summary>
		/// Gets the types of the Init arguments that a service which has no instance yet is going to receive.
		/// </summary>
		internal static string GetInitParameterTypes([AllowNull] Type concreteType, out string tooltip)
		{
			if(concreteType is not { ContainsGenericParameters: false })
			{
				tooltip = "Which Init arguments the service receives is only known once its concrete type is.";
				return "";
			}

			// The first set is the one that would be used to initialize the service; the rest are alternatives.
			foreach(var parameterTypes in ServiceInjector.GetParameterTypesForAllInitMethods(concreteType))
			{
				if(parameterTypes.Length is 0)
				{
					continue;
				}

				var tooltipBuilder = new StringBuilder();
				for(int i = 0; i < parameterTypes.Length; i++)
				{
					if(i > 0)
					{
						tooltipBuilder.Append('\n');
					}

					tooltipBuilder.Append(TypeUtility.ToString(parameterTypes[i]));
				}

				tooltip = tooltipBuilder.ToString();
				return JoinTypeNames(parameterTypes);
			}

			tooltip = "The service does not receive any Init arguments.";
			return "";
		}

		/// <summary>
		/// Gets the status of a service that is waiting to be created, taking into account how long it has been waiting.
		/// </summary>
		/// <param name="pendingService"> The service that is waiting to be created. </param>
		/// <param name="pendingSeconds"> For how many seconds creation of the service has been in progress. </param>
		/// <param name="tooltip"> Text that explains the status. </param>
		/// <param name="isStalled">
		/// <see langword="true"/> if creation of the service has been in progress for so long that it is probably
		/// never going to complete; otherwise, <see langword="false"/>.
		/// </param>
		internal static string GetPendingServiceStatus(ServiceInjector.PendingServiceInfo pendingService, double pendingSeconds, out string tooltip, out bool isStalled)
		{
			var status = GetPendingServiceStatus(pendingService, out tooltip);
			isStalled = false;

			// A service that is waiting for something to request it is not waiting for anything to complete.
			if(pendingService.State is ServiceInjector.PendingServiceState.Lazy)
			{
				return status;
			}

			if(pendingSeconds >= StalledAfterSeconds)
			{
				isStalled = true;
				tooltip = "Stalled: creation of the service has been in progress for " + FormatSeconds(pendingSeconds) + " without completing.\n\n" + tooltip;
				return status + " (" + FormatSeconds(pendingSeconds) + ")";
			}

			return pendingSeconds >= ShowElapsedTimeAfterSeconds ? status + " (" + FormatSeconds(pendingSeconds) + ")" : status;
		}

		internal static string FormatSeconds(double seconds) => seconds < 100d ? seconds.ToString("0.#") + " s" : Mathf.RoundToInt((float)seconds) + " s";

		internal static string GetClientInitStateText(InitState initState) => initState switch
		{
			InitState.Uninitialized => "Uninitialized",
			InitState.Initializing => "Initializing",
			InitState.Initialized => "Initialized",
			InitState.Failed => "Failed",
			_ => initState.ToString()
		};

		/// <summary>
		/// Gets the text for the Status column of a client, taking into account how long it has been initializing.
		/// </summary>
		internal static string GetClientStatus(InitState initState, double initializingSeconds, out bool isStalled)
		{
			var status = GetClientInitStateText(initState);
			isStalled = false;
			if(initState is not InitState.Initializing)
			{
				return status;
			}

			if(initializingSeconds >= StalledAfterSeconds)
			{
				isStalled = true;
				return status + " (" + FormatSeconds(initializingSeconds) + ")";
			}

			return initializingSeconds >= ShowElapsedTimeAfterSeconds ? status + " (" + FormatSeconds(initializingSeconds) + ")" : status;
		}

		internal static string GetClientStatusTooltip(bool isStalled, double initializingSeconds)
			=> isStalled
			? "Stalled: initialization of the client has been in progress for " + FormatSeconds(initializingSeconds) + " without completing. "
				+ "Most likely an asynchronous service that it depends on is never becoming available.\n\n" + ClientStatusTooltip
			: ClientStatusTooltip;

		/// <summary>
		/// The label and the tooltip for the Via column, describing how a client receives its Init arguments.
		/// </summary>
		internal static (string Label, string Tooltip) GetClientVia(bool hasInitializer, [AllowNull] string initializerTypeName, int argumentCount, bool allArgumentsAreServices, InitState initState, bool nullArgumentGuardDisabled, bool waitForServices)
		{
			if(hasInitializer)
			{
				return ("Initializer", initializerTypeName is not null
					? "Init arguments are provided by the " + initializerTypeName + " component."
					: "Init arguments are provided by an Initializer component.");
			}

			if(argumentCount is 0)
			{
				return ("-", "The client has no Init arguments.");
			}

			if(allArgumentsAreServices)
			{
				return ("Services", "All Init arguments of the client are services, and get injected to it automatically.");
			}

			// An initializer removes itself once it has initialized its target (see
			// IInitializer.IsRemovedAfterTargetInitialized), so in Play Mode there is usually nothing left of
			// it, and the client having reached Initialized is the only evidence that one ever existed.
			if(initState is InitState.Initialized)
			{
				return ("Initializer", "Init arguments have been provided to the client by an Initializer, which has since removed itself.\n\nThis is inferred from the client having been initialized even though not all of its Init arguments are services. Arguments passed programmatically, using AddComponent, Instantiate or new GameObject, look the same.");
			}

			if(nullArgumentGuardDisabled)
			{
				return ("Disabled", "Null Argument Guard is disabled for this client - on its Initializer, via [Init(NullArgumentGuard = NullArgumentGuard.None)], or from the Init section's context menu - so no claim is made about how its Init arguments are provided.");
			}

			if(waitForServices)
			{
				return ("Wait For Services", "The client has been configured, via [Init(WaitForServices = true)], to wait until all its Init arguments are available as services before initializing itself, instead of receiving them manually.");
			}

			return ("Manual", "Init arguments are provided to the client manually.");
		}

		/// <summary>
		/// The client's Init arguments as a comma-separated list, with the ones that can not be provided
		/// to it tinted red.
		/// </summary>
		/// <param name="tintGreen">
		/// Whether every dependency should be tinted green, because the client's Status has already reached
		/// Initialized (or, for a service, Active) - at which point every one of them is known to be resolved.
		/// </param>
		/// <param name="ambiguous">
		/// Specifies which of the dependencies are services that the client has access to multiple
		/// instances of with the same proximity; they are tinted yellow. Can be <see langword="null"/>.
		/// </param>
		internal static string GetClientDependencies([AllowNull] string[] names, [AllowNull] bool[] available, bool nullArgumentGuardDisabled, InitState initState, bool tintGreen, [AllowNull] bool[] ambiguous = null)
		{
			int count = names?.Length ?? 0;
			if(count is 0)
			{
				return "";
			}

			var stringBuilder = new StringBuilder();
			for(int i = 0; i < count; i++)
			{
				if(i > 0)
				{
					stringBuilder.Append(", ");
				}

				var name = names[i];

				if(IsAmbiguous(ambiguous, i))
				{
					stringBuilder.Append(AmbiguousDependencyColorTag).Append(name).Append("</color>");
				}
				else if(tintGreen)
				{
					stringBuilder.Append(AvailableDependencyColorTag).Append(name).Append("</color>");
				}
				else if(IsInitArgumentAvailable(available, i, nullArgumentGuardDisabled, initState))
				{
					stringBuilder.Append(name);
				}
				else
				{
					stringBuilder.Append(MissingDependencyColorTag).Append(name).Append("</color>");
				}
			}

			return stringBuilder.ToString();
		}

		internal static string GetClientDependenciesTooltip([AllowNull] string[] names, [AllowNull] bool[] available, bool nullArgumentGuardDisabled, InitState initState, bool tintGreen, [AllowNull] bool[] ambiguous = null)
		{
			int count = names?.Length ?? 0;
			if(count is 0)
			{
				return "The client has no Init arguments.";
			}

			if(nullArgumentGuardDisabled)
			{
				var guardDisabled = new StringBuilder();
				for(int i = 0; i < count; i++)
				{
					if(i > 0)
					{
						guardDisabled.Append('\n');
					}

					guardDisabled.Append(names[i]);
					if(IsAmbiguous(ambiguous, i))
					{
						guardDisabled.Append(": ").Append(AmbiguousMatchText);
					}
				}

				return guardDisabled.Append("\n\nNull Argument Guard is disabled for this client, so missing arguments are not highlighted.").ToString();
			}

			var stringBuilder = new StringBuilder();
			for(int i = 0; i < count; i++)
			{
				if(i > 0)
				{
					stringBuilder.Append('\n');
				}

				stringBuilder.Append(names[i]).Append(": ");
				stringBuilder.Append(IsAmbiguous(ambiguous, i) ? AmbiguousMatchText : tintGreen || IsInitArgumentAvailable(available, i, nullArgumentGuardDisabled, initState) ? "Available" : "Missing");
			}

			return stringBuilder.ToString();
		}

		private const string AmbiguousMatchText = "Service: Ambiguous Match";

		private static bool IsAmbiguous([AllowNull] bool[] ambiguous, int index) => ambiguous is not null && index < ambiguous.Length && ambiguous[index];

		private static bool IsInitArgumentAvailable([AllowNull] bool[] available, int index, bool nullArgumentGuardDisabled, InitState initState)
			=> nullArgumentGuardDisabled
			|| initState is InitState.Initialized
			|| (available is not null && index < available.Length && available[index]);
	}
}
#endif