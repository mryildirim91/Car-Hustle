using System;
using UnityEditor;
using UnityEngine;

namespace Sisus.Init.EditorOnly
{
	/// <summary>
	/// Project-wide settings for Init(args), stored in the user's project at
	/// <c>ProjectSettings/InitArgsSettings.asset</c> and edited via Project Settings &gt; Init(args).
	/// </summary>
	[FilePath("ProjectSettings/InitArgsSettings.asset", FilePathAttribute.Location.ProjectFolder)]
	internal sealed class InitArgsProjectSettings : ScriptableSingleton<InitArgsProjectSettings>
	{
		[Header("Init Order Optimization")]
		[Tooltip("When enabled, script execution orders are re-optimized automatically whenever scripts are reloaded "
				+ "or new initializers are imported.\n\n"
				+ "When disabled, execution orders are only optimized when the 'Re-optimize Now' button is pressed "
				+ "in Project Settings.")]
		[SerializeField]
		internal bool optimizeAutomatically = true;


		[Tooltip("Per-category settings for the script execution order optimizer.\n\n"
				+ "Each entry records whether a category's execution orders are optimized automatically, and the "
				+ "inclusive execution order range the optimizer may assign to its components. Categories without an "
				+ "entry are optimized automatically using their default range.\n\n"
				+ "[InitAfter] is always honoured, even for categories whose automatic optimization is disabled, "
				+ "and components with the [DefaultExecutionOrder] attribute are never modified.")]
		[SerializeField]
		internal CategorySettings[] initOrderSettings = Array.Empty<CategorySettings>();

		/// <summary>
		/// <see langword="true"/> if the category with the given name is optimized automatically.
		/// <para>
		/// Categories are enabled by default, until the user disables them in Project Settings.
		/// </para>
		/// </summary>
		internal bool IsAutoOptimizeEnabled(string categoryName)
		{
			foreach(var range in initOrderSettings)
			{
				if(string.Equals(range.name, categoryName))
				{
					return range.autoOptimize;
				}
			}

			const bool IsEnabledByDefault = true;
			return IsEnabledByDefault;
		}

		/// <summary>
		/// Gets the customized execution order range for the category with the given name, or
		/// <paramref name="defaultRange"/> if the user has not customized it.
		/// </summary>
		internal Vector2Int GetExecutionOrderRange(string categoryName, Vector2Int defaultRange)
		{
			foreach(var range in initOrderSettings)
			{
				if(string.Equals(range.name, categoryName))
				{
					return range.Range;
				}
			}

			return defaultRange;
		}

		/// <summary>
		/// Enables or disables automatic optimization of the category with the given name.
		/// </summary>
		internal void SetEnabled(string categoryName, bool enabled, Vector2Int defaultRange)
			=> Set(categoryName, enabled, GetExecutionOrderRange(categoryName, defaultRange), defaultRange);

		/// <summary>
		/// Sets the customized execution order range for the category with the given name.
		/// </summary>
		internal void SetExecutionOrderRange(string categoryName, Vector2Int range, Vector2Int defaultRange)
			=> Set(categoryName, IsAutoOptimizeEnabled(categoryName), range, defaultRange);

		/// <summary>
		/// Upserts the settings entry for the category with the given name.
		/// <para>
		/// An entry holding the default state - enabled, with a range equal to <paramref name="defaultRange"/> -
		/// is removed rather than stored, so that categories left at their defaults don't persist redundant entries.
		/// </para>
		/// </summary>
		private void Set(string categoryName, bool autoOptimize, Vector2Int range, Vector2Int defaultRange)
		{
			int existingIndex = -1;
			for(int i = 0; i < initOrderSettings.Length; i++)
			{
				if(string.Equals(initOrderSettings[i].name, categoryName))
				{
					existingIndex = i;
					break;
				}
			}

			const bool AutoOptimizeByDefault = true; 

			// If all settings are at a default values, remove the entry.
			if(autoOptimize == AutoOptimizeByDefault && range == defaultRange)
			{
				if(existingIndex >= 0)
				{
					var trimmed = new CategorySettings[initOrderSettings.Length - 1];
					Array.Copy(initOrderSettings, 0, trimmed, 0, existingIndex);
					Array.Copy(initOrderSettings, existingIndex + 1, trimmed, existingIndex, initOrderSettings.Length - existingIndex - 1);
					initOrderSettings = trimmed;
				}

				return;
			}

			var entry = new CategorySettings(categoryName, autoOptimize, range);
			if(existingIndex >= 0)
			{
				initOrderSettings[existingIndex] = entry;
				return;
			}

			var appended = new CategorySettings[initOrderSettings.Length + 1];
			Array.Copy(initOrderSettings, appended, initOrderSettings.Length);
			appended[initOrderSettings.Length] = entry;
			initOrderSettings = appended;
		}

		internal void Save() => Save(true);

		/// <summary>
		/// User-customized settings for a single <see cref="IInitOrderCategory"/>, identified by its
		/// <see cref="IInitOrderCategory.Name"/>: whether it is optimized automatically, and the inclusive
		/// execution order range the optimizer may assign to its components.
		/// </summary>
		[Serializable]
		internal struct CategorySettings
		{
			[SerializeField] internal string name;
			[SerializeField] internal bool autoOptimize;
			[SerializeField] internal int min;
			[SerializeField] internal int max;

			internal Vector2Int Range => new(min, max);

			internal CategorySettings(string name, bool autoOptimize, Vector2Int range)
			{
				this.name = name;
				this.autoOptimize = autoOptimize;
				min = range.x;
				max = range.y;
			}
		}
	}
}