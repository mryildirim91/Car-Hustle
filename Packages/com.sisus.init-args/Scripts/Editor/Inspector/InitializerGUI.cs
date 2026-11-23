//#define DEBUG_DISPOSE
#define DEBUG_REPAINT
//#define DEBUG_SET_UNFOLDED

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text;
using Sisus.Init.Internal;
using Sisus.Shared.EditorOnly;
using UnityEditor;
using UnityEditor.Presets;
using UnityEditorInternal;
using UnityEngine;
using Component = UnityEngine.Component;
using Object = UnityEngine.Object;
using static Sisus.Init.FlagsValues;

#if ODIN_INSPECTOR
using Sirenix.OdinInspector.Editor;
#endif

#if DEV_MODE && DEBUG && !INIT_ARGS_DISABLE_PROFILING
using UnityEngine.Profiling;
using Unity.Profiling;
#endif

namespace Sisus.Init.EditorOnly.Internal
{
	public delegate void AfterHeaderGUIHandler(Rect remainingRect, Editor initializerEditor);

	[InitializeOnLoad]
	public sealed class InitializerGUI : IDisposable
	{
		private const float IconWidth = 20f;
		/// <summary>
		/// Vertical distance from the top edge of the Init header's background to the top edge of its content.
		/// </summary>
		private const float HeaderContentOffsetY = 3f;

		public static bool ServicesShown
		{
			get => EditorPrefs.GetBool(ServiceVisibilityEditorPrefsKey, true);
			set => EditorPrefs.SetBool(ServiceVisibilityEditorPrefsKey, value);
		}

		public const string SetInitializerTargetOnScriptsReloadedEditorPrefsKey = "InitArgs.SetInitializerTarget";
		private const string ServiceVisibilityEditorPrefsKey = "InitArgs.InitializerServiceVisibility";
		private const string HideInitSectionUserDataKey = "hideInitSection";
		private const string ShowInitSectionUserDataKey = "showInitSection";
		private const string NullArgumentGuardUserDataKey = "nullArgumentGuard";
		private const string DefaultHeaderText = "Init";
		private const string ClientInitializedDuringOnAfterDeserializeText = "Client will be initialized during deserialization.";
		private static readonly GUIContent ClientInitializedDuringOnAfterDeserializeLabel = new(ClientInitializedDuringOnAfterDeserializeText);
		private const string ClientInitializedWhenBecomesActiveText = "Client will be initialized when it becomes active.";
		private static readonly GUIContent ClientInitializedWhenBecomesActiveLabel = new(ClientInitializedWhenBecomesActiveText, "Client will only receive its Init arguments once the game object becomes active.");

		private const string SomeDependenciesMissingText = "Some services that this object depends on are missing. <a href=\"https://docs.sisus.co/init-args/problems-and-solutions/client-not-receiving-services\">Help</a>";
		private static readonly GUIContent SomeDependenciesMissingLabel = new(SomeDependenciesMissingText, SomeDependenciesMissingTooltipNoInitializer);
		private const string SomeDependenciesMissingTooltipNoInitializer = "Potential fixes:\n- Register Missing Services\n- Change Service Availability\n- Attach an Initializer\n\nClick to Open Documentation";
		private const string SomeDependenciesMissingTooltipHasInitializer = "Potential fixes:\n- Register Missing Services\n- Change Service Availability\n- Assign Values Using Inspector\n- Select 'Wait For Service'\n\nClick to Open Documentation";

		private static readonly GUIContent ValueProviderValueMissingLabel = new("Some value providers can't provide a value. <a href=\"Help\">https://docs.sisus.co/init-args/problems-and-solutions/client-not-receiving-services/</a>",
			"Check that all the value providers has been configured properly.");
		
		private const string TargetHasMissingDependenciesHelpURL = "https://docs.sisus.co/init-args/problems-and-solutions/client-not-receiving-services/";
		/// <summary>
		/// Appended to the end of the messages in help boxes that open
		/// <see cref="TargetHasMissingDependenciesHelpURL"/> when clicked.
		/// </summary>
		private const string TargetHasMissingDependenciesHelpLink = " <a href=\"" + TargetHasMissingDependenciesHelpURL + "\">Help</a>";
		private static readonly GUIContent WrappedObjectNullWarningLabel = new(WrappedObjectNullWarningText, WrappedObjectNullWarningTooltipNoConstructorInjection);
		private const string WrappedObjectNullWarningText = "Wrapped object is null. <a href=\"https://docs.sisus.co/init-args/wrappers/wrapper/\">Help</a>";
		/// <summary>
		/// Shown when the wrapped class has no constructors that accept arguments, and can as such only be serialized by Unity, or created by the wrapper itself.
		/// </summary>
		private const string WrappedObjectNullWarningTooltipNoConstructorInjection = "Potential fixes:\n- Add [Serializable] to the wrapped class\n- Create the instance in a parameterless constructor of the wrapper and pass it to the base constructor.\n\nClick to Open Documentation";
		/// <summary>
		/// Shown when the wrapped class has constructors that accept arguments, and can as such be initialized using constructor injection.
		/// </summary>
		private const string WrappedObjectNullWarningTooltipConstructorInjection = "Fix by attaching an Initializer.\n\nClick to Open Documentation";
		private const string WrapperHelpURL = "https://docs.sisus.co/init-args/wrappers/wrapper/";

		private const string ClientInitFailedHelpURL = "https://docs.sisus.co/init-args/problems-and-solutions/client-not-receiving-services/";
		/// <summary>
		/// Appended to the end of the message in the help box that is drawn when initialization of a client has
		/// failed, so that the box advertises the documentation the same way the other help boxes do.
		/// </summary>
		private const string ClientInitFailedHelpLink = " <a href=\"" + ClientInitFailedHelpURL + "\">Help</a>";
		private const string ClientInitFailedTooltip = "Initialization of this component failed at runtime, so it never received all of its Init arguments.\n\nSee the Console for the full stack trace.\n\nClick to Open Documentation";

		private const string ClientWaitingForInitArgumentsText = "Waiting for Init arguments to become available...";
		private const string ClientWaitingForInitArgumentsTooltip = "The client has been temporarily disabled, so that its OnEnable, Start and Update event functions don't get executed before it has received all of its Init arguments.\n\nIt will be enabled again automatically once initialization has completed.";
		private static readonly GUIContent ClientWaitingForInitArgumentsLabel = new(ClientWaitingForInitArgumentsText, ClientWaitingForInitArgumentsTooltip);
		
		private const string IsUnfoldedUserDataKey = "initArgsUnfolded";
		private const string AddInitializerTooltip = "Attach an Initializer.\n\n" +
													 "An Initializer can be used to customize the Init arguments for this specific component using the Inspector.";
		private const string AddStateMachineInitializerTooltip = "Attach a State Machine Behaviour Initializer.\n\nThis can be used to customize the arguments received by the state machine behaviour during initialization.";
		private static readonly GUIContent useAwakeButtonLabel = new("  Use Awake", "Initialize target later during the Awake event when the game object becomes active?");
		private static readonly GUIContent useOnAfterDeserializeButtonLabel = new("  Use OnAfterDeserialize", "Initialize target earlier during the OnAfterDeserialize event before the game object becomes active?");
		private static readonly GUIContent nullAllowedLabel = new("Null", "No service was found for this argument, so null will be passed to the client's Init method.\n\nThe argument is allowed to be null, because the Init method parameter has a default value of null, is a nullable type, or has the [AllowNull] attribute.");
		private static readonly GUIContent notFoundLabel = new("Not Found", "No global service of type Service not found.\n\nIf this is a scene based service that only becomes available at runtime, you can attach an Initializer to this component and then select 'Wait For Service' from the Init argument's dropdown menu.");
		private static readonly GUIContent wrappedObjectNullLabel = new("Null", "Wrapped object is null");
		private const string notFoundTooltip = "No service of type {0} was found.\n\nYou can use [Service(typeof({0}))] to define a global service.\n\nIf {0} only becomes available at runtime, you can attach an Initializer to this component and select 'Wait For Service' from the Init argument's dropdown menu.";
		private static readonly Vector2 IconSize = new(16f, 16f);
		private static readonly GUILayoutOption[] guiLayoutOption = new GUILayoutOption[1];
		private static GUIStyle helpBoxTextStyle;
		/// <summary>
		/// Number of frames in the built-in "WaitSpin" animation that is used as the loading indicator.
		/// </summary>
		private const int LoadingIconFrameCount = 12;
		/// <summary>
		/// Rate at which the loading indicator advances to its next frame.
		/// </summary>
		private const double LoadingIconFramesPerSecond = 12d;
		private static Texture[] loadingIconFrames;
		private static readonly Dictionary<Type, bool> initSectionShownByType = new();

		public static InitializerGUI NowDrawing { get; private set; }

		public event Action<InitializerGUI> Changed;
		public event AfterHeaderGUIHandler AfterHeaderGUI;

		/// <summary>
		/// Scriptable object of the editor that owns this InitializerGUI (e.g. InitializerEditor, InitializableEditor, MultiInitializableEditor).
		/// </summary>
		private readonly SerializedObject ownerSerializedObject;
		private readonly Object[] targets; // E.g. Initializer, Animator
		private readonly object[] initializables; // E.g. MonoBehaviour<T...>, StateMachineBehaviour<T...>
		private bool isResponsibleForInitializerEditorLifetime;
		private readonly GameObject[] gameObjects;
		private readonly Object[] rootObjects; // e.g. GameObject[] or ScriptableObject[]
		private GUIStyle initArgsFoldoutBackgroundStyle;
		private GUIStyle initArgsFoldoutStyle;
		private GUIStyle noInitArgsLabelStyle;
		private readonly GUIContent addInitializerIcon = new();
		private readonly GUIContent addInitializerTooltipOnly = new();
		private bool addInitializerDisabled;
		private readonly GUIContent contextMenuIcon = new();
		private readonly GUIContent nullGuardDisabledIcon = new();
		private readonly GUIContent nullGuardPassedIcon = new();
		private readonly GUIContent nullGuardFailedIcon = new();

		/// <summary>
		/// Descriptions of Init arguments that are services, for which the client has access to multiple local
		/// services of the same type with the same proximity. Only populated in Edit Mode.
		/// </summary>
		private readonly List<string> ambiguousServiceWarnings = new(0);
		private string ambiguousServiceWarningsTooltip = "";

		/// <summary>
		/// Whether <see cref="ambiguousServiceWarnings"/> needs to be recalculated, because something that
		/// can affect them has changed. They are not recalculated every time that the GUI is drawn.
		/// </summary>
		private bool shouldUpdateAmbiguousServiceWarnings = true;
		private bool ambiguousServiceWarningsAreApplicable;
		private readonly GUIContent initStateUninitializedIcon = new();
		private readonly GUIContent initStateInitializedIcon = new();
		private readonly GUIContent initStateFailedIcon = new();
		private readonly GUIContent initStateInitializingIcon = new();
		private readonly GUIContent servicesHiddenIcon = new();
		private readonly GUIContent servicesShownIcon = new();
		private readonly GUIContent headerLabel = new(DefaultHeaderText);
		private readonly GUIContent clientInitFailedLabel = new("", ClientInitFailedTooltip);
		private GUIStyle initializerBackgroundStyle;
		private GUIStyle noInitializerBackgroundStyle;
		private readonly Type[] initParameterTypes;
		private readonly GUIContent[] initParameterLabels;
		private readonly bool[] initParametersAreServices;
		private readonly bool[] initParametersAllowNull;
		private readonly bool shouldWaitForServices;
		private bool hasServiceParameters;
		private bool allParametersAreServices;
		private bool allNonServiceParametersAllowNull;
		private bool anyParameterIsAsyncLoadedServiceRequiringInitializer;
		private readonly bool targetImplementsIArgs;
		private readonly bool targetCanSelfInitializeWithoutInitializer;
		private readonly bool targetHidesAwake;
		private readonly bool targetSupportsWaitForServices;
		private bool? hadInitializerLastFrame;
		private int? nullGuardFailureCountLastFrame;
		private Object[] initializers = new Object[1];
		private Editor initializerEditor;
		private bool lockInitializers;
		private bool shouldUpdateInitArgumentDependentState;
		private readonly List<NullGuardResult> nullGuardFailures = new(0);

		#if ODIN_INSPECTOR
		private PropertyTree odinPropertyTree;
		internal PropertyTree OdinPropertyTree => odinPropertyTree ??= PropertyTree.Create(OdinPropertyTreeSerializedObject);
		private SerializedObject initializersSerializedObject;
		private SerializedObject OdinPropertyTreeSerializedObject => !initializers.SingleOrDefault() ? ownerSerializedObject : initializersSerializedObject ??= new(initializers);
		#endif
		
		[MaybeNull]
		private Object Target => targets[0];

		[MaybeNull]
		private GameObject FirstGameObject => gameObjects.Length > 0 ? gameObjects[0] : null;

		public Action<Rect> OnAddInitializerButtonPressedOverride { get; set; }

		public Object[] Initializers
		{
			get => initializers;

			set
			{
				#if DEV_MODE
				Debug.Assert(value != null && value.GetType() == typeof(Object[]));
				#endif

				initializers = value;
				lockInitializers = true;
				headerLabel.text = initializers.Length == 0 || !initializers[0] ? DefaultHeaderText : "Init → " + ObjectNames.NicifyVariableName(initializables[0].GetType().Name);
				GUI.changed = true;
			}
		}

		static InitializerGUI() => InitializerUtility.requestNullArgumentGuardFlags = GetNullArgumentGuardFlags;

		/// <param name="ownerSerializedObject">
		/// Scriptable object of the editor that owns this InitializerGUI (e.g. InitializerEditor, InitializableEditor, MultiInitializableEditor).
		/// </param>
		/// <param name="ownerSerializedObject">
		/// Scriptable object of the InitializerEditor that owns this InitializerGUI.
		/// </param>
		/// <param name="targets">
		/// The components or scriptable objects that are the targets of the top-level Editor.
		/// <para>
		/// These can be for example Initializer components or Animator components.
		/// </para>
		/// </param>
		/// <param name="initializables">
		/// The client objects to which the Init arguments will be injected.
		/// <para>
		/// These can be for example <see cref="MonoBehaviour{T...}"/> or <see cref="StateMachineBehaviour{T...}"/> instances.
		/// </para>
		/// </param>
		/// <param name="initParameterTypes"> Types of all init parameter, if known; otherwise an empty array. </param>
		/// <param name="initializerEditor"> (Optional) Delegate for drawing the arguments inside the Init section. </param>
		/// <param name="gameObjects"> GamesObjects for all component type clients. If null, then the array  will be automatically generated. </param>
		public InitializerGUI(SerializedObject ownerSerializedObject, object[] initializables, Type[] initParameterTypes, InitializerEditor initializerEditor = null, GameObject[] gameObjects = null)
		{
			NowDrawing = this;

			#if DEV_MODE && DEBUG && !INIT_ARGS_DISABLE_PROFILING
			using var x = constructorMarker.Auto();
			#endif

			this.ownerSerializedObject = ownerSerializedObject;
			targets = ownerSerializedObject.targetObjects;
			this.initializables = initializables;

			int count = targets.Length;
			if(count > 0)
			{
				var target = targets[0];
				if(gameObjects is null)
				{
					if(target is Component)
					{
						gameObjects = new GameObject[count];

						for(int i = 0; i < count; i++)
						{
							var component = targets[i] as Component;
							gameObjects[i] = component ? component.gameObject : null;
						}
					}
					else
					{
						gameObjects = Array.Empty<GameObject>();
					}
				}

				var targetType = target.GetType();
				targetHidesAwake = InitializableUtility.HidesAwake(target);
				targetCanSelfInitializeWithoutInitializer = !targetHidesAwake && InitializableUtility.CanSelfInitializeWithoutInitializer(target);
				targetSupportsWaitForServices = !targetHidesAwake && target is IInitializableEditorOnly { SupportsDeferredInit: true };
				targetImplementsIArgs = InitializableUtility.TryGetIArgsInterface(targetType, out _);
			}
			else
			{
				gameObjects ??= Array.Empty<GameObject>();
			}

			this.initParameterTypes = initParameterTypes;
			initParametersAreServices = new bool[initParameterTypes.Length];
			initParametersAllowNull = new bool[initParameterTypes.Length];
			if(initializables.FirstOrDefault()?.GetType() is { } initializableType && InitializerEditorUtility.TryGetInitParameters(initializableType, initParameterTypes, out var initParameters))
			{
				initParameterLabels = initParameters.Select(x => new GUIContent(ObjectNames.NicifyVariableName(x.Name), TypeUtility.ToString(x.ParameterType))).ToArray();
			}
			else
			{
				initParameterLabels = initParameterTypes.Select(x => new GUIContent(TypeUtility.ToStringNicified(x), TypeUtility.ToString(x))).ToArray();
			}

			shouldWaitForServices = initializables.FirstOrDefault()?.GetType().GetCustomAttribute<InitAttribute>() is { WaitForServices: true };

			this.gameObjects = gameObjects;
			rootObjects = gameObjects.Length > 0 ? gameObjects : targets;

			isResponsibleForInitializerEditorLifetime = initializerEditor is null;
			this.initializerEditor = initializerEditor;

			GetInitializersOnTargets(out bool hasInitializers, out Object firstInitializer);

			if(TryGetCustomHeaderLabel(hasInitializers, firstInitializer, out string customHeaderText))
			{
				headerLabel.text = customHeaderText;
			}
			else
			{
				headerLabel.text = DefaultHeaderText;
			}

			// Make sure cached state like tooltips updated when services change.
			Service.AnyChangedEditorOnly += OnAnyServiceChanged;

			// Local services being added, removed or edited, or the hierarchy changing, can make it so that
			// the client has access to multiple services of the same type with the same proximity.
			ServiceTag.ChangedEditorOnly += OnLocalServicesChanged;
			Services.ChangedEditorOnly += OnLocalServicesChanged;
			EditorApplication.hierarchyChanged += OnLocalServicesChanged;

			Setup();
			UpdateInitArgumentDependentState(hasInitializers, firstInitializer);
			NowDrawing = null;
		}

		public bool IsValid()
		{
			// Check if any of the Editor targets have been destroyed
			foreach(var target in targets)
			{
				if(!target)
				{
					return false;
				}
			}

			foreach(var initializable in initializables)
			{
				// Check if any of the initializers have been destroyed
				if(initializable is Object unityObject && !unityObject)
				{
					return false;
				}
			}
			
			return true;
		}

		private void UpdateInitArgumentDependentState(bool hasInitializers, Object firstInitializer)
		{
			#if DEV_MODE
			using var x = updateInitArgumentDependentStateGUIMarker.Auto();
			#endif

			shouldUpdateInitArgumentDependentState = false;
			int count = initParameterTypes.Length;
			allParametersAreServices = true;
			allNonServiceParametersAllowNull = true;
			var clientType = Target?.GetType();

			// -> MonoBehaviour<T...> can handle SceneName, SceneBuildIndex
			// -> others can not handle SceneName, SceneBuildIndex -> unless they exist in the same scene!
			anyParameterIsAsyncLoadedServiceRequiringInitializer = false;
			hasServiceParameters = false;
			for(int i = 0; i < count; i++)
			{
				Type parameterType = initParameterTypes[i];
				if(IsService(parameterType))
				{
					hasServiceParameters = true;
					initParametersAreServices[i] = true;
					initParametersAllowNull[i] = false;

					if(!anyParameterIsAsyncLoadedServiceRequiringInitializer && ServiceAttributeUtility.TryGetInfoForDefiningType(parameterType, out var serviceInfo))
					{
						if(serviceInfo.LoadAsync)
						{
							anyParameterIsAsyncLoadedServiceRequiringInitializer = true;
						}
						// Dependency to service registered using [Service(LoadScene = "...")] requires an initializer if
						// 1. the service exists in a different scene than the client, and
						// 2. the client's class does not derive from MonoBehaviour<T...>.
						else if(serviceInfo.referenceType is ReferenceType.SceneName)
						{
							if(!FirstGameObject || (FirstGameObject.scene.name != serviceInfo.SceneName && !TypeUtility.DerivesFromGenericBaseType(Target?.GetType())))
							{
								anyParameterIsAsyncLoadedServiceRequiringInitializer = true;
							}
						}
						else if(serviceInfo.referenceType is ReferenceType.SceneBuildIndex)
						{
							if(!FirstGameObject || (FirstGameObject.scene.buildIndex != serviceInfo.SceneBuildIndex && !TypeUtility.DerivesFromGenericBaseType(Target?.GetType())))
							{
								anyParameterIsAsyncLoadedServiceRequiringInitializer = true;
							}
						}
					}
				}
				else
				{
					allParametersAreServices = false;
					initParametersAreServices[i] = false;

					// Parameters that have a default value of null, are nullable reference types or have the
					// [AllowNull] attribute can be satisfied by null, so they should not cause warnings.
					bool allowsNull = clientType is not null && InitializerUtility.IsNullAllowed(clientType, parameterType, i);
					initParametersAllowNull[i] = allowsNull;
					if(!allowsNull)
					{
						allNonServiceParametersAllowNull = false;
					}
				}
			}

			UpdateTooltips(hasInitializers, firstInitializer);
		}

		private void OnAnyServiceChanged()
		{
			shouldUpdateInitArgumentDependentState = true;
			shouldUpdateAmbiguousServiceWarnings = true;
		}

		private void OnLocalServicesChanged() => shouldUpdateAmbiguousServiceWarnings = true;

		/// <summary>
		/// Gets a value indicating whether or not the user has hidden the Init section for the target.
		/// </summary>
		/// <param name="target">
		/// Components or scriptable object that is the target of the top-level Editor.
		/// <para>
		/// This can be for example an Initializer or an Animator component.
		/// </para>
		/// </param>
		/// <returns> <see langword="true"/> if user has hidden the Init section for the target via the context menu; otherwise, <see langword="false"/>. </returns>
		public static bool IsInitSectionHidden([DisallowNull] Object target)
		{
			GetScriptAndTargetType(target, out MonoScript targetScript, out Type targetType);
			return IsInitSectionHidden(targetScript, targetType);
		}
		
		internal static void GetScriptAndTargetType([DisallowNull] Object target, out MonoScript targetScript, out Type targetType)
		{
			if(target is MonoBehaviour monoBehaviour)
			{
				targetScript = MonoScript.FromMonoBehaviour(monoBehaviour);
				targetType = monoBehaviour.GetType();
			}
			else if(target is MonoScript script)
			{
				targetScript = script;
				targetType = targetScript.GetClass();
			}
			else
			{
				targetScript = null;
				targetType = target.GetType();
			}
		}

		public static bool IsInitSectionHidden([AllowNull] MonoScript initializableScript, [DisallowNull] Type initializableType)
		{
			// Priority 1: [Init(HideInInspector = true)]
			// Using the attribute disables the "Hide Init Section" context menu item.
			if(InitAttributeUtility.TryGet(initializableType, out InitAttribute initAttribute))
			{
				return initAttribute.HideInInspector;
			}

			// Priority 2: Meta data
			if (initializableScript && initializableScript.TryGetUserData(HideInitSectionUserDataKey, out bool? valueFromMetaData))
			{
				return valueFromMetaData ?? false;
			}

			// Priority 3: Use EditorPrefs as fallback, in cases where type is inside a DLL etc.
			return EditorPrefsUtility.GetBoolUserData(initializableType, HideInitSectionUserDataKey);
		}

		/// <summary>
		/// Gets a value indicating whether the user has requested that the Init section be shown for the type,
		/// even in situations where it would not be drawn by default.
		/// </summary>
		public static bool IsInitSectionEnabledByUser([DisallowNull] Object target)
		{
			GetScriptAndTargetType(target, out MonoScript targetScript, out Type targetType);
			return IsInitSectionEnabledByUser(targetScript, targetType);
		}

		/// <inheritdoc cref="IsInitSectionEnabledByUser(Object)"/>
		public static bool IsInitSectionEnabledByUser([AllowNull] MonoScript initializableScript, [DisallowNull] Type initializableType)
			=> GetBoolUserData(initializableScript, initializableType, ShowInitSectionUserDataKey);

		/// <summary>
		/// Records whether the Init section is currently being drawn for the <paramref name="initializableType"/>,
		/// so that the "Show Init Section" context menu item can reflect it.
		/// </summary>
		internal static void SetInitSectionShown([DisallowNull] Type initializableType, bool shown)
			=> initSectionShownByType[initializableType] = shown;

		/// <summary>
		/// Gets a value indicating whether the Init section is currently being drawn for the
		/// <paramref name="initializableType"/>.
		/// </summary>
		private static bool IsInitSectionShown([DisallowNull] Type initializableType)
			=> initSectionShownByType.TryGetValue(initializableType, out bool shown) && shown;

		public static void ToggleHideInitSection([AllowNull] MonoScript initializableScript, [DisallowNull] Type initializableType)
		{
			bool show = !IsInitSectionShown(initializableType);
			Menu.SetChecked(ComponentMenuItems.ShowInitSection, show);
			SetUserData(initializableScript, initializableType, HideInitSectionUserDataKey, !show);
			SetUserData(initializableScript, initializableType, ShowInitSectionUserDataKey, show);
			EditorDecoratorInjector.RemoveFrom(initializableType);
		}

		public static NullArgumentGuard GetNullArgumentGuardFlags([DisallowNull] Object target)
		{
			Type targetType;
			MonoScript initializableScript;
			if(target is MonoBehaviour monoBehaviour)
			{
				// Priority 1: Initializer (per instance)
				if(InitializerUtility.TryGetInitializer(monoBehaviour, out IInitializer initializer)
					&& initializer is IInitializerEditorOnly initializerEditorOnly)
				{
					return initializerEditorOnly.NullArgumentGuard;
				}

				// Priority 2: [Init(NullArgumentGuard = x)] (per class)
				targetType = monoBehaviour.GetType();
				if(InitAttributeUtility.TryGet(targetType, out var initAttribute) && initAttribute.nullArgumentGuard is { } nullArgumentGuard)
				{
					return nullArgumentGuard;
				}

				// fallback: script meta data / EditorPrefs
				initializableScript = MonoScript.FromMonoBehaviour(monoBehaviour);
			}
			else
			{
				initializableScript = target as MonoScript;
				targetType = initializableScript ? initializableScript.GetClass() : target.GetType();
			}

			return GetEnumUserData(initializableScript, targetType, NullArgumentGuardUserDataKey, InitializerUtility.DefaultNullArgumentGuardFlags);
		}

		public static void ToggleNullArgumentGuardFlag([DisallowNull] Object target, NullArgumentGuard flag)
		{
			Type initializableType;
			MonoScript initializableScript;
			if(target is MonoBehaviour monoBehaviour)
			{
				if(InitializerUtility.TryGetInitializer(monoBehaviour, out IInitializer initializer)
					&& initializer is IInitializerEditorOnly initializerEditorOnly)
				{
					Undo.RecordObject(target, "Set Null Argument Guard");
					initializerEditorOnly.NullArgumentGuard = WithFlagToggled(initializerEditorOnly.NullArgumentGuard, flag);
					return;
				}

				initializableScript = MonoScript.FromMonoBehaviour(monoBehaviour);
				initializableType = monoBehaviour.GetType();
			}
			else
			{
				initializableScript = target as MonoScript;
				initializableType = initializableScript ? initializableScript.GetClass() : target.GetType();
			}

			ToggleNullArgumentGuardFlag(initializableScript, initializableType, flag);
			
		}

		public static void ToggleNullArgumentGuardFlag([DisallowNull] Object[] targets, NullArgumentGuard flag)
		{
			bool alltargetsHandled = true;

			foreach(Object target in targets)
			{
				if(target is MonoBehaviour monoBehaviour
					&& InitializerUtility.TryGetInitializer(monoBehaviour, out IInitializer initializer)
					&& initializer is IInitializerEditorOnly initializerEditorOnly)
				{
					Undo.RecordObject(target, "Set Null Argument Guard");
					initializerEditorOnly.NullArgumentGuard = WithFlagToggled(initializerEditorOnly.NullArgumentGuard, flag);
					continue;
				}

				alltargetsHandled = false;
			}

			if(alltargetsHandled)
			{
				return;
			}

			// If any of the targets does not have an initializer attached, then record the flag in the script's metadata

			Type initializableType;
			MonoScript initializableScript;
			var firstTarget = targets[0];
			if(firstTarget is MonoBehaviour firstMonoBehaviour)
			{
				initializableScript = MonoScript.FromMonoBehaviour(firstMonoBehaviour);
				initializableType = firstMonoBehaviour.GetType();
			}
			else
			{
				initializableScript = firstTarget as MonoScript;
				initializableType = initializableScript ? initializableScript.GetClass() : firstTarget.GetType();
			}

			ToggleNullArgumentGuardFlag(initializableScript, initializableType, flag);
		}

		private void SetNullArgumentGuardFlags(NullArgumentGuard value)
		{
			bool allTargetsHandled = true;
			
			if(Target is IInitializer)
			{
				if(ownerSerializedObject.FindProperty("nullArgumentGuard") is { } nullArgumentGuardProperty)
				{
					nullArgumentGuardProperty.intValue = (int)value;
					ownerSerializedObject.ApplyModifiedProperties();
				}
				else
				{
					Undo.RecordObjects(targets, "Set Null Argument Guard");

					foreach(Object target in targets)
					{
						if (target is not IInitializerEditorOnly initializerEditorOnly)
						{
							allTargetsHandled = false;
							continue;
						}

						initializerEditorOnly.NullArgumentGuard = value;
					}

					ownerSerializedObject.Update();
					ownerSerializedObject.ApplyModifiedProperties();
				}
			}
			else
			{
				var initializers = targets.Select(t => t is MonoBehaviour monoBehaviour && InitializerUtility.TryGetInitializer(monoBehaviour, out IInitializer initializer) ? initializer as Object : null).Where(i => i).ToArray();

				if(initializers.Any())
				{
					using var tempSerializedObject = new SerializedObject(initializers);
					if(tempSerializedObject.FindProperty("nullArgumentGuard") is { } nullArgumentGuardProperty)
					{
						nullArgumentGuardProperty.intValue = (int)value;
						tempSerializedObject.ApplyModifiedProperties();
					}
					else
					{
						Undo.RecordObjects(initializers, "Set Null Argument Guard");

						foreach(Object initializer in initializers)
						{
							if(initializer is not IInitializerEditorOnly initializerEditorOnly)
							{
								allTargetsHandled = false;
								continue;
							}

							initializerEditorOnly.NullArgumentGuard = value;
						}

						tempSerializedObject.Update();
						tempSerializedObject.ApplyModifiedProperties();
					}
				}
				else
				{
					allTargetsHandled = false;
				}
			}

			if(allTargetsHandled)
			{
				return;
			}

			// If any of the targets does not have an initializer attached, then record the flag in the script's metadata

			Type initializableType;
			MonoScript initializableScript;
			var firstTarget = targets[0];
			if(firstTarget is MonoBehaviour firstMonoBehaviour)
			{
				initializableScript = MonoScript.FromMonoBehaviour(firstMonoBehaviour);
				initializableType = firstMonoBehaviour.GetType();
			}
			else
			{
				initializableScript = firstTarget as MonoScript;
				initializableType = initializableScript ? initializableScript.GetClass() : firstTarget.GetType();
			}

			SetNullArgumentGuardFlags(initializableScript, initializableType, value);
		}

		private static void SetNullArgumentGuardFlags([AllowNull] MonoScript initializableScript, [DisallowNull] Type initializableType, NullArgumentGuard value)
			=> SetUserData(initializableScript, initializableType, NullArgumentGuardUserDataKey, value, InitializerUtility.DefaultNullArgumentGuardFlags);

		private static void ToggleNullArgumentGuardFlag([AllowNull] MonoScript initializableScript, [DisallowNull] Type initializableType, NullArgumentGuard flag)
		{
			var nullArgumentGuardWas = GetEnumUserData(initializableScript, initializableType, NullArgumentGuardUserDataKey, InitializerUtility.DefaultNullArgumentGuardFlags);
			NullArgumentGuard setNullArgumentGuard = WithFlagToggled(nullArgumentGuardWas, flag);
			SetNullArgumentGuardFlags(initializableScript, initializableType, setNullArgumentGuard);
		}

		private static NullArgumentGuard WithFlagToggled(NullArgumentGuard nullArgumentGuard, NullArgumentGuard toggleFlag)
			=> toggleFlag == NullArgumentGuard.None ? NullArgumentGuard.None : nullArgumentGuard.WithFlagToggled(toggleFlag);

		private static bool GetBoolUserData([AllowNull] MonoScript initializableScript, [DisallowNull] Type initializableType, [DisallowNull] string userDataKey, bool defaultValue = false)
		{
			if (initializableScript && initializableScript.TryGetUserData(userDataKey, out bool? valueFromMetaData))
			{
				return valueFromMetaData ?? defaultValue;
			}

			// Use EditorPrefs as fallback, in cases where type is inside a DLL etc.
			return EditorPrefsUtility.GetBoolUserData(initializableType, userDataKey, defaultValue);
		}

		private static TEnum GetEnumUserData<TEnum>([AllowNull] MonoScript targetScript, [DisallowNull] Type targetType, [DisallowNull] string userDataKey, TEnum defaultValue = default) where TEnum : struct, Enum
		{
			if(targetScript && targetScript.TryGetUserData(userDataKey, out TEnum? valueFromMetaData))
			{
				return valueFromMetaData ?? defaultValue;
			}

			// Use EditorPrefs as fallback, in cases where type is inside a DLL etc.
			return EditorPrefsUtility.GetEnumUserData(targetType, userDataKey, defaultValue);
		}

		private static void SetUserData([AllowNull] MonoScript initializableScript, [DisallowNull] Type initializableType, [DisallowNull] string userDataKey, bool value, bool defaultValue = false)
		{
			if(!initializableScript || !initializableScript.TrySetUserData(userDataKey, value, defaultValue))
			{
				EditorPrefsUtility.SetUserData(initializableType, userDataKey, value, defaultValue);
			}
		}

		private static void SetUserData<TEnum>([AllowNull] MonoScript initializableScript, [DisallowNull] Type initializableType, [DisallowNull] string userDataKey, TEnum value, TEnum defaultValue = default) where TEnum : Enum
		{
			if(!initializableScript || !initializableScript.TrySetUserData(userDataKey, value, defaultValue))
			{
				EditorPrefsUtility.SetUserData(initializableType, userDataKey, value, defaultValue);
			}
		}

		private bool IsService(Type parameterType) => EditorServiceTagUtility.IsService(Target, parameterType);

		private static bool TryGetCustomHeaderLabel(bool hasInitializers, Object firstInitializer, out string customHeaderText)
		{
			if(hasInitializers && firstInitializer.GetType().GetNestedType(InitializerEditor.InitArgumentMetadataClassName, BindingFlags.Public | BindingFlags.NonPublic) is { } metadata
				&& metadata.GetCustomAttributes<DisplayNameAttribute>().FirstOrDefault() is { } displayNameAttribute)
			{
				customHeaderText = displayNameAttribute.DisplayName;
				return true;
			}

			customHeaderText = null;
			return false;
		}

		private void Setup()
		{
			#if DEV_MODE
			using var x = setupMarker.Auto();
			#endif

			initializerBackgroundStyle = new GUIStyle(EditorStyles.helpBox);
			noInitializerBackgroundStyle = new GUIStyle(EditorStyles.label);

			var padding = initializerBackgroundStyle.padding;
			padding.left += 14;
			noInitializerBackgroundStyle.padding = padding;
			initializerBackgroundStyle.padding = padding;

			initArgsFoldoutStyle = new GUIStyle(EditorStyles.foldout);
			initArgsFoldoutStyle.fontStyle = FontStyle.Bold;

			noInitArgsLabelStyle = new GUIStyle(EditorStyles.label);
			noInitArgsLabelStyle.fontStyle = FontStyle.Bold;

			initArgsFoldoutBackgroundStyle = "RL Header";
			initArgsFoldoutBackgroundStyle.fixedHeight = 24f;

			addInitializerIcon.image = EditorGUIUtility.TrIconContent("Toolbar Plus").image;
			contextMenuIcon.image = EditorGUIUtility.IconContent("_Menu").image;
			nullGuardDisabledIcon.image = EditorGUIUtility.IconContent("DebuggerDisabled").image;
			nullGuardPassedIcon.image = Icons.NullGuardPassedIcon;
			nullGuardFailedIcon.image = EditorGUIUtility.IconContent("DebuggerEnabled").image;
			initStateUninitializedIcon.image = EditorGUIUtility.IconContent("TestIgnored").image;
			initStateInitializingIcon.image = LoadingIconFrames[0];
			initStateInitializedIcon.image = Icons.NullGuardPassedIcon;
			initStateFailedIcon.image = Styles.ErrorIcon.image;

			servicesHiddenIcon.image = EditorGUIUtility.IconContent("animationvisibilitytoggleoff").image;
			servicesShownIcon.image = EditorGUIUtility.IconContent("animationvisibilitytoggleon").image;
			
			#if DEV_MODE
			Debug.Assert(addInitializerIcon.image);
			Debug.Assert(contextMenuIcon.image);
			Debug.Assert(nullGuardDisabledIcon.image);
			Debug.Assert(nullGuardFailedIcon.image);
			Debug.Assert(initStateUninitializedIcon.image);
			Debug.Assert(initStateInitializingIcon.image);
			Debug.Assert(initStateInitializedIcon.image);
			Debug.Assert(initStateFailedIcon.image);
			Debug.Assert(servicesHiddenIcon.image);
			Debug.Assert(servicesShownIcon.image);
			#endif

			if(LayoutUtility.NowDrawing)
			{
				LayoutUtility.NowDrawing.Repaint();
			}
		}

		/// <summary>
		/// The frames of the animation that is used as the loading indicator.
		/// <para>
		/// Unity's built-in "WaitSpin" icons form a twelve frame animation of a rotating spinner.
		/// If they can not be loaded for some reason, then the static "Loading" icon is used for
		/// every frame, so that an indicator is still shown - it just won't animate.
		/// </para>
		/// </summary>
		private static Texture[] LoadingIconFrames
		{
			get
			{
				if(loadingIconFrames is not null)
				{
					return loadingIconFrames;
				}

				loadingIconFrames = new Texture[LoadingIconFrameCount];
				for(int i = 0; i < LoadingIconFrameCount; i++)
				{
					loadingIconFrames[i] = EditorGUIUtility.IconContent("WaitSpin" + i.ToString("00")).image;
				}

				if(!loadingIconFrames[0])
				{
					var fallback = EditorGUIUtility.IconContent("Loading").image;
					for(int i = 0; i < LoadingIconFrameCount; i++)
					{
						loadingIconFrames[i] = fallback;
					}
				}

				return loadingIconFrames;
			}
		}

		/// <summary>
		/// Gets the icon that is shown while the client is still being initialized, with its image
		/// set to the frame of the loading animation that matches the current time.
		/// <para>
		/// Nothing else changes in the Inspector while the client waits for its Init arguments, so a
		/// repaint has to be requested here as well; without it the indicator would freeze on whichever
		/// frame happened to be drawn last.
		/// </para>
		/// </summary>
		private GUIContent GetInitStateInitializingIcon()
		{
			var frames = LoadingIconFrames;
			initStateInitializingIcon.image = frames[(int)(EditorApplication.timeSinceStartup * LoadingIconFramesPerSecond) % frames.Length];

			if(Event.current.type is EventType.Repaint)
			{
				if(LayoutUtility.NowDrawing)
				{
					LayoutUtility.NowDrawing.Repaint();
				}
				else
				{
					InspectorContents.Repaint();
				}
			}

			return initStateInitializingIcon;
		}

		private void UpdateTooltips(bool hasInitializers, Object firstInitializer)
		{
			addInitializerDisabled = false;
			addInitializerIcon.tooltip = Target is Animator ? AddStateMachineInitializerTooltip : AddInitializerTooltip;

			if(!hasInitializers && Target
				&& !InitializerEditorUtility.HasAnyInitializerTypes(Target.GetType(), matchInitializersForDerivedAndInterfaceTypes: true)
				&& !ScriptGenerator.CanGenerateInitializer(Target.GetType(), out string cannotAddInitializerReason))
			{
				addInitializerDisabled = true;
				addInitializerIcon.tooltip = cannotAddInitializerReason;
			}

			contextMenuIcon.tooltip = firstInitializer ? TypeUtility.ToStringNicified(firstInitializer.GetType()) : ""; 
			
			if(hasServiceParameters)
			{
				servicesShownIcon.tooltip = GetServiceVisibilityTooltip(initParameterTypes, initParametersAreServices, allParametersAreServices, hasInitializers, servicesShown: true);
				servicesHiddenIcon.tooltip = GetServiceVisibilityTooltip(initParameterTypes, initParametersAreServices, allParametersAreServices, hasInitializers, servicesShown: false);
			}
			else
			{
				servicesShownIcon.tooltip = "";
				servicesHiddenIcon.tooltip = "";
			}

			headerLabel.tooltip = GetInitArgumentsTooltip(initParameterTypes, initParametersAreServices, hasInitializers);
		}

		public void OnInspectorGUI()
		{
			#if DEV_MODE
			using var x = onInspectorGUIMarker.Auto();
			#endif

			if(initializerBackgroundStyle is null)
			{
				Setup();
			}

			NowDrawing = this;
			bool hierarchyModeWas = EditorGUIUtility.hierarchyMode;
			bool initSectionLayoutGroupsOpen = false;

			ownerSerializedObject.Update();

			try
			{
				GetInitializersOnTargets(out bool hasInitializers, out Object firstInitializer);

				if(shouldUpdateInitArgumentDependentState)
				{
					UpdateInitArgumentDependentState(hasInitializers, firstInitializer);
				}

				bool mixedInitializers = false;
				if(hasInitializers)
				{
					for(int i = 0, initializerCount = initializers.Length; i < initializerCount; i++)
					{
						if(!initializers[i])
						{
							mixedInitializers = true;
							break;
						}
					}
				}
				// Don't draw Init GUI in play mode unless the target has an Initializer
				// (possible if the GameObject is inactive), the client's initialization has failed,
				// or the client is still waiting for its Init arguments - in which cases the Init
				// section is where the user gets told what is going on.
				else if(Application.isPlaying && !TryGetFailedClient(out _) && !IsClientWaitingForInitArguments())
				{
					return;
				}

				if(!hadInitializerLastFrame.HasValue || hadInitializerLastFrame.Value != hasInitializers)
				{
					hadInitializerLastFrame = hasInitializers;
					UpdateInitArgumentDependentState(hasInitializers, firstInitializer);
				}

				EditorGUIUtility.hierarchyMode = true;
				EditorGUI.indentLevel = 0;

				var firstInitializerEditorOnly = firstInitializer as IInitializerEditorOnly;
				var hasInitializerThatProvidesCustomInitArguments = firstInitializerEditorOnly is { ProvidesCustomInitArguments: true };

				HelpBoxMessageType helpBoxMessage;
				if(mixedInitializers)
				{
					helpBoxMessage = HelpBoxMessageType.None;
				}
				else if(IsGameObjectInactive())
				{
					if(hasInitializers)
					{
						helpBoxMessage = CanInitializerInitInactiveTarget(firstInitializerEditorOnly)
									? HelpBoxMessageType.TargetInitializedWhenDeserialized
									: HelpBoxMessageType.TargetInitializedWhenBecomesActive;
					}
					else
					{
						helpBoxMessage = IsInitializableUnableToInitSelfWhenInactive()
									? HelpBoxMessageType.TargetInitializedWhenBecomesActive
									: HelpBoxMessageType.TargetInitializedWhenDeserialized;
					}
				}
				// Also show the help box if an InactiveInitializer is attached to a component on an active GameObject.
				else if(CanInitializerInitInactiveTarget(firstInitializerEditorOnly))
				{
					helpBoxMessage = HelpBoxMessageType.TargetInitializedWhenDeserialized;
				}
				else
				{
					helpBoxMessage = HelpBoxMessageType.None;
				}

				bool drawInitHeader = !string.IsNullOrEmpty(headerLabel.text);
				bool servicesShown = ServicesShown;
				// A wrapper is the source of its wrapped object, rather than a receiver of it, so there is nothing to visualize once the wrapped object exists.
				bool isWrapper = targets.FirstOrDefault() is IWrapper;
				bool isWrapperWithoutInitializer = !hasInitializers && isWrapper;
				bool hideInitArguments = isWrapperWithoutInitializer && ((IWrapper)targets[0]).WrappedObject is not null;
				// Services are never injected into a wrapper's wrapped object, so the service tags and their visibility toggle are not relevant to it.
				bool isCollapsible = drawInitHeader && (helpBoxMessage != HelpBoxMessageType.None || (!hideInitArguments && initParameterTypes.Length > 0 && (isWrapperWithoutInitializer || !allParametersAreServices || servicesShown)));
				bool drawServiceVisibilityIcon = hasServiceParameters && !isWrapperWithoutInitializer;

				var backgroundBoxRect = Rect.zero;
				if(drawInitHeader)
				{
					var backgroundStyle = isCollapsible ? initializerBackgroundStyle : noInitializerBackgroundStyle;
					EditorGUILayout.BeginHorizontal();
					GUILayout.Space(-14f);
					backgroundBoxRect = EditorGUILayout.BeginVertical(backgroundStyle);
					initSectionLayoutGroupsOpen = true;
				}

				var labelStyle = isCollapsible ? initArgsFoldoutStyle : noInitArgsLabelStyle;
				var headerRect = EditorGUILayout.GetControlRect(false, 20f, labelStyle);

				bool isUnfolded;
				// if there is no control for toggling collapsed state, then always draw contents
				if(!isCollapsible)
				{
					isUnfolded = true;
				}
				else if(CanUseInitializersToStoreUnfoldedState(hasInitializers))
				{
					isUnfolded = InternalEditorUtility.GetIsInspectorExpanded(firstInitializer);
				}
				else
				{
					isUnfolded = EditorPrefsUtility.GetBoolUserData(GetIsUnfoldedUserDataType(), IsUnfoldedUserDataKey);
				}

				if(isCollapsible)
				{
					// Align the header with the top edge of the background box that surrounds the Init section.
					// The offset can not be hard-coded, because the padding of the background style differs between
					// Unity versions (EditorStyles.helpBox has larger padding starting from Unity 6.5).
					headerRect.y = backgroundBoxRect.y + HeaderContentOffsetY;
				}

				var foldoutRect = headerRect;
				bool drawAddInitializerButton = !hasInitializers;
				bool drawContextMenuButton = !drawAddInitializerButton && isResponsibleForInitializerEditorLifetime;
				var targetProperty = ownerSerializedObject?.FindProperty("target");

				// When initializer has no target, or target is on another GameObject, then draw target field on the Initializer.
				// Otherwise, Initializer will be drawn embedded inside the client's editor, and we don't want to draw the target field.
				bool drawTargetField = targetProperty != null && firstInitializer is Component initializerComponent and IInitializer init
					&& (!init.Target || (init.Target is Component clientComponent && clientComponent.gameObject != initializerComponent.gameObject));

				var drawNullGuard = drawAddInitializerButton ? targetImplementsIArgs || Target is IWrapper : firstInitializerEditorOnly is { ShowNullArgumentGuard: true };
				
				Rect targetFieldRect = headerRect;

				if(drawTargetField)
				{
					var labelWidth = labelStyle.CalcSize(headerLabel).x;
					targetFieldRect.x += labelWidth;
					targetFieldRect.width -= labelWidth;
					targetFieldRect.height = EditorGUIUtility.singleLineHeight;
					
					if(isResponsibleForInitializerEditorLifetime)
					{
						foldoutRect.x -= 12f;
					}

					foldoutRect.xMax = targetFieldRect.x;
				}
				else if(!isResponsibleForInitializerEditorLifetime)
				{
					foldoutRect.x -= 12f;
					foldoutRect.width -= 38f + IconWidth;
				}
				else
				{
					foldoutRect.width -= 42f + IconWidth;
				}
				
				// Leave space to draw the Null Argument Guard icon
				if(drawNullGuard)
				{
					targetFieldRect.width -= IconWidth;
				}

				// Leave space to draw the [+] or the kebab menu icon
				if(drawAddInitializerButton || drawContextMenuButton)
				{
					targetFieldRect.width -= IconWidth;
				}

				// Leave space to draw the service visibility icon
				if(drawServiceVisibilityIcon)
				{
					targetFieldRect.width -= IconWidth;
				}

				foldoutRect.y -= 1f;

				var addInitializerOrContextMenuRect = headerRect;
				addInitializerOrContextMenuRect.x += addInitializerOrContextMenuRect.width - IconWidth;
				addInitializerOrContextMenuRect.width = IconWidth;
				addInitializerOrContextMenuRect.height = IconWidth;
				if(hasInitializers)
				{
					addInitializerOrContextMenuRect.y -= 1f;
				}

				var nullGuard = !drawNullGuard? NullArgumentGuard.None : firstInitializerEditorOnly?.NullArgumentGuard ?? GetNullArgumentGuardFlags(Target);
				var nullGuardDisabled = !nullGuard.IsEnabled(Application.isPlaying ? NullArgumentGuard.RuntimeException : NullArgumentGuard.EditModeWarning);

				if(drawAddInitializerButton)
				{
					addInitializerTooltipOnly.tooltip = addInitializerIcon.tooltip;
					EditorGUI.BeginDisabledGroup(addInitializerDisabled);
					bool addInitializerButtonPressed = GUI.Button(addInitializerOrContextMenuRect, addInitializerTooltipOnly, EditorStyles.label);
					EditorGUI.EndDisabledGroup();
					if(addInitializerButtonPressed)
					{
						if(OnAddInitializerButtonPressedOverride != null)
						{
							OnAddInitializerButtonPressedOverride.Invoke(addInitializerOrContextMenuRect);
							return;
						}

						AddInitializer(addInitializerOrContextMenuRect);
					}
				}
				else if(!isResponsibleForInitializerEditorLifetime)
				{
					addInitializerOrContextMenuRect.x += addInitializerOrContextMenuRect.width;
				}
				else if(GUI.Button(addInitializerOrContextMenuRect, GUIContent.none, EditorStyles.label))
				{
					OnInitializerContextMenuButtonPressed(firstInitializer, mixedInitializers, addInitializerOrContextMenuRect);
				}

				// All the icons in the Init header occupy a rect of the same size, so spacing the rects exactly
				// one icon width apart is what keeps them aligned with each other.
				var nullGuardIconRect = addInitializerOrContextMenuRect;
				nullGuardIconRect.x -= IconWidth;

				// The glyph inside the null argument guard / init state icon is wider than the one inside the
				// add initializer icon on its right, so evenly spaced rects leave visibly more empty space on
				// its right side than on its left. This evens out the two gaps optically.
				nullGuardIconRect.x += 2f;

				var clientIsWaitingForInitArguments = IsClientWaitingForInitArguments();

				// When an Initializer provides the arguments, any of the service arguments might have been
				// overridden with an explicit value, so it can't be known here whether the service will actually
				// be used. Avoid false positives by not warning at this level in that case; the Service labels
				// of the individual arguments still warn when they are drawn.
				var checkForAmbiguousServices = !Application.isPlaying && !hasInitializerThatProvidesCustomInitArguments;
				if(checkForAmbiguousServices != ambiguousServiceWarningsAreApplicable)
				{
					ambiguousServiceWarningsAreApplicable = checkForAmbiguousServices;
					shouldUpdateAmbiguousServiceWarnings = true;
				}

				if(shouldUpdateAmbiguousServiceWarnings)
				{
					shouldUpdateAmbiguousServiceWarnings = false;
					UpdateAmbiguousServiceWarnings(checkForAmbiguousServices);
				}

				// If an initializer is attached, use it alone to determine if all arguments are available.
				if(hasInitializerThatProvidesCustomInitArguments)
				{
					try
					{
						for(int i = 0, initializerCount = initializers.Length; i < initializerCount; i++)
						{
							if(initializers[i] is IInitializerEditorOnly initializerEditorOnly)
							{
								initializerEditorOnly.EvaluateNullGuard(nullGuardFailures);
							}
						}
					}
					catch(Exception e)
					{
						nullGuardFailures.Add(NullGuardResult.Exception(e));
					}
				}
				// Missing Awake method technically doesn't prevent receiving dependencies if an Initializer is attached.
				else if(targetHidesAwake)
				{
					DrawHelpBox(MessageType.Warning, new(NullGuardResult.ClientHidesAwake.Message), TargetHasMissingDependenciesHelpURL);
				}
				// If no initializers are attached, check if the target is a wrapper with a null wrapped object.
				else if(!hasInitializers && targets.Length > 0 && targets[0] is IWrapper wrapper)
				{
					if(wrapper.WrappedObject is null && !nullGuardDisabled)
					{
						WrappedObjectNullWarningLabel.tooltip = WrapperUtility.WrappedObjectHasConstructorsWithParameters(targets[0])
							? WrappedObjectNullWarningTooltipConstructorInjection
							: WrappedObjectNullWarningTooltipNoConstructorInjection;

						DrawHelpBox(MessageType.Warning, WrappedObjectNullWarningLabel, WrapperHelpURL);
					}
				}
				// If all the parameters are services, or the client has been instructed to wait for them, then all is good.
				else if(allParametersAreServices || allNonServiceParametersAllowNull || shouldWaitForServices || clientIsWaitingForInitArguments)
				{

				}
				else if(FirstGameObject is { } gameObject && gameObject ? gameObject.IsAsset(resultIfSceneObjectInEditMode: true) : !Application.isPlaying)
				{
					nullGuardFailures.Add(NullGuardResult.Warning
					(
						"<color=#ffd100>Missing arguments detected!</color>\n\n" +
						"If a missing argument is a service that only becomes available at runtime, select 'Wait For Service' from the its dropdown menu.\n\n" +
						"If null arguments should be allowed, then set the 'Null Argument Guard' option to 'None'."
					));
				}
				else
				{
					nullGuardFailures.Add(NullGuardResult.Error("<color=#ffd100>Missing argument detected!"));
				}

				if(!nullGuardFailureCountLastFrame.HasValue || nullGuardFailureCountLastFrame.Value != nullGuardFailures.Count)
				{
					nullGuardFailureCountLastFrame = nullGuardFailures.Count;
					UpdateInitArgumentDependentState(hasInitializers, firstInitializer);
				}

				bool isAsset = FirstGameObject?.IsAsset(true) ?? !Application.isPlaying;

				// An Initializer that has failed to initialize its client describes the failure itself, in
				// which case there is no need for the client to also explain the same problem in its own box.
				bool initializerExplainsFailure = false;
				if(!nullGuardDisabled)
				{
					foreach(var nullGuardFailure in nullGuardFailures)
					{
						if(nullGuardFailure.Type.HasFlag(NullGuardResultType.DrawAsHelpBox))
						{
							initializerExplainsFailure = true;
							break;
						}
					}
				}

				string clientInitFailedMessage = null;
				bool drawClientInitFailedHelpBox = !initializerExplainsFailure && TryGetClientInitFailedMessage(out clientInitFailedMessage);

				if(!nullGuardDisabled && nullGuardFailures.Count > 0)
				{
					var someDependenciesMissingWarningDrawn = false;
					foreach(var nullGuardFailure in nullGuardFailures)
					{
						if(nullGuardFailure.Type.HasFlag(NullGuardResultType.DrawAsHelpBox))
						{
							// NOTE: NullGuardResultType.Warning must be used here, not MessageType.Warning;
							// Enum.HasFlag throws an ArgumentException if the flag is of a different enum type.
							DrawHelpBox(nullGuardFailure.Type.HasFlag(NullGuardResultType.Warning) ? MessageType.Warning : MessageType.Error, new(nullGuardFailure.Message + TargetHasMissingDependenciesHelpLink), TargetHasMissingDependenciesHelpURL);
						}
						// A detailed explanation of what went wrong makes the generic warning redundant.
						// This applies to a help box drawn by an initializer that failed to initialize its
						// client as well, even when the failure being handled here is a different one; the
						// missing argument that the error box already names is what caused the failure.
						else if(!someDependenciesMissingWarningDrawn && !drawClientInitFailedHelpBox && !initializerExplainsFailure)
						{
							someDependenciesMissingWarningDrawn = true;
							SomeDependenciesMissingLabel.tooltip = hasInitializerThatProvidesCustomInitArguments ? SomeDependenciesMissingTooltipHasInitializer : SomeDependenciesMissingTooltipNoInitializer;
							DrawHelpBox(MessageType.Warning, SomeDependenciesMissingLabel, TargetHasMissingDependenciesHelpURL);
						}
					}
				}

				// Initialization having failed at runtime is always worth warning about, even if the null
				// argument guard has been disabled, because at this point the failure has already happened.
				if(drawClientInitFailedHelpBox)
				{
					clientInitFailedLabel.text = clientInitFailedMessage;
					DrawHelpBox(MessageType.Error, clientInitFailedLabel, ClientInitFailedHelpURL);
				}

				// The client being disabled at runtime looks like a bug unless the user knows that the
				// framework disables it on purpose for the duration of a deferred initialization.
				if(isUnfolded && clientIsWaitingForInitArguments)
				{
					DrawHelpBox(MessageType.Info, ClientWaitingForInitArgumentsLabel);
				}

				if(drawNullGuard && GUI.Button(nullGuardIconRect, GUIContent.none, EditorStyles.label))
				{
					var canChangeNullArgumentGuard = hasInitializers || !InitAttributeUtility.TryGet(Target.GetType(), out InitAttribute initAttribute) || !initAttribute.nullArgumentGuard.HasValue;
					OnInitializerNullGuardButtonPressed(nullGuard, nullGuardIconRect, CanThrowRuntimeExceptions(hasInitializers, targetCanSelfInitializeWithoutInitializer), canChangeNullArgumentGuard);
				}

				var serviceVisibilityIconRect = nullGuardIconRect;
				if(drawNullGuard)
				{
					serviceVisibilityIconRect.x -= IconWidth;
				}

				if(drawServiceVisibilityIcon && GUI.Button(serviceVisibilityIconRect, GUIContent.none, EditorStyles.label))
				{
					servicesShown = !servicesShown;
					ServicesShown = servicesShown;
					EditorPrefs.SetBool(ServiceVisibilityEditorPrefsKey, servicesShown);
				}
				
				var iconSizeWas = EditorGUIUtility.GetIconSize();
				// Helps help box warning icons and toolbar icons to be sharp
				EditorGUIUtility.SetIconSize(IconSize);

				if(isUnfolded)
				{
					if(helpBoxMessage != HelpBoxMessageType.None)
					{
						if(drawAddInitializerButton && helpBoxMessage.HasFlag(HelpBoxMessageType.TargetInitializedWhenBecomesActive))
						{
							DrawHelpBoxes(helpBoxMessage & ~HelpBoxMessageType.TargetInitializedWhenBecomesActive, hasInitializerThatProvidesCustomInitArguments);
							DrawInactiveInitializerHelpBox(HelpBoxMessageType.TargetInitializedWhenBecomesActive);
						}
						else if(helpBoxMessage.HasFlag(HelpBoxMessageType.TargetInitializedWhenDeserialized))
						{
							DrawHelpBoxes(helpBoxMessage & ~HelpBoxMessageType.TargetInitializedWhenDeserialized, hasInitializerThatProvidesCustomInitArguments);
							DrawInactiveInitializerHelpBox(HelpBoxMessageType.TargetInitializedWhenDeserialized);
						}
						else
						{
							DrawHelpBoxes(helpBoxMessage, hasInitializerThatProvidesCustomInitArguments);
						}
					}

					GUILayout.Space(3f);

					if(hasInitializerThatProvidesCustomInitArguments)
					{
						if(!allParametersAreServices || servicesShown)
						{
							DrawInitializerArguments();
						}
					}
					else if(!hideInitArguments)
					{
						var wrapper = targets.FirstOrDefault() as IWrapper;
						var isWrapperWithWrappedObject = wrapper?.WrappedObject is not null;
						for(int parameterIndex = 0; parameterIndex < initParameterTypes.Length; parameterIndex++)
						{
							var isService = !isWrapper && initParametersAreServices[parameterIndex];
							if(!servicesShown && (isService || shouldWaitForServices))
							{
								continue;
							}

							Type parameterType = initParameterTypes[parameterIndex];
							var rect = EditorGUILayout.GetControlRect();
							var prefixLabel = initParameterLabels[parameterIndex];
							var controlRect = EditorGUI.PrefixLabel(rect, prefixLabel);

							if(isService)
							{
								string ambiguousServiceTooltip = null;
								if(Target is Component ambiguityClient)
								{
									InitializerEditorUtility.TryGetAmbiguousLocalService(ambiguityClient, parameterType, out ambiguousServiceTooltip);
								}

								var clicked = EditorServiceTagUtility.Draw(controlRect, nullGuardResult: ambiguousServiceTooltip is null ? default : NullGuardResult.Warning(ambiguousServiceTooltip));
								if(clicked)
								{
									if(Event.current.button == 1)
									{
										#if DEV_MODE
										Debug.Log($"OpenContextMenuForServiceOfClient({Target}, {prefixLabel.text})");
										#endif
										EditorServiceTagUtility.OpenContextMenuForServiceOfClient(Target, parameterType, rect);
									}
									else if(!EditorServiceTagUtility.PingServiceOfClient(Target, parameterType))
									{
										EditorApplication.ExecuteMenuItem("Window/General/Console");
										var type = ServiceAttributeUtility.TryGetInfoForDefiningType(parameterType, out var serviceInfo) ? serviceInfo.classWithAttribute ?? parameterType : parameterType;
										if(parameterType == type)
										{
											Debug.Log($"{TypeUtility.ToString(parameterType)} is registered as a service using the [Service] attribute. Could not locate its script asset.\nThis can happen when the name of the script does not match the type name.");
										}
										else
										{
											Debug.Log($"{TypeUtility.ToString(parameterType)} is registered as a service using the [Service] attribute in the class {TypeUtility.ToString(type)}. Could not locate its script asset.\nThis can happen when the name of the script does not match the type name.");
										}
									}

									LayoutUtility.ExitGUI();
								}

								continue;
							}

							if(shouldWaitForServices)
							{
								var clicked = EditorServiceTagUtility.Draw(controlRect, label: new("Wait For Service", "This service is expected to become available for the client at runtime.\n\nService can be a component that has the Service Tag, or an Object registered as a service in a Services component, that is located in another scene or prefab. The service can also be manually registered at runtime using " + nameof(Service) + "." + nameof(Service.Set) + ".\n\nInitialization will be delayed until the service has become available."));
								if(clicked && Find.Script(parameterType) is { } scriptAsset)
								{
									EditorGUIUtility.PingObject(scriptAsset);
									LayoutUtility.ExitGUI();
								}

								continue;
							}

							if(isWrapperWithWrappedObject)
							{
								bool clicked = EditorServiceTagUtility.Draw(controlRect, label:new("Wrapped Object", "Wrapper has a non-null wrapped object."));
								if(clicked)
								{
									if(Event.current.button == 1)
									{
										#if DEV_MODE
										Debug.Log($"OpenContextMenuForServiceOfClient({Target}, {prefixLabel.text})");
										#endif
										EditorServiceTagUtility.OpenContextMenuForServiceOfClient(Target, parameterType, rect);
									}
									else if(!EditorServiceTagUtility.PingServiceOfClient(Target, parameterType))
									{
										EditorApplication.ExecuteMenuItem("Window/General/Console");
										var type = ServiceAttributeUtility.TryGetInfoForDefiningType(parameterType, out var serviceInfo) ? serviceInfo.classWithAttribute ?? parameterType : parameterType;
										if(parameterType == type)
										{
											Debug.Log($"{TypeUtility.ToString(parameterType)} is registered as a service using the [Service] attribute. Could not locate its script asset.\nThis can happen when the name of the script does not match the type name.");
										}
										else
										{
											Debug.Log($"{TypeUtility.ToString(parameterType)} is registered as a service using the [Service] attribute in the class {TypeUtility.ToString(type)}. Could not locate its script asset.\nThis can happen when the name of the script does not match the type name.");
										}
									}

									LayoutUtility.ExitGUI();
								}
								
								continue;
							}

							// Arguments that are allowed to be null are not tinted, since nothing is wrong with them being missing.
							if(!isWrapper && initParametersAllowNull[parameterIndex])
							{
								EditorGUI.LabelField(controlRect, nullAllowedLabel);
								continue;
							}

							var guiColorWas = GUI.color;

							if(!nullGuardDisabled && !isService && InitializerEditorUtility.TryGetTintForNullGuardResult(NullGuardResultType.Error, out var nullGuardTint))
							{
								GUI.color = nullGuardTint;
							}

							if(rect.Contains(Event.current.mousePosition))
							{
								notFoundLabel.tooltip = string.Format(notFoundTooltip, TypeUtility.ToString(parameterType));
							}

							EditorGUI.LabelField(controlRect, isWrapper ? wrappedObjectNullLabel : notFoundLabel);
							GUI.color = guiColorWas;
						}
					}
				}

				if(!isUnfolded || !drawInitHeader)
				{
					if(InitializableEditorDecorator.InitializerEditorElement is { } initializerElement)
					{
						initializerElement.visible = false;
					}
				}

				if(drawInitHeader)
				{
					DrawInitHeader(headerRect, backgroundBoxRect, ref foldoutRect, labelStyle, isUnfolded, isCollapsible, drawServiceVisibilityIcon, hasInitializers, mixedInitializers, firstInitializer, nullGuardFailures);
				}

				if(drawAddInitializerButton)
				{
					EditorGUI.BeginDisabledGroup(addInitializerDisabled);
					GUI.Label(addInitializerOrContextMenuRect, addInitializerIcon);
					EditorGUI.EndDisabledGroup();
				}
				else if(drawContextMenuButton)
				{
					GUI.Label(addInitializerOrContextMenuRect, contextMenuIcon);
				}

				if(drawNullGuard)
				{
					GUIContent nullGuardIcon = GetNullGuardIconContent(ref nullGuardIconRect);
					GUI.Label(nullGuardIconRect, nullGuardIcon);
				}

				if(drawServiceVisibilityIcon)
				{
					var serviceVisibilityIcon = servicesShown ? servicesShownIcon : servicesHiddenIcon;
					GUI.Label(serviceVisibilityIconRect, serviceVisibilityIcon);
				}

				EditorGUIUtility.SetIconSize(iconSizeWas);

				if(drawTargetField)
				{
					if(targetFieldRect.width > EditorGUIUtility.singleLineHeight)
					{
						bool isInitializable;
						if(initializables.Length > 0)
						{
							isInitializable = initializables.Length > 0 && InitializerEditorUtility.IsInitializable(initializables[0]);
						}
						else if(targets.Length > 0 && targets[0] is IInitializer initializer)
						{
							Type clientType = InitializerEditorUtility.GetClientType(initializer.GetType());
							isInitializable = Find.typesToWrapperTypes.ContainsKey(clientType) || InitializerEditorUtility.IsInitializable(clientType);
						}
						else
						{
							isInitializable = false;
						}

						InitializerEditorUtility.DrawClientField(targetFieldRect, targetProperty, GUIContent.none, isInitializable);
					}
				}
				
				GUIContent GetNullGuardIconContent(ref Rect nullGuardIconRect)
				{
					if(!drawNullGuard)
					{
						return GUIContent.none;
					}
					
					GUIContent nullGuardIcon;

					if(!hasInitializers)
					{
						// Play Mode
						if(!(FirstGameObject?.IsAsset(true) ?? !Application.isPlaying) && Target is IArgs initializable)
						{
							switch (initializable.InitState)
							{
								case InitState.Uninitialized:
									if(firstInitializerEditorOnly?.IsAsync ?? false)
									{
										nullGuardIcon = initStateUninitializedIcon;
										nullGuardIcon.tooltip = "Target is still being initialized asynchronously...";
										return nullGuardIcon;
									}
									
									if(nullGuard.HasFlag(NullArgumentGuard.RuntimeException))
									{
										nullGuardIcon = initStateFailedIcon;
										nullGuardIcon.tooltip = "○ Target has not been initialized.";
										return nullGuardIcon;
									}

									nullGuardIcon = initStateUninitializedIcon;
									nullGuardIcon.tooltip = "Target has not been initialized.";
									return nullGuardIcon;
								case InitState.Initializing:
									nullGuardIcon = GetInitStateInitializingIcon();
									nullGuardIcon.tooltip = "Target initialization is in progress...";
									return nullGuardIcon;
								case InitState.Initialized:
									nullGuardIcon = initStateInitializedIcon;
									nullGuardIcon.tooltip = "◉️ Target has been initialized.";
									return nullGuardIcon;
								case InitState.Failed:
									nullGuardIcon = initStateFailedIcon;
									nullGuardIcon.tooltip = "○ Target initialization has failed.";
									return nullGuardIcon;
								default:
									throw new ArgumentOutOfRangeException(initializable.InitState.ToString());
							}
						}

						// Edit Mode...

						if(!nullGuard.HasFlag(NullArgumentGuard.EditModeWarning) && !Application.isPlaying)
						{
							nullGuardIcon = nullGuardDisabledIcon;
							nullGuardIcon.tooltip = GetTooltip(nullGuard, false, targetCanSelfInitializeWithoutInitializer) + "\n\nNull argument guard is off.";
							return nullGuardIcon;
						}

						if(targets.Length > 0 && targets[0] is IWrapper wrapper)
						{
							if(wrapper.WrappedObject is null)
							{
								nullGuardIcon = nullGuardFailedIcon;
								var wrapperTypeName = TypeUtility.ToString(wrapper.GetType());
								var wrappedTypeName = WrapperUtility.TryGetGetWrappedObjectType(wrapper.GetType(), out var wrappedType) ? TypeUtility.ToString(wrappedType) : "the wrapped type";
								nullGuardIcon.tooltip = GetTooltip(nullGuard, false, targetCanSelfInitializeWithoutInitializer) + "\n\n" +
								                        "<color=#ffd100>Wrapped object is null!</color>\n\n" +
								                        "To fix the issue, perform one of the actions listed below:\n" +
								                        $"1. Add the [Serializable] attribute to {wrappedTypeName} to have Unity create the instance.\n" +
								                        $"2. Attach an Initializer to {wrapperTypeName} and implement CreateWrappedObject.\n" +
								                        $"3. Define a parameterless constructor in {wrapperTypeName} that creates the wrapped object and passes it to the base constructor.";
								return nullGuardIcon;
							}

							nullGuardIcon = nullGuardPassedIcon;
							nullGuardIcon.tooltip
								= GetTooltip(nullGuard, false, true) +
									"\n\nWrapper has a non-null wrapped object.";
							return nullGuardIcon;
						}

						if(allParametersAreServices)
						{
							if(anyParameterIsAsyncLoadedServiceRequiringInitializer && !(shouldWaitForServices && targetSupportsWaitForServices))
							{
								nullGuardIcon = nullGuardFailedIcon;
								nullGuardIcon.tooltip
									= GetTooltip(nullGuard, false, targetCanSelfInitializeWithoutInitializer)
									+ "\n\nAll arguments are services, but some of them are loaded asynchronously, and might not be ready yet when this client is loaded.\n\n"
									+ (targetSupportsWaitForServices
									? "To add support for deferred initialization, do one of the following:\n1. Add [Init(WaitForServices = true)] to the client class.\n2. Attach an Initializer to the client."
									: "Attaching an Initializer to the client is recommended for deferred initialization support.");

								if(ambiguousServiceWarnings.Count > 0)
								{
									nullGuardIcon.tooltip += "\n\n" + ambiguousServiceWarningsTooltip;
								}

								return nullGuardIcon;
							}

							nullGuardIcon = nullGuardPassedIcon;
							nullGuardIcon.tooltip
								= GetTooltip(nullGuard, false, targetCanSelfInitializeWithoutInitializer) +
								(targetCanSelfInitializeWithoutInitializer
								? "\n\nAll arguments are services.\n\nThe client will receive them automatically during initialization.\n\nAdding an Initializer is not necessary - unless there is a need to override some of the services for this particular client."
								: "\n\nAll arguments are services.\n\nThe client can use InitArgs.TryGet to acquire them during initialization, in which case adding an Initializer is not necessary - unless there is a need to override some of the services for this particular client");

							if(ambiguousServiceWarnings.Count > 0)
							{
								nullGuardFailedIcon.tooltip = nullGuardIcon.tooltip + "\n\n" + ambiguousServiceWarningsTooltip;
								nullGuardIcon = nullGuardFailedIcon;
							}

							return nullGuardIcon;
						}

						// Arguments that are not services but are allowed to be null do not need to be provided.
						if(allNonServiceParametersAllowNull && !(anyParameterIsAsyncLoadedServiceRequiringInitializer && !(shouldWaitForServices && targetSupportsWaitForServices)))
						{
							nullGuardIcon = nullGuardPassedIcon;
							nullGuardIcon.tooltip = GetTooltip(nullGuard, false, targetCanSelfInitializeWithoutInitializer) + "\n\nAll arguments are either services or allowed to be null.";

							if(ambiguousServiceWarnings.Count > 0)
							{
								nullGuardFailedIcon.tooltip = nullGuardIcon.tooltip + "\n\n" + ambiguousServiceWarningsTooltip;
								nullGuardIcon = nullGuardFailedIcon;
							}

							return nullGuardIcon;
						}

						if(shouldWaitForServices)
						{
							nullGuardIcon = nullGuardPassedIcon;
							nullGuardIcon.tooltip = GetTooltip(nullGuard, false, targetCanSelfInitializeWithoutInitializer) + "\n\nSome services are expected to become available for the client at runtime.\n\nServices can be components that have the Service Tag, or Objects registered as services in Services components, that are located in other scenes or prefabs. The services can also be manually registered at runtime using " + nameof(Service) + "." + nameof(Service.Set) + ".\n\nInitialization will be delayed until all services have become available.";

							if(ambiguousServiceWarnings.Count > 0)
							{
								nullGuardFailedIcon.tooltip = nullGuardIcon.tooltip + "\n\n" + ambiguousServiceWarningsTooltip;
								nullGuardIcon = nullGuardFailedIcon;
							}

							return nullGuardIcon;
						}

						nullGuardIcon = nullGuardFailedIcon;

						const string suffix = "\n\n" +
						"<color=#ffd100>Missing arguments detected!</color>\n\n" +
						"If a missing argument is a Local Service that only becomes available at runtime, attach an Initializer to the component, and select 'Wait For Service' from the argument's dropdown.\n\n" + 
						"If this client does not need to receive Init arguments at runtime you can hide the Init section using [Init(Enabled = false)].";
						nullGuardIcon.tooltip = GetTooltip(nullGuard, false, targetCanSelfInitializeWithoutInitializer) + suffix;

						if(ambiguousServiceWarnings.Count > 0)
						{
							nullGuardIcon.tooltip += "\n\n" + ambiguousServiceWarningsTooltip;
						}

						return nullGuardIcon;
					}

					if(!isAsset && Target is IArgs initializable2)
					{
						switch (initializable2.InitState)
						{
							case InitState.Uninitialized:
								if(firstInitializerEditorOnly?.IsAsync ?? false)
								{
									nullGuardIcon = initStateUninitializedIcon;
									nullGuardIcon.tooltip = "Target is still being initialized asynchronously...";
									return nullGuardIcon;
								}
								
								if(nullGuard.HasFlag(NullArgumentGuard.RuntimeException))
								{
									nullGuardIcon = initStateFailedIcon;
									nullGuardIcon.tooltip = "○ Target has not been initialized.";
									return nullGuardIcon;
								}
								
								nullGuardIcon = initStateUninitializedIcon;
								nullGuardIcon.tooltip = "Target has not been initialized.";
								return nullGuardIcon;
							case InitState.Initializing:
								nullGuardIcon = GetInitStateInitializingIcon();
								nullGuardIcon.tooltip = "Target initialization is in progress...";
								return nullGuardIcon;
							case InitState.Initialized:
								nullGuardIcon = initStateInitializedIcon;
								nullGuardIcon.tooltip = "◉️ Target has been initialized.";
								return nullGuardIcon;
							case InitState.Failed:
								nullGuardIcon = initStateFailedIcon;
								nullGuardIcon.tooltip = "○ Target initialization has failed.";
								return nullGuardIcon;
							default:
								throw new ArgumentOutOfRangeException(initializable2.InitState.ToString());
						}
					}

					if(nullGuardDisabled)
					{
						nullGuardIcon = nullGuardDisabledIcon;
						nullGuardIconRect.width -= 1f;
						nullGuardIconRect.height -= 1f;
						nullGuardIcon.tooltip = GetTooltip(nullGuard, true, targetCanSelfInitializeWithoutInitializer) + "\n\nNull argument guard is off.";
						return nullGuardIcon;
					}

					if(nullGuardFailures.Count > 0)
					{
						const string suffix = "\n\n" +
						"<color=#ffd100>Missing arguments detected!\n\n" +
						"If a missing argument is a service that only becomes available at runtime, select 'Wait For Service' from the its dropdown menu.\n\n" +
						"If null arguments should be allowed, then set the 'Null Argument Guard' option to 'None'.";
						nullGuardIcon = nullGuardFailedIcon;
						nullGuardIcon.tooltip = GetTooltip(nullGuard, true, targetCanSelfInitializeWithoutInitializer) + suffix;

						if(ambiguousServiceWarnings.Count > 0)
						{
							nullGuardIcon.tooltip += "\n\n" + ambiguousServiceWarningsTooltip;
						}

						return nullGuardIcon;
					}

					if(!string.IsNullOrEmpty(firstInitializerEditorOnly.NullGuardFailedMessage))
					{
						firstInitializerEditorOnly.NullGuardFailedMessage = "";
					}

					nullGuardIcon = nullGuardPassedIcon;
					nullGuardIcon.tooltip = GetTooltip(nullGuard, true, targetCanSelfInitializeWithoutInitializer) + "\n\nAll arguments provided.";

					if(ambiguousServiceWarnings.Count > 0)
					{
						nullGuardFailedIcon.tooltip = nullGuardIcon.tooltip + "\n\n" + ambiguousServiceWarningsTooltip;
						nullGuardIcon = nullGuardFailedIcon;
					}

					return nullGuardIcon;
				}

			}
			finally
			{
				// The layout groups that surround the Init section must be closed even if an exception was
				// thrown, or the method returned early, while drawing its contents. Leaving them open corrupts
				// the IMGUI layout for the rest of the Inspector: the background box still gets drawn, but
				// without any of its contents, and no space is reserved for it, so it ends up overlapping the
				// fields that follow it.
				if(initSectionLayoutGroupsOpen)
				{
					EditorGUILayout.EndVertical();
					EditorGUILayout.EndHorizontal();
				}

				if(ownerSerializedObject.IsValid())
				{
					ownerSerializedObject.ApplyModifiedProperties();
				}

				EditorGUIUtility.hierarchyMode = hierarchyModeWas;
				NowDrawing = null;

				nullGuardFailures.Clear();
			}
		}

		/// <summary>
		/// Finds out whether the client has access to multiple local services of the same type with the
		/// same proximity, for any of the Init arguments that are services.
		/// <para>
		/// This is only done in Edit Mode, because at runtime the problem gets logged as a warning.
		/// This is only called when something that can affect the result has changed, and the results
		/// are additionally cached by <see cref="InitializerEditorUtility.TryGetAmbiguousLocalService"/>.
		/// </para>
		/// </summary>
		private void UpdateAmbiguousServiceWarnings(bool check)
		{
			ambiguousServiceWarnings.Clear();
			ambiguousServiceWarningsTooltip = "";

			if(!check || !hasServiceParameters || Target is not Component client || !client)
			{
				return;
			}

			for(int i = 0; i < initParameterTypes.Length; i++)
			{
				if(initParametersAreServices[i] && InitializerEditorUtility.TryGetAmbiguousLocalService(client, initParameterTypes[i], out var warning))
				{
					ambiguousServiceWarnings.Add(warning);
				}
			}

			ambiguousServiceWarningsTooltip = string.Join("\n\n", ambiguousServiceWarnings);
		}

		/// <summary>
		/// Gets a value indicating whether initialization of a client is still in progress at runtime.
		/// <para>
		/// This is the case when one of the client's Init arguments is a service that has not become
		/// available yet; the client is disabled until all of them have been acquired.
		/// </para>
		/// </summary>
		/// <returns> <see langword="true"/> if the client is waiting for its Init arguments; otherwise, <see langword="false"/>. </returns>
		private bool IsClientWaitingForInitArguments()
		{
			if(!Application.isPlaying)
			{
				return false;
			}

			// With a Wrapper it is the wrapped object, and not the component itself, that gets initialized.
			foreach(var initializable in initializables)
			{
				if(initializable is IInitializableEditorOnly { InitState: InitState.Initializing })
				{
					return true;
				}
			}

			return Target is IInitializableEditorOnly { InitState: InitState.Initializing };
		}

		/// <summary>
		/// Gets the client whose initialization has failed at runtime, if there is one.
		/// </summary>
		/// <param name="failedClient"> When this method returns, contains the client whose
		/// <see cref="IInitializableEditorOnly.InitState"/> is <see cref="InitState.Failed"/>,
		/// if one was found; otherwise, <see langword="null"/>. </param>
		/// <returns> <see langword="true"/> if initialization of the client has failed; otherwise, <see langword="false"/>. </returns>
		private bool TryGetFailedClient(out IInitializableEditorOnly failedClient)
		{
			// With a Wrapper it is the wrapped object, and not the component itself, that gets initialized.
			foreach(var initializable in initializables)
			{
				if(initializable is IInitializableEditorOnly { InitState: InitState.Failed } initializableWithFailedInit)
				{
					failedClient = initializableWithFailedInit;
					return true;
				}
			}

			if(Target is IInitializableEditorOnly { InitState: InitState.Failed } targetWithFailedInit)
			{
				failedClient = targetWithFailedInit;
				return true;
			}

			failedClient = null;
			return false;
		}

		/// <summary>
		/// Gets a message explaining why initialization of the client failed at runtime,
		/// if its initialization has indeed failed.
		/// </summary>
		/// <param name="message"> When this method returns, contains an explanation of what went wrong,
		/// if initialization of the client has failed; otherwise, <see langword="null"/>. </param>
		/// <returns> <see langword="true"/> if initialization of the client has failed; otherwise, <see langword="false"/>. </returns>
		private bool TryGetClientInitFailedMessage(out string message)
		{
			if(!TryGetFailedClient(out var failedClient))
			{
				message = null;
				return false;
			}

			message = GetClientInitFailedMessage(failedClient);
			return true;
		}

		/// <summary>
		/// Gets a message explaining why initialization of the <paramref name="failedClient"/> failed at runtime.
		/// </summary>
		/// <param name="failedClient"> A client whose initialization has failed. </param>
		internal static string GetClientInitFailedMessage([DisallowNull] IInitializableEditorOnly failedClient)
		{
			// The message is recorded by the client when its initialization fails. It can be missing if the
			// failure took place before the client had a chance to record it - after a domain reload, say.
			var message = failedClient.NullGuardFailedMessage is { Length: > 0 } recordedMessage
				? recordedMessage
				: $"Initialization of {TypeUtility.ToString(failedClient.GetType())} failed. See the Console for more information.";

			return message + ClientInitFailedHelpLink;
		}

		private static bool CanThrowRuntimeExceptions(bool hasInitializers, bool targetCanSelfInitializeWithoutInitializer) => hasInitializers || targetCanSelfInitializeWithoutInitializer;

		private bool CanUseInitializersToStoreUnfoldedState(bool hasInitializers) => hasInitializers && initializables.Length > 0;
		private Type GetIsUnfoldedUserDataType() => Target?.GetType() ?? typeof(Object);

		private void DrawInactiveInitializerHelpBox(HelpBoxMessageType message)
		{
			bool usingOnAfterDeserialize = message == HelpBoxMessageType.TargetInitializedWhenDeserialized;
			var helpBoxText = usingOnAfterDeserialize ? ClientInitializedDuringOnAfterDeserializeLabel : ClientInitializedWhenBecomesActiveLabel;

			GUILayout.Space(3f);

			helpBoxTextStyle ??= new(EditorStyles.label)
			{
				richText = true,
				wordWrap = true,
				alignment = TextAnchor.MiddleLeft
			};

			var boxWidth = EditorGUIUtility.currentViewWidth - 55f;
			var textWidth = boxWidth - 30f; 
			var textHeight = helpBoxTextStyle.CalcHeight(helpBoxText, textWidth);
			var boxHeight = Mathf.Max(textHeight + 14f + 45f, 75f);
			var helpBoxRect = GUILayoutUtility.GetRect(boxWidth, boxHeight, EditorStyles.helpBox);
			helpBoxRect.height = boxHeight;
			helpBoxRect.width = boxWidth;

			GUI.Label(helpBoxRect, "", EditorStyles.helpBox);

			var iconRect = helpBoxRect;
			iconRect.x += 5f;
			iconRect.width = IconWidth;
			iconRect.y += 20f;

			GUI.Label(iconRect, Styles.InfoIcon);

			var textRect = helpBoxRect; 
			textRect.x += 25f;
			textRect.y += 51f;
			textRect.width -= 25f;
			textRect.height = EditorGUIUtility.singleLineHeight;
			textRect.width = textWidth;
			textRect.height = textHeight;
			GUI.Label(textRect, helpBoxText, helpBoxTextStyle);

			var toggleRect = helpBoxRect;
			const float TogglesLeftOffset = 7f;
			const float textRightRightOffset = 10f;
			toggleRect.x += TogglesLeftOffset;
			float buttonMaxWidth = helpBoxRect.width - 45f;
			toggleRect.width -= TogglesLeftOffset + textRightRightOffset;
			toggleRect.y += 8f;
			toggleRect.height = EditorGUIUtility.singleLineHeight;

			var buttonStyle = EditorStyles.radioButton;

			buttonStyle.CalcMinMaxWidth(useOnAfterDeserializeButtonLabel, out float buttonOptimalWidth, out _);
			toggleRect.width = Mathf.Min(buttonOptimalWidth, buttonMaxWidth);
			if(GUI.Toggle(toggleRect, usingOnAfterDeserialize, useOnAfterDeserializeButtonLabel, buttonStyle) && !usingOnAfterDeserialize)
			{
				InitializerEditorUtility.AddInitializer(targets, typeof(InactiveInitializer));
			}

			toggleRect.y += toggleRect.height + 2f;
			buttonStyle.CalcMinMaxWidth(useAwakeButtonLabel, out buttonOptimalWidth, out _);
			toggleRect.width = Mathf.Min(buttonOptimalWidth, buttonMaxWidth);
			if(GUI.Toggle(toggleRect, !usingOnAfterDeserialize, useAwakeButtonLabel, buttonStyle) && usingOnAfterDeserialize)
			{
				LayoutUtility.OnLayoutEvent(RemoveInitializerFromAllTargets);
			}
		}

		private static void DrawHelpBoxes(HelpBoxMessageType message, bool hasInitializerThatProvidesCustomInitArguments)
		{
			if(message.HasFlag(HelpBoxMessageType.TargetInitializedWhenBecomesActive))
			{
				DrawHelpBox(MessageType.Info, ClientInitializedWhenBecomesActiveLabel);
			}
			else if(message.HasFlag(HelpBoxMessageType.TargetInitializedWhenDeserialized))
			{
				DrawHelpBox(MessageType.Info, ClientInitializedDuringOnAfterDeserializeLabel);
			}
		}

		private static void DrawHelpBox(MessageType type, GUIContent content, string url = "")
		{
			// Without this an empty box would be drawn, which just looks like a rendering glitch to the user.
			if(string.IsNullOrEmpty(content.text))
			{
				#if DEV_MODE
				Debug.LogWarning($"DrawHelpBox called with empty content. MessageType:{type}, url:\"{url}\".");
				#endif
				return;
			}

			GUILayout.Space(3f);

			helpBoxTextStyle ??= new(EditorStyles.label)
			{
				richText = true,
				wordWrap = true,
				alignment = TextAnchor.MiddleLeft
			};

			var boxWidth = EditorGUIUtility.currentViewWidth - 55f;
			var textWidth = boxWidth - 30f; 
			var textHeight = helpBoxTextStyle.CalcHeight(content, textWidth);
			var boxHeight = Mathf.Max(textHeight + 14f, 30f);
			var helpBoxRect = GUILayoutUtility.GetRect(boxWidth, boxHeight, EditorStyles.helpBox);
			helpBoxRect.width = boxWidth;
			helpBoxRect.height = boxHeight;

			GUI.Label(helpBoxRect, "", EditorStyles.helpBox);

			var iconRect = helpBoxRect;
			iconRect.x += 5f;
			iconRect.width = IconWidth;
			GUI.Label(iconRect, type switch
			{
				MessageType.Error => Styles.ErrorIcon,
				MessageType.Warning => Styles.WarningIcon,
				_ => Styles.InfoIcon,
			});

			var textRect = helpBoxRect; 
			textRect.x += 25f;
			textRect.y += 7f;
			textRect.width -= 25f;
			textRect.height = EditorGUIUtility.singleLineHeight;
			textRect.width = textWidth;
			textRect.height = textHeight;

			GUI.Label(textRect, content, helpBoxTextStyle);

			if(url.Length > 0)
			{
				EditorGUIUtility.AddCursorRect(textRect, MouseCursor.Link);
				if(GUI.Button(textRect, GUIContent.none, EditorStyles.label))
				{
					Application.OpenURL(url);
				}
			}
		}

		bool IsGameObjectInactive()
		{
			if(gameObjects.Length == 0)
			{
				return false;
			}

			// activeInHierarchy is always false for prefab assets, using activeSelf is more reliable.
			for(var transform = gameObjects[0].transform; transform; transform = transform.transform.parent)
			{
				if(!transform.gameObject.activeSelf)
				{
					return true;
				}
			}

			return false;
		}

		bool CanInitializerInitInactiveTarget([AllowNull] IInitializerEditorOnly initializerEditorOnly) => initializerEditorOnly is { CanInitTargetWhenInactive: true };
		bool IsInitializableUnableToInitSelfWhenInactive() => initializables.Length == 0 || initializables[0] is not IInitializableEditorOnly { CanInitSelfWhenInactive: true };

		private void DrawInitHeader(Rect headerRect, Rect backgroundBoxRect, ref Rect foldoutRect, GUIStyle labelStyle, bool isUnfolded, bool isCollapsible, bool drawServiceVisibilityIcon, bool hasInitializers, bool mixedInitializers, Object firstInitializer, List<NullGuardResult> nullGuardFailures)
		{
			#if DEV_MODE && DEBUG && !INIT_ARGS_DISABLE_PROFILING
			using var x = drawInitHeaderGUIMarker.Auto();
			#endif

			// Derive the header background from the box that surrounds the Init section, so that it covers the box's
			// full width, and is aligned with its top edge. The offsets can not be hard-coded, because the padding of
			// the background styles differs between Unity versions (EditorStyles.helpBox has larger padding starting
			// from Unity 6.5).
			var backgroundRect = headerRect;
			backgroundRect.y -= HeaderContentOffsetY;
			backgroundRect.x = backgroundBoxRect.x;
			backgroundRect.width = backgroundBoxRect.width;

			var remainingRect = headerRect;
			float xMax = headerRect.xMax - IconWidth - 3f;
			if(drawServiceVisibilityIcon)
			{
				xMax -= IconWidth;
			}

			if(isResponsibleForInitializerEditorLifetime)
			{
				xMax -= IconWidth;
			}

			remainingRect.x += EditorStyles.label.CalcSize(headerLabel).x + 15f;
			remainingRect.xMax = xMax;
			AfterHeaderGUI?.Invoke(remainingRect, initializerEditor);

			var foldoutClickableRect = foldoutRect;
			foldoutClickableRect.x -= 5f;
			foldoutClickableRect.width += 5f;
			foldoutClickableRect.x -= 12f;
			foldoutClickableRect.width += 12f;
			
			bool setUnfolded = isUnfolded;
			if(Event.current.type == EventType.MouseDown && foldoutClickableRect.Contains(Event.current.mousePosition))
			{
				if(Event.current.button == 0)
				{
					setUnfolded = isCollapsible ? !isUnfolded : isUnfolded;
				}
				else if(Event.current.button == 1)
				{
					if(hasInitializers)
					{
						OnInitializerContextMenuButtonPressed(firstInitializer, mixedInitializers, null);
					}
					else if(Target is { } target && target)
					{
						var initializableType = target.GetType();
						var script = target is MonoBehaviour monoBehaviour ? MonoScript.FromMonoBehaviour(monoBehaviour) : Find.Script(initializableType);
						var menu = new GenericMenu();
						menu.AddItem(new("Show Init Section"), true, () => ToggleHideInitSection(script, initializableType));
						menu.ShowAsContext();
					}
				}

				Event.current.Use();
			}

			var guiWasEnabled = GUI.enabled;
			if(Event.current.type is EventType.Repaint)
			{
				initArgsFoldoutBackgroundStyle.Draw(backgroundRect, false, false, false, false);
			}

			foldoutRect.x -= 12f;

			if(initParameterTypes.Length is 0 || nullGuardFailures.Count > 0)
			{
				GUI.enabled = false;
			}

			if(Event.current.type is EventType.Repaint)
			{
				labelStyle.Draw(foldoutRect, headerLabel, GUIUtility.GetControlID(FocusType.Passive), isUnfolded);
			}

			GUI.enabled = guiWasEnabled;

			if(setUnfolded != isUnfolded)
			{
				if(CanUseInitializersToStoreUnfoldedState(hasInitializers))
				{
					for(int i = 0, count = initializers.Length; i < count; i++)
					{
						var initializer = initializers[i];
						if(initializer)
						{
							#if DEV_MODE && DEBUG_SET_UNFOLDED
							Debug.Log($"SetIsInspectorExpanded({initializer.GetType().Name}, {setUnfolded})");
							#endif
							
							LayoutUtility.OnLayoutEvent(() =>
							{
								if(initializer)
								{
									InternalEditorUtility.SetIsInspectorExpanded(initializer, setUnfolded);
								}
							});
						}
					}
				}
				else
				{
					Type userDataType = GetIsUnfoldedUserDataType();

					#if DEV_MODE && DEBUG_ENABLED
					Debug.Log($"SetUserData({userDataType.Name}, {setUnfolded})");
					#endif

					LayoutUtility.OnLayoutEvent(() =>
					{
						EditorPrefsUtility.SetUserData(userDataType, IsUnfoldedUserDataKey, setUnfolded);
					});
				}

				LayoutUtility.ExitGUI();
			}

			#if DEV_MODE
			if(Event.current.alt)
			{
				var color = Color.yellow;
				color.a = 0.5f;
				EditorGUI.DrawRect(foldoutClickableRect, color);
			}
			#endif
		}

		[return: MaybeNull]
		public Editor GetOrCreateInitializerEditor()
		{
			if(!initializerEditor && initializers.Length > 0 && initializers[0])
			{
				isResponsibleForInitializerEditorLifetime = true;
				Editor.CreateCachedEditor(initializers, null, ref initializerEditor);
				if(initializerEditor is InitializerEditor setup)
				{
					setup.Setup(this);
				}
			}

			return initializerEditor;
		}

		private void DrawInitializerArguments()
		{
			if(initializers.Length is 0 || !initializers[0])
			{
				if(initializerEditor is not null)
				{
					EditorDecoratorInjector.RemoveFrom(initializerEditor, ExecutionOptions.CanBeExecutedImmediately);
				}

				return;
			}

			if(!initializerEditor)
			{
				isResponsibleForInitializerEditorLifetime = true;
				Editor.CreateCachedEditor(initializers, null, ref initializerEditor);
				if(initializerEditor is InitializerEditor setup)
				{
					setup.Setup(this);
				}
			}

			// If Initializer Editor is VisualElement-based (instead of IMGUI)
			// then position it correctly and set it visible.
			if(InitializableEditorDecorator.InitializerEditorElement is { } initializerElement)
			{
				const float BottomPadding = 5f;
				var height = initializerElement.resolvedStyle.height + BottomPadding;
				guiLayoutOption[0] = GUILayout.Height(height);
				var rect = EditorGUILayout.GetControlRect(guiLayoutOption);
				initializerElement.style.left = rect.x;
				initializerElement.style.top = rect.y;
				initializerElement.visible = true;
				return;
			}

			if(initializerEditor is InitializerEditor internalInitializerEditor)
			{
				var nowDrawing = LayoutUtility.NowDrawing;
				internalInitializerEditor.OnBeforeNestedInspectorGUI();
				if(!initializerEditor || !initializerEditor.target)
				{
					if(initializerEditor is not null)
					{
						EditorDecoratorInjector.RemoveFrom(initializerEditor, ExecutionOptions.CanBeExecutedImmediately);
					}

					return;
				}

				internalInitializerEditor.DrawArgumentFields();
				internalInitializerEditor.OnAfterNestedInspectorGUI(nowDrawing);
			}
			else
			{
				initializerEditor.OnNestedInspectorGUI();
			}
		}

		private string GetInitArgumentsTooltip([DisallowNull] Type[] initParameterTypes, bool[] initParametersAreServices, bool hasInitializers)
		{
			int count = initParameterTypes.Length;

			var sb = new StringBuilder();

			if(count > 0)
			{
				if((allParametersAreServices && targetCanSelfInitializeWithoutInitializer) || (hasInitializers && nullGuardFailureCountLastFrame is 0))
				{
					sb.Append("The client will receive ");
					sb.Append(count switch
					{
						1 => "one argument",
						2 => "two arguments",
						3 => "three arguments",
						4 => "four arguments",
						5 => "five arguments",
						6 => "six arguments",
						7 => "seven arguments",
						8 => "eight arguments",
						9 => "nine arguments",
						10 => "ten arguments",
						11 => "eleven arguments",
						12 => "twelve arguments",
						_ => $"{count} arguments"
					});

					sb.Append(" during initialization:");
				}
				else if(allParametersAreServices && targetImplementsIArgs && !hasInitializers)
				{
					sb.Append(count switch
					{
						1 => "One argument is",
						2 => "Both arguments are",
						3 => "All three arguments are",
						4 => "All four arguments are",
						5 => "All five arguments are",
						6 => "All six arguments are",
						7 => "All seven arguments are",
						8 => "All eight arguments are",
						9 => "All nine arguments are",
						10 => "All ten arguments are",
						11 => "All eleven arguments are",
						12 => "All twelve arguments are",
						_ => $"All {count} arguments are"
					});

					sb.Append(" available for the client:");
				}
				else
				{
					sb.Append("The client can receive ");
					sb.Append(count switch
					{
						1 => "one argument",
						2 => "two arguments",
						3 => "three arguments",
						4 => "four arguments",
						5 => "five arguments",
						6 => "six arguments",
						7 => "seven arguments",
						8 => "eight arguments",
						9 => "nine arguments",
						10 => "ten arguments",
						11 => "eleven arguments",
						12 => "twelve arguments",
						_ => $"{count} arguments"
					});

					sb.Append(" during initialization:");
				}
				
				for(int i = 0; i < count; i++)
				{
					sb.Append('\n');
					sb.Append(i + 1);
					sb.Append(". ");
					sb.Append(TypeUtility.ToString(initParameterTypes[i]));
					if(initParametersAreServices[i])
					{
						sb.Append(" <color=grey>(Service)</color>");
					}
				}
			}

			if(Target is IInitializer initializer)
			{
				if(!initializer.Target)
				{
					if(sb.Length > 0)
					{
						sb.Append("\n\n");
					}

					sb.Append("Client component will be attached to the game object at runtime.");
				}
				else if(initializer.Target is Component targetComponent && (initializer is not Component initializerComponent || initializerComponent.gameObject != targetComponent.gameObject))
				{
					sb.Append("\n\nClient component will be instantiated at runtime.");
				}
			}

			return sb.ToString();
		}

		private string GetServiceVisibilityTooltip([DisallowNull] Type[] initParameterTypes, [DisallowNull] bool[] initServiceParameters, bool allParametersAreServices, bool hasInitializers, bool servicesShown)
		{
			var sb = new StringBuilder();

			int serviceCount = initServiceParameters.Count(b => b);
			sb.Append(serviceCount switch
			{
				1 => "One service argument is",
				2 => "Two service arguments are",
				3 => "Three service arguments are",
				4 => "Four service arguments are",
				5 => "Five service arguments are",
				6 => "Six service arguments are",
				_ => serviceCount + " service arguments are"
			});

			sb.Append(servicesShown ? " shown:" : " hidden:");

			for(int i = 0, count = initParameterTypes.Length; i < count; i++)
			{
				if(initServiceParameters[i])
				{
					sb.Append("\n ");
					sb.Append(TypeUtility.ToString(initParameterTypes[i]));
				}
			}

			if(hasInitializers || allParametersAreServices)
			{
				sb.Append("\n\nThese services can be provided automatically during initialization.");
			}

			return sb.ToString();
		}

		private static string GetTooltip(NullArgumentGuard guard, bool hasInitializers, bool targetCanSelfInitializeWithoutInitializer)
		{
			return CanThrowRuntimeExceptions(hasInitializers, targetCanSelfInitializeWithoutInitializer) 
			? guard switch
			{
				NullArgumentGuard.EditModeWarning => "Null Argument Guard:\n◉️ Edit Mode Warning\n○ Runtime Exception",
				NullArgumentGuard.RuntimeException => "Null Argument Guard:\n○ Edit Mode Warning\n◉️ Runtime Exception",
				NullArgumentGuard.EditModeWarning | NullArgumentGuard.RuntimeException => "Null Argument Guard:\n◉️ Edit Mode Warning\n◉️ Runtime Exception",
				_ => "Null Argument Guard:\n○ Edit Mode Warning\n○ Runtime Exception"
			}
			:  guard switch
			{
				NullArgumentGuard.EditModeWarning => "Null Argument Guard:\n◉️ Edit Mode Warning",
				_ => "Null Argument Guard:\n○ Edit Mode Warning"
			};
		}

		/// <param name="canThrowRuntimeExceptions">
		/// If component does not have an Initializer and does not derive from MonoBehaviour{T...} etc., then the only type of
		/// warning that can be enabled is showing a warning icon in the Inspector in Edit Mode. 
		/// </param>
		private void OnInitializerNullGuardButtonPressed(NullArgumentGuard nullGuard, Rect nullGuardIconRect, bool canThrowRuntimeExceptions, bool canChangeNullArgumentGuard)
		{
			var menu = new GenericMenu();

			switch(Event.current.button)
			{
				case 0:
					if(canChangeNullArgumentGuard)
					{
						menu.AddItem(new("None"), nullGuard is NullArgumentGuard.None, () => SetNullArgumentGuardFlags(NullArgumentGuard.None));
						menu.AddItem(new("Edit Mode Warning"), nullGuard.IsEnabled(NullArgumentGuard.EditModeWarning), () => Toggle(NullArgumentGuard.EditModeWarning));

						if(canThrowRuntimeExceptions)
						{
							menu.AddItem(new("Runtime Exception"), nullGuard.IsEnabled(NullArgumentGuard.RuntimeException), () => Toggle(NullArgumentGuard.RuntimeException));
							menu.AddItem(new("All"), nullGuard is (NullArgumentGuard.EditModeWarning | NullArgumentGuard.RuntimeException), () => SetNullArgumentGuardFlags(NullArgumentGuard.EditModeWarning | NullArgumentGuard.RuntimeException));
						}
						else // for now these features are not supported without an initializer
						{
							menu.AddDisabledItem(new("Runtime Exception"), false);
							menu.AddDisabledItem(new("All"), false);
						}
					}
					else
					{
						menu.AddDisabledItem(new("None"), nullGuard is NullArgumentGuard.None);
						menu.AddDisabledItem(new("Edit Mode Warning"), nullGuard.IsEnabled(NullArgumentGuard.EditModeWarning));
						menu.AddDisabledItem(new("Runtime Exception"), nullGuard.IsEnabled(NullArgumentGuard.RuntimeException));
						menu.AddDisabledItem(new("All"), nullGuard is (NullArgumentGuard.EditModeWarning | NullArgumentGuard.RuntimeException));
					}

					break;
				case 1:
					menu.AddItem(new("Debug"), false, ()=> EditorApplication.ExecuteMenuItem(ServiceDebuggerWindow.MenuItemName));
					menu.AddItem(new("Help"), false, ()=> Application.OpenURL("https://docs.sisus.co/init-args/common-problems-solutions/client-not-receiving-services/"));
					break;
				default:
					return;
			}

			void Toggle(NullArgumentGuard flag) => SetNullArgumentGuardFlags(nullGuard.WithFlagToggled(flag));

			menu.DropDown(nullGuardIconRect);
		}

		public void AddInitializer(Rect addButtonRect)
		{
			var target = targets[0];
			var targetType = target.GetType();
			var initializerTypes = InitializerEditorUtility.GetInitializerTypes(targetType, matchInitializersForDerivedAndInterfaceTypes: true).ToArray();
			
			int count = initializerTypes.Length;
			if(count > 0)
			{
				var menu = new GenericMenu();
				int activeOptions = 0;
				foreach(var initializerType in initializerTypes)
				{
					var label = new GUIContent(TypeUtility.ToString(initializerType));
					if(IsTargetedByInitializerOfType(initializerType))
					{
						menu.AddDisabledItem(label, true);
					}
					else
					{
						menu.AddItem(label, false, () => InitializerEditorUtility.AddInitializer(targets, initializerType));
						activeOptions++;
					}
				}

				if(activeOptions == 1)
				{
					InitializerEditorUtility.AddInitializer(targets, initializerTypes.First(initializerType => !IsTargetedByInitializerOfType(initializerType)));
				}
				else
				{
					menu.DropDown(addButtonRect);
				}
			}
			else
			{
				var menu = new GenericMenu();
				menu.AddItem(new("Generate Initializer"), false, () => InitializerEditorUtility.GenerateAndAttachInitializer(targets, target));
				menu.DropDown(addButtonRect);
			}

			GUI.changed = true;

			if(Event.current != null)
			{
				LayoutUtility.ExitGUI();
			}
		}

		private bool IsTargetedByInitializerOfType(Type initializerType)
		{
			for(int i = 0, count = gameObjects.Length; i < count; i++)
			{
				var gameObject = gameObjects[i];
				foreach(var initializer in gameObject.GetComponentsNonAlloc<IInitializer>())
				{
					if(initializer.GetType() == initializerType && initializer.Target == targets[i])
					{
						return true;
					}
				}
			}

			return false;
		}

		private void OnInitializerContextMenuButtonPressed(Object firstInitializer, bool mixedInitializers, Rect? toggleInitializerRect)
		{
			var menu = new GenericMenu();

			menu.AddItem(new("Reset"), false, Reset);

			menu.AddSeparator("");

			menu.AddItem(new("Remove"), false, () => LayoutUtility.OnLayoutEvent(RemoveInitializerFromAllTargets));

			if(MonoScript.FromMonoBehaviour(firstInitializer as MonoBehaviour) is { } scriptAsset && AssetDatabase.IsMainAsset(scriptAsset))
			{
				menu.AddSeparator("");
				menu.AddItem(new("Edit Script"), false, () => AssetDatabase.OpenAsset(scriptAsset));
				menu.AddItem(new("Ping Script"), false, () => EditorApplication.delayCall += () => EditorGUIUtility.PingObject(scriptAsset));
			}

			if(!mixedInitializers)
			{
				menu.AddSeparator("");
				menu.AddItem(new("Preset"), false, () => PresetSelector.ShowSelector(initializers, null, true));
			}

			if(toggleInitializerRect.HasValue)
			{
				menu.DropDown(toggleInitializerRect.Value);
			}
			else
			{
				menu.ShowAsContext();
			}

			void Reset()
			{
				EditorGUIUtility.editingTextField = false;

				Object destroyWhenDone;
				Object copySource;
				if(firstInitializer is Component)
				{
					var tempGameObject = new GameObject("");
					tempGameObject.SetActive(false);
					destroyWhenDone = tempGameObject;
					var tempComponent = tempGameObject.AddComponent(firstInitializer.GetType());
					tempComponent.hideFlags = HideFlags.HideInInspector;
					(tempComponent as IInitializer).Target = Target;
					copySource = tempComponent;
				}
				else if(firstInitializer is ScriptableObject)
				{
					var tempScriptableObject = ScriptableObject.CreateInstance(firstInitializer.GetType());
					(tempScriptableObject as IInitializer).Target = Target;
					copySource = tempScriptableObject;
					destroyWhenDone = tempScriptableObject;
				}
				else
				{
					return;
				}

				ForEachInitializer("", (index, initializer) =>
				{
					EditorUtility.CopySerialized(copySource, initializer);
					((IInitializer)initializer).Target = targets[index];
					initializer.hideFlags = gameObjects.Length >= index && targets[index] ? HideFlags.HideInInspector : HideFlags.None;
				});

				Object.DestroyImmediate(destroyWhenDone);
			}
		}

		private void RemoveInitializerFromAllTargets()
		{
			if(initializerEditor)
			{
				AnyPropertyDrawer.Dispose(initializerEditor.serializedObject);
			}

			ForEachInitializer("Remove Initializer", RemoveInitializer);

			if(isResponsibleForInitializerEditorLifetime && initializerEditor)
			{
				EditorDecoratorInjector.RemoveFrom(initializerEditor, ExecutionOptions.CanBeExecutedImmediately);
				Object.DestroyImmediate(initializerEditor);
				initializerEditor = null;
			}

			if(targets[0] is ScriptableObject scriptableObject
				&& TypeUtility.DerivesFromGenericBaseType(scriptableObject.GetType())
				&& ownerSerializedObject.FindProperty("initializer") is SerializedProperty initializerProperty)
			{
				initializerProperty.objectReferenceValue = null;
				ownerSerializedObject.ApplyModifiedProperties();
			}

			foreach(var target in targets)
			{
				string path = target ? AssetDatabase.GetAssetPath(target) : null;
				if(!string.IsNullOrEmpty(path))
				{
					AssetDatabase.ImportAsset(path);
				}
			}

			Changed?.Invoke(this);
		}

		void RemoveInitializer(Object initializer)
		{
			if(AssetDatabase.IsSubAsset(initializer))
			{
				AssetDatabase.RemoveObjectFromAsset(initializer);
			}

			if(initializer)
			{
				Undo.DestroyObjectImmediate(initializer);
			}
		}

		private void ForEachInitializer(string undoName, Action<int, Component> action)
		{
			if(!string.IsNullOrEmpty(undoName))
			{
				Undo.RecordObjects(initializers, undoName);
			}

			for(int i = 0, count = initializers.Length; i < count; i++)
			{
				var initializer = initializers[i] as Component;
				if(initializer)
				{
					action(i, initializer);
				}
			}

			if(initializerEditor)
			{
				initializerEditor.serializedObject.Update();

				#if DEV_MODE && DEBUG_REPAINT
				Debug.Log(initializerEditor.GetType().Name + "Repaint");
				#if DEV_MODE && DEBUG_REPAINT && DEBUG && !INIT_ARGS_DISABLE_PROFILING
				Profiler.BeginSample("Sisus.Repaint");
				#endif
				#endif

				initializerEditor.Repaint();

				#if DEV_MODE && DEBUG_REPAINT && DEBUG && !INIT_ARGS_DISABLE_PROFILING
				Profiler.EndSample();
				#endif
			}
		}

		private void ForEachInitializer(string undoName, Action<Object> action)
		{
			var notNullInitializers = initializers.All(i => (bool)i) ? initializers : initializers.Where(i => (bool)i).ToArray();
			if(!string.IsNullOrEmpty(undoName) && notNullInitializers.Length > 0)
			{
				Undo.RecordObjects(notNullInitializers, undoName);
			}

			for(int i = 0, count = notNullInitializers.Length; i < count; i++)
			{
				action(notNullInitializers[i]);
			}

			if(initializerEditor && initializerEditor.target)
			{
				initializerEditor.serializedObject.Update();

				#if DEV_MODE && DEBUG_REPAINT
				Debug.Log(initializerEditor.GetType().Name + "Repaint");
				#if DEV_MODE && DEBUG_REPAINT && DEBUG && !INIT_ARGS_DISABLE_PROFILING
				Profiler.BeginSample("Sisus.Repaint");
				#endif
				#endif

				initializerEditor.Repaint();

				#if DEV_MODE && DEBUG_REPAINT && DEBUG && !INIT_ARGS_DISABLE_PROFILING
				Profiler.EndSample();
				#endif
			}
		}

		public void Dispose()
		{
			#if DEV_MODE && DEBUG_DISPOSE
			Debug.Log($"{GetType().Name}.Dispose() with Event.current:{Event.current?.type.ToString() ?? "None"}");
			#endif

			if(Changed is not null)
			{
				var callback = Changed;
				Changed = null;
				callback(this);
			}

			Service.AnyChangedEditorOnly -= OnAnyServiceChanged;
			ServiceTag.ChangedEditorOnly -= OnLocalServicesChanged;
			Services.ChangedEditorOnly -= OnLocalServicesChanged;
			EditorApplication.hierarchyChanged -= OnLocalServicesChanged;

			if(initializerEditor && isResponsibleForInitializerEditorLifetime)
			{
				Object.DestroyImmediate(initializerEditor);
				initializerEditor = null;
			}

			#if ODIN_INSPECTOR
			if(odinPropertyTree != null)
			{
				odinPropertyTree.Dispose();
				odinPropertyTree = null;
			}

			if(initializersSerializedObject is not null)
			{
				initializersSerializedObject.Dispose();
				initializersSerializedObject = null;
			}
			#endif

			AfterHeaderGUI = null;
			NowDrawing = null;
			// Set target to null, so that IsValid() will return false
			targets[0] = null;
		}

		private void GetInitializersOnTargets(out bool hasInitializers, out Object firstInitializer)
		{
			#if DEV_MODE
			using var x = getInitializersOnTargetsGUIMarker.Auto();
			#endif

			if(initializerEditor)
			{
				initializers = initializerEditor.targets;
				firstInitializer = initializers[0];
				hasInitializers = firstInitializer;
				return;
			}

			if(lockInitializers)
			{
				firstInitializer = initializers.Length == 0 ? null : initializers[0];
				hasInitializers = firstInitializer;
				if(!hasInitializers && headerLabel.text != DefaultHeaderText)
				{
					headerLabel.text = DefaultHeaderText;
					GUI.changed = true;
				}
				return;
			}

			int targetCount = targets.Length;
			hasInitializers = false;
			Array.Resize(ref initializers, targetCount);

			firstInitializer = null;
			for(int i = 0; i < targetCount; i++)
			{
				initializers[i] = null;

				var rootObject = rootObjects[i];
				if(!InitializerEditors.InitializersOnInspectedObjects.TryGetValue(rootObject, out var initializersOnRootObject))
				{
					continue;
				}

				foreach(var initializer in initializersOnRootObject)
				{
					if(!ShouldDrawInitializerEmbedded(initializer))
					{
						continue;
					}

					var initializerAsObject = initializer as Object;
					if(!initializerAsObject)
					{
						continue;
					}

					initializers[i] = initializerAsObject;
					hasInitializers = true;

					if(!firstInitializer)
					{
						firstInitializer = initializerAsObject;
					}
				}
			}
		}

		private bool ShouldDrawInitializerEmbedded([DisallowNull] IInitializer initializer)
		{
			if(initializer is Object initializerAsObject && !initializerAsObject)
			{
				return false;
			}

			var initializerTarget = initializer.Target;
			if(!initializerTarget)
			{
				return false;
			}

			foreach(var target in targets)
			{
				if(initializerTarget == target)
				{
					return true;
				}
			}

			return false;
		}

		[Flags]
		private enum HelpBoxMessageType
		{
			None = _0,
			TargetInitializedWhenBecomesActive = _1,
			TargetInitializedWhenDeserialized = _2,
			TargetHidesAwake = _0
		}

		#if DEV_MODE && DEBUG && !INIT_ARGS_DISABLE_PROFILING
		private static readonly ProfilerMarker constructorMarker = new(ProfilerCategory.Gui, nameof(InitializerGUI) + ".Ctr");
		private static readonly ProfilerMarker setupMarker = new(ProfilerCategory.Gui, nameof(InitializerGUI) + "." + nameof(Setup));
		private static readonly ProfilerMarker onInspectorGUIMarker = new(ProfilerCategory.Gui, nameof(InitializerGUI) + "." + nameof(OnInspectorGUI));
		private static readonly ProfilerMarker getInitializersOnTargetsGUIMarker = new(ProfilerCategory.Gui, nameof(InitializerGUI) + "." + nameof(GetInitializersOnTargets));
		private static readonly ProfilerMarker updateInitArgumentDependentStateGUIMarker = new(ProfilerCategory.Gui, nameof(InitializerGUI) + "." + nameof(UpdateInitArgumentDependentState));
		private static readonly ProfilerMarker drawInitHeaderGUIMarker = new(ProfilerCategory.Gui, nameof(InitializerGUI) + "." + nameof(DrawInitHeader));
		#endif
	}
}