using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Sisus.Init.Internal;
using Sisus.Init.ValueProviders;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static Sisus.NullExtensions;
using Object = UnityEngine.Object;

namespace Sisus.Init.EditorOnly.Internal
{
	internal sealed class ServiceDebuggerWindow : EditorWindow
	{
		public const string MenuItemName = "Window/Analysis/Service Debugger";
		private const double clientsListAutoRebuildInterval = 0.5d;
		private const double repaintInterval = 1d;
		private const string clientStatusTooltip = ServiceDebuggerDescriptions.ClientStatusTooltip;
		private const string showClientsPrefsKey = "Sisus.Init.ServiceDebugger.ShowClients";
		private const string showInactivePrefsKey = "Sisus.Init.ServiceDebugger.ShowInactive";
		private const string scanScenesNotOpenPrefsKey = "Sisus.Init.ServiceDebugger.ScanScenesNotOpen";
		private static readonly GUIContent titleLabel = new("Service Debugger");

		private ClientInfo[] clients = Array.Empty<ClientInfo>();
		private bool showClients;
		private bool showInactive = true;

		/// <summary>
		/// Whether the local services of scenes in Build Settings that are not open are listed as well.
		/// </summary>
		private bool scanScenesNotOpen;

		private bool autoRebuildEnabled;
		private string filter = "";
		private double lastClientsListRebuildTime;

		/// <summary>
		/// The connection to the Development Build that is being inspected instead of the Editor, if any.
		/// </summary>
		private readonly ServiceDebuggerPlayerClient playerClient = new();

		/// <summary>
		/// The id of the player that is being inspected. Serialized so that the window attaches to the same player
		/// again after the domain has been reloaded.
		/// </summary>
		[SerializeField] private int attachedPlayerId = ServiceDebuggerPlayerClient.NoPlayer;

		private readonly ServiceDebuggerElapsedTracker pendingServiceTracker = new();
		private readonly ServiceDebuggerElapsedTracker initializingClientTracker = new();
		private readonly List<ServiceDebuggerException> exceptions = new();
		private readonly Dictionary<string, int> clientCountsByTypeName = new();
		private int lastExceptionVersion = -1;
		private int lastPlayerSnapshotSequence = -1;
		private bool exceptionsAreDirty = true;
		private static readonly Color stalledStatusColor = new(1f, 0.6f, 0.2f);

		/// <summary> How many of the messages that concern a service or a client its Status tooltip lists. </summary>
		private const int MaxLoggedMessagesInTooltip = 3;

		private static Color WarningColor => EditorGUIUtility.isProSkin ? new Color(1f, 0.82f, 0f) : new Color(0.65f, 0.45f, 0f);

		private bool InPlayerMode => playerClient.IsAttached;

		[MenuItem(MenuItemName, priority = 10000)]
		public static void Open()
		{
			var window = GetWindow<ServiceDebuggerWindow>();
			window.titleContent = titleLabel;
		}

		private void OnEnable()
		{
			titleContent = titleLabel;

			showClients = EditorPrefs.GetBool(showClientsPrefsKey, false);
			showInactive = EditorPrefs.GetBool(showInactivePrefsKey, true);
			scanScenesNotOpen = EditorPrefs.GetBool(scanScenesNotOpenPrefsKey, false);

			// The serialized array is what survives a domain reload; the set is rebuilt from it here.
			collapsedGroups ??= Array.Empty<string>();
			collapsedGroupLookup.Clear();
			collapsedGroupLookup.UnionWith(collapsedGroups);

			if(showClients)
			{
				RebuildClientsList();
			}

			SceneServiceScanner.Changed -= OnSceneScanChanged;
			SceneServiceScanner.Changed += OnSceneScanChanged;

			Service.AnyChangedEditorOnly -= OnAnyServiceChanged;
			Service.AnyChangedEditorOnly += OnAnyServiceChanged;

			// So that warnings about a client having access to multiple services of the same type
			// with the same proximity get updated when the local services change.
			ServiceTag.ChangedEditorOnly -= OnAnyServiceChanged;
			ServiceTag.ChangedEditorOnly += OnAnyServiceChanged;
			Services.ChangedEditorOnly -= OnAnyServiceChanged;
			Services.ChangedEditorOnly += OnAnyServiceChanged;

			ServiceDebuggerExceptionRecorder.Start();
			playerClient.Changed -= OnPlayerClientChanged;
			playerClient.Changed += OnPlayerClientChanged;
			if(attachedPlayerId != ServiceDebuggerPlayerClient.NoPlayer)
			{
				if(ServiceDebuggerPlayerClient.GetPlayers().Exists(player => player.Id == attachedPlayerId))
				{
					playerClient.Attach(attachedPlayerId);
				}
				else
				{
					attachedPlayerId = ServiceDebuggerPlayerClient.NoPlayer;
				}
			}
			ObjectChangeEvents.changesPublished -= OnAnyObjectChanged;
			ObjectChangeEvents.changesPublished += OnAnyObjectChanged;

			// Whether the window or the Editor draws the tooltips depends on both of these.
			EditorApplication.pauseStateChanged -= OnPauseStateChanged;
			EditorApplication.pauseStateChanged += OnPauseStateChanged;
			EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
			EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
		}

		private void OnDisable()
		{
			SceneServiceScanner.Changed -= OnSceneScanChanged;
			Service.AnyChangedEditorOnly -= OnAnyServiceChanged;
			ServiceTag.ChangedEditorOnly -= OnAnyServiceChanged;
			Services.ChangedEditorOnly -= OnAnyServiceChanged;
			playerClient.Changed -= OnPlayerClientChanged;
			playerClient.Detach();
			connectionState?.Dispose();
			connectionState = null;
			ObjectChangeEvents.changesPublished -= OnAnyObjectChanged;
			EditorApplication.pauseStateChanged -= OnPauseStateChanged;
			EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
		}

		private void OnAnyServiceChanged() => RequestRefresh();

		private void OnSceneScanChanged()
		{
			// The button doubles as the progress indicator for the scan, so it is relabelled whenever the scan
			// starts or finishes, on top of the rows themselves being rebuilt.
			if(sceneScopeButton is not null)
			{
				UpdateToolbarLabels();
			}

			RequestRefresh();
		}

		private void OnAnyObjectChanged(ref ObjectChangeEventStream stream) => RequestRefresh();

		// Pausing, and entering or leaving Play Mode, change which of the two draws the tooltips, so any
		// tooltip that is on screen at that moment is taken down.
		private void OnPauseStateChanged(PauseState pauseState) => tooltipOverlay?.Hide();
		private void OnPlayModeStateChanged(PlayModeStateChange playModeState) => tooltipOverlay?.Hide();

		private void HandleUpdateClientsList()
		{
			if(!showClients || !autoRebuildEnabled || InPlayerMode)
			{
				return;
			}

			double timeSinceLastUpdate = EditorApplication.timeSinceStartup - lastClientsListRebuildTime;
			if(timeSinceLastUpdate < clientsListAutoRebuildInterval)
			{
				return;
			}

			RebuildClientsList();
			RequestRefresh();
		}

		private void RebuildClientsList()
		{
			var instances = Find.All<IInitializableEditorOnly>(showInactive);
			int count = instances.Length;
			clients = new ClientInfo[count];
			for(int i = 0; i < count; i++)
			{
				clients[i] = new(instances[i]);
			}

			lastClientsListRebuildTime = EditorApplication.timeSinceStartup;
		}

		private bool PassesFilter(string primaryText, string secondaryText)
			=> filter.Length is 0
			|| (primaryText is not null && primaryText.IndexOf(filter, StringComparison.OrdinalIgnoreCase) is not -1)
			|| (secondaryText is not null && secondaryText.IndexOf(filter, StringComparison.OrdinalIgnoreCase) is not -1);

		private static void SelectObject(object service)
		{
			if(TryGetUnityObject(service, true, out Object unityObject))
			{
				if(unityObject is Component component)
				{
					Selection.activeObject = component.gameObject;
				}
				else
				{
					Selection.activeObject = unityObject;
				}
			}
		}

		private static void PingObject(object service)
		{
			if(TryGetUnityObject(service, true, out var unityObject))
			{
				EditorGUIUtility.PingObject(unityObject is Component component ? component.gameObject : unityObject);
			}
		}

		private static bool TryGetUnityObject(object obj, bool includingMonoScript, out Object unityObject)
		{ 
			unityObject = obj as Object;
			if(unityObject is not null)
			{
				return true;
			}
			
			if(Find.WrapperOf(obj, out var wrapper))
			{
				unityObject = wrapper as Object;
				return unityObject is not null;
			}

			if(includingMonoScript && Find.Script(obj.GetType(), out var script))
			{
				unityObject = script;
				return true;
			}

			return false;
		}

		private static bool IsPrefabAsset([AllowNull] object obj) => obj != Null && Find.In(obj, out Transform transform) && transform.gameObject.IsPartOfPrefabAsset();

		private static readonly Color inactiveTint = new(1f, 1f, 1f, 0.5f);
		private static readonly Color activeStatusColor = ServiceDebuggerDescriptions.ActiveStatusColor;
		private static readonly Color lazyDependencyTint = ServiceDebuggerDescriptions.LazyDependencyTint;
		private static readonly string missingDependencyColorTag = ServiceDebuggerDescriptions.MissingDependencyColorTag;
		private static readonly string availableDependencyColorTag = ServiceDebuggerDescriptions.AvailableDependencyColorTag;
		private static readonly string lazyDependencyColorTag = ServiceDebuggerDescriptions.LazyDependencyColorTag;

		private MultiColumnTreeView treeView;
		private TooltipOverlay tooltipOverlay;
		private VisualElement treeViewContainer;
		private VisualElement clientRefreshControls;
		private VisualElement exceptionsPane;
		private ListView exceptionsList;
		private Label exceptionsHeader;
		private Label exceptionDetails;
		private ToolbarButton viewButton;
		private ToolbarButton inactiveButton;
		private ToolbarButton sceneScopeButton;
		private List<Node> builtNodes;
		private string treeStructureId = "";
		private bool treeIsDirty = true;
		private double lastTreeRebuildTime;

		/// <summary>
		/// The paths of the group rows - 'Global Services', scenes and GameObjects - that the user has collapsed.
		/// </summary>
		/// <remarks>
		/// Serialized so that the fold state survives both entering and exiting Play Mode and script
		/// recompilation, each of which reloads the domain and would otherwise reset every field of the window.
		/// </remarks>
		[SerializeField] private string[] collapsedGroups = Array.Empty<string>();

		/// <summary> <see cref="collapsedGroups"/> in the form that it is tested against. </summary>
		private readonly HashSet<string> collapsedGroupLookup = new();

		/// <summary>
		/// The path of every group row that is currently in the tree and has children, by the id of its item.
		/// </summary>
		/// <remarks>
		/// Item ids are handed out anew every time that the tree is rebuilt from scratch, so this is rebuilt
		/// along with it, in <see cref="ToItemData"/>.
		/// </remarks>
		private readonly Dictionary<int, string> groupPathsByItemId = new();

		private void RequestRefresh() => treeIsDirty = true;

		private void CreateGUI()
		{
			var root = rootVisualElement;
			root.Clear();
			tooltipOverlay = new(root);

			var toolbar = new Toolbar();

			// The target selection dropdown of the Profiler and the Console. The window follows the connection:
			// while the Editor is connected to a Development Build, that build is what is displayed, and
			// choosing the Editor in the dropdown goes back to displaying the Editor itself.
			toolbar.Add(CreateConnectionDropdown());

			viewButton = new ToolbarButton(ToggleView) { style = { width = 62f, flexShrink = 0f } };
			toolbar.Add(viewButton);

			inactiveButton = new ToolbarButton(ToggleShowInactive) { style = { width = 58f, flexShrink = 0f } };
			toolbar.Add(inactiveButton);

			sceneScopeButton = new ToolbarButton(ToggleSceneScope) { style = { width = 86f, flexShrink = 0f } };
			toolbar.Add(sceneScopeButton);

			var searchField = new ToolbarSearchField { value = filter, style = { flexGrow = 1f, minWidth = 40f, marginRight = 2f } };
			searchField.RegisterValueChangedCallback(changed =>
			{
				filter = changed.newValue ?? "";
				RequestRefresh();
			});

			toolbar.Add(searchField);
			root.Add(toolbar);

			treeViewContainer = new VisualElement { style = { flexGrow = 1f, minHeight = 60f } };
			exceptionsPane = CreateExceptionsPane();

			var splitView = new TwoPaneSplitView(1, 130f, TwoPaneSplitViewOrientation.Vertical) { style = { flexGrow = 1f } };
			splitView.Add(treeViewContainer);
			splitView.Add(exceptionsPane);
			root.Add(splitView);

			clientRefreshControls = CreateClientRefreshControls();
			root.Add(clientRefreshControls);

			tooltipOverlay.Attach(viewButton);
			tooltipOverlay.Attach(inactiveButton);
			tooltipOverlay.Attach(sceneScopeButton);

			// So that tooltips are drawn on top of the rest of the window.
			tooltipOverlay.BringToFront();

			RecreateTreeView();
			UpdateToolbarLabels();
		}

		/// <summary>
		/// The tooltip that the pointer is resting on should not stay on screen once the window is no longer
		/// the one being used.
		/// </summary>
		private void OnLostFocus() => tooltipOverlay?.Hide();

		private void Update()
		{
			SyncWithConnection();
			playerClient.Update();
			HandleUpdateClientsList();

			if(treeView is null)
			{
				return;
			}

			TrackCollapsedGroups();

			if(treeIsDirty || EditorApplication.timeSinceStartup > lastTreeRebuildTime + repaintInterval)
			{
				RebuildTree();
			}
		}

		private VisualElement CreateClientRefreshControls()
		{
			var container = new VisualElement { style = { flexShrink = 0f, paddingTop = 4f, paddingBottom = 6f, paddingLeft = 8f, paddingRight = 8f } };

			var refreshButton = new Button(() =>
			{
				RebuildClientsList();
				RequestRefresh();
			})
			{
				text = "Refresh List",
				tooltip = "Rebuild the list of clients that can receive services.",
				style = { height = 26f }
			};

			tooltipOverlay?.Attach(refreshButton);
			container.Add(refreshButton);

			var autoRefreshToggle = new Toggle("Refresh Continuously") { value = autoRebuildEnabled, style = { marginTop = 4f } };
			autoRefreshToggle.RegisterValueChangedCallback(changed =>
			{
				autoRebuildEnabled = changed.newValue;
				refreshButton.SetEnabled(!autoRebuildEnabled);
			});

			refreshButton.SetEnabled(!autoRebuildEnabled);
			container.Add(autoRefreshToggle);
			return container;
		}

		private void ToggleView()
		{
			showClients = !showClients;
			EditorPrefs.SetBool(showClientsPrefsKey, showClients);

			if(showClients)
			{
				RebuildClientsList();
			}

			RecreateTreeView();
			UpdateToolbarLabels();
		}

		private void ToggleShowInactive()
		{
			showInactive = !showInactive;
			EditorPrefs.SetBool(showInactivePrefsKey, showInactive);

			if(showClients)
			{
				RebuildClientsList();
			}

			UpdateToolbarLabels();
			RequestRefresh();
		}

		private void ToggleSceneScope()
		{
			scanScenesNotOpen = !scanScenesNotOpen;
			EditorPrefs.SetBool(scanScenesNotOpenPrefsKey, scanScenesNotOpen);
			UpdateToolbarLabels();
			RequestRefresh();
		}

		private void UpdateToolbarLabels()
		{
			viewButton.text = showClients ? "Clients" : "Services";
			viewButton.tooltip = showClients
				? "Displaying clients that can receive services.\n\nClick to display services instead."
				: "Displaying services that can be received by clients.\n\nClick to display clients instead.";

			inactiveButton.text = showInactive ? "Inactive" : "Active";
			inactiveButton.tooltip = showInactive ? "Inactive services are listed as well." : "Inactive services not listed.";

			// Scene files are only ever read to find services in scenes that are not open, which are inactive by
			// definition, so the button has nothing to offer while those are being left out - or while clients
			// are what is being listed.
			var sceneScopeApplies = !showClients && showInactive && !InPlayerMode;
			sceneScopeButton.style.display = sceneScopeApplies ? DisplayStyle.Flex : DisplayStyle.None;

			if(sceneScopeApplies)
			{
				sceneScopeButton.text = SceneServiceScanner.IsScanning ? "Scanning..." : scanScenesNotOpen ? "All Scenes" : "Open Scenes";
				sceneScopeButton.tooltip = scanScenesNotOpen
					? "Local services are listed from the open scenes, and from every scene in Build Settings.\n\nThe scenes that are not open are read from their files, so changes to them that have not been saved are not reflected.\n\nClick to only list them from the open scenes."
					: "Local services are listed from the open scenes only.\n\nClick to list them from every scene in Build Settings as well.";
			}

			clientRefreshControls.style.display = showClients && !InPlayerMode ? DisplayStyle.Flex : DisplayStyle.None;
		}

		private void RecreateTreeView()
		{
			treeViewContainer.Clear();

			treeView = new()
			{
				style = { flexGrow = 1f },
				selectionType = SelectionType.Single,
				fixedItemHeight = 20f
			};

			treeView.columns.Add(new()
			{
				name = "name",
				title = showClients ? "Client" : "Service",
				stretchable = true,
				minWidth = 120f,
				sortable = false,
				makeCell = MakeNameCell,
				bindCell = BindNameCell,
				unbindCell = UnbindNameCell
			});

			treeView.columns.Add(new()
			{
				name = "via",
				title = "Via",
				width = 110f,
				minWidth = 50f,
				sortable = false,
				makeCell = MakeTextCell,
				bindCell = BindViaCell,
				unbindCell = UnbindTextCell
			});

			treeView.columns.Add(new()
			{
				name = "status",
				title = "Status",
				width = 100f,
				minWidth = 50f,
				sortable = false,
				makeCell = MakeStatusCell,
				bindCell = BindStatusCell,
				unbindCell = UnbindTextCell
			});

			if(!showClients)
			{
				treeView.columns.Add(new()
				{
					name = "availability",
					title = "Availability",
					width = 120f,
					minWidth = 50f,
					sortable = false,
					makeCell = MakeAvailabilityCell,
					bindCell = BindAvailabilityCell,
					unbindCell = UnbindTextCell
				});
			}

			treeView.columns.Add(new()
			{
				name = "dependencies",
				title = "Dependencies",
				width = 220f,
				minWidth = 50f,
				stretchable = true,
				sortable = false,
				makeCell = MakeTextCell,
				bindCell = BindDependenciesCell,
				unbindCell = UnbindTextCell
			});

			treeView.columns.stretchMode = Columns.StretchMode.GrowAndFill;
			treeView.selectionChanged += OnTreeSelectionChanged;
			treeViewContainer.Add(treeView);
			treeStructureId = "";
			builtNodes = null;
			groupPathsByItemId.Clear();
			treeIsDirty = true;
		}

		private VisualElement MakeNameCell()
		{
			var cell = new VisualElement
			{
				style =
				{
					flexDirection = FlexDirection.Row,
					alignItems = Align.Center,
					flexGrow = 1f,
					overflow = Overflow.Hidden
				}
			};

			var icon = new Image
			{
				name = "icon",
				scaleMode = ScaleMode.ScaleToFit,
				style = { width = 16f, height = 16f, marginRight = 4f, flexShrink = 0f }
			};

			var label = new Label
			{
				name = "label",
				enableRichText = true,

				// A TextElement whose text is elided REPLACES its own tooltip with that text, and the cells are
				// elided by design. Left on, the column's text is all a hover ever reveals, and the tooltip built
				// for the row - which for a failed service is the exception that explains it - never gets shown.
				displayTooltipWhenElided = false,

				style =
				{
					flexShrink = 1f,
					overflow = Overflow.Hidden,
					whiteSpace = WhiteSpace.NoWrap,
					textOverflow = TextOverflow.Ellipsis,
					unityTextAlign = TextAnchor.MiddleLeft
				}
			};

			cell.Add(icon);
			cell.Add(label);
			cell.AddManipulator(new ContextualMenuManipulator(populateEvent => PopulateContextMenu(populateEvent, cell.userData as Node)));
			tooltipOverlay?.Attach(cell);
			return cell;
		}

		private VisualElement MakeTextCell()
		{
			var cell = new Label
			{
				enableRichText = true,

				// See MakeNameCell: the automatic elided-text tooltip would overwrite the one the row provides.
				// "Exception Was Thrown" is wide enough to elide in the Status column, which is exactly why a
				// failed service used to show its status text on hover instead of the exception behind it.
				displayTooltipWhenElided = false,

				style =
				{
					flexGrow = 1f,
					overflow = Overflow.Hidden,
					whiteSpace = WhiteSpace.NoWrap,
					textOverflow = TextOverflow.Ellipsis,
					unityTextAlign = TextAnchor.MiddleLeft,
					paddingLeft = 2f,
					paddingRight = 2f
				}
			};

			tooltipOverlay?.Attach(cell);
			return cell;
		}

		private VisualElement MakeStatusCell()
		{
			var cell = MakeTextCell();
			cell.AddManipulator(new ContextualMenuManipulator(populateEvent => PopulateStatusContextMenu(populateEvent, cell.userData as Node)));
			return cell;
		}

		private static void PopulateStatusContextMenu(ContextualMenuPopulateEvent populateEvent, [AllowNull] Node node)
		{
			if(node is not { StatusIsError: true } || node.StatusCopyText.Length == 0)
			{
				return;
			}

			populateEvent.menu.AppendAction("Copy error to clipboard", _ => GUIUtility.systemCopyBuffer = node.StatusCopyText);
		}

		private VisualElement MakeAvailabilityCell()
		{
			var cell = MakeTextCell();
			cell.RegisterCallback<ClickEvent>(static clickEvent =>
			{
				if(((VisualElement)clickEvent.currentTarget).userData is Node { Kind: NodeKind.Service, Target: not null } node)
				{
					EditorServiceTagUtility.SelectAllGlobalServiceClientsInScene(node.Target);
				}
			});

			return cell;
		}

		private void BindNameCell(VisualElement cell, int index)
		{
			var node = treeView.GetItemDataForIndex<Node>(index);
			cell.userData = node;

			// The name is repeated at the top of the tooltip because the automatic elided-text tooltip, which
			// used to reveal a truncated name, is turned off in MakeNameCell - it would replace this tooltip.
			cell.tooltip = node.SortName is { Length: > 0 } name && node.Tooltip is { Length: > 0 } nameCellTooltip
				? name + "\n\n" + nameCellTooltip
				: node.Tooltip;

			cell.style.opacity = node.IsActive ? 1f : 0.5f;
			cell.Q<Image>("icon").image = node.Icon;

			if(node.ExceptionCount > 0)
			{
				cell.tooltip += "\n\n" + node.ExceptionCount + (node.ExceptionCount == 1 ? " error was" : " errors were") + " logged from this type. See the list below.";
			}

			var label = cell.Q<Label>("label");
			label.text = node.ExceptionCount > 0 ? node.Name + " <color=#E05050>(" + node.ExceptionCount + (node.ExceptionCount == 1 ? " error)" : " errors)") + "</color>" : node.Name;
			label.style.unityFontStyleAndWeight = node.Kind is NodeKind.Group ? FontStyle.Bold : FontStyle.Normal;
		}

		private static void UnbindNameCell(VisualElement cell, int index)
		{
			cell.userData = null;
			cell.Q<Image>("icon").image = null;
			cell.Q<Label>("label").text = null;
		}

		private static void UnbindTextCell(VisualElement cell, int index)
		{
			cell.userData = null;
			((Label)cell).text = null;
		}

		private void BindViaCell(VisualElement cell, int index) => BindTextCell(cell, index, static node => node.Via, static node => node.ViaTooltip, null);
		private void BindStatusCell(VisualElement cell, int index) => BindTextCell(cell, index, static node => node.Status, static node => node.StatusTooltip, static node => node.StatusColor);
		private void BindAvailabilityCell(VisualElement cell, int index) => BindTextCell(cell, index, static node => node.Availability, static node => node.AvailabilityTooltip, null);
		private void BindDependenciesCell(VisualElement cell, int index) => BindTextCell(cell, index, static node => node.Dependencies, static node => node.DependenciesTooltip, null);

		private void BindTextCell(VisualElement cell, int index, Func<Node, string> getText, Func<Node, string> getTooltip, [AllowNull] Func<Node, Color> getColor)
		{
			var node = treeView.GetItemDataForIndex<Node>(index);
			var label = (Label)cell;
			label.userData = node;
			label.text = getText(node);
			label.tooltip = getTooltip(node);
			label.style.opacity = node.IsActive || node.StatusIsError || node.WarningCount > 0 ? 1f : 0.5f;

			if(getColor is null || label.text.Length is 0)
			{
				label.style.color = StyleKeyword.Null;
			}
			else
			{
				label.style.color = getColor(node);
			}
		}

		private void OnTreeSelectionChanged(IEnumerable<object> selection)
		{
			foreach(var selected in selection)
			{
				if(selected is not Node node)
				{
					continue;
				}

				if(node.Kind is not NodeKind.Group && node.Target is not null)
				{
					PingObject(node.Target);

					if(node.Kind is NodeKind.Client)
					{
						SelectObject(node.Target);
					}
				}
				else if(node.GetPingTarget() is { } pingTarget && pingTarget)
				{
					EditorGUIUtility.PingObject(pingTarget);
				}

				return;
			}
		}

		private static void PopulateContextMenu(ContextualMenuPopulateEvent populateEvent, [AllowNull] Node node)
		{
			if(node is null)
			{
				return;
			}

			if(node.Kind is NodeKind.Group)
			{
				if(node.GetPingTarget() is { } pingTarget && pingTarget)
				{
					populateEvent.menu.AppendAction("Ping", _ => EditorGUIUtility.PingObject(pingTarget));
					populateEvent.menu.AppendAction("Select", _ => Selection.activeObject = pingTarget);
				}

				AppendOpenSceneActions(populateEvent, node);
				return;
			}

			if(node.Target is not { } target)
			{
				// A service that was read out of a scene file has no instance to act on, but the scene it is
				// defined in can be located, and opened - which is what makes it a normal row.
				if(node.ScenePath is { Length: > 0 })
				{
					if(node.PingTarget is { } sceneObject && sceneObject)
					{
						populateEvent.menu.AppendAction("Ping", _ => EditorGUIUtility.PingObject(sceneObject));
						populateEvent.menu.AppendAction("Select", _ => Selection.activeObject = sceneObject);
					}

					AppendOpenSceneActions(populateEvent, node);

					if(node.GetSceneServiceScript() is { } sceneServiceScript && sceneServiceScript)
					{
						populateEvent.menu.AppendSeparator();
						populateEvent.menu.AppendAction("Ping Script", _ => EditorGUIUtility.PingObject(sceneServiceScript));
						populateEvent.menu.AppendAction("Edit Script", _ => AssetDatabase.OpenAsset(sceneServiceScript));
					}

					return;
				}

				if(node.GetPingTarget() is { } script && script)
				{
					populateEvent.menu.AppendAction("Ping Script", _ => EditorGUIUtility.PingObject(script));
					populateEvent.menu.AppendAction("Select Script", _ => Selection.activeObject = script);
					populateEvent.menu.AppendAction("Edit Script", _ => AssetDatabase.OpenAsset(script));
				}

				return;
			}

			populateEvent.menu.AppendAction("Ping", _ => PingObject(target));
			populateEvent.menu.AppendAction("Select", _ => SelectObject(target));

			if(node.Kind is NodeKind.Service)
			{
				if(node.Registerer && !ReferenceEquals(target, node.Registerer))
				{
					var registerer = node.Registerer;
					populateEvent.menu.AppendAction("Ping Registerer", _ => PingObject(registerer));
				}
				else if((node.DefiningType ?? node.ConcreteType) is { } definingType
					&& ServiceAttributeUtility.TryGetInfoForDefiningType(definingType, out var globalServiceInfo)
					&& globalServiceInfo.classWithAttribute is { } classWithAttribute
					&& classWithAttribute != node.ConcreteType
					&& Find.Script(classWithAttribute, out var scriptWithAttribute))
				{
					populateEvent.menu.AppendAction("Ping Type With [Service] Attribute", _ => PingObject(scriptWithAttribute));
				}

				if(node.ConcreteType is { } concreteType && Find.Script(concreteType, out var script))
				{
					populateEvent.menu.AppendAction("Ping Script", _ => PingObject(script));
				}
			}

			populateEvent.menu.AppendAction("Find Clients In Scenes", _ => EditorServiceTagUtility.SelectAllGlobalServiceClientsInScene(target));

			populateEvent.menu.AppendSeparator();

			if(node.ConcreteType is { } scriptType && Find.Script(scriptType, out var scriptAsset))
			{
				populateEvent.menu.AppendAction("Edit Script", _ => AssetDatabase.OpenAsset(scriptAsset));
			}

			// Only offered when there is an Object to inspect; the Property Editor has nothing to show for a
			// plain C# service, and showing it for the MonoScript would just open the script importer.
			if(TryGetUnityObject(target, false, out var targetUnityObject))
			{
				populateEvent.menu.AppendAction("Properties...", _ => EditorUtility.OpenPropertyEditor(targetUnityObject));
			}
		}

		/// <summary>
		/// Offers to open the scene that the node belongs to, when it is not open already.
		/// </summary>
		private static void AppendOpenSceneActions(ContextualMenuPopulateEvent populateEvent, Node node)
		{
			if(Application.isPlaying
			|| node.ScenePath is not { Length: > 0 } scenePath
			|| SceneManager.GetSceneByPath(scenePath).isLoaded)
			{
				return;
			}

			populateEvent.menu.AppendSeparator();

			populateEvent.menu.AppendAction("Open Scene", _ =>
			{
				if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
				{
					EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
				}
			});

			populateEvent.menu.AppendAction("Open Scene Additively", _ => EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive));
		}

		private void RebuildTree()
		{
			treeIsDirty = false;
			lastTreeRebuildTime = EditorApplication.timeSinceStartup;

			var roots = new List<Node>();

			RefreshExceptions();

			if(InPlayerMode)
			{
				BuildPlayerNodes(roots);
			}
			else if(showClients)
			{
				BuildClientNodes(roots);
			}
			else
			{
				BuildServiceNodes(roots);
			}

			SortNodes(roots);

			if(exceptions.Count > 0)
			{
				clientCountsByTypeName.Clear();
				CountClientsByType(roots);
			}

			ApplyExceptionCounts(roots);

			if(roots.Count is 0)
			{
				roots.Add(new Node
				{
					Kind = NodeKind.Group,
					Key = "empty",
					Name = InPlayerMode && playerClient.Latest is null ? "Waiting for " + ServiceDebuggerPlayerClient.GetPlayerName(playerClient.PlayerId) + " to send its services..." + (playerClient.SubscribeCount > 3 ? " (no response to " + playerClient.SubscribeCount + " requests - is the build up to date, and made with DEBUG defined?)" : "") : showClients ? "No clients to list." : "No services to list.",
					SortName = "",
					Icon = Icons.Info
				});
			}

			var structureIdBuilder = new StringBuilder();
			AppendStructureId(structureIdBuilder, roots);
			var structureId = structureIdBuilder.ToString();

			if(structureId == treeStructureId && builtNodes is not null)
			{
				CopyNodeData(builtNodes, roots);
				treeView.RefreshItems();
				return;
			}

			treeStructureId = structureId;
			builtNodes = roots;

			int id = 0;
			groupPathsByItemId.Clear();
			treeView.SetRootItems(ToItemData(roots, "", ref id));
			treeView.Rebuild();
			ApplyCollapsedGroups();
		}

		/// <summary>
		/// Restores the fold state of the group rows after the tree has been rebuilt from scratch, which
		/// starts every row out expanded.
		/// </summary>
		private void ApplyCollapsedGroups()
		{
			treeView.ExpandAll();

			if(collapsedGroupLookup.Count is 0)
			{
				return;
			}

			foreach(var groupPathByItemId in groupPathsByItemId)
			{
				if(collapsedGroupLookup.Contains(groupPathByItemId.Value))
				{
					treeView.CollapseItem(groupPathByItemId.Key);
				}
			}
		}

		/// <summary>
		/// Picks up the fold state of the group rows from the tree, so that it can be restored the next time
		/// that the tree is rebuilt from scratch, and after the domain has been reloaded.
		/// </summary>
		/// <remarks>
		/// <see cref="MultiColumnTreeView"/> has no event for a row being expanded or collapsed, and the state
		/// can change by more means than clicking the arrow - Alt-clicking it, the arrow keys - so it is read
		/// back from the tree instead of being recorded at the point where the user clicks.
		/// <para>
		/// Only the rows that are in the tree at this moment are updated: a group that has been collapsed and
		/// has since disappeared - a scene that was closed, say - keeps its entry, so that it comes back
		/// collapsed if it returns.
		/// </para>
		/// </remarks>
		private void TrackCollapsedGroups()
		{
			bool changed = false;

			foreach(var groupPathByItemId in groupPathsByItemId)
			{
				changed |= treeView.IsExpanded(groupPathByItemId.Key)
					? collapsedGroupLookup.Remove(groupPathByItemId.Value)
					: collapsedGroupLookup.Add(groupPathByItemId.Value);
			}

			if(changed)
			{
				collapsedGroups = collapsedGroupLookup.ToArray();
			}
		}

		private static void AppendStructureId(StringBuilder stringBuilder, List<Node> nodes)
		{
			foreach(var node in nodes)
			{
				stringBuilder.Append(node.Key).Append('{');
				AppendStructureId(stringBuilder, node.Children);
				stringBuilder.Append('}');
			}
		}

		private static void CopyNodeData(List<Node> to, List<Node> from)
		{
			for(int i = 0, count = Mathf.Min(to.Count, from.Count); i < count; i++)
			{
				to[i].CopyDataFrom(from[i]);
				CopyNodeData(to[i].Children, from[i].Children);
			}
		}

		/// <summary>
		/// Converts the nodes into the items of the tree, and records the path of every group row that has
		/// children into <see cref="groupPathsByItemId"/>, so that its fold state can be remembered.
		/// </summary>
		private List<TreeViewItemData<Node>> ToItemData(List<Node> nodes, string parentPath, ref int id)
		{
			var result = new List<TreeViewItemData<Node>>(nodes.Count);

			// Two GameObjects under the same parent can share a name, and so a path; the second one and any
			// after it get a number, so that collapsing one of them does not collapse the rest.
			Dictionary<string, int> pathCounts = null;

			foreach(var node in nodes)
			{
				int itemId = id++;
				var path = node.Kind is NodeKind.Group && node.PersistentKey is { Length: > 0 } persistentKey
					? parentPath + "/" + persistentKey
					: "";

				if(path.Length > 0)
				{
					pathCounts ??= new();
					if(pathCounts.TryGetValue(path, out int count))
					{
						pathCounts[path] = count + 1;
						path += "#" + count;
					}
					else
					{
						pathCounts.Add(path, 1);
					}
				}

				var children = ToItemData(node.Children, path, ref id);

				// A group with no children has no arrow to click, so there is no fold state to remember for it.
				if(path.Length > 0 && children.Count > 0)
				{
					groupPathsByItemId.Add(itemId, path);
				}

				result.Add(new TreeViewItemData<Node>(itemId, node, children));
			}

			return result;
		}

		private static void SortNodes(List<Node> nodes)
		{
			nodes.Sort(CompareNodes);

			foreach(var node in nodes)
			{
				SortNodes(node.Children);
			}
		}

		private static int CompareNodes(Node x, Node y)
		{
			int compareSortOrder = x.SortOrder.CompareTo(y.SortOrder);
			return compareSortOrder is not 0 ? compareSortOrder : string.Compare(x.SortName, y.SortName, StringComparison.OrdinalIgnoreCase);
		}

		// The texts are built by ServiceDebuggerDescriptions, which is also used for the services and clients of a
		// build, so that they look exactly the same in both.
		private static string BuildServiceLabel([AllowNull] Type concreteType, [DisallowNull] Type[] definingTypes) => ServiceDebuggerDescriptions.BuildServiceLabel(concreteType, definingTypes);
		private static string GetServiceLabelText(Service.ActiveServiceInfo serviceInfo) => ServiceDebuggerDescriptions.GetServiceLabelText(serviceInfo);
		private static Type GetPresentedType(Service.ActiveServiceInfo serviceInfo) => ServiceDebuggerDescriptions.GetPresentedType(serviceInfo);
		private static string GetInitFailDetails(Service.ActiveServiceInfo serviceInfo, bool summarizeExceptions) => ServiceDebuggerDescriptions.GetInitFailDetails(serviceInfo, summarizeExceptions);
		private static string GetInitFailTooltip(string initFailDetails) => ServiceDebuggerDescriptions.GetInitFailTooltip(initFailDetails);
		private static string GetUnrecordedInitFailDetails([AllowNull] object client) => ServiceDebuggerDescriptions.GetUnrecordedInitFailDetails(client);
		private static (string Label, string Tooltip) GetVia(Service.ActiveServiceInfo serviceInfo) => ServiceDebuggerDescriptions.GetVia(serviceInfo);
		private static (string Label, string Tooltip) GetServiceAttributeVia(ServiceInfo serviceInfo) => ServiceDebuggerDescriptions.GetServiceAttributeVia(serviceInfo);
		private static string GetPendingServiceLabelText(ServiceInfo serviceInfo) => ServiceDebuggerDescriptions.GetPendingServiceLabelText(serviceInfo);
		private static string GetPendingServiceStatus(ServiceInjector.PendingServiceInfo pendingService, out string tooltip) => ServiceDebuggerDescriptions.GetPendingServiceStatus(pendingService, out tooltip);
		private static string GetPendingServiceDependencies(ServiceInjector.PendingServiceInfo pendingService, IReadOnlyDictionary<Type, ServiceInjector.PendingServiceState> pendingServiceStatesByType, out string tooltip) => ServiceDebuggerDescriptions.GetPendingServiceDependencies(pendingService, pendingServiceStatesByType, out tooltip);
		private static Dictionary<Type, ServiceInjector.PendingServiceState> BuildPendingServiceStateLookup(List<ServiceInjector.PendingServiceInfo> pendingServices) => ServiceDebuggerDescriptions.BuildPendingServiceStateLookup(pendingServices);
		private static string GetAvailabilityTooltip(Clients toClients) => ServiceDebuggerDescriptions.GetAvailabilityTooltip(toClients);
		private static string GetInitParameterTypes([AllowNull] Type concreteType, out string tooltip) => ServiceDebuggerDescriptions.GetInitParameterTypes(concreteType, out tooltip);

		private void BuildServiceNodes(List<Node> roots)
		{
			var listedTypes = new HashSet<Type>();
			var listedLocalServices = new HashSet<string>(StringComparer.Ordinal);

			Service.UsingActiveInstancesEditorOnly((activeServices, inactiveServices) =>
			{
				foreach(var serviceInfo in activeServices)
				{
					TryAddServiceNode(roots, serviceInfo, listedTypes, listedLocalServices);
				}

				if(!showInactive)
				{
					return;
				}

				foreach(var serviceInfo in inactiveServices)
				{
					TryAddServiceNode(roots, serviceInfo, listedTypes, listedLocalServices);
				}
			});

			// Everything below has no instance at all, so none of it belongs in the window while the services
			// that do have one but are inactive are being left out either.
			if(!showInactive)
			{
				return;
			}

			AddPendingServiceNodes(roots, listedTypes);
			AddUninitializedGlobalServiceNodes(roots, listedTypes);
			AddServicesInScenesNodes(roots, listedLocalServices);
		}

		private void TryAddServiceNode(List<Node> roots, Service.ActiveServiceInfo serviceInfo, HashSet<Type> listedTypes, HashSet<string> listedLocalServices)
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

			EnsureSetupDone(ref serviceInfo);

			// A wrapper that the Services component added to hold a plain C# service is not what the row is
			// about, so the row is named after the object inside it instead.
			var presentedType = GetPresentedType(serviceInfo);
			var isWrapped = presentedType != serviceInfo.ConcreteType;
			var labelText = isWrapped ? BuildServiceLabel(presentedType, GetDefiningTypes(serviceInfo)) : GetServiceLabelText(serviceInfo);

			if(!PassesFilter(labelText, serviceInfo.ClientsText))
			{
				return;
			}

			Object unityObject = null;
			var isUnityObject = !isNull && TryGetUnityObject(service, false, out unityObject);
			var registererIsInactive = registerer && registerer is Behaviour { isActiveAndEnabled : false };
			var isActive = !isNull && !registererIsInactive && (!isUnityObject || (unityObject && unityObject is not Behaviour { isActiveAndEnabled : false }));
			if(!isActive && !showInactive)
			{
				return;
			}

			var hasInitFailed = serviceInfo.InitFailReason is not ServiceInitFailReason.None;
			var serviceIsMissing = isNull && !hasInitFailed;

			// The tooltip gets the summarized details, so that a stack trace embedded in the message can not make
			// it unreadable; what gets copied to the clipboard is the message in full.
			var initFailDetails = hasInitFailed ? GetInitFailDetails(serviceInfo, summarizeExceptions: false) : "";
			var initFailSummary = hasInitFailed ? GetInitFailDetails(serviceInfo, summarizeExceptions: true) : "";
			var via = GetVia(serviceInfo);
			var serviceDependencies = GetServiceDependencies(service, isActive);

			var node = new Node
			{
				Kind = NodeKind.Service,
				Key = "service:" + GetTargetId(service) + ":" + (serviceInfo.definingType?.FullName ?? serviceInfo.ConcreteType?.FullName ?? "") + ":" + (registerer ? GetEntityIdString(registerer) : "0"),
				Name = ToUiToolkitRichText(labelText),
				SortName = StripRichText(labelText),
				Tooltip = serviceInfo.Label.tooltip is { Length: > 0 } tooltip ? tooltip + "\n\nClick to locate service." : "Click to locate service.",
				Icon = isUnityObject && !isWrapped
					? EditorGUIUtility.ObjectContent(unityObject, serviceInfo.ConcreteType).image
					: EditorGUIUtility.ObjectContent(null, typeof(MonoScript)).image,
				IsActive = isActive,
				SortOrder = leafSortOrder,
				Target = service,
				HasNoObject = isNull,
				PingTarget = serviceIsMissing ? registerer : null,
				Registerer = registerer,
				ConcreteType = presentedType,
				DefiningType = serviceInfo.definingType,
				Via = via.Label,
				ViaTooltip = via.Tooltip,
				Status = hasInitFailed ? ObjectNames.NicifyVariableName(serviceInfo.InitFailReason.ToString()) : serviceIsMissing ? "Service Missing" : isActive ? "Active" : "Inactive",
				StatusTooltip = hasInitFailed
					? GetInitFailTooltip(initFailSummary)
					: serviceIsMissing ? "The " + (serviceInfo.RegistererType is Service.RegistererType.ServiceTag ? "Service Tag" : "Services component") + " has no service to register: either none was assigned to it, or the object that was has been destroyed."
					: isActive ? "The service is registered and its registerer is active." : "The service, or the object that registered it, is inactive.",
				StatusCopyText = initFailDetails,
				StatusColor = hasInitFailed || serviceIsMissing ? Color.red : isActive ? activeStatusColor : inactiveTint,
				StatusIsError = hasInitFailed || serviceIsMissing,
				Availability = ObjectNames.NicifyVariableName(serviceInfo.ClientsText),
				AvailabilityTooltip = GetAvailabilityTooltip(serviceInfo.ToClients) + "\n\nClick to find all clients.",
				Dependencies = serviceDependencies.Text,
				DependenciesTooltip = serviceDependencies.Tooltip
			};

			// A Service Tag or a Services component lives on a GameObject, and that is where it belongs in the
			// tree no matter how far its services reach; only a service that no scene object registered is a
			// global one. The registerer is what to fall back on for a service that has no Transform of its
			// own - a plain C# object held by a wrapper, say.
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

			// A service that the editor service injector created exists in the editor alone, never in a build, so
			// it gets a root group of its own rather than being listed among the global services.
			var group = serviceInfo.RegistererType is Service.RegistererType.EditorServiceAttribute
				? GetOrAddEditorServicesGroup(roots)
				: GetGroup(roots, !registeredLocally && serviceInfo.ToClients is Clients.Everywhere, scene, transform, "Global Services", "Registered globally, available to all clients.");
			group.Children.Add(node);

			// So that the same service does not get listed a second time from what the scene file says about it.
			if(registerer)
			{
				listedLocalServices.Add(GetLocalServiceIdentity(registerer.gameObject.scene.path, GetHierarchyPath(registerer.transform), serviceInfo.definingType?.FullName ?? ""));
			}

			if(serviceInfo.definingType is { } listedDefiningType)
			{
				listedTypes.Add(listedDefiningType);
			}

			if(serviceInfo.ConcreteType is { } listedConcreteType)
			{
				listedTypes.Add(listedConcreteType);
			}
		}

		private void BuildClientNodes(List<Node> roots)
		{
			initializingClientTracker.Begin();
			var now = ServiceDebuggerClock.Now;

			foreach(var clientInfo in clients)
			{
				if(clientInfo.IsAsset)
				{
					continue;
				}

				// How long a client has been initializing is measured from the first time that the window sees it.
				var initializingSeconds = 0d;
				if((clientInfo.unityObject is null || (bool)clientInfo.unityObject) && clientInfo.client.InitState is Init.Internal.InitState.Initializing)
				{
					initializingSeconds = initializingClientTracker.Touch("client:" + GetTargetId(clientInfo.client), now);
				}

				if(!PassesFilter(clientInfo.Label.text, clientInfo.InitState))
				{
					continue;
				}

				var unityObject = clientInfo.unityObject;
				var isUnityObject = (bool)unityObject;
				if(unityObject is not null && !isUnityObject)
				{
					continue;
				}

				// Value provider ScriptableObjects (e.g. GetOrAddComponent, FindFromScene) are not interesting
				// to see listed among clients under "Other Objects"; they are visualized elsewhere as providers.
				if(unityObject is ScriptableObject && ValueProviderUtility.IsValueProvider(unityObject))
				{
					continue;
				}

				var isActive = !isUnityObject || (unityObject && (unityObject is not Behaviour behaviour || behaviour.isActiveAndEnabled));
				if(!isActive && !showInactive)
				{
					continue;
				}

				object client = clientInfo.client;
				var clientVia = clientInfo.Via;
				var hasInitFailed = clientInfo.InitFailed;
				var initFailDetails = hasInitFailed ? clientInfo.InitFailDetails : "";

				// In Edit Mode, the dependencies that the client has access to multiple local services of the same
				// type with the same proximity for are tinted yellow, because it is unclear which one it would receive.
				var ambiguousArguments = clientInfo.GetAmbiguousServiceArguments();
				var clientIsInitialized = clientInfo.client.InitState is Init.Internal.InitState.Initialized;

				var node = new Node
				{
					Kind = NodeKind.Client,
					Key = "client:" + GetTargetId(client),
					Name = clientInfo.Label.text,
					SortName = StripRichText(clientInfo.Label.text),
					Tooltip = "Click to locate client.",
					Icon = clientInfo.Label.image,
					IsActive = isActive,
					SortOrder = leafSortOrder,
					Target = client,
					ConcreteType = client?.GetType(),
					Via = clientVia.Label,
					ViaTooltip = clientVia.Tooltip,
					Status = ServiceDebuggerDescriptions.GetClientStatus(clientInfo.client.InitState, initializingSeconds, out var clientIsStalled),
					StatusTooltip = !hasInitFailed
						? ServiceDebuggerDescriptions.GetClientStatusTooltip(clientIsStalled, initializingSeconds)
						: initFailDetails.Length > 0
							? "Client initialization failed!\n\n" + initFailDetails
							: "Client initialization failed!\n\n" + GetUnrecordedInitFailDetails(client),
					StatusCopyText = initFailDetails,
					StatusColor = clientIsStalled ? stalledStatusColor : clientInfo.InitStateColor,
					StatusIsError = hasInitFailed,
					Dependencies = clientInfo.GetDependencies(clientIsInitialized, ambiguousArguments),
					DependenciesTooltip = clientInfo.GetDependenciesTooltip(clientIsInitialized, ambiguousArguments)
				};

				var group = GetGroup(roots, false, clientInfo.Scene, clientInfo.Transform, "Other Objects", "Clients that do not belong to any scene.");
				group.Children.Add(node);
			}

			initializingClientTracker.End();
		}

		private IDisposable connectionState;

		private VisualElement CreateConnectionDropdown()
		{
			// The type of the connection state is deliberately not named: where it lives has changed between Unity versions.
			connectionState?.Dispose();
			var state = UnityEditor.Networking.PlayerConnection.PlayerConnectionGUIUtility.GetConnectionState(this);
			connectionState = state as IDisposable;
			return new IMGUIContainer(() => UnityEditor.Networking.PlayerConnection.PlayerConnectionGUILayout.ConnectionTargetSelectionDropdown(state, EditorStyles.toolbarDropDown, 100))
			{
				style = { width = 104f, flexShrink = 0f }
			};
		}

		private void AttachToPlayer(int playerId)
		{
			attachedPlayerId = playerId;
			playerClient.Attach(playerId);
			OnTargetChanged();
		}

		/// <summary>
		/// Makes the window display the Development Build that the Editor is connected to, if any, and the
		/// Editor itself otherwise - the same way that the Profiler follows its connection target.
		/// </summary>
		private void SyncWithConnection()
		{
			var now = EditorApplication.timeSinceStartup;
			if(now < nextConnectionSyncTime)
			{
				return;
			}

			nextConnectionSyncTime = now + 0.5d;
			var players = ServiceDebuggerPlayerClient.GetPlayers();
			if(InPlayerMode)
			{
				if(!players.Exists(player => player.Id == playerClient.PlayerId))
				{
					DetachFromPlayer();
				}
			}
			else if(players.Count > 0)
			{
				AttachToPlayer(players[0].Id);
			}
		}

		private double nextConnectionSyncTime;

		private void DetachFromPlayer()
		{
			attachedPlayerId = ServiceDebuggerPlayerClient.NoPlayer;
			playerClient.Detach();
			OnTargetChanged();
		}

		private void OnTargetChanged()
		{
			exceptionsAreDirty = true;
			treeStructureId = "";
			builtNodes = null;
			RequestRefresh();
			if(viewButton is not null)
			{
				UpdateToolbarLabels();
			}
		}

		private void OnPlayerClientChanged()
		{
			// The player has disconnected.
			if(!InPlayerMode && attachedPlayerId != ServiceDebuggerPlayerClient.NoPlayer)
			{
				attachedPlayerId = ServiceDebuggerPlayerClient.NoPlayer;
				OnTargetChanged();
				return;
			}

			exceptionsAreDirty = true;
			RequestRefresh();
		}

		/// <summary>
		/// Adds the rows of the services or the clients of the build that the window is attached to.
		/// </summary>
		/// <remarks>
		/// The build has already worked out everything that the rows say; see <see cref="ServiceDebuggerSnapshotBuilder"/>.
		/// All that is left to do here is to arrange them in the same groups that the rows of the Editor are in.
		/// </remarks>
		private void BuildPlayerNodes(List<Node> roots)
		{
			if(playerClient.Latest is not { } snapshot)
			{
				return;
			}

			foreach(var row in snapshot.rows)
			{
				if(row.isClient && !row.guardKnown)
				{
					ApplyProjectNullArgumentGuard(row);
				}

				if(row.isClient != showClients
					|| (!showInactive && !row.isActive)
					|| !PassesFilter(row.name, row.isClient ? row.status : row.availability))
				{
					continue;
				}

				var node = new Node
				{
					Kind = row.isClient ? NodeKind.Client : NodeKind.Service,
					Key = "player:" + row.key,
					Name = ToUiToolkitRichText(row.name),
					SortName = row.sortName,
					Tooltip = row.tooltip,
					Icon = Icons.Script,
					IsActive = row.isActive,
					SortOrder = leafSortOrder,
					Via = row.via,
					ViaTooltip = row.viaTooltip,
					Status = row.status,
					StatusTooltip = row.statusTooltip,
					StatusCopyText = row.statusCopyText,
					StatusColor = GetStatusColor(row.statusKind),
					StatusIsError = row.statusIsError,
					Availability = row.availability,
					AvailabilityTooltip = row.availabilityTooltip,
					Dependencies = row.dependencies,
					DependenciesTooltip = row.dependenciesTooltip,
					TypeName = row.typeName
				};

				GetPlayerGroup(roots, row).Children.Add(node);
			}
		}

		/// <summary>
		/// A build can not read the Null Argument Guard setting that is stored in the project (in the user data of the
		/// client's script), so for clients where that setting decides, it is looked up here and the Via and Dependencies
		/// texts are regenerated from the raw data that the player sent.
		/// </summary>
		private static void ApplyProjectNullArgumentGuard(ServiceDebuggerRow row)
		{
			row.guardKnown = true;

			if(row.hasInitializer || !TryGetClientScript(row.typeName, out var script))
			{
				return;
			}

			var flags = InitializerGUI.GetNullArgumentGuardFlags(script);
			if(flags.IsEnabled(NullArgumentGuard.RuntimeException))
			{
				return;
			}

			row.guardDisabled = true;
			var initState = (Init.Internal.InitState)row.initState;
			var via = ServiceDebuggerDescriptions.GetClientVia(row.hasInitializer, row.initializerTypeName, row.dependencyNames.Length, row.allDependenciesAreServices, initState, true, row.waitForServices);
			row.via = via.Label;
			row.viaTooltip = via.Tooltip;
			var initialized = initState is Init.Internal.InitState.Initialized;
			row.dependencies = ServiceDebuggerDescriptions.GetClientDependencies(row.dependencyNames, row.dependencyAvailable, true, initState, initialized);
			row.dependenciesTooltip = ServiceDebuggerDescriptions.GetClientDependenciesTooltip(row.dependencyNames, row.dependencyAvailable, true, initState, initialized);
		}

		private static Dictionary<string, MonoScript> scriptsByTypeName;

		private static bool TryGetClientScript(string typeName, out MonoScript script)
		{
			if(scriptsByTypeName is null)
			{
				scriptsByTypeName = new Dictionary<string, MonoScript>();
				foreach(var monoScript in Resources.FindObjectsOfTypeAll<MonoScript>())
				{
					var type = monoScript.GetClass();
					if(type is not null)
					{
						scriptsByTypeName[ServiceDebuggerSnapshotBuilder.GetTypeName(type)] = monoScript;
					}
				}
			}

			return scriptsByTypeName.TryGetValue(typeName ?? "", out script);
		}

		private static Node GetPlayerGroup(List<Node> roots, ServiceDebuggerRow row)
		{
			if(row.scene.Length is 0)
			{
				return row.isClient
					? GetOrAddGroup(roots, "global", "player:global", "Other Objects", "Clients that do not belong to any scene.", Icons.Global, globalGroupSortOrder, null)
					: GetOrAddGroup(roots, "global", "player:global", "Global Services", "Registered globally, available to all clients.", Icons.Global, globalGroupSortOrder, null);
			}

			var sceneKey = "scene:" + row.scenePath + "|" + row.scene;
			var tooltip = row.sceneIsLoaded
				? "Objects that belong to this scene."
				: "A scene that is open, but not loaded.\n\nNothing in it has been loaded, so none of its services have been registered.";
			var group = GetOrAddGroup(roots, sceneKey, "player:" + GetScenePersistentKey(row.scenePath, row.scene), row.scene, tooltip, Icons.Scene, sceneGroupSortOrder, null, row.sceneIsLoaded);

			var path = sceneKey;
			for(int i = 0, count = row.hierarchy.Length; i < count; i++)
			{
				var isActive = i >= row.hierarchyActive.Length || row.hierarchyActive[i];
				// Clones of a prefab share a name, so the identity of the GameObject is what tells them apart.
				var id = i < row.hierarchyIds.Length ? row.hierarchyIds[i] : row.hierarchy[i];
				path += "/" + row.hierarchy[i] + "#" + id;
				group = GetOrAddGroup(group.Children, path, "player:gameObject:" + row.hierarchy[i], row.hierarchy[i], isActive ? "" : "The GameObject is inactive.", Icons.GameObject, gameObjectGroupSortOrder, null, isActive);
			}

			return group;
		}

		private static Color GetStatusColor(int statusKind) => statusKind switch
		{
			ServiceDebuggerStatusKind.Active => activeStatusColor,
			ServiceDebuggerStatusKind.Error => Color.red,
			ServiceDebuggerStatusKind.Inactive => inactiveTint,
			ServiceDebuggerStatusKind.Pending => Color.grey,
			ServiceDebuggerStatusKind.Stalled => stalledStatusColor,
			_ => Color.white
		};

		/// <summary>
		/// Gets the exceptions, errors and warnings of the target that the window is displaying.
		/// </summary>
		private void RefreshExceptions()
		{
			var version = ServiceDebuggerExceptionRecorder.Version;
			var sequence = playerClient.Latest?.sequence ?? -1;
			if(!exceptionsAreDirty && version == lastExceptionVersion && sequence == lastPlayerSnapshotSequence)
			{
				return;
			}

			exceptionsAreDirty = false;
			lastExceptionVersion = version;
			lastPlayerSnapshotSequence = sequence;

			exceptions.Clear();
			if(InPlayerMode)
			{
				if(playerClient.Latest is { } snapshot)
				{
					exceptions.AddRange(snapshot.exceptions);
				}
			}
			else
			{
				ServiceDebuggerExceptionRecorder.CopyTo(exceptions);
			}

			int errors = 0;
			int warnings = 0;
			foreach(var exception in exceptions)
			{
				if(exception.logType == (int)LogType.Warning)
				{
					warnings += exception.count;
				}
				else
				{
					errors += exception.count;
				}
			}

			if(exceptionsList is not null)
			{
				exceptionsHeader.text = errors + warnings is 0 ? "Errors and Warnings" : "Errors and Warnings (" + FormatLoggedCounts(errors, warnings) + ")";
				exceptionsList.RefreshItems();
				ShowExceptionDetails();
			}
		}

		private void CountClientsByType(List<Node> nodes)
		{
			foreach(var node in nodes)
			{
				if(node.Kind is NodeKind.Client)
				{
					var typeName = node.TypeName.Length > 0 ? node.TypeName : ServiceDebuggerSnapshotBuilder.GetTypeName(node.ConcreteType ?? node.DefiningType);
					clientCountsByTypeName.TryGetValue(typeName, out int count);
					clientCountsByTypeName[typeName] = count + 1;
				}

				CountClientsByType(node.Children);
			}
		}

		private void ApplyExceptionCounts(List<Node> nodes)
		{
			foreach(var node in nodes)
			{
				if(node.Kind is not NodeKind.Group)
				{
					ApplyLoggedMessages(node);
				}

				ApplyExceptionCounts(node.Children);
			}
		}

		/// <summary>
		/// Counts the exceptions, errors and warnings that concern the service or client, and reflects them in its Status.
		/// </summary>
		/// <remarks>
		/// An error that already explains why the Status is an error - the exception that made initialization fail -
		/// is not mentioned in it again.
		/// </remarks>
		private void ApplyLoggedMessages(Node node)
		{
			node.ExceptionCount = 0;
			node.WarningCount = 0;

			if(exceptions.Count is 0)
			{
				return;
			}

			var typeName = node.TypeName.Length > 0 ? node.TypeName : ServiceDebuggerSnapshotBuilder.GetTypeName(node.ConcreteType ?? node.DefiningType);
			if(typeName.Length is 0)
			{
				return;
			}

			StringBuilder tooltip = null;
			StringBuilder copyText = null;
			int listed = 0;
			foreach(var logged in exceptions)
			{
				// A message that is known to concern a client instance concerns that instance only - not every other
				// instance of the same type, which may well have initialized without any trouble. If it is not known
				// which instance it was, it can only be said to concern a client if the type has no other instances.
				if(node.Kind is NodeKind.Client)
				{
					if(logged.contextId.Length > 0)
					{
						if(!node.Key.EndsWith("client:" + logged.contextId, StringComparison.Ordinal))
						{
							continue;
						}
					}
					else if(!ServiceDebuggerExceptionRecorder.Concerns(logged, typeName) || !clientCountsByTypeName.TryGetValue(typeName, out int instances) || instances > 1)
					{
						continue;
					}
				}
				else if(!ServiceDebuggerExceptionRecorder.Concerns(logged, typeName))
				{
					continue;
				}

				var isWarning = logged.logType == (int)LogType.Warning;
				if(isWarning)
				{
					node.WarningCount += logged.count;
				}
				else
				{
					node.ExceptionCount += logged.count;
				}

				copyText ??= new StringBuilder();
				copyText.Append(copyText.Length is 0 ? "" : "\n\n").Append(logged.message);

				if(listed++ < MaxLoggedMessagesInTooltip)
				{
					var firstLine = GetFirstLine(logged.message);
					tooltip ??= new StringBuilder();
					tooltip.Append('\n').Append(GetLogTypePrefix(logged.logType)).Append(firstLine.Length > 200 ? firstLine.Substring(0, 200) + "..." : firstLine);
				}
			}

			var shownErrors = node.StatusIsError ? 0 : node.ExceptionCount;
			if(shownErrors is 0 && node.WarningCount is 0)
			{
				return;
			}

			var counts = " (" + FormatLoggedCounts(shownErrors, node.WarningCount) + ")";
			node.Status = string.IsNullOrEmpty(node.Status) ? counts.TrimStart() : node.Status + counts;

			if(listed > MaxLoggedMessagesInTooltip)
			{
				tooltip.Append("\n...and ").Append(listed - MaxLoggedMessagesInTooltip).Append(" more");
			}

			node.StatusTooltip = (string.IsNullOrEmpty(node.StatusTooltip) ? "" : node.StatusTooltip + "\n\n") + "Logged while initializing:" + tooltip + "\nSee the list below.";

			if(shownErrors > 0)
			{
				node.StatusColor = Color.red;
				node.StatusIsError = true;
				node.StatusCopyText = copyText.ToString();
			}
			else if(!node.StatusIsError && node.StatusColor != stalledStatusColor)
			{
				node.StatusColor = WarningColor;
			}
		}

		private static string FormatLoggedCounts(int errors, int warnings)
		{
			var errorsText = errors is 0 ? "" : errors + (errors == 1 ? " error" : " errors");
			var warningsText = warnings is 0 ? "" : warnings + (warnings == 1 ? " warning" : " warnings");
			return errors > 0 && warnings > 0 ? errorsText + ", " + warningsText : errors > 0 ? errorsText : warningsText;
		}

		private static string GetLogTypePrefix(int logType) => (LogType)logType switch
		{
			LogType.Warning => "Warning: ",
			LogType.Assert => "Assert: ",
			_ => "Error: "
		};

		private static string GetFirstLine(string message)
		{
			message ??= "";
			int lineEnd = message.IndexOf('\n');
			return lineEnd >= 0 ? message.Substring(0, lineEnd) : message;
		}

		private VisualElement CreateExceptionsPane()
		{
			var pane = new VisualElement { style = { flexGrow = 1f, minHeight = 60f } };

			var header = new Toolbar();
			exceptionsHeader = new Label("Errors and Warnings") { style = { flexGrow = 1f, unityTextAlign = TextAnchor.MiddleLeft, paddingLeft = 6f, unityFontStyleAndWeight = FontStyle.Bold } };
			header.Add(exceptionsHeader);
			header.Add(new ToolbarButton(ClearExceptions) { text = "Clear", tooltip = "Forget the exceptions, errors and warnings that have been recorded." });
			pane.Add(header);

			exceptionsList = new ListView
			{
				fixedItemHeight = 18f,
				selectionType = SelectionType.Single,
				showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
				itemsSource = exceptions,
				style = { flexGrow = 1f, flexBasis = 0f }
			};

			exceptionsList.makeItem = () => new Label
			{
				style =
				{
					unityTextAlign = TextAnchor.MiddleLeft,
					paddingLeft = 6f,
					overflow = Overflow.Hidden,
					whiteSpace = WhiteSpace.NoWrap,
					textOverflow = TextOverflow.Ellipsis
				}
			};

			exceptionsList.bindItem = (element, index) =>
			{
				if(index >= 0 && index < exceptions.Count)
				{
					var logged = exceptions[index];
					var label = (Label)element;
					label.text = FormatExceptionSummary(logged);
					if(logged.logType == (int)LogType.Warning)
					{
						label.style.color = WarningColor;
					}
					else
					{
						label.style.color = StyleKeyword.Null;
					}
				}
			};

			exceptionsList.selectionChanged += _ => ShowExceptionDetails();
			var detailsScroll = new ScrollView { style = { minHeight = 30f } };
			exceptionDetails = new Label
			{
				style =
				{
					whiteSpace = WhiteSpace.Normal,
					unityTextAlign = TextAnchor.UpperLeft,
					paddingLeft = 6f,
					paddingRight = 6f,
					paddingTop = 4f,
					paddingBottom = 4f
				}
			};
#if UNITY_2022_1_OR_NEWER
			exceptionDetails.selection.isSelectable = true;
#endif
			detailsScroll.Add(exceptionDetails);

			var listAndDetails = new TwoPaneSplitView(1, 70f, TwoPaneSplitViewOrientation.Vertical) { style = { flexGrow = 1f } };
			exceptionsList.style.minHeight = 36f;
			listAndDetails.Add(exceptionsList);
			listAndDetails.Add(detailsScroll);
			pane.Add(listAndDetails);
			return pane;
		}

		private static string FormatExceptionSummary(ServiceDebuggerException exception)
		{
			// The message of an exception already starts with its type.
			return "[" + ServiceDebuggerDescriptions.FormatSeconds(exception.time) + "] " + GetLogTypePrefix(exception.logType) + GetFirstLine(exception.message) + (exception.count > 1 ? "  (x" + exception.count + ")" : "");
		}

		private void ShowExceptionDetails()
		{
			if(exceptionDetails is null)
			{
				return;
			}

			exceptionDetails.text = exceptionsList.selectedItem is ServiceDebuggerException exception
				? exception.message + "\n\n" + exception.stackTrace
				: "";
		}

		private void ClearExceptions()
		{
			if(InPlayerMode)
			{
				playerClient.RequestClearExceptions();
			}
			else
			{
				ServiceDebuggerExceptionRecorder.Clear();
			}

			exceptionsAreDirty = true;
			RequestRefresh();
		}

		private static Node GetGroup(List<Node> roots, bool global, Scene scene, [AllowNull] Transform transform, string fallbackGroupName, string fallbackGroupTooltip)
		{
			if(global || !scene.IsValid())
			{
				return GetOrAddGroup(roots, "global", "global", fallbackGroupName, fallbackGroupTooltip, Icons.Global, globalGroupSortOrder, null);
			}

			var sceneNode = GetOrAddSceneGroup(roots, scene);
			return transform ? GetOrAddGameObjectGroup(sceneNode, transform) : sceneNode;
		}

		/// <summary>
		/// Gets the root group that the services registered with the <see cref="EditorServiceAttribute"/>
		/// belong to.
		/// </summary>
		private static Node GetOrAddEditorServicesGroup(List<Node> roots)
			=> GetOrAddGroup(roots, "editorServices", "editorServices", "Editor Services", "Registered via the [EditorService] attribute, and available in the editor only.", Icons.Editor, editorServicesGroupSortOrder, null);

		/// <summary>
		/// Gets the group of a scene that is open, whether or not it has been loaded.
		/// </summary>
		/// <remarks>
		/// A scene in the Hierarchy can be unloaded, and then none of its objects exist and none of its services
		/// have been registered - so it is drawn greyed out, like a service that is not active.
		/// </remarks>
		private static Node GetOrAddSceneGroup(List<Node> roots, Scene scene)
		{
			var isLoaded = scene.isLoaded;
			var tooltip = isLoaded
				? "Objects that belong to this scene."
				: "A scene that is open, but not loaded.\n\nNothing in it has been loaded, so none of its services have been registered.";
			var node = GetOrAddGroup(roots, "scene:" + scene.handle, GetScenePersistentKey(scene.path, scene.name), scene.name is { Length: > 0 } sceneName ? sceneName : "Untitled Scene", tooltip, Icons.Scene, sceneGroupSortOrder, GetSceneAsset(scene), isLoaded);
			node.ScenePath = scene.path;
			return node;
		}

		/// <summary>
		/// Gets the group of a GameObject, adding one for every GameObject above it in the hierarchy as well.
		/// </summary>
		/// <remarks>
		/// An inactive GameObject is drawn greyed out, like a service that is not active. What decides it is
		/// <see cref="GameObject.activeInHierarchy"/>, so everything under an inactive GameObject is greyed out
		/// along with it.
		/// </remarks>
		private static Node GetOrAddGameObjectGroup(Node sceneNode, Transform transform)
		{
			var parentNode = transform.parent is { } parentTransform ? GetOrAddGameObjectGroup(sceneNode, parentTransform) : sceneNode;
			var gameObject = transform.gameObject;
			var isActive = gameObject.activeInHierarchy;
			var tooltip = isActive ? "Click to locate GameObject." : "The GameObject is inactive.\n\nClick to locate it.";
			return GetOrAddGroup(parentNode.Children, "gameObject:" + GetEntityIdString(transform), "gameObject:" + transform.name, transform.name, tooltip, Icons.GameObject, gameObjectGroupSortOrder, gameObject, isActive);
		}

		private static Node GetOrAddGroup(List<Node> siblings, string key, string persistentKey, string name, string tooltip, Texture icon, int sortOrder, [AllowNull] Object pingTarget, bool isActive = true)
		{
			foreach(var sibling in siblings)
			{
				if(sibling.Kind is NodeKind.Group && string.Equals(sibling.Key, key, StringComparison.Ordinal))
				{
					return sibling;
				}
			}

			var node = new Node
			{
				Kind = NodeKind.Group,
				Key = key,
				PersistentKey = persistentKey,
				Name = name,
				SortName = name,
				Tooltip = tooltip,
				Icon = icon,
				IsActive = isActive,
				SortOrder = sortOrder,
				PingTarget = pingTarget
			};

			siblings.Add(node);
			return node;
		}

		/// <summary>
		/// Gets the identifier by which a scene group is remembered, when the user collapses it.
		/// </summary>
		/// <remarks>
		/// The scene handle that the group's <see cref="Node.Key"/> is built from is regenerated whenever the
		/// scene is reloaded - entering Play Mode alone is enough - so it is the asset path that identifies the
		/// scene here. A scene that has never been saved has no path, so its name stands in for one.
		/// <para>
		/// A scene that is open and one that has only been read from its file share this identifier, so that
		/// the group stays collapsed when the scene is opened or closed.
		/// </para>
		/// </remarks>
		private static string GetScenePersistentKey(string scenePath, string sceneName)
			=> "scene:" + (scenePath is { Length: > 0 } ? scenePath : "?" + sceneName);

		[return: MaybeNull]
		private static Object GetSceneAsset(Scene scene) => scene.path is { Length: > 0 } path ? AssetDatabase.LoadAssetAtPath<SceneAsset>(path) : null;

		private static void EnsureSetupDone(ref Service.ActiveServiceInfo serviceInfo)
		{
			if(serviceInfo.IsSetupDone)
			{
				return;
			}

			var definingTypes = GetDefiningTypes(serviceInfo);

			// When the concrete type is not known, Setup builds the label out of the defining types alone,
			// and indexes them without first checking that there are any. Skip it if we have none to give.
			if(serviceInfo.ConcreteType is not null || definingTypes.Length > 0)
			{
				serviceInfo.Setup(definingTypes);
			}
		}

		private static Type[] GetDefiningTypes(Service.ActiveServiceInfo serviceInfo)
		{
			var service = serviceInfo.ServiceOrProvider;

			// A service whose initialization failed can have no instance at all, and a destroyed one is no
			// longer usable as a lookup key. EditorServiceTagUtility.GetServiceDefiningTypes does not accept
			// null, so fall back to the defining type that the service info was registered with.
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

			return EditorServiceTagUtility.GetServiceDefiningTypes(service).ToArray();
		}

		/// <summary>
		/// Finds the script that defines a service, so that one with no instance - a service whose
		/// initialization failed, or one that has not been created yet - can still be located and opened.
		/// </summary>
		/// <remarks>
		/// Only called from <see cref="Node.GetPingTarget"/>, on demand; see the note there.
		/// </remarks>
		[return: MaybeNull]
		private static Object FindScript([AllowNull] Type concreteType, [AllowNull] Type definingType)
		{
			// The concrete type is the type of the instance, so it is null exactly when there is none; the
			// defining type and the class with the [Service] attribute are what is left to go by.
			if(concreteType is not null && Find.Script(concreteType, out var concreteTypeScript))
			{
				return concreteTypeScript;
			}

			if(definingType is null)
			{
				return null;
			}

			if(ServiceAttributeUtility.TryGetInfoForDefiningType(definingType, out var attributeServiceInfo)
				&& attributeServiceInfo.classWithAttribute is { } classWithAttribute
				&& Find.Script(classWithAttribute, out var classWithAttributeScript))
			{
				return classWithAttributeScript;
			}

			return Find.Script(definingType, out var definingTypeScript) ? definingTypeScript : null;
		}










		/// <summary>
		/// Adds a row for every service that the service injector knows about but has not finished creating.
		/// <para>
		/// These have no instance yet, so they never reach the active instances list, and without this a service
		/// whose initialization never completes - or one that waits forever for such a service - is invisible.
		/// </para>
		/// </summary>
		private void AddPendingServiceNodes(List<Node> roots, HashSet<Type> listedTypes)
		{
			var pendingServices = ServiceInjector.GetPendingServicesEditorOnly();
			var pendingServiceStatesByType = BuildPendingServiceStateLookup(pendingServices);

			// How long creation of a service has been in progress is not recorded anywhere, so it is measured from
			// the first time that the window sees it.
			pendingServiceTracker.Begin();
			var now = ServiceDebuggerClock.Now;

			foreach(var pendingService in pendingServices)
			{
				var serviceInfo = pendingService.ServiceInfo;
				var pendingSeconds = pendingService.State is ServiceInjector.PendingServiceState.Lazy
					? 0d
					: pendingServiceTracker.Touch(serviceInfo.ConcreteOrDefiningType?.FullName ?? serviceInfo.classWithAttribute.FullName, now);
				if(IsAlreadyListed(serviceInfo, listedTypes))
				{
					continue;
				}

				var labelText = GetPendingServiceLabelText(serviceInfo);
				if(!PassesFilter(labelText, everywhereClientsText))
				{
					continue;
				}

				var pendingVia = GetServiceAttributeVia(serviceInfo);
				var status = ServiceDebuggerDescriptions.GetPendingServiceStatus(pendingService, pendingSeconds, out var statusTooltip, out var isStalled);
				var dependencies = GetPendingServiceDependencies(pendingService, pendingServiceStatesByType, out var dependenciesTooltip);
				var node = new Node
				{
					Kind = NodeKind.Service,
					Key = "pending:" + (serviceInfo.ConcreteOrDefiningType?.FullName ?? serviceInfo.classWithAttribute.FullName),
					Name = labelText,
					SortName = StripRichText(labelText),
					Tooltip = "The service has not been created yet.\n\nClick to locate its script.",
					Icon = EditorGUIUtility.ObjectContent(null, typeof(MonoScript)).image,
					IsActive = false,
					SortOrder = leafSortOrder,
					HasNoObject = true,
					ConcreteType = serviceInfo.concreteType,
					DefiningType = serviceInfo.definingTypes.FirstOrDefault(),
					Via = pendingVia.Label,
					ViaTooltip = pendingVia.Tooltip,
					Status = status,
					StatusTooltip = statusTooltip,
					StatusColor = isStalled ? stalledStatusColor : Color.grey,
					Availability = ObjectNames.NicifyVariableName(everywhereClientsText),
					AvailabilityTooltip = GetAvailabilityTooltip(Clients.Everywhere),
					Dependencies = dependencies,
					DependenciesTooltip = dependenciesTooltip
				};

				GetOrAddGroup(roots, "global", "global", "Global Services", "Registered globally, available to all clients.", Icons.Global, globalGroupSortOrder, null).Children.Add(node);
				MarkListed(serviceInfo, listedTypes);
			}

			pendingServiceTracker.End();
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






		/// <summary>
		/// Gets the Init arguments of the service, if it is a client as well.
		/// </summary>
		private static (string Text, string Tooltip) GetServiceDependencies([AllowNull] object service, bool isActive)
		{
			// ClientInfo needs a Unity Object to read the null argument guard flags and the Init parameter types from.
			if(service is IInitializableEditorOnly initializableService && TryGetUnityObject(initializableService, false, out _))
			{
				var clientInfo = new ClientInfo(initializableService);
				return (clientInfo.GetDependencies(isActive), clientInfo.GetDependenciesTooltip(isActive));
			}

			return ("", "The service does not receive any Init arguments.");
		}


		/// <summary>
		/// Adds a row for every global service that a <see cref="ServiceAttribute"/> defines but that has no
		/// instance.
		/// <para>
		/// In Edit Mode the service injector has not run at all, so it knows of no services, pending or
		/// otherwise; the registry that the attribute scan fills is then the only record of which global
		/// services the project has, and without this none of them would be listed before Play Mode.
		/// </para>
		/// </summary>
		private void AddUninitializedGlobalServiceNodes(List<Node> roots, HashSet<Type> listedTypes)
		{
			foreach(var serviceInfo in GetServicesWithAttribute())
			{
				if(IsAlreadyListed(serviceInfo, listedTypes))
				{
					continue;
				}

				var labelText = GetPendingServiceLabelText(serviceInfo);
				if(!PassesFilter(labelText, everywhereClientsText))
				{
					continue;
				}

				var via = GetServiceAttributeVia(serviceInfo);
				var dependencies = GetInitParameterTypes(serviceInfo.concreteType, out var dependenciesTooltip);
				var node = new Node
				{
					Kind = NodeKind.Service,
					Key = "uninitialized:" + (serviceInfo.ConcreteOrDefiningType?.FullName ?? serviceInfo.classWithAttribute.FullName),
					Name = labelText,
					SortName = StripRichText(labelText),
					Tooltip = "The service has not been created yet.\n\nClick to locate its script.",
					Icon = EditorGUIUtility.ObjectContent(null, typeof(MonoScript)).image,
					IsActive = false,
					SortOrder = leafSortOrder,
					HasNoObject = true,
					ConcreteType = serviceInfo.concreteType,
					DefiningType = serviceInfo.definingTypes.FirstOrDefault(),
					Via = via.Label,
					ViaTooltip = via.Tooltip,
					Status = "Uninitialized",
					StatusTooltip = uninitializedServiceTooltip,
					StatusColor = Color.grey,
					Availability = ObjectNames.NicifyVariableName(everywhereClientsText),
					AvailabilityTooltip = GetAvailabilityTooltip(Clients.Everywhere),
					Dependencies = dependencies,
					DependenciesTooltip = dependenciesTooltip
				};

				GetOrAddGroup(roots, "global", "global", "Global Services", "Registered globally, available to all clients.", Icons.Global, globalGroupSortOrder, null).Children.Add(node);
				MarkListed(serviceInfo, listedTypes);
			}
		}

		/// <summary>
		/// Gets every service that a <see cref="ServiceAttribute"/> defines, once each.
		/// </summary>
		/// <remarks>
		/// The registry indexes the same info under the concrete type and under every defining type, so the two
		/// dictionaries overlap heavily; what makes an entry unique is the info itself.
		/// </remarks>
		private static IEnumerable<ServiceInfo> GetServicesWithAttribute()
		{
			var handled = new HashSet<ServiceInfo>();

			foreach(var serviceInfo in ServiceAttributeUtility.concreteTypes.Values)
			{
				if(handled.Add(serviceInfo))
				{
					yield return serviceInfo;
				}
			}

			foreach(var serviceInfo in ServiceAttributeUtility.definingTypes.Values)
			{
				if(handled.Add(serviceInfo) && (serviceInfo.concreteType is not null || serviceInfo.definingTypes.Length > 0))
				{
					yield return serviceInfo;
				}
			}
		}


		/// <summary>
		/// Adds a row for every local service that a <see cref="ServiceTag"/> or a <see cref="Services"/>
		/// component defines in a scene that has not been loaded - one that is not open, or one that is open in
		/// the Hierarchy but unloaded.
		/// <para>
		/// Nothing in such a scene is loaded, so none of it reaches the registries that the rows above come
		/// from. What is listed here was read out of the scene files instead, on a background thread. Scenes
		/// that are loaded are not read this way: their registerers are loaded objects, which the rows above
		/// already cover - and which, unlike the files, reflect edits that have not been saved yet.
		/// </para>
		/// </summary>
		private void AddServicesInScenesNodes(List<Node> roots, HashSet<string> listedLocalServices)
		{
			SceneServiceScanner.RequestScan(scanScenesNotOpen);

			if(SceneServiceScanner.Result is not { } scanResult)
			{
				return;
			}

			foreach(var sceneService in scanResult.Services)
			{
				// A scene that has been loaded since the scan finished is listed from its objects instead, and the
				// scene scope may have been turned back down since; neither is worth throwing a completed scan away
				// over. A scene that is open but not loaded stays listed whatever the scope is: it is open.
				if(sceneService.SceneIsLoaded || (!scanScenesNotOpen && !sceneService.SceneIsOpen))
				{
					continue;
				}

				var definingTypeName = sceneService.DefiningType?.FullName ?? sceneService.DefiningTypeNameAndAssembly;
				if(!listedLocalServices.Add(GetLocalServiceIdentity(sceneService.ScenePath, GetHierarchyPath(sceneService.GameObjectPath), definingTypeName)))
				{
					continue;
				}

				var labelText = GetSceneServiceLabelText(sceneService);
				if(!PassesFilter(labelText, sceneService.ToClients.ToString()))
				{
					continue;
				}

				var isServiceTag = sceneService.RegistererKind is LocalServiceRegistererKind.ServiceTag;
				var status = GetSceneServiceStatus(sceneService, out var statusTooltip, out var statusIsError);
				var dependencies = GetInitParameterTypes(sceneService.ServiceType, out var dependenciesTooltip);
				var group = GetSceneServiceGroup(roots, sceneService, out var gameObject);

				group.Children.Add(new Node
				{
					Kind = NodeKind.Service,
					Key = "sceneService:" + sceneService.ScenePath + ":" + GetHierarchyPath(sceneService.GameObjectPath) + ":" + definingTypeName,
					Name = labelText,
					SortName = StripRichText(labelText),
					Tooltip = sceneService.SceneIsLoaded
						? "The service has not been registered.\n\nClick to locate it."
						: sceneService.SceneIsOpen
							? "The scene that defines the service is not loaded.\n\nClick to locate the scene asset."
							: "The scene that defines the service is not open.\n\nClick to locate the scene asset.",
					Icon = EditorGUIUtility.ObjectContent(null, typeof(MonoScript)).image,
					IsActive = false,
					SortOrder = leafSortOrder,
					HasNoObject = true,
					ScenePath = sceneService.ScenePath,
					ConcreteType = sceneService.ServiceType,
					DefiningType = sceneService.DefiningType,
					PingTarget = gameObject ? (Object)gameObject : AssetDatabase.LoadAssetAtPath<SceneAsset>(sceneService.ScenePath),
					Via = isServiceTag ? "Service Tag" : "Services",
					ViaTooltip = GetSceneServiceViaTooltip(sceneService, isServiceTag),
					Status = status,
					StatusTooltip = statusTooltip,
					StatusColor = statusIsError ? Color.red : Color.grey,
					StatusIsError = statusIsError,
					Availability = ObjectNames.NicifyVariableName(sceneService.ToClients.ToString()),
					AvailabilityTooltip = GetAvailabilityTooltip(sceneService.ToClients),
					Dependencies = dependencies,
					DependenciesTooltip = dependenciesTooltip
				});
			}

			AddUnreadableScenesNode(roots, scanResult);
		}

		/// <summary>
		/// Reports the scenes that could not be read, so that a service that is missing from the window has an
		/// explanation - a scene serialized in binary form can not be read without being opened.
		/// </summary>
		private static void AddUnreadableScenesNode(List<Node> roots, SceneServiceScanResult scanResult)
		{
			var count = scanResult.UnreadableScenePaths.Count;
			if(count is 0)
			{
				return;
			}

			roots.Add(new Node
			{
				Kind = NodeKind.Group,
				Key = "unreadableScenes:" + count,
				Name = count is 1 ? "1 scene could not be read." : count + " scenes could not be read.",
				SortName = "",
				Tooltip = "Listing the services of a scene without opening it needs the scene to have been serialized as text. "
					+ "These could not be read:\n\n" + string.Join("\n", scanResult.UnreadableScenePaths),
				Icon = Icons.Info,
				SortOrder = unreadableScenesSortOrder
			});
		}

		/// <summary>
		/// Gets the group to put a service that was read out of a scene file under, and the GameObject that
		/// holds it, when the scene turns out to be open after all.
		/// </summary>
		private static Node GetSceneServiceGroup(List<Node> roots, SceneServiceInfo sceneService, [MaybeNull] out GameObject gameObject)
		{
			gameObject = null;

			var scene = SceneManager.GetSceneByPath(sceneService.ScenePath);
			var sceneIsOpen = scene.IsValid();
			var sceneIsLoaded = sceneIsOpen && scene.isLoaded;

			// A scene that is open already has a group of its own, keyed by its handle, whether or not it has
			// been loaded; joining that one rather than adding a second group for the same scene is what keeps
			// the two sources of rows together.
			var sceneNode = sceneIsOpen
				? GetOrAddSceneGroup(roots, scene)
				: GetOrAddGroup(roots, "scenePath:" + sceneService.ScenePath, GetScenePersistentKey(sceneService.ScenePath, sceneService.SceneName), sceneService.SceneName, "A scene that is not open.\n\nNothing in it has been loaded, so none of its services have been registered.", Icons.Scene, sceneGroupSortOrder, AssetDatabase.LoadAssetAtPath<SceneAsset>(sceneService.ScenePath), false);

			if(!sceneIsOpen)
			{
				sceneNode.ScenePath = sceneService.ScenePath;
			}

			var gameObjectPath = sceneService.ServiceGameObjectPath.Length > 0 ? sceneService.ServiceGameObjectPath : sceneService.GameObjectPath;
			if(gameObjectPath.Length is 0)
			{
				return sceneNode;
			}

			if(sceneIsLoaded && TryFindTransform(scene, gameObjectPath, out var transform))
			{
				gameObject = transform.gameObject;
				return GetOrAddGameObjectGroup(sceneNode, transform);
			}

			var node = sceneNode;
			var key = new StringBuilder("gameObjectPath:").Append(sceneService.ScenePath);
			foreach(var name in gameObjectPath)
			{
				key.Append('/').Append(name);
				node = GetOrAddGroup(node.Children, key.ToString(), "gameObject:" + name, name, "A GameObject in a scene that is not loaded.", Icons.GameObject, gameObjectGroupSortOrder, null, false);
			}

			return node;
		}

		private static bool TryFindTransform(Scene scene, string[] gameObjectPath, [MaybeNullWhen(false)] out Transform transform)
		{
			transform = null;

			foreach(var rootGameObject in scene.GetRootGameObjects())
			{
				if(string.Equals(rootGameObject.name, gameObjectPath[0], StringComparison.Ordinal))
				{
					transform = rootGameObject.transform;
					break;
				}
			}

			for(int i = 1; transform && i < gameObjectPath.Length; i++)
			{
				transform = transform.Find(gameObjectPath[i]);
			}

			return transform;
		}

		private static string GetSceneServiceStatus(SceneServiceInfo sceneService, out string tooltip, out bool isError)
		{
			var registerer = sceneService.RegistererKind is LocalServiceRegistererKind.ServiceTag ? "Service Tag" : "Services component";
			isError = false;

			if(sceneService.ServiceReferenceIsMissing)
			{
				isError = true;
				tooltip = "No service has been assigned to the " + registerer + ", so it registers nothing.";
				return "Service Missing";
			}

			if(!sceneService.SceneIsLoaded)
			{
				tooltip = (sceneService.SceneIsOpen
						? "The scene is open, but not loaded, so nothing in it exists and the service has not been registered.\n\n"
						: "The scene is not open, so nothing in it has been loaded and the service has not been registered.\n\n")
					+ sceneFileTooltipNote;
				return "Not Loaded";
			}

			if(!sceneService.GameObjectIsActive)
			{
				tooltip = "The GameObject is inactive, so the " + registerer + " on it has not registered the service.\n\n" + sceneFileTooltipNote;
				return "Inactive";
			}

			if(!sceneService.RegistererIsEnabled)
			{
				tooltip = "The " + registerer + " is disabled, so it has not registered the service.\n\n" + sceneFileTooltipNote;
				return "Inactive";
			}

			tooltip = "The " + registerer + " defines the service, but it has not been registered.\n\n" + sceneFileTooltipNote;
			return "Inactive";
		}

		private static string GetSceneServiceViaTooltip(SceneServiceInfo sceneService, bool isServiceTag)
		{
			var gameObjectName = sceneService.GetGameObjectName();
			var result = isServiceTag
				? gameObjectName.Length > 0 ? $"Registered via a Service Tag on '{gameObjectName}'." : "Registered via a Service Tag."
				: gameObjectName.Length > 0 ? $"Registered via a Services component on '{gameObjectName}'." : "Registered via a Services component.";

			return sceneService.PrefabAssetPath is { Length: > 0 } prefabAssetPath ? result + "\n\nIt comes from the prefab " + prefabAssetPath + "." : result;
		}

		/// <summary>
		/// Builds the same "ConcreteType (as DefiningTypes)" label that the services with an instance get, out of
		/// what the scene file says.
		/// </summary>
		private static string GetSceneServiceLabelText(SceneServiceInfo sceneService)
		{
			var definingTypeName = sceneService.DefiningType is { } definingType
				? TypeUtility.ToString(definingType)
				: GetShortTypeName(sceneService.DefiningTypeNameAndAssembly);

			if(sceneService.ServiceType is not { } serviceType)
			{
				return definingTypeName.Length > 0 ? definingTypeName : "Unknown Service";
			}

			var serviceTypeName = TypeUtility.ToString(serviceType);
			if(definingTypeName.Length is 0 || string.Equals(definingTypeName, serviceTypeName, StringComparison.Ordinal))
			{
				return serviceTypeName;
			}

			return serviceTypeName + " <color=#808080>(as " + definingTypeName + ")</color>";
		}

		/// <summary>
		/// Shortens a serialized "Namespace.Type, Assembly" name down to the type name, for a defining type whose
		/// class no longer exists and so can not be resolved into a <see cref="Type"/>.
		/// </summary>
		private static string GetShortTypeName(string typeNameAndAssembly)
		{
			var end = typeNameAndAssembly.IndexOf(',');
			if(end is -1)
			{
				end = typeNameAndAssembly.Length;
			}

			if(end <= 0)
			{
				return "";
			}

			var start = typeNameAndAssembly.LastIndexOf('.', end - 1) + 1;
			return typeNameAndAssembly.Substring(start, end - start);
		}

		/// <summary>
		/// Builds a key that identifies the same local service whether it was found in a live registry or read
		/// out of a scene file, so that one which is already listed does not get listed a second time.
		/// </summary>
		private static string GetLocalServiceIdentity(string scenePath, string hierarchyPath, string definingTypeName)
			=> scenePath + "|" + hierarchyPath + "|" + definingTypeName;

		private static string GetHierarchyPath([DisallowNull] Transform transform)
		{
			var stringBuilder = new StringBuilder(transform.name);
			for(var parent = transform.parent; parent; parent = parent.parent)
			{
				stringBuilder.Insert(0, '/').Insert(0, parent.name);
			}

			return stringBuilder.ToString();
		}

		private static string GetHierarchyPath(string[] gameObjectPath) => string.Join("/", gameObjectPath);

		private static string ToUiToolkitRichText([AllowNull] string text) => text is null ? "" : text.Replace("<color=grey>", "<color=#808080>");

		private static string StripRichText([AllowNull] string text)
		{
			if(text is null)
			{
				return "";
			}

			if(text.IndexOf('<') is -1)
			{
				return text;
			}

			var stringBuilder = new StringBuilder(text.Length);
			bool insideTag = false;
			foreach(var character in text)
			{
				if(character is '<')
				{
					insideTag = true;
				}
				else if(character is '>')
				{
					insideTag = false;
				}
				else if(!insideTag)
				{
					stringBuilder.Append(character);
				}
			}

			return stringBuilder.ToString();
		}

		private static string GetTargetId([AllowNull] object target) => target switch
		{
			null => "null",
			Object unityObject => GetEntityIdString(unityObject),
			_ => RuntimeHelpers.GetHashCode(target).ToString()
		};

		private static string GetEntityIdString(Object unityObject)
		{
			#if UNITY_6000_4_OR_NEWER
			return unityObject.GetEntityId().ToString();
			#else
			return unityObject.GetInstanceID().ToString();
			#endif
		}

		private const string uninitializedServiceTooltip = ServiceDebuggerDescriptions.UninitializedServiceTooltip;
		private const string sceneFileTooltipNote =
			"What is listed was read from the scene file, so changes that have not been saved are not reflected here.";
		private const string everywhereClientsText = ServiceDebuggerDescriptions.EverywhereClientsText;
		private const int editorServicesGroupSortOrder = 0;
		private const int globalGroupSortOrder = 1;
		private const int leafSortOrder = 2;
		private const int sceneGroupSortOrder = 3;
		private const int gameObjectGroupSortOrder = 4;
		private const int unreadableScenesSortOrder = int.MaxValue;

		private enum NodeKind { Group, Service, Client }

		/// <summary>
		/// Draws the tooltips of the elements attached to it, for as long as the Editor will not draw them.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The Editor does not show tooltips during Play Mode, unless the game has been paused, or "Enable
		/// PlayMode Tooltips" has been turned on in Preferences > General. This dates back to IMGUI having to
		/// repaint a whole window to work out that the pointer was hovering over something in it - too much
		/// overhead to pay while a game is running.
		/// </para>
		/// <para>
		/// That is exactly when this window is at its most useful, though, so it draws the tooltips itself
		/// during Play Mode. Outside of it - and whenever the user has turned the preference on - the Editor's
		/// own tooltips are used, because those are not confined to the bounds of the window.
		/// </para>
		/// </remarks>
		private sealed class TooltipOverlay
		{
			/// <summary>
			/// <see cref="EditorPrefs"/> key of the "Enable PlayMode Tooltips" preference.
			/// </summary>
			/// <remarks>
			/// This is internal to the Editor, so if it is ever renamed, the preference will read as disabled,
			/// and this overlay will draw a second tooltip next to the Editor's own one during Play Mode.
			/// </remarks>
			private const string enableTooltipsInPlayModePrefsKey = "EnableTooltipsInPlayMode";

			/// <summary> How long the pointer has to rest on an element before its tooltip is shown. </summary>
			private const long showDelayMilliseconds = 500L;

			/// <summary> Distance between the pointer and the corner of the tooltip. </summary>
			private const float offsetFromPointer = 16f;

			private const float maxWidth = 400f;

			private readonly VisualElement root;
			private readonly Label label;

			[MaybeNull] private IVisualElementScheduledItem scheduledShow;
			[MaybeNull] private VisualElement hovered;
			private Vector2 pointerPosition;
			private bool isShown;

			/// <summary>
			/// Whether the window has to draw tooltips itself, because the Editor will not draw them.
			/// </summary>
			private static bool IsNeeded
				=> EditorApplication.isPlaying
				&& !EditorApplication.isPaused
				&& !EditorPrefs.GetBool(enableTooltipsInPlayModePrefsKey, false);

			public TooltipOverlay([DisallowNull] VisualElement root)
			{
				this.root = root;

				var isProSkin = EditorGUIUtility.isProSkin;
				var borderColor = isProSkin ? new Color(0.15f, 0.15f, 0.15f) : new Color(0.44f, 0.44f, 0.44f);

				label = new Label
				{
					// Tooltips can contain type names with angle brackets in them, and the Editor does not draw
					// its own tooltips as rich text either.
					enableRichText = false,

					// So that hovering the tooltip itself can never count as leaving the element under it.
					pickingMode = PickingMode.Ignore,
					style =
					{
						position = Position.Absolute,
						display = DisplayStyle.None,
						maxWidth = maxWidth,
						whiteSpace = WhiteSpace.Normal,
						paddingLeft = 6f,
						paddingRight = 6f,
						paddingTop = 4f,
						paddingBottom = 4f,
						backgroundColor = isProSkin ? new Color(0.18f, 0.18f, 0.18f, 0.98f) : new Color(0.94f, 0.94f, 0.94f, 0.98f),
						color = isProSkin ? new Color(0.83f, 0.83f, 0.83f) : new Color(0.06f, 0.06f, 0.06f),
						borderTopWidth = 1f,
						borderBottomWidth = 1f,
						borderLeftWidth = 1f,
						borderRightWidth = 1f,
						borderTopColor = borderColor,
						borderBottomColor = borderColor,
						borderLeftColor = borderColor,
						borderRightColor = borderColor
					}
				};

				root.Add(label);
			}

			/// <summary> Moves the tooltip on top of everything else that has been added to the root. </summary>
			public void BringToFront() => label.BringToFront();

			/// <summary>
			/// Starts drawing the <see cref="VisualElement.tooltip"/> of the <paramref name="element"/> when the
			/// pointer rests on it.
			/// </summary>
			/// <remarks>
			/// The tooltip text is read at the moment it is shown, so elements whose tooltip changes - the cells
			/// of the tree view, which get re-bound to a different node as the user scrolls - only need to be
			/// attached once, when they are created.
			/// </remarks>
			public void Attach([DisallowNull] VisualElement element)
			{
				element.RegisterCallback<PointerEnterEvent>(OnPointerEnter);
				element.RegisterCallback<PointerMoveEvent>(OnPointerMove);
				element.RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
				element.RegisterCallback<PointerDownEvent>(OnPointerDown);
				element.RegisterCallback<WheelEvent>(OnWheel);
			}

			public void Hide()
			{
				hovered = null;
				isShown = false;
				scheduledShow?.Pause();
				scheduledShow = null;
				label.style.display = DisplayStyle.None;
			}

			// The element that the callback was registered on is used, rather than the one the event targets,
			// because the name cell is a container, and it is the container that holds the tooltip, while the
			// pointer is over the icon or the label inside it.
			private void OnPointerEnter(PointerEnterEvent pointerEvent) => BeginHover(pointerEvent.currentTarget as VisualElement, pointerEvent.position);
			private void OnPointerDown(PointerDownEvent pointerEvent) => Hide();
			private void OnWheel(WheelEvent wheelEvent) => Hide();

			private void OnPointerLeave(PointerLeaveEvent pointerEvent)
			{
				if(ReferenceEquals(hovered, pointerEvent.currentTarget))
				{
					Hide();
				}
			}

			private void OnPointerMove(PointerMoveEvent pointerEvent)
			{
				if(!ReferenceEquals(hovered, pointerEvent.currentTarget))
				{
					BeginHover(pointerEvent.currentTarget as VisualElement, pointerEvent.position);
					return;
				}

				// A tooltip that is already on screen stays where it is until the pointer leaves the element,
				// the same way the Editor's own tooltips behave. One that has not appeared yet keeps waiting
				// for the pointer to come to a rest.
				if(!isShown)
				{
					pointerPosition = root.WorldToLocal((Vector2)pointerEvent.position);
					RestartShowTimer();
				}
			}

			private void BeginHover([AllowNull] VisualElement element, Vector3 position)
			{
				Hide();

				if(element is null || !IsNeeded)
				{
					return;
				}

				hovered = element;
				pointerPosition = root.WorldToLocal((Vector2)position);
				RestartShowTimer();
			}

			// A new scheduled item is created every time, instead of the previous one being rescheduled, because
			// Pause takes an item off the scheduler, and it is not worth depending on ExecuteLater putting a
			// paused one back.
			private void RestartShowTimer()
			{
				scheduledShow?.Pause();
				scheduledShow = root.schedule.Execute(Show).StartingIn(showDelayMilliseconds);
			}

			private void Show()
			{
				if(hovered is null || !IsNeeded || hovered.tooltip is not { Length: > 0 } tooltip)
				{
					Hide();
					return;
				}

				label.text = tooltip;

				// The tooltip has to be laid out before its size is known, and its size is what decides where it
				// fits, so it is kept invisible - but not hidden, which would skip the layout - for one update.
				isShown = true;
				label.style.visibility = Visibility.Hidden;
				label.style.display = DisplayStyle.Flex;
				label.schedule.Execute(UpdatePosition);
			}

			private void UpdatePosition()
			{
				if(hovered is null)
				{
					return;
				}

				var size = label.localBound.size;
				var bounds = root.contentRect.size;

				var x = Mathf.Clamp(pointerPosition.x + offsetFromPointer, 0f, Mathf.Max(0f, bounds.x - size.x));

				// Below the pointer, unless it does not fit there, in which case above it.
				var y = pointerPosition.y + offsetFromPointer;
				if(y + size.y > bounds.y)
				{
					y = Mathf.Max(0f, pointerPosition.y - offsetFromPointer - size.y);
				}

				label.style.left = x;
				label.style.top = y;
				label.style.visibility = Visibility.Visible;
			}
		}

		private static class Icons
		{
			public static readonly Texture Global = FindGlobalIcon();
			public static readonly Texture Editor = EditorGUIUtility.IconContent("BuildSettings.Standalone.Small").image;
			public static readonly Texture Scene = EditorGUIUtility.IconContent("SceneAsset Icon").image;
			public static readonly Texture GameObject = EditorGUIUtility.IconContent("GameObject Icon").image;
			public static readonly Texture Info = EditorGUIUtility.IconContent("console.infoicon.sml").image;
			public static readonly Texture Script = EditorGUIUtility.ObjectContent(null, typeof(MonoScript)).image;

			/// <summary>
			/// Gets the globe to draw next to the global services.
			/// </summary>
			/// <remarks>
			/// <para>
			/// The one wanted here is EntityWorld, which the Entities package ships and the Hierarchy window
			/// draws next to a World: a filled Earth. It is loaded by its path so that nothing has to reference
			/// that package, and so that its absence costs nothing but a different icon.
			/// </para>
			/// <para>
			/// Older versions of the package have no EntityWorld, only World, which is a wireframe globe rather
			/// than an Earth; and a project that does not use Entities at all has neither. Both of those fall
			/// back to that same wireframe globe, so that what is drawn stays the same shape whichever of them
			/// it comes from. None of the built-in icons are a filled Earth - every built-in globe, from the Web
			/// build target's small icon to the global tool handle, is that one wireframe.
			/// </para>
			/// </remarks>
			private static Texture FindGlobalIcon()
			{
				var skin = EditorGUIUtility.isProSkin ? "dark" : "light";

				// An old enough version of the package has only one of the two resolutions, so both are tried,
				// starting with the one that suits the display.
				var resolutions = EditorGUIUtility.pixelsPerPoint > 1f ? new[] { "@2x", "" } : new[] { "", "@2x" };

				foreach(var iconName in new[] { "Entity/EntityWorld", "World/World" })
				{
					foreach(var resolution in resolutions)
					{
						var iconPath = $"Packages/com.unity.entities/Editor Default Resources/icons/{skin}/{iconName}{resolution}.png";
						if(AssetDatabase.LoadAssetAtPath<Texture>(iconPath) is { } icon && icon)
						{
							return icon;
						}
					}
				}

				return EditorGUIUtility.IconContent("BuildSettings.WebGL.Small").image;
			}
		}

		private sealed class Node
		{
			public NodeKind Kind;
			public string Key = "";

			/// <summary>
			/// Identifies a group row across domain reloads, unlike <see cref="Key"/>, which contains instance
			/// ids and scene handles that are regenerated whenever the domain is reloaded.
			/// </summary>
			/// <remarks>
			/// Empty for every node that is not a group. Part of the node's identity, like <see cref="Key"/>,
			/// so it is not among the fields that <see cref="CopyDataFrom"/> refreshes.
			/// </remarks>
			public string PersistentKey = "";
			public string Name = "";
			public string SortName = "";
			public string Tooltip = "";
			public Texture Icon;
			public bool IsActive = true;
			public int SortOrder;
			public string Via = "";
			public string ViaTooltip = "";
			public string Status = "";
			public string StatusTooltip = "";
			public string StatusCopyText = "";
			public Color StatusColor = Color.white;
			public bool StatusIsError;
			public string Availability = "";
			public string AvailabilityTooltip = "";
			public string Dependencies = "";
			public string DependenciesTooltip = "";

			/// <summary> The number of recorded exceptions and errors that concern this service or client. </summary>
			public int ExceptionCount;

			/// <summary> The number of recorded warnings that concern this service or client. </summary>
			public int WarningCount;

			/// <summary> The full name of the type of a service or client of a build, which has no <see cref="ConcreteType"/> here. </summary>
			public string TypeName = "";
			[MaybeNull] public object Target;

			/// <summary> The object to ping, for nodes that have one up front - GameObject and scene groups. </summary>
			[MaybeNull] public Object PingTarget;

			/// <summary>
			/// The scene the node belongs to, for the ones that can offer to open it: a scene group, and a
			/// service that was read out of a scene file.
			/// </summary>
			public string ScenePath = "";

			/// <summary>
			/// Whether the node has no object of its own, and its script should be located instead.
			/// </summary>
			public bool HasNoObject;

			[MaybeNull] public Component Registerer;
			[MaybeNull] public Type ConcreteType;
			[MaybeNull] public Type DefiningType;
			public readonly List<Node> Children = new();

			[MaybeNull] private Object script;
			private bool scriptResolved;

			/// <summary>
			/// Gets the object that clicking or pinging the node should locate.
			/// </summary>
			/// <remarks>
			/// Locating a script asset is not cheap, and the tree is rebuilt every second, while this is only
			/// ever needed when the user clicks or right-clicks a row - so it is resolved on demand and cached.
			/// </remarks>
			[return: MaybeNull]
			public Object GetPingTarget()
			{
				if(PingTarget)
				{
					return PingTarget;
				}

				if(!HasNoObject)
				{
					return null;
				}

				if(!scriptResolved)
				{
					scriptResolved = true;
					script = FindScript(ConcreteType, DefiningType);
				}

				return script;
			}

			/// <summary>
			/// Finds the script of a service that was read out of a scene file, for which the scene asset -
			/// not the script - is what the node pings.
			/// </summary>
			[return: MaybeNull]
			public Object GetSceneServiceScript()
			{
				if(!scriptResolved)
				{
					scriptResolved = true;
					script = FindScript(ConcreteType, DefiningType);
				}

				return script;
			}

			public void CopyDataFrom(Node other)
			{
				Name = other.Name;
				SortName = other.SortName;
				Tooltip = other.Tooltip;
				Icon = other.Icon;
				IsActive = other.IsActive;
				SortOrder = other.SortOrder;
				Via = other.Via;
				ViaTooltip = other.ViaTooltip;
				Status = other.Status;
				StatusTooltip = other.StatusTooltip;
				StatusCopyText = other.StatusCopyText;
				StatusColor = other.StatusColor;
				StatusIsError = other.StatusIsError;
				Availability = other.Availability;
				Dependencies = other.Dependencies;
				DependenciesTooltip = other.DependenciesTooltip;
				ExceptionCount = other.ExceptionCount;
				WarningCount = other.WarningCount;
				AvailabilityTooltip = other.AvailabilityTooltip;
				Target = other.Target;
				PingTarget = other.PingTarget;
				ScenePath = other.ScenePath;
				Registerer = other.Registerer;

				// The cached script belongs to these two types, so it only survives while they do.
				if(ConcreteType != other.ConcreteType || DefiningType != other.DefiningType || HasNoObject != other.HasNoObject)
				{
					script = null;
					scriptResolved = false;
				}

				HasNoObject = other.HasNoObject;
				ConcreteType = other.ConcreteType;
				DefiningType = other.DefiningType;
			}
		}

		[StructLayout(LayoutKind.Auto)]
		private struct ClientInfo : IEquatable<ClientInfo>
		{
			public readonly IInitializableEditorOnly client;
			public readonly Type[] initParameterTypes;
			public readonly bool[] initArgsAreServices;
			public readonly bool[] initArgsAreAvailable;
			public readonly bool hasInitializer;
			public readonly Object unityObject;
			public readonly IInitializer initializer;
			public readonly NullArgumentGuard nullArgumentGuard;
			private bool? isAsset;
			private readonly Lazy<GUIContent> label;

			public readonly GUIContent Label => label.Value;
			
			public readonly string InitState => ServiceDebuggerDescriptions.GetClientInitStateText(client.InitState);

			public readonly Color InitStateColor => client.InitState switch
			{
				Init.Internal.InitState.Uninitialized => Color.grey,
				Init.Internal.InitState.Initializing => Color.grey,
				Init.Internal.InitState.Initialized => activeStatusColor,
				Init.Internal.InitState.Failed => Color.red,
				_ => Color.white
			};
			public readonly bool InitFailed => client.InitState is Init.Internal.InitState.Failed;

			/// <summary>
			/// The reason why initialization of the client failed, if it has failed; otherwise, an empty string.
			/// </summary>
			/// <remarks>
			/// Both the client and its initializer record the exception that caused initialization to fail into
			/// their NullGuardFailedMessage, so whichever of them has one is used, preferring the client's own.
			/// An initializer that has already removed itself can no longer be asked, but in that case the client
			/// will have been initialized successfully anyway.
			/// </remarks>
			public readonly string InitFailDetails
			{
				get
				{
					if(client.NullGuardFailedMessage is { Length: > 0 } clientMessage)
					{
						return clientMessage;
					}

					if(initializer is IInitializerEditorOnly { NullGuardFailedMessage: { Length: > 0 } initializerMessage })
					{
						return initializerMessage;
					}

					return "";
				}
			}

			public bool IsAsset => isAsset ??= IsPrefabAsset(client);

			public readonly Scene Scene => unityObject is Component component ? component.gameObject.scene : default;

			[MaybeNull]
			public readonly Transform Transform => unityObject is Component component ? component.transform : null;

			public readonly int InitArgumentCount => initParameterTypes?.Length ?? 0;

			public readonly int ServiceArgumentCount
			{
				get
				{
					int count = 0;
					if(initArgsAreServices is not null)
					{
						foreach(var isService in initArgsAreServices)
						{
							if(isService)
							{
								count++;
							}
						}
					}

					return count;
				}
			}

			public readonly bool AllArgumentsAreServices => InitArgumentCount > 0 && ServiceArgumentCount == InitArgumentCount;

			/// <summary>
			/// Finds the Init arguments that are services that the client has access to multiple local instances
			/// of with the same proximity, in which case it is unclear which one it would receive at runtime.
			/// </summary>
			/// <returns>
			/// An array that specifies for each Init argument whether it is such a service,
			/// or <see langword="null"/> if none of them are.
			/// </returns>
			/// <remarks>
			/// Only detected in Edit Mode, because at runtime the problem is reported by a warning being logged.
			/// Clients with an initializer are skipped, because any of their arguments could have been overridden
			/// with an explicit value, and it is better to not warn than to warn falsely.
			/// </remarks>
			[return: MaybeNull]
			public readonly bool[] GetAmbiguousServiceArguments()
			{
				if(Application.isPlaying || hasInitializer || initParameterTypes is null || initArgsAreServices is null || unityObject is not Component component || !component)
				{
					return null;
				}

				bool[] result = null;
				for(int i = 0; i < initParameterTypes.Length && i < initArgsAreServices.Length; i++)
				{
					if(initArgsAreServices[i] && InitializerEditorUtility.TryGetAmbiguousLocalService(component, initParameterTypes[i], out _))
					{
						result ??= new bool[initParameterTypes.Length];
						result[i] = true;
					}
				}

				return result;
			}

			/// <summary>
			/// The label and the tooltip for the Via column, describing how the client receives its Init arguments.
			/// </summary>
			/// <remarks>
			/// The texts come from <see cref="ServiceDebuggerDescriptions"/>, which also builds them for the clients of
			/// a build, so that they are the same for both.
			/// </remarks>
			public readonly (string Label, string Tooltip) Via
				=> ServiceDebuggerDescriptions.GetClientVia(
					hasInitializer,
					initializer is object initializerObject ? TypeUtility.ToString(initializerObject.GetType()) : null,
					InitArgumentCount,
					AllArgumentsAreServices,
					client.InitState,
					NullArgumentGuardDisabled,
					unityObject is not null && InitAttributeUtility.TryGet(unityObject.GetType(), out var initAttribute) && initAttribute.WaitForServices);

			/// <summary>
			/// The client's Init arguments as a comma-separated list, with the ones that can not be provided
			/// to it tinted using the same color the Init section in the Inspector tints them with.
			/// </summary>
			/// <param name="tintGreen">
			/// Whether every dependency should be tinted green, because the client's Status has already reached
			/// Initialized (or, for a service, Active) - at which point every one of them is known to be resolved.
			/// </param>
			public readonly string GetDependencies(bool tintGreen, [AllowNull] bool[] ambiguousArguments = null)
				=> ServiceDebuggerDescriptions.GetClientDependencies(GetInitParameterNames(), initArgsAreAvailable, NullArgumentGuardDisabled, client.InitState, tintGreen, ambiguousArguments);

			public readonly string GetDependenciesTooltip(bool tintGreen, [AllowNull] bool[] ambiguousArguments = null)
				=> ServiceDebuggerDescriptions.GetClientDependenciesTooltip(GetInitParameterNames(), initArgsAreAvailable, NullArgumentGuardDisabled, client.InitState, tintGreen, ambiguousArguments);

			private readonly string[] GetInitParameterNames()
			{
				var types = initParameterTypes ?? Type.EmptyTypes;
				var names = new string[types.Length];
				for(int i = 0; i < names.Length; i++)
				{
					names[i] = TypeUtility.ToString(types[i]);
				}

				return names;
			}

			/// <summary>
			/// Has the user turned the null argument guard off for this client?
			/// </summary>
			/// <remarks>
			/// The same test the Init section in the Inspector uses before it tints anything. The flags come from
			/// <see cref="InitializerGUI.GetNullArgumentGuardFlags"/>, which already resolves the initializer,
			/// <see cref="InitAttribute.NullArgumentGuard"/> and the stored per-script setting in that order.
			/// </remarks>
			private readonly bool NullArgumentGuardDisabled
				=> !nullArgumentGuard.IsEnabled(Application.isPlaying ? NullArgumentGuard.RuntimeException : NullArgumentGuard.EditModeWarning);

			/// <summary>
			/// Determines which of the client's Init arguments can be provided to it, by any means.
			/// </summary>
			/// <remarks>
			/// An initializer assigns every Init argument itself, so when its null argument guard reports no
			/// failures, all of them are available, whether or not any of them are services. Without one, an
			/// argument is only available if a service exists for it that the client is able to access.
			/// </remarks>
			private static bool[] GetInitArgumentsAvailable([AllowNull] Object client, [DisallowNull] Type[] initParameterTypes, bool hasInitializer, [AllowNull] IInitializer initializer)
			{
				var results = new bool[initParameterTypes.Length];

				if(hasInitializer && initializer is IInitializerEditorOnly { ProvidesCustomInitArguments: true } initializerEditorOnly && NullGuardPasses(initializerEditorOnly))
				{
					for(int i = 0; i < results.Length; i++)
					{
						results[i] = true;
					}

					return results;
				}

				for(int i = 0; i < results.Length; i++)
				{
					results[i] = EditorServiceTagUtility.IsService(client, initParameterTypes[i]);
				}

				return results;
			}

			private static bool NullGuardPasses([DisallowNull] IInitializerEditorOnly initializer)
			{
				var failures = new List<NullGuardResult>();

				try
				{
					initializer.EvaluateNullGuard(failures);
				}
				catch(Exception)
				{
					return false;
				}

				return failures.Count is 0;
			}

			public ClientInfo(IInitializableEditorOnly client) : this()
			{
				this.client = client;
				hasInitializer = client.HasInitializer;
				initializer = client.Initializer;
				TryGetUnityObject(client, false, out unityObject);
				nullArgumentGuard = InitializerUtility.requestNullArgumentGuardFlags(unityObject);
				initParameterTypes = InitializerEditorUtility.GetInitParameterTypes(unityObject);
				initArgsAreServices = new bool[initParameterTypes.Length];
				for(int i = 0; i < initParameterTypes.Length; i++)
				{
					initArgsAreServices[i] = ServiceUtility.IsServiceDefiningType(initParameterTypes[i]);
				}

				initArgsAreAvailable = GetInitArgumentsAvailable(unityObject, initParameterTypes, hasInitializer, initializer);

				Object obj = unityObject;
				label = new(()=> new(TypeUtility.ToString(client.GetType()), (obj ? EditorGUIUtility.ObjectContent(obj, obj.GetType()) : EditorGUIUtility.ObjectContent(null, typeof(MonoScript))).image));
			}

			public bool Equals(ClientInfo other) => ReferenceEquals(client, other.client);
			public override bool Equals(object obj) => obj is ClientInfo clientInfo && Equals(clientInfo);
			public override int GetHashCode() => client.GetHashCode();
		}
	}
	
	/// <summary>
	/// Finds the local services that <see cref="ServiceTag"/> and <see cref="Services"/> components define in
	/// scenes that are not loaded, by reading the serialized data in the scene and prefab asset files.
	/// <para>
	/// A scene that is not loaded has loaded nothing, so none of its registerers exist as objects and none of them
	/// appear in the live registries that the Service Debugger window lists. Reading the serialized data is what
	/// makes them visible, and it does so without loading a single scene: the files are parsed on a background
	/// thread, and only the handful of type lookups that the results need are done on the main thread afterwards.
	/// </para>
	/// <para>
	/// Scenes that are loaded are deliberately not read here. Their registerers are loaded objects that
	/// <see cref="ServiceTag.GetAllEditorOnly"/> and <see cref="Services.GetAllEditorOnly"/> hand out - including
	/// the ones on inactive GameObjects, which add themselves from OnValidate rather than from OnEnable - so the
	/// window lists those from the objects themselves. That is what a file can not offer: the objects reflect
	/// edits that have not been saved yet, and the file does not.
	/// </para>
	/// <para>
	/// A scene that is open in the Hierarchy but unloaded holds no objects either, so it is read from its file
	/// just like one that is not open at all.
	/// </para>
	/// </summary>
	internal static class SceneServiceScanner
	{
		/// <summary> A scene deeper than this in a chain of nested prefabs is not followed. </summary>
		private const int maxPrefabDepth = 8;

		/// <summary> Raised whenever <see cref="Result"/> changes, so that the window can repaint. </summary>
		internal static event Action Changed;

		/// <summary> The result of the last completed scan, or <see langword="null"/> if none has completed yet. </summary>
		[MaybeNull] internal static SceneServiceScanResult Result { get; private set; }

		internal static bool IsScanning { get; private set; }

		/// <summary>
		/// The scenes that were open but not loaded when the last scan ran, in the order the Hierarchy had them.
		/// </summary>
		/// <remarks>
		/// An unloaded scene is read from its file while a loaded one is not, and loading or unloading a scene
		/// does not reliably raise <see cref="EditorSceneManager.sceneOpened"/> or
		/// <see cref="EditorSceneManager.sceneClosed"/> - so what the last scan covered is compared against what
		/// would be covered now, rather than waiting for an event that may never come.
		/// </remarks>
		private static string[] scannedUnloadedOpenScenePaths = Array.Empty<string>();

		private static bool resultIsStale = true;
		private static bool resultIncludedScenesThatAreNotOpen;
		private static bool rescanRequested;
		private static bool rescanRequestedIncludesScenesThatAreNotOpen;

		static SceneServiceScanner()
		{
			EditorBuildSettings.sceneListChanged -= Invalidate;
			EditorBuildSettings.sceneListChanged += Invalidate;
			EditorSceneManager.sceneOpened -= OnSceneOpened;
			EditorSceneManager.sceneOpened += OnSceneOpened;
			EditorSceneManager.sceneClosed -= OnSceneClosed;
			EditorSceneManager.sceneClosed += OnSceneClosed;
			EditorSceneManager.sceneSaved -= OnSceneSaved;
			EditorSceneManager.sceneSaved += OnSceneSaved;
		}

		private static void OnSceneOpened(Scene scene, OpenSceneMode mode) => Invalidate();
		private static void OnSceneClosed(Scene scene) => Invalidate();
		private static void OnSceneSaved(Scene scene) => Invalidate();

		/// <summary>
		/// Marks the cached result as out of date, so that the next <see cref="RequestScan"/> starts a new scan.
		/// </summary>
		internal static void Invalidate()
		{
			resultIsStale = true;
			Changed?.Invoke();
		}

		/// <summary>
		/// Starts a scan, unless the cached result is still up to date, or one is already running.
		/// </summary>
		/// <param name="includeScenesThatAreNotOpen">
		/// Whether the scenes in Build Settings that are not open should be scanned. Scenes that are open but
		/// not loaded are read whatever this is: they are open, so they are in scope even while only the open
		/// scenes are being listed, and nothing in them is loaded, so their files are the only record of what
		/// they hold.
		/// </param>
		internal static void RequestScan(bool includeScenesThatAreNotOpen)
		{
			if(IsScanning)
			{
				// Let the scan that is running finish, and start another one after it if what it covers is not
				// what is being asked for now.
				rescanRequested = true;
				rescanRequestedIncludesScenesThatAreNotOpen = includeScenesThatAreNotOpen;
				return;
			}

			if(!resultIsStale && Result is not null && resultIncludedScenesThatAreNotOpen == includeScenesThatAreNotOpen && !UnloadedOpenScenesChangedSinceLastScan())
			{
				return;
			}

			_ = ScanAsync(includeScenesThatAreNotOpen);
		}

		private static async Task ScanAsync(bool includeScenesThatAreNotOpen)
		{
			IsScanning = true;
			resultIsStale = false;
			resultIncludedScenesThatAreNotOpen = includeScenesThatAreNotOpen;

			// So that whoever is listening can say that a scan is under way, rather than leave the window
			// looking like the scenes hold no services at all until the first one finishes.
			Changed?.Invoke();

			SceneServiceScanResult result;

			try
			{
				// Everything that needs the AssetDatabase is gathered up front, because it can only be used on
				// the main thread; what the background pass gets is plain file paths and GUIDs.
				var unloadedOpenScenePaths = GetUnloadedOpenScenePaths();
				scannedUnloadedOpenScenePaths = unloadedOpenScenePaths.ToArray();
				var targets = GetScanTargets(GetScenePathsToScan(includeScenesThatAreNotOpen, unloadedOpenScenePaths), GetOpenScenePaths(), GetLoadedScenePaths());
				var serviceTagScriptGuid = GetScriptGuid(typeof(ServiceTag));
				var servicesScriptGuid = GetScriptGuid(typeof(Services));
				var serviceWrapperScriptGuid = GetScriptGuid(typeof(ServiceWrapper));

				result = await Task.Run(() => Scan(targets, serviceTagScriptGuid, servicesScriptGuid, serviceWrapperScriptGuid));

				ResolveTypes(result);
			}
			catch(Exception exception)
			{
				Debug.LogWarning($"Scanning scenes for local services failed.\n{exception}");
				result = new();
			}
			finally
			{
				IsScanning = false;
			}

			Result = result;
			Changed?.Invoke();

			if(rescanRequested)
			{
				rescanRequested = false;
				var rescanIncludesScenesThatAreNotOpen = rescanRequestedIncludesScenesThatAreNotOpen;
				if(rescanIncludesScenesThatAreNotOpen != includeScenesThatAreNotOpen)
				{
					resultIsStale = true;
				}

				RequestScan(rescanIncludesScenesThatAreNotOpen);
			}
		}

		#region Main thread

		private sealed class ScanTarget
		{
			public string ScenePath = "";
			public string SceneName = "";
			public bool SceneIsOpen;
			public bool SceneIsLoaded;
			public string AbsoluteScenePath = "";

			/// <summary> Absolute paths of the prefab assets that the scene uses, by their GUID. </summary>
			public readonly Dictionary<string, string> AbsolutePrefabPathsByGuid = new();

			/// <summary> Asset paths of the same prefabs, for reporting where a service was found. </summary>
			public readonly Dictionary<string, string> AssetPrefabPathsByGuid = new();
		}

		/// <summary>
		/// Scans exactly the given scenes on the calling thread, and returns the result without caching it or
		/// raising <see cref="Changed"/>.
		/// </summary>
		/// <remarks>
		/// This exists so that the scanner can be tested against fixture scenes without those having to be open
		/// or listed in Build Settings; the window itself always goes through <see cref="RequestScan"/>.
		/// </remarks>
		internal static SceneServiceScanResult ScanScenesEditorOnly([DisallowNull] IReadOnlyList<string> scenePaths)
		{
			var result = Scan(GetScanTargets(scenePaths, GetOpenScenePaths(), GetLoadedScenePaths()), GetScriptGuid(typeof(ServiceTag)), GetScriptGuid(typeof(Services)), GetScriptGuid(typeof(ServiceWrapper)));
			ResolveTypes(result);
			return result;
		}

		/// <summary>
		/// Gets the paths of the scenes that are in the Hierarchy, loaded or not.
		/// </summary>
		private static HashSet<string> GetOpenScenePaths()
		{
			var results = new HashSet<string>(StringComparer.Ordinal);

			for(int i = 0, sceneCount = SceneManager.sceneCount; i < sceneCount; i++)
			{
				if(SceneManager.GetSceneAt(i).path is { Length: > 0 } openScenePath)
				{
					results.Add(openScenePath);
				}
			}

			return results;
		}

		/// <summary>
		/// Gets the paths of the scenes whose contents have been loaded.
		/// </summary>
		/// <remarks>
		/// These are the scenes whose services the window lists from their loaded objects; everything else is
		/// read from a file, whether or not the scene is in the Hierarchy.
		/// </remarks>
		private static HashSet<string> GetLoadedScenePaths()
		{
			var results = new HashSet<string>(StringComparer.Ordinal);

			for(int i = 0, sceneCount = SceneManager.sceneCount; i < sceneCount; i++)
			{
				var scene = SceneManager.GetSceneAt(i);
				if(scene.isLoaded && scene.path is { Length: > 0 } loadedScenePath)
				{
					results.Add(loadedScenePath);
				}
			}

			return results;
		}

		/// <summary>
		/// Gets the paths of the scenes that are in the Hierarchy but have not been loaded, in the order that
		/// the Hierarchy has them.
		/// </summary>
		private static List<string> GetUnloadedOpenScenePaths()
		{
			var results = new List<string>();

			for(int i = 0, sceneCount = SceneManager.sceneCount; i < sceneCount; i++)
			{
				var scene = SceneManager.GetSceneAt(i);
				if(!scene.isLoaded && scene.path is { Length: > 0 } unloadedScenePath)
				{
					results.Add(unloadedScenePath);
				}
			}

			return results;
		}

		/// <summary>
		/// Gets whether a scene has been loaded or unloaded since the last scan ran, which changes what there
		/// is to read from the scene files.
		/// </summary>
		private static bool UnloadedOpenScenesChangedSinceLastScan()
		{
			var index = 0;

			for(int i = 0, sceneCount = SceneManager.sceneCount; i < sceneCount; i++)
			{
				var scene = SceneManager.GetSceneAt(i);
				if(scene.isLoaded || scene.path is not { Length: > 0 } unloadedScenePath)
				{
					continue;
				}

				if(index >= scannedUnloadedOpenScenePaths.Length
				|| !string.Equals(scannedUnloadedOpenScenePaths[index], unloadedScenePath, StringComparison.Ordinal))
				{
					return true;
				}

				index++;
			}

			return index != scannedUnloadedOpenScenePaths.Length;
		}

		/// <summary>
		/// Gets the paths of the scenes to read.
		/// </summary>
		/// <remarks>
		/// The scenes that are open but not loaded are always among them: they are open, so they are in scope
		/// even while only the open scenes are being listed, and none of their objects exist, so their files are
		/// the only record of the services they hold.
		/// </remarks>
		private static List<string> GetScenePathsToScan(bool includeScenesThatAreNotOpen, [DisallowNull] List<string> unloadedOpenScenePaths)
		{
			var results = new List<string>(unloadedOpenScenePaths);

			if(!includeScenesThatAreNotOpen)
			{
				return results;
			}

			// The scenes that are open but not loaded are in the list already, and they are open, so nothing is
			// added twice here.
			var openScenePaths = GetOpenScenePaths();
			foreach(var sceneInBuild in EditorBuildSettings.scenes)
			{
				if(sceneInBuild.path is { Length: > 0 } sceneInBuildPath && !openScenePaths.Contains(sceneInBuildPath))
				{
					results.Add(sceneInBuildPath);
				}
			}

			return results;
		}

		private static List<ScanTarget> GetScanTargets([DisallowNull] IReadOnlyList<string> scenePaths, [DisallowNull] HashSet<string> openScenePaths, [DisallowNull] HashSet<string> loadedScenePaths)
		{
			var targets = new List<ScanTarget>();
			var serviceTagScriptPath = GetScriptPath(typeof(ServiceTag));
			var servicesScriptPath = GetScriptPath(typeof(Services));
			if(serviceTagScriptPath.Length is 0 && servicesScriptPath.Length is 0)
			{
				return targets;
			}

			var projectPath = Directory.GetParent(Application.dataPath)?.FullName ?? "";

			foreach(var scenePath in scenePaths)
			{
				// Unity keeps a dependency index, so this is a much cheaper way to rule a scene out than opening
				// its file: a scene that does not depend on either script can contain no local services at all,
				// not in the scene itself and not in any prefab that it uses.
				var dependencies = AssetDatabase.GetDependencies(scenePath, recursive: true);
				if(!Contains(dependencies, serviceTagScriptPath) && !Contains(dependencies, servicesScriptPath))
				{
					continue;
				}

				var target = new ScanTarget
				{
					ScenePath = scenePath,
					SceneName = Path.GetFileNameWithoutExtension(scenePath),
					SceneIsOpen = openScenePaths.Contains(scenePath),
					SceneIsLoaded = loadedScenePaths.Contains(scenePath),
					AbsoluteScenePath = Path.Combine(projectPath, scenePath)
				};

				foreach(var dependency in dependencies)
				{
					if(!dependency.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					if(AssetDatabase.AssetPathToGUID(dependency) is { Length: > 0 } prefabGuid)
					{
						target.AbsolutePrefabPathsByGuid[prefabGuid] = Path.Combine(projectPath, dependency);
						target.AssetPrefabPathsByGuid[prefabGuid] = dependency;
					}
				}

				targets.Add(target);
			}

			return targets;

			static bool Contains(string[] paths, string path) => path.Length > 0 && Array.IndexOf(paths, path) is not -1;
		}

		private static string GetScriptPath(Type type) => Find.Script(type, out var script) ? AssetDatabase.GetAssetPath(script) : "";
		private static string GetScriptGuid(Type type) => GetScriptPath(type) is { Length: > 0 } path ? AssetDatabase.AssetPathToGUID(path) : "";

		/// <summary>
		/// Turns the type names and script GUIDs that the background pass collected into types.
		/// </summary>
		private static void ResolveTypes(SceneServiceScanResult result)
		{
			var typesByScriptGuid = new Dictionary<string, Type>(StringComparer.Ordinal);

			foreach(var service in result.Services)
			{
				// A serialized type name is resolved the same way that _Type resolves it when a scene is
				// loaded, script GUID fallback included, so that a type that has been moved between namespaces
				// or assemblies is still found.
				service.DefiningType = service.DefiningTypeNameAndAssembly is { Length: > 0 } definingTypeName
					? Type.GetType(definingTypeName, throwOnError: false) ?? GetTypeFromScriptGuid(service.DefiningTypeScriptGuid)
					: null;

				// The type of a service held by a ServiceWrapper is resolved the same way, because the plain old
				// class object inside the wrapper can have been authored in a file that is not named after it,
				// leaving it with no script of its own to be found by GUID.
				service.ServiceType = service.ServiceTypeNameAndAssembly is { Length: > 0 } serviceTypeName
					? Type.GetType(serviceTypeName, throwOnError: false) ?? GetTypeFromScriptGuid(service.ServiceScriptGuid)
					: GetTypeFromScriptGuid(service.ServiceScriptGuid);
			}

			Type GetTypeFromScriptGuid(string scriptGuid)
			{
				if(scriptGuid.Length is 0)
				{
					return null;
				}

				if(!typesByScriptGuid.TryGetValue(scriptGuid, out var type))
				{
					type = AssetDatabase.GUIDToAssetPath(scriptGuid) is { Length: > 0 } scriptPath
						&& AssetDatabase.LoadAssetAtPath<MonoScript>(scriptPath) is { } script
						? script.GetClass()
						: null;

					typesByScriptGuid[scriptGuid] = type;
				}

				return type;
			}
		}

		#endregion

		#region Background thread

		// Everything below reads the serialized data, and runs on a background thread - so nothing in it may
		// touch the AssetDatabase, or any other part of the Editor API.

		private const int gameObjectClassId = 1;
		private const int transformClassId = 4;
		private const int monoBehaviourClassId = 114;
		private const int prefabInstanceClassId = 1001;
		private const int rectTransformClassId = 224;

		private const string yamlHeader = "%YAML";
		private const string documentPrefix = "--- !u!";
		private const string strippedSuffix = "stripped";

		/// <summary> A serialized array size beyond this is taken as corrupt data rather than acted on. </summary>
		private const int maxServicesPerComponent = 10000;

		private sealed class ScanContext
		{
			public ScanTarget Target;
			public string ServiceTagScriptGuid = "";
			public string ServicesScriptGuid = "";
			public string ServiceWrapperScriptGuid = "";
			public SceneServiceScanResult Result;
		}

		private static SceneServiceScanResult Scan(List<ScanTarget> targets, string serviceTagScriptGuid, string servicesScriptGuid, string serviceWrapperScriptGuid)
		{
			var result = new SceneServiceScanResult();

			foreach(var target in targets)
			{
				var context = new ScanContext
				{
					Target = target,
					ServiceTagScriptGuid = serviceTagScriptGuid,
					ServicesScriptGuid = servicesScriptGuid,
					ServiceWrapperScriptGuid = serviceWrapperScriptGuid,
					Result = result
				};

				try
				{
					ScanScene(context);
				}
				catch(Exception)
				{
					// One unreadable file must not take the rest of the scan down with it; the window reports
					// the scenes that could not be read, so that a missing service can be explained.
					result.UnreadableScenePaths.Add(target.ScenePath);
				}
			}

			return result;
		}

		private static void ScanScene(ScanContext context)
		{
			if(!TryReadFile(context.Target.AbsoluteScenePath, out var text) || !IsWorthParsing(context, text))
			{
				if(!IsTextSerialized(context.Target.AbsoluteScenePath, out var readable) || !readable)
				{
					context.Result.UnreadableScenePaths.Add(context.Target.ScenePath);
				}

				return;
			}

			var file = YamlFile.Parse(text);
			ScanFile(context, file, containingFile: null, Array.Empty<string>(), prefabAssetPath: "", overrides: null, depth: 0, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
		}

		/// <summary>
		/// Rules out a file that can contain no local services, so that its documents never need to be parsed.
		/// </summary>
		private static bool IsWorthParsing(ScanContext context, string text)
			=> text.StartsWith(yamlHeader, StringComparison.Ordinal)
			&& (Contains(text, context.ServiceTagScriptGuid)
				|| Contains(text, context.ServicesScriptGuid)
				|| text.IndexOf("m_SourcePrefab", StringComparison.Ordinal) is not -1);

		private static bool Contains(string text, string value)
			=> value.Length > 0 && text.IndexOf(value, StringComparison.Ordinal) is not -1;

		/// <summary>
		/// Tells a file that was serialized in binary form - which this can not read - apart from one that
		/// simply contains no services.
		/// </summary>
		private static bool IsTextSerialized(string absolutePath, out bool readable)
		{
			try
			{
				using var reader = new StreamReader(absolutePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
				var buffer = new char[yamlHeader.Length];
				readable = true;
				return reader.Read(buffer, 0, buffer.Length) == buffer.Length && new string(buffer) == yamlHeader;
			}
			catch(Exception)
			{
				readable = false;
				return false;
			}
		}

		private static bool TryReadFile(string absolutePath, out string text)
		{
			try
			{
				text = File.ReadAllText(absolutePath);
				return true;
			}
			catch(Exception)
			{
				text = "";
				return false;
			}
		}

		/// <summary>
		/// Adds a service for every <see cref="ServiceTag"/> and every entry in every <see cref="Services"/>
		/// component in the file, and descends into the prefabs that the file uses.
		/// </summary>
		/// <param name="containingFile">
		/// The scene that uses the prefab being read, when <paramref name="file"/> is a prefab; a reference that
		/// a prefab instance overrides points into that file rather than into the prefab.
		/// </param>
		private static void ScanFile(ScanContext context, YamlFile file, [AllowNull] YamlFile containingFile, IReadOnlyList<string> pathPrefix, string prefabAssetPath, [AllowNull] PrefabInstanceOverrides overrides, int depth, HashSet<string> prefabPathsInProgress)
		{
			foreach(var document in file.Documents)
			{
				if(document.IsStripped)
				{
					continue;
				}

				if(document.ClassId is monoBehaviourClassId)
				{
					if(!TryGetReference(document.Body, "m_Script", 2, out _, out var scriptGuid))
					{
						continue;
					}

					var isServiceTag = string.Equals(scriptGuid, context.ServiceTagScriptGuid, StringComparison.Ordinal);
					if(isServiceTag || string.Equals(scriptGuid, context.ServicesScriptGuid, StringComparison.Ordinal))
					{
						AddServices(context, file, containingFile, document, isServiceTag, pathPrefix, prefabAssetPath, overrides);
					}
				}
				else if(document.ClassId is prefabInstanceClassId && depth < maxPrefabDepth)
				{
					ScanPrefabInstance(context, file, document, pathPrefix, overrides, depth, prefabPathsInProgress);
				}
			}
		}

		private static void AddServices(ScanContext context, YamlFile file, [AllowNull] YamlFile containingFile, YamlDocument document, bool isServiceTag, IReadOnlyList<string> pathPrefix, string prefabAssetPath, [AllowNull] PrefabInstanceOverrides overrides)
		{
			if(!TryGetReference(document.Body, "m_GameObject", 2, out var gameObjectFileId, out _))
			{
				return;
			}

			var gameObjectPath = GetGameObjectPath(file, gameObjectFileId, pathPrefix, overrides, out var gameObjectIsActive);
			var registererIsEnabled = GetBoolean(document.Body, document.FileId, "m_Enabled", overrides, defaultValue: true);
			var toClients = (Clients)GetInt32(document.Body, document.FileId, "toClients", overrides, (int)Clients.Everywhere);

			foreach(var entry in isServiceTag ? GetServiceTagEntries(document, overrides) : GetServicesEntries(document, overrides))
			{
				// The component that was assigned as the service usually sits on the same GameObject as the
				// registerer, but it can be any component in the same file - or, when a prefab instance is what
				// assigned it, one in the scene that uses the prefab.
				var serviceFile = entry.ServiceIsInContainingFile ? containingFile : file;
				var servicePathPrefix = entry.ServiceIsInContainingFile ? Array.Empty<string>() : pathPrefix;
				var serviceOverrides = entry.ServiceIsInContainingFile ? null : overrides;
				var serviceGameObjectPath = gameObjectPath;
				var serviceIsActive = true;

				if(entry.ServiceGuid.Length is 0
				&& entry.ServiceFileId is not 0
				&& serviceFile is not null
				&& serviceFile.TryGetDocument(entry.ServiceFileId, out var serviceDocument)
				&& TryGetReference(serviceDocument.Body, "m_GameObject", 2, out var serviceGameObjectFileId, out _)
				&& serviceGameObjectFileId is not 0)
				{
					if(!entry.ServiceIsInContainingFile && serviceGameObjectFileId == gameObjectFileId)
					{
						serviceIsActive = gameObjectIsActive;
					}
					else
					{
						serviceGameObjectPath = GetGameObjectPath(serviceFile, serviceGameObjectFileId, servicePathPrefix, serviceOverrides, out serviceIsActive);
					}

					// A component that serializes no enabled flag at all is one that can not be disabled.
					serviceIsActive &= GetBoolean(serviceDocument.Body, entry.ServiceFileId, "m_Enabled", serviceOverrides, defaultValue: true);
				}

				var (serviceScriptGuid, serviceTypeNameAndAssembly) = GetServiceType(context, serviceFile, entry, serviceOverrides);

				context.Result.Services.Add(new()
				{
					ScenePath = context.Target.ScenePath,
					SceneName = context.Target.SceneName,
					SceneIsOpen = context.Target.SceneIsOpen,
					SceneIsLoaded = context.Target.SceneIsLoaded,
					GameObjectPath = gameObjectPath,
					ServiceGameObjectPath = serviceGameObjectPath,
					GameObjectIsActive = gameObjectIsActive,
					RegistererIsEnabled = registererIsEnabled,
					ServiceIsActive = serviceIsActive,
					RegistererKind = isServiceTag ? LocalServiceRegistererKind.ServiceTag : LocalServiceRegistererKind.ServicesComponent,
					ToClients = toClients,
					DefiningTypeNameAndAssembly = entry.DefiningTypeName,
					DefiningTypeScriptGuid = entry.DefiningTypeScriptGuid,
					ServiceScriptGuid = serviceScriptGuid,
					ServiceTypeNameAndAssembly = serviceTypeNameAndAssembly,
					ServiceReferenceIsMissing = entry.ServiceFileId is 0,
					PrefabAssetPath = prefabAssetPath
				});
			}
		}

		/// <summary>
		/// One service as a registerer serializes it, with whatever a prefab instance changed about it applied.
		/// </summary>
		private sealed class ServiceEntry
		{
			public long ServiceFileId;
			public string ServiceGuid = "";

			/// <summary> Whether the service reference points into the scene that uses the prefab, rather than into the prefab. </summary>
			public bool ServiceIsInContainingFile;

			public string DefiningTypeName = "";
			public string DefiningTypeScriptGuid = "";
		}

		private static List<ServiceEntry> GetServiceTagEntries(YamlDocument document, [AllowNull] PrefabInstanceOverrides overrides)
		{
			var entry = new ServiceEntry();
			TryGetReference(document.Body, "service", 2, out entry.ServiceFileId, out entry.ServiceGuid);
			(entry.DefiningTypeName, entry.DefiningTypeScriptGuid) = GetDefiningType(document.Body, 0, document.Body.Length, 2);
			ApplyOverrides(overrides, document.FileId, "", entry);
			return new() { entry };
		}

		private static List<ServiceEntry> GetServicesEntries(YamlDocument document, [AllowNull] PrefabInstanceOverrides overrides)
		{
			var entries = new List<ServiceEntry>();

			if(TryFindBlock(document.Body, 0, document.Body.Length, "providesServices", 2, out var blockStart, out var blockEnd))
			{
				foreach(var (itemStart, itemEnd) in GetListItems(document.Body, blockStart, blockEnd, 2))
				{
					var entry = new ServiceEntry();
					TryGetReference(document.Body, itemStart, itemEnd, "service", 4, out entry.ServiceFileId, out entry.ServiceGuid);
					(entry.DefiningTypeName, entry.DefiningTypeScriptGuid) = GetDefiningType(document.Body, itemStart, itemEnd, 4);
					entries.Add(entry);
				}
			}

			// A prefab instance can add entries to the list that the prefab itself serializes, or drop some of
			// them; the ones it adds exist only as modifications, so the list has to be resized to match first.
			if(overrides is not null
			&& overrides.TryGetValue(document.FileId, "providesServices.Array.size", out var sizeText)
			&& int.TryParse(sizeText, out var size)
			&& size >= 0
			&& size < maxServicesPerComponent)
			{
				while(entries.Count > size)
				{
					entries.RemoveAt(entries.Count - 1);
				}

				while(entries.Count < size)
				{
					entries.Add(new());
				}
			}

			for(int i = 0; i < entries.Count; i++)
			{
				ApplyOverrides(overrides, document.FileId, "providesServices.Array.data[" + i + "].", entries[i]);
			}

			return entries;
		}

		private static void ApplyOverrides([AllowNull] PrefabInstanceOverrides overrides, long targetFileId, string propertyPathPrefix, ServiceEntry entry)
		{
			if(overrides is null)
			{
				return;
			}

			if(overrides.TryGetObjectReference(targetFileId, propertyPathPrefix + "service", out var serviceFileId))
			{
				entry.ServiceFileId = serviceFileId;
				entry.ServiceGuid = "";
				entry.ServiceIsInContainingFile = true;
			}

			if(overrides.TryGetValue(targetFileId, propertyPathPrefix + "definingType.TypeNameAndAssembly", out var definingTypeName))
			{
				entry.DefiningTypeName = definingTypeName;
			}

			if(overrides.TryGetValue(targetFileId, propertyPathPrefix + "definingType.scriptAssetGuid", out var definingTypeScriptGuid))
			{
				entry.DefiningTypeScriptGuid = definingTypeScriptGuid;
			}
		}

		/// <summary>
		/// Gets what identifies the type of the service: the GUID of the script that defines the component that
		/// was assigned as the service, plus the serialized type name when that component only holds the service.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A ServiceWrapper is the component that a <see cref="Services"/> component adds to hold a service which
		/// is a plain old class object. It is hidden in the Inspector because it is an implementation detail, so
		/// naming the service after it would only be confusing; what the service is, is the object inside it, and
		/// that is what gets reported. Wrappers that the user wrote are left alone - those are components they
		/// chose and can see.
		/// </para>
		/// <para>
		/// A reference that points into an asset that is not being read - a component in another prefab, say -
		/// is left unresolved; what the service is registered as is known from its defining type either way.
		/// </para>
		/// </remarks>
		private static (string ScriptGuid, string TypeNameAndAssembly) GetServiceType(ScanContext context, [AllowNull] YamlFile file, ServiceEntry entry, [AllowNull] PrefabInstanceOverrides overrides)
		{
			if(entry.ServiceFileId is 0
			|| entry.ServiceGuid.Length is not 0
			|| file is null
			|| !file.TryGetDocument(entry.ServiceFileId, out var serviceDocument)
			|| serviceDocument.ClassId is not monoBehaviourClassId
			|| !TryGetReference(serviceDocument.Body, "m_Script", 2, out _, out var scriptGuid))
			{
				return ("", "");
			}

			if(!string.Equals(scriptGuid, context.ServiceWrapperScriptGuid, StringComparison.Ordinal))
			{
				return (scriptGuid, "");
			}

			var (wrappedTypeName, wrappedTypeScriptGuid) = GetSerializedType(serviceDocument.Body, 0, serviceDocument.Body.Length, "wrappedObjectType", 2);

			if(overrides is not null)
			{
				if(overrides.TryGetValue(entry.ServiceFileId, "wrappedObjectType.TypeNameAndAssembly", out var overriddenTypeName))
				{
					wrappedTypeName = overriddenTypeName;
				}

				if(overrides.TryGetValue(entry.ServiceFileId, "wrappedObjectType.scriptAssetGuid", out var overriddenScriptGuid))
				{
					wrappedTypeScriptGuid = overriddenScriptGuid;
				}
			}

			// A wrapper that says nothing about what it holds - one whose type was never assigned, or one left
			// behind by a class that no longer exists - is all there is to go by, so it is what gets reported.
			return wrappedTypeName.Length is 0 && wrappedTypeScriptGuid.Length is 0
				? (scriptGuid, "")
				: (wrappedTypeScriptGuid, wrappedTypeName);
		}

		private static (string NameAndAssembly, string ScriptGuid) GetDefiningType(string body, int start, int end, int indent)
			=> GetSerializedType(body, start, end, "definingType", indent);

		/// <summary>
		/// Reads a serialized Sisus.Init.Serialization._Type: the name it was serialized under, and the GUID of
		/// the script that defines it, which is what finds the type again after it has been renamed or moved.
		/// </summary>
		private static (string NameAndAssembly, string ScriptGuid) GetSerializedType(string body, int start, int end, string key, int indent)
		{
			if(!TryFindBlock(body, start, end, key, indent, out var blockStart, out var blockEnd))
			{
				return ("", "");
			}

			TryFindValue(body, blockStart, blockEnd, "TypeNameAndAssembly", indent + 2, out var nameAndAssembly);
			TryFindValue(body, blockStart, blockEnd, "scriptAssetGuid", indent + 2, out var scriptGuid);
			return (Unquote(nameAndAssembly), scriptGuid);
		}

		private static void ScanPrefabInstance(ScanContext context, YamlFile file, YamlDocument document, IReadOnlyList<string> pathPrefix, [AllowNull] PrefabInstanceOverrides containingOverrides, int depth, HashSet<string> prefabPathsInProgress)
		{
			if(!TryGetReference(document.Body, "m_SourcePrefab", 2, out _, out var prefabGuid)
			|| prefabGuid.Length is 0
			|| !context.Target.AbsolutePrefabPathsByGuid.TryGetValue(prefabGuid, out var absolutePrefabPath)
			|| !prefabPathsInProgress.Add(absolutePrefabPath))
			{
				return;
			}

			try
			{
				if(!TryReadFile(absolutePrefabPath, out var prefabText) || !IsWorthParsing(context, prefabText))
				{
					return;
				}

				var prefabFile = YamlFile.Parse(prefabText);
				var overrides = PrefabInstanceOverrides.Parse(document.Body, prefabGuid);
				var parentPath = GetPrefabInstanceParentPath(file, document, pathPrefix, containingOverrides);
				context.Target.AssetPrefabPathsByGuid.TryGetValue(prefabGuid, out var assetPrefabPath);
				ScanFile(context, prefabFile, file, parentPath, assetPrefabPath ?? "", overrides, depth + 1, prefabPathsInProgress);
			}
			finally
			{
				// Removed rather than kept, so that the same prefab used twice in one scene is reported twice;
				// only a prefab that contains itself needs to be cut off.
				prefabPathsInProgress.Remove(absolutePrefabPath);
			}
		}

		/// <summary>
		/// Gets the path of the GameObject that a prefab instance was parented to, which is where the objects
		/// inside the prefab appear in the containing hierarchy.
		/// </summary>
		/// <param name="containingOverrides">
		/// What the file's own user changed about it, which has to be applied here as well: when a prefab that
		/// contains a nested prefab is itself instanced and renamed, the nested prefab's contents belong under
		/// the name the instance was given, not under the one the prefab has.
		/// </param>
		private static string[] GetPrefabInstanceParentPath(YamlFile file, YamlDocument document, IReadOnlyList<string> pathPrefix, [AllowNull] PrefabInstanceOverrides containingOverrides)
		{
			if(!TryFindBlock(document.Body, 0, document.Body.Length, "m_Modification", 2, out var blockStart, out var blockEnd)
			|| !TryGetReference(document.Body, blockStart, blockEnd, "m_TransformParent", 4, out var parentTransformFileId, out _)
			|| parentTransformFileId is 0
			|| !TryGetGameObjectOfTransform(file, parentTransformFileId, out var parentGameObjectFileId))
			{
				return ToArray(pathPrefix);
			}

			return GetGameObjectPath(file, parentGameObjectFileId, pathPrefix, containingOverrides, out _);
		}

		/// <summary>
		/// Gets the names of the GameObjects from the root of the hierarchy down to the given one, and whether
		/// every one of them is active - which is what decides whether a registerer on it ever gets to run.
		/// </summary>
		private static string[] GetGameObjectPath(YamlFile file, long gameObjectFileId, IReadOnlyList<string> pathPrefix, [AllowNull] PrefabInstanceOverrides overrides, out bool activeInHierarchy)
		{
			var names = new List<string>();
			var visited = new HashSet<long>();
			activeInHierarchy = true;

			for(var currentFileId = gameObjectFileId; currentFileId is not 0 && visited.Add(currentFileId);)
			{
				if(!file.TryGetDocument(currentFileId, out var gameObjectDocument) || gameObjectDocument.ClassId is not gameObjectClassId)
				{
					break;
				}

				names.Add(GetGameObjectName(gameObjectDocument, currentFileId, overrides));
				activeInHierarchy &= GetBoolean(gameObjectDocument.Body, currentFileId, "m_IsActive", overrides, defaultValue: true);

				if(!file.TryGetTransformOfGameObject(currentFileId, out var transformFileId)
				|| !file.TryGetDocument(transformFileId, out var transformDocument)
				|| !TryGetReference(transformDocument.Body, "m_Father", 2, out var parentTransformFileId, out _)
				|| parentTransformFileId is 0
				|| !TryGetGameObjectOfTransform(file, parentTransformFileId, out currentFileId))
				{
					break;
				}
			}

			names.Reverse();

			var result = new string[pathPrefix.Count + names.Count];
			for(int i = 0; i < pathPrefix.Count; i++)
			{
				result[i] = pathPrefix[i];
			}

			names.CopyTo(result, pathPrefix.Count);
			return result;
		}

		private static bool TryGetGameObjectOfTransform(YamlFile file, long transformFileId, out long gameObjectFileId)
		{
			if(file.TryGetDocument(transformFileId, out var transformDocument)
			&& TryGetReference(transformDocument.Body, "m_GameObject", 2, out gameObjectFileId, out _))
			{
				return gameObjectFileId is not 0;
			}

			gameObjectFileId = 0;
			return false;
		}

		private static string GetGameObjectName(YamlDocument document, long fileId, [AllowNull] PrefabInstanceOverrides overrides)
		{
			if(overrides is not null && overrides.TryGetValue(fileId, "m_Name", out var overriddenName))
			{
				return overriddenName;
			}

			return TryFindValue(document.Body, 0, document.Body.Length, "m_Name", 2, out var name) && name.Length > 0 ? Unquote(name) : "GameObject";
		}

		private static bool GetBoolean(string body, long fileId, string key, [AllowNull] PrefabInstanceOverrides overrides, bool defaultValue)
			=> GetInt32(body, fileId, key, overrides, defaultValue ? 1 : 0) is not 0;

		private static int GetInt32(string body, long fileId, string key, [AllowNull] PrefabInstanceOverrides overrides, int defaultValue)
		{
			if(overrides is not null && overrides.TryGetValue(fileId, key, out var overriddenValue) && int.TryParse(overriddenValue, out var overriddenResult))
			{
				return overriddenResult;
			}

			return TryFindValue(body, 0, body.Length, key, 2, out var value) && int.TryParse(value, out var result) ? result : defaultValue;
		}

		private static string[] ToArray(IReadOnlyList<string> values)
		{
			var result = new string[values.Count];
			for(int i = 0; i < values.Count; i++)
			{
				result[i] = values[i];
			}

			return result;
		}

		#region Overrides applied by a prefab instance

		/// <summary>
		/// The property modifications that a prefab instance applies to the objects inside the prefab.
		/// </summary>
		private sealed class PrefabInstanceOverrides
		{
			private readonly Dictionary<string, string> valuesByTargetAndPropertyPath = new(StringComparer.Ordinal);
			private readonly Dictionary<string, long> objectReferencesByTargetAndPropertyPath = new(StringComparer.Ordinal);

			public bool TryGetValue(long targetFileId, string propertyPath, out string value)
				=> valuesByTargetAndPropertyPath.TryGetValue(targetFileId + ":" + propertyPath, out value);

			public bool TryGetObjectReference(long targetFileId, string propertyPath, out long fileId)
				=> objectReferencesByTargetAndPropertyPath.TryGetValue(targetFileId + ":" + propertyPath, out fileId);

			/// <summary>
			/// Reads the modifications that target objects in the prefab that the instance was made from.
			/// </summary>
			/// <remarks>
			/// A modification whose target lies in a nested prefab is skipped, because the file ids that those
			/// use are remapped, and can not be matched against the ids inside the file being read.
			/// </remarks>
			public static PrefabInstanceOverrides Parse(string body, string sourcePrefabGuid)
			{
				var result = new PrefabInstanceOverrides();

				if(!TryFindBlock(body, 0, body.Length, "m_Modification", 2, out var modificationStart, out var modificationEnd)
				|| !TryFindBlock(body, modificationStart, modificationEnd, "m_Modifications", 4, out var blockStart, out var blockEnd))
				{
					return result;
				}

				foreach(var (itemStart, itemEnd) in GetListItems(body, blockStart, blockEnd, 4))
				{
					if(!TryGetReference(body, itemStart, itemEnd, "target", 6, out var targetFileId, out var targetGuid)
					|| !string.Equals(targetGuid, sourcePrefabGuid, StringComparison.Ordinal)
					|| !TryFindValue(body, itemStart, itemEnd, "propertyPath", 6, out var quotedPropertyPath)
					|| Unquote(quotedPropertyPath) is not { Length: > 0 } propertyPath)
					{
						continue;
					}

					TryFindValue(body, itemStart, itemEnd, "value", 6, out var value);
					result.valuesByTargetAndPropertyPath[targetFileId + ":" + propertyPath] = Unquote(value);

					// A reference is carried by the objectReference field rather than by the value one, and the
					// two are always both present, so an empty reference must not shadow a real value.
					if(TryGetReference(body, itemStart, itemEnd, "objectReference", 6, out var objectReferenceFileId, out _) && objectReferenceFileId is not 0)
					{
						result.objectReferencesByTargetAndPropertyPath[targetFileId + ":" + propertyPath] = objectReferenceFileId;
					}
				}

				return result;
			}
		}

		#endregion

		#region Reading the documents

		private readonly struct YamlDocument
		{
			public readonly long FileId;
			public readonly int ClassId;
			public readonly string Body;
			public readonly bool IsStripped;

			public YamlDocument(long fileId, int classId, string body, bool isStripped)
			{
				FileId = fileId;
				ClassId = classId;
				Body = body;
				IsStripped = isStripped;
			}
		}

		/// <summary>
		/// The documents of one scene or prefab file, with the lookups that walking a hierarchy needs.
		/// </summary>
		private sealed class YamlFile
		{
			public readonly List<YamlDocument> Documents = new();
			private readonly Dictionary<long, YamlDocument> documentsByFileId = new();
			private readonly Dictionary<long, long> transformFileIdsByGameObjectFileId = new();

			public bool TryGetDocument(long fileId, out YamlDocument document) => documentsByFileId.TryGetValue(fileId, out document);
			public bool TryGetTransformOfGameObject(long gameObjectFileId, out long transformFileId) => transformFileIdsByGameObjectFileId.TryGetValue(gameObjectFileId, out transformFileId);

			public static YamlFile Parse(string text)
			{
				var result = new YamlFile();

				for(int index = text.IndexOf(documentPrefix, StringComparison.Ordinal); index is not -1;)
				{
					var headerStart = index + documentPrefix.Length;
					var headerEnd = GetLineEnd(text, headerStart, text.Length);
					var bodyStart = GetNextLineStart(text, headerEnd, text.Length);

					var next = text.IndexOf(documentPrefix, bodyStart, StringComparison.Ordinal);
					var bodyEnd = next is -1 ? text.Length : next;

					if(TryParseHeader(text, headerStart, headerEnd, out var classId, out var fileId, out var isStripped))
					{
						var document = new YamlDocument(fileId, classId, text.Substring(bodyStart, bodyEnd - bodyStart), isStripped);
						result.Documents.Add(document);
						result.documentsByFileId[fileId] = document;

						if(!isStripped
						&& classId is transformClassId or rectTransformClassId
						&& TryGetReference(document.Body, "m_GameObject", 2, out var gameObjectFileId, out _)
						&& gameObjectFileId is not 0)
						{
							result.transformFileIdsByGameObjectFileId[gameObjectFileId] = fileId;
						}
					}

					index = next;
				}

				return result;
			}

			/// <summary>
			/// Reads "114 &amp;1915163270" - and the "stripped" that a placeholder for an object that lives in a
			/// nested prefab has after it - out of a document header.
			/// </summary>
			private static bool TryParseHeader(string text, int start, int end, out int classId, out long fileId, out bool isStripped)
			{
				classId = 0;
				fileId = 0;
				isStripped = false;

				var anchor = text.IndexOf('&', start);
				if(anchor is -1 || anchor >= end || !int.TryParse(text.Substring(start, anchor - start).Trim(), out classId))
				{
					return false;
				}

				var fileIdStart = anchor + 1;
				var fileIdEnd = fileIdStart;
				while(fileIdEnd < end && text[fileIdEnd] is >= '0' and <= '9')
				{
					fileIdEnd++;
				}

				isStripped = text.IndexOf(strippedSuffix, fileIdEnd, end - fileIdEnd, StringComparison.Ordinal) is not -1;
				return long.TryParse(text.Substring(fileIdStart, fileIdEnd - fileIdStart), out fileId);
			}
		}

		#endregion

		#region Reading the lines

		private static bool TryFindValue(string text, int start, int end, string key, int indent, out string value)
		{
			if(!TryFindKeyLine(text, start, end, key, indent, out _, out var valueStart, out var lineEnd))
			{
				value = "";
				return false;
			}

			value = text.Substring(valueStart, lineEnd - valueStart).Trim();
			return true;
		}

		private static bool TryGetReference(string body, string key, int indent, out long fileId, out string guid)
			=> TryGetReference(body, 0, body.Length, key, indent, out fileId, out guid);

		/// <summary>
		/// Reads a "{fileID: 11500000, guid: 8a0a..., type: 3}" reference.
		/// </summary>
		private static bool TryGetReference(string text, int start, int end, string key, int indent, out long fileId, out string guid)
		{
			fileId = 0;
			guid = "";

			if(!TryFindValue(text, start, end, key, indent, out var value))
			{
				return false;
			}

			const string fileIdPrefix = "fileID:";
			var fileIdStart = value.IndexOf(fileIdPrefix, StringComparison.Ordinal);
			if(fileIdStart is -1)
			{
				return false;
			}

			fileIdStart += fileIdPrefix.Length;
			var fileIdEnd = value.IndexOf(',', fileIdStart);
			if(fileIdEnd is -1)
			{
				fileIdEnd = value.IndexOf('}', fileIdStart);
			}

			if(fileIdEnd is -1 || !long.TryParse(value.Substring(fileIdStart, fileIdEnd - fileIdStart).Trim(), out fileId))
			{
				return false;
			}

			const string guidPrefix = "guid:";
			var guidStart = value.IndexOf(guidPrefix, fileIdEnd, StringComparison.Ordinal);
			if(guidStart is not -1)
			{
				guidStart += guidPrefix.Length;
				var guidEnd = value.IndexOf(',', guidStart);
				if(guidEnd is -1)
				{
					guidEnd = value.IndexOf('}', guidStart);
				}

				if(guidEnd is not -1)
				{
					guid = value.Substring(guidStart, guidEnd - guidStart).Trim();
				}
			}

			return true;
		}

		/// <summary>
		/// Finds the lines that belong under a key: the ones indented deeper than it, plus the list items that
		/// sit at the same indentation as it does.
		/// </summary>
		private static bool TryFindBlock(string text, int start, int end, string key, int indent, out int blockStart, out int blockEnd)
		{
			if(!TryFindKeyLine(text, start, end, key, indent, out _, out _, out var lineEnd))
			{
				blockStart = 0;
				blockEnd = 0;
				return false;
			}

			blockStart = GetNextLineStart(text, lineEnd, end);

			for(var lineStart = blockStart; lineStart < end;)
			{
				var currentLineEnd = GetLineEnd(text, lineStart, end);
				var lineIndent = GetIndent(text, lineStart, currentLineEnd);
				var isEmptyLine = lineIndent == currentLineEnd - lineStart;

				if(!isEmptyLine && lineIndent <= indent && !IsListItem(text, lineStart + lineIndent, currentLineEnd, lineIndent, indent))
				{
					blockEnd = lineStart;
					return true;
				}

				lineStart = GetNextLineStart(text, currentLineEnd, end);
			}

			blockEnd = end;
			return true;

			static bool IsListItem(string text, int contentStart, int lineEnd, int lineIndent, int keyIndent)
				=> lineIndent == keyIndent && contentStart < lineEnd && text[contentStart] is '-';
		}

		/// <summary>
		/// Splits the items of a YAML list, each of which starts with a "- " at the given indentation.
		/// </summary>
		private static List<(int Start, int End)> GetListItems(string text, int start, int end, int indent)
		{
			var results = new List<(int Start, int End)>();
			var itemStart = -1;

			for(var lineStart = start; lineStart < end;)
			{
				var lineEnd = GetLineEnd(text, lineStart, end);
				var lineIndent = GetIndent(text, lineStart, lineEnd);
				var contentStart = lineStart + lineIndent;

				if(lineIndent == indent && contentStart < lineEnd && text[contentStart] is '-')
				{
					if(itemStart is not -1)
					{
						results.Add((itemStart, lineStart));
					}

					itemStart = lineStart;
				}

				lineStart = GetNextLineStart(text, lineEnd, end);
			}

			if(itemStart is not -1)
			{
				results.Add((itemStart, end));
			}

			return results;
		}

		/// <summary>
		/// Finds a "key:" at the given indentation, and where its value starts and its line ends.
		/// </summary>
		/// <remarks>
		/// A list item's first key sits after the "- " that starts the item, so that spelling is accepted at the
		/// item's own indentation as well.
		/// </remarks>
		private static bool TryFindKeyLine(string text, int start, int end, string key, int indent, out int lineStart, out int valueStart, out int lineEnd)
		{
			for(var currentLineStart = start; currentLineStart < end;)
			{
				var currentLineEnd = GetLineEnd(text, currentLineStart, end);
				var lineIndent = GetIndent(text, currentLineStart, currentLineEnd);
				var contentStart = currentLineStart + lineIndent;

				if(contentStart >= currentLineEnd)
				{
					currentLineStart = GetNextLineStart(text, currentLineEnd, end);
					continue;
				}

				if(lineIndent == indent || (lineIndent == indent - 2 && contentStart + 1 < currentLineEnd && text[contentStart] is '-' && text[contentStart + 1] is ' '))
				{
					if(text[contentStart] is '-' && contentStart + 2 <= currentLineEnd)
					{
						contentStart += 2;
					}

					if(currentLineEnd - contentStart > key.Length
					&& string.CompareOrdinal(text, contentStart, key, 0, key.Length) is 0
					&& text[contentStart + key.Length] is ':')
					{
						lineStart = currentLineStart;
						valueStart = contentStart + key.Length + 1;
						lineEnd = currentLineEnd;
						return true;
					}
				}

				currentLineStart = GetNextLineStart(text, currentLineEnd, end);
			}

			lineStart = 0;
			valueStart = 0;
			lineEnd = 0;
			return false;
		}

		private static int GetLineEnd(string text, int lineStart, int end)
		{
			var index = lineStart;
			while(index < end && text[index] is not '\n' and not '\r')
			{
				index++;
			}

			return index;
		}

		private static int GetNextLineStart(string text, int lineEnd, int end)
		{
			var index = lineEnd;
			if(index < end && text[index] is '\r')
			{
				index++;
			}

			if(index < end && text[index] is '\n')
			{
				index++;
			}

			return index > lineEnd ? index : end;
		}

		/// <summary>
		/// Removes the single quotes that YAML puts around a value which would otherwise be ambiguous - a name
		/// that is only whitespace, say.
		/// </summary>
		private static string Unquote(string value)
			=> value.Length > 1 && value[0] is '\'' && value[value.Length - 1] is '\''
			? value.Substring(1, value.Length - 2).Replace("''", "'")
			: value;

		private static int GetIndent(string text, int lineStart, int lineEnd)
		{
			var index = lineStart;
			while(index < lineEnd && text[index] is ' ')
			{
				index++;
			}

			return index - lineStart;
		}

		#endregion

		#endregion
	}

	/// <summary>
	/// Describes a single local service that a <see cref="ServiceTag"/> or a <see cref="Services"/> component
	/// defines in a scene, as read from the serialized data of the scene - or of a prefab that the scene uses.
	/// </summary>
	internal sealed class SceneServiceInfo
	{
		public string ScenePath = "";
		public string SceneName = "";

		/// <summary> Whether the scene is in the Hierarchy, whether or not its contents have been loaded. </summary>
		public bool SceneIsOpen;

		/// <summary>
		/// Whether the contents of the scene have been loaded.
		/// <para>
		/// A scene that is open in the Hierarchy can still be unloaded, in which case none of its objects exist
		/// and none of its services have been registered - exactly like a scene that is not open at all.
		/// </para>
		/// </summary>
		public bool SceneIsLoaded;

		/// <summary> Names of the GameObjects from the root of the hierarchy down to the one that holds the registerer. </summary>
		public string[] GameObjectPath = Array.Empty<string>();

		/// <summary> The same, for the GameObject that holds the component that was assigned as the service. </summary>
		public string[] ServiceGameObjectPath = Array.Empty<string>();

		public bool GameObjectIsActive = true;
		public bool RegistererIsEnabled = true;

		/// <summary> Whether the component assigned as the service is enabled, and on an active GameObject. </summary>
		public bool ServiceIsActive = true;
		public LocalServiceRegistererKind RegistererKind;
		public Clients ToClients = Clients.Everywhere;

		/// <summary> The name of the defining type, as it was serialized; kept so that a type that no longer exists can still be named. </summary>
		public string DefiningTypeNameAndAssembly = "";

		/// <summary> GUID of the script that defines the defining type, which is what finds it after a rename. </summary>
		public string DefiningTypeScriptGuid = "";

		[MaybeNull] public Type DefiningType;

		/// <summary>
		/// GUID of the script that defines the type of the service: the component that was assigned as the
		/// service, if it is a MonoBehaviour - or, when that component is a <see cref="ServiceWrapper"/>, the
		/// plain old class object that it holds.
		/// </summary>
		public string ServiceScriptGuid = "";

		/// <summary>
		/// The name of the service's type, as it was serialized, when the component that was assigned as the
		/// service is a <see cref="ServiceWrapper"/> holding a plain old class object; empty for anything else,
		/// the type of which is known from its script instead.
		/// </summary>
		public string ServiceTypeNameAndAssembly = "";

		[MaybeNull] public Type ServiceType;

		/// <summary> <see langword="true"/> if no component at all was assigned as the service. </summary>
		public bool ServiceReferenceIsMissing;

		/// <summary> Path of the prefab asset that the registerer lives in, or "" when it was authored in the scene itself. </summary>
		public string PrefabAssetPath = "";

		public string GetGameObjectName() => GameObjectPath.Length > 0 ? GameObjectPath[GameObjectPath.Length - 1] : "";
	}

	/// <summary>
	/// The outcome of one scan.
	/// </summary>
	internal sealed class SceneServiceScanResult
	{
		public readonly List<SceneServiceInfo> Services = new();
		public readonly List<string> UnreadableScenePaths = new();
	}

	/// <summary>
	/// Which kind of component registered a local service.
	/// </summary>
	internal enum LocalServiceRegistererKind
	{
		ServiceTag,
		ServicesComponent
	}
}