#define DEBUG_WRAPPED_SCRIPT

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Reflection;
using Sisus.Init.Internal;
using Sisus.Shared.EditorOnly;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sisus.Init.EditorOnly.Internal
{
	/// <summary>
	/// Handles drawing the serialized fields of the wrapped object wrapped by a <see cref="Wrapper{T}"/>.
	/// </summary>
	internal sealed class WrapperEditorDecorator : InitializableEditorDecorator
	{
		private static readonly Dictionary<Type, bool> canBeInitializedCache = new();

		private readonly Dictionary<string, bool> shouldDrawCache = new();

		protected override Type BaseTypeDefinition => typeof(Wrapper<>);
		private object WrappedObject => GetInitializable(target);

		public WrapperEditorDecorator(Editor decoratedEditor) : base(decoratedEditor) { }

		protected override object GetInitializable(Object inspectedTarget) => ((IWrapper)inspectedTarget).WrappedObject;

		[Pure]
		protected override RuntimeFieldsDrawer CreateRuntimeFieldsDrawer()
			=> WrappedObject is not null ? new(WrappedObject, typeof(object), ShouldDrawAsRuntimeField) : base.CreateRuntimeFieldsDrawer();

		protected override bool ShouldDrawAsRuntimeField([DisallowNull] FieldInfo field) => field.Name is "wrapped" || RuntimeFieldsDrawer.ShouldDrawAsRuntimeField(field);

		/// <summary>
		/// Gets a value indicating whether the Init section should be drawn for the wrapper.
		/// <para>
		/// Unlike with most other clients, the Init section is only drawn for wrappers if it could
		/// actually be of some use: if an initializer has been attached to the wrapper, if initializer
		/// components exist that can target the wrapper, if the wrapped object has any constructors
		/// that accept arguments, or if the wrapped object is missing and the null argument guard
		/// needs to warn about it.
		/// </para>
		/// </summary>
		protected override bool ShouldDrawInitSection()
		{
			// Always draw the Init section if the wrapper has an initializer attached.
			return InitializerUtility.HasInitializer(target) 
			// Otherwise only draw it if the wrapper can actually be initialized,
			// if the user has requested the section to be shown via [Init] attribute or the context menu,
			// or if the wrapped object is missing and the null argument guard needs to show a warning about it in the Inspector.
			|| (!InitializerGUI.IsInitSectionHidden(TargetScript, TargetType) && (CanBeInitialized(target) || InitializerGUI.IsInitSectionEnabledByUser(TargetScript, TargetType) || (target is IWrapper { WrappedObject: null } && InitializerGUI.GetNullArgumentGuardFlags(target).IsEnabled(NullArgumentGuard.EditModeWarning))));
		}

		public override void OnAfterInspectorGUI()
		{
			if(!DecoratingDefaultOrOdinEditor)
			{
				base.OnAfterInspectorGUI();
				return;
			}

			var serializedObject = SerializedObject;
			if(serializedObject?.FindProperty("wrapped") is not { } wrappedObjectProperty)
			{
				base.OnAfterInspectorGUI();
				return;
			}

			if(!wrappedObjectProperty.Next(true))
			{
				wrappedObjectProperty.Dispose();
				base.OnAfterInspectorGUI();
				return;
			}

			serializedObject.Update();

			const float minLabelWidth = 120f;
			const float expandLabelWidthThreshold = 355f;
			EditorGUIUtility.labelWidth = EditorGUIUtility.currentViewWidth <= expandLabelWidthThreshold ? minLabelWidth : minLabelWidth + (EditorGUIUtility.currentViewWidth - expandLabelWidthThreshold) * 0.449f;

			try
			{
				do
				{
					if(!shouldDrawCache.TryGetValue(wrappedObjectProperty.propertyPath, out var shouldDraw))
					{
						shouldDraw = wrappedObjectProperty.GetMemberInfo()?.IsDefined(typeof(HideInInspector), false) is not true;
						shouldDrawCache[wrappedObjectProperty.propertyPath] = shouldDraw;
					}

					if(shouldDraw)
					{
						EditorGUILayout.PropertyField(wrappedObjectProperty, includeChildren: true);
					}
				}
				while(wrappedObjectProperty.Next(enterChildren: false));
			}
			finally
			{
				if(serializedObject.IsValid())
				{
					serializedObject.ApplyModifiedProperties();
				}
			}
			
			wrappedObjectProperty.Dispose();

			base.OnAfterInspectorGUI();
		}

		/// <summary>
		/// Gets a value indicating whether any Init arguments could be injected to the object wrapped by
		/// the <paramref name="wrapper"/>.
		/// </summary>
		/// <param name="wrapper"> The wrapper component or asset being inspected. </param>
		/// <returns>
		/// <see langword="true"/> if initializer components exist that can target the wrapper, or the
		/// wrapped object has at least one constructor that accepts arguments; otherwise, <see langword="false"/>.
		/// </returns>
		private static bool CanBeInitialized([DisallowNull] Object wrapper)
		{
			var wrapperType = wrapper.GetType();
			if(canBeInitializedCache.TryGetValue(wrapperType, out bool result))
			{
				return result;
			}

			result = InitializerEditorUtility.HasAnyInitializerTypes(wrapperType, matchInitializersForDerivedAndInterfaceTypes: true)
				|| WrapperUtility.WrappedObjectHasConstructorsWithParameters(wrapper);

			canBeInitializedCache[wrapperType] = result;
			return result;
		}
	}
}