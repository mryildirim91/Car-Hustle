using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Sisus.Init.EditorOnly
{
	/// <summary>
	/// Registers the Project Settings &gt; Init(args) page for configuring the <see cref="InitOrderOptimizer"/>.
	/// <para>
	/// All <see cref="IInitOrderCategory"/> implementations are discovered dynamically, and each one is drawn
	/// as a single foldout row, expandable to reveal an Optimize All checkbox, the execution order range,
	/// and the scripts the category covered during the last optimization pass.
	/// </para>
	/// </summary>
	internal static class InitArgsProjectSettingsProvider
	{
		private const string WindowPath = "Project/Init(args)";

		private static readonly GUIContent optimizationHeader = new("Init Order Optimization",
			"The component categories whose script execution orders are optimized automatically, "
			+ "so that the dependencies of each component are always initialized before the component itself.\n\n"
			+ "[InitAfter] is always honoured, even for categories whose automatic optimization is disabled, "
			+ "and components with the [DefaultExecutionOrder] attribute are never modified.");

		private static readonly GUIContent executionOrderRangeLabel = new("Execution Order Range",
			"The inclusive range of script execution order values the optimizer may assign to components of this "
			+ "category. Narrow it to reserve part of the band for scripts you order manually. Values are clamped "
			+ "to the category's default band so that categories never overlap.");

		private static readonly GUIContent optimizeAllLabel = new("Include All",
			"When enabled, the script execution orders of all components in this category are optimized automatically based on their dependencies. "
			+ "When disabled, only components with the [InitAfter] attribute are optimized.");

		private static readonly GUIContent resetAllLabel = new("Reset All",
			"Removes the script execution order settings applied by the optimizer from all affected scripts, "
			+ "resetting them back to the default execution order of 0.");

		private static readonly GUIContent optimizeAutomaticallyLabel = new("Optimize Automatically",
			"When enabled, script execution orders are re-optimized automatically whenever scripts are reloaded.\n\n"
			+ "When disabled, execution orders are only optimized when the 'Optimize All' button is pressed.");

		private static readonly GUIContent autoOptimizedScriptsHeader = new("Auto-Optimized Scripts",
			"The scripts in this category whose execution orders were adjusted during the last optimization pass.");

		private const string InitAfterAlwaysOptimizedInfo = "Scripts with the [InitAfter] attribute are always "
			+ "processed, regardless of the 'Optimize All' setting.";

		private static IInitOrderCategory[] categories;
		private static readonly Dictionary<string, bool> expandedStates = new();

		// The scripts each category covers, computed on demand from the current types and settings, and cached
		// until something that could change the result (a settings edit, or a manual re-optimization) happens.
		private static Dictionary<string, List<MonoScript>> affectedScripts;

		private static IReadOnlyList<MonoScript> GetAffectedScripts(IInitOrderCategory category)
		{
			affectedScripts ??= InitOrderOptimizer.GetAffectedScripts(categories);
			return affectedScripts.TryGetValue(category.Name, out var scripts) ? scripts : Array.Empty<MonoScript>();
		}

		[SettingsProvider]
		private static SettingsProvider CreateProvider() => new(WindowPath, SettingsScope.Project)
		{
			label = "Init(args)",
			keywords = new HashSet<string> { "Init", "Initializer", "Execution Order", "Init Order", "Init(args)", "DI", "Dependency" },
			guiHandler = DrawGUI
		};

		private static void DrawGUI(string searchContext)
		{
			categories ??= IInitOrderCategory.CreateAll();

			var settings = InitArgsProjectSettings.instance;
			settings.hideFlags &= ~HideFlags.NotEditable;

			EditorGUILayout.LabelField(optimizationHeader, EditorStyles.boldLabel);

			var settingsChanged = false;

			foreach(var category in categories)
			{
				var scripts = GetAffectedScripts(category);
				var defaultRange = category.DefaultExecutionOrderRange;

				// Each category is drawn as a single foldout row, expandable to reveal its settings and scripts.
				expandedStates.TryGetValue(category.Name, out bool wasExpanded);
				bool isExpanded = EditorGUILayout.Foldout(wasExpanded, $"{category.Name} ({scripts.Count})", toggleOnLabelClick: true);
				if(isExpanded != wasExpanded)
				{
					expandedStates[category.Name] = isExpanded;
				}

				if(!isExpanded)
				{
					continue;
				}

				using(new EditorGUI.IndentLevelScope())
				{
					var wasEnabled = settings.IsAutoOptimizeEnabled(category.Name);
					var isEnabled = EditorGUILayout.Toggle(optimizeAllLabel, wasEnabled);
					if(isEnabled != wasEnabled)
					{
						settings.SetEnabled(category.Name, isEnabled, defaultRange);
						settingsChanged = true;
					}

					// Let the user narrow the execution order band this category may occupy.
					var currentRange = settings.GetExecutionOrderRange(category.Name, defaultRange);

					float sliderMin = currentRange.x;
					float sliderMax = currentRange.y;

					EditorGUI.BeginChangeCheck();

					EditorGUILayout.MinMaxSlider(executionOrderRangeLabel, ref sliderMin, ref sliderMax, short.MinValue, short.MaxValue);

					int newMin = Mathf.RoundToInt(sliderMin);
					int newMax = Mathf.RoundToInt(sliderMax);

					using(new EditorGUILayout.HorizontalScope())
					{
						newMin = EditorGUILayout.DelayedIntField("Min", newMin);
						newMax = EditorGUILayout.DelayedIntField("Max", newMax);
					}

					if(EditorGUI.EndChangeCheck())
					{
						newMin = Mathf.Clamp(newMin, short.MinValue, short.MaxValue);
						newMax = Mathf.Clamp(newMax, newMin, short.MaxValue);
						settings.SetExecutionOrderRange(category.Name, new(newMin, newMax), defaultRange);
						settingsChanged = true;
					}

					EditorGUILayout.Space();

					EditorGUILayout.LabelField(autoOptimizedScriptsHeader, EditorStyles.boldLabel);

					if(scripts.Count == 0)
					{
						EditorGUILayout.LabelField("None", EditorStyles.miniLabel);
						continue;
					}

					if(!isEnabled)
					{
						EditorGUILayout.HelpBox(InitAfterAlwaysOptimizedInfo, MessageType.Info);
					}

					const float ExecutionOrderLabelWidth = 60f;
					foreach(var script in scripts)
					{
						if(!script)
						{
							continue;
						}

						var scriptRowRect = EditorGUILayout.GetControlRect();

						var objectFieldRect = scriptRowRect;
						objectFieldRect.width -= ExecutionOrderLabelWidth;

						var executionOrderRect = scriptRowRect;
						executionOrderRect.xMin = objectFieldRect.xMax;

						using(new EditorGUI.DisabledScope(true))
						{
							EditorGUI.ObjectField(objectFieldRect, script, typeof(MonoScript), false);
						}

						int executionOrder = MonoImporter.GetExecutionOrder(script);
						EditorGUI.LabelField(executionOrderRect, executionOrder.ToString(), EditorStyles.miniLabel);
					}
				}
			}

			EditorGUILayout.Space();

			using(new EditorGUILayout.HorizontalScope())
			using(new EditorGUI.DisabledScope(EditorApplication.isCompiling || EditorApplication.isUpdating))
			{
				if(GUILayout.Button("Optimize All", GUILayout.Width(150f)))
				{
					affectedScripts = null;
					InitOrderOptimizer.Optimize(InteractionMode.UserAction);
				}

				if(GUILayout.Button(resetAllLabel, GUILayout.Width(150f))
					&& EditorUtility.DisplayDialog(
						"Reset Execution Orders",
						"This will remove the script execution order settings from all "
						+ "the meta files of all script assets managed by Init(args), resetting them back to the default execution order.\n\n"
						+ "Are you sure you want to continue?",
						"Reset All",
						"Cancel"))
				{
					affectedScripts = null;
					InitOrderOptimizer.ResetAll();
				}
			}

			var wasOptimizedAutomatically = settings.optimizeAutomatically;
			var isOptimizedAutomatically = EditorGUILayout.Toggle(optimizeAutomaticallyLabel, wasOptimizedAutomatically);
			if(isOptimizedAutomatically != wasOptimizedAutomatically)
			{
				settings.optimizeAutomatically = isOptimizedAutomatically;
				settingsChanged = true;
			}

			// Track changes per toggle instead of using a ChangeCheckScope, because expanding or
			// collapsing a foldout would also mark the GUI as changed.
			if(settingsChanged)
			{
				settings.Save();
				// Clear the cache whenever settings change
				affectedScripts = null;
				InitOrderOptimizer.Optimize(InteractionMode.AutomatedAction);
			}
		}
	}
}