using System;
using System.Diagnostics.CodeAnalysis;
using Sisus.Init.EditorOnly.Internal;
using UnityEditor;
using UnityEngine;

namespace Sisus.Init.EditorOnly
{
	internal class DropdownButton
	{
		public const float ADD_ICON_WIDTH = 15f;

		private readonly GUIContent prefixLabel;
		internal readonly GUIContent buttonLabel;
		private readonly Action<Rect> openDropdown;

		/// <summary>
		/// The clickable area as it was positioned when the button was last painted.
		/// <para>
		/// This is what the user actually sees and aims at. The rect that gets calculated during mouse events
		/// can end up being offset from it (for example inside the Init section of an Initializer), so click
		/// detection also tests against this.
		/// </para>
		/// </summary>
		private Rect lastPaintedClickableRect;

		/// <summary>
		/// Where the button was last painted in screen space. The dropdown is anchored to this, because the rect
		/// calculated during a mouse event can be offset from where the button actually is, which made the
		/// dropdown sometimes open too far to the left.
		/// </summary>
		private Rect lastPaintedScreenRect;

		public DropdownButton(GUIContent prefixLabel, GUIContent buttonLabel, [DisallowNull] Action<Rect> openDropdown)
		{
			this.prefixLabel = prefixLabel;
			this.buttonLabel = buttonLabel;
			this.openDropdown = openDropdown;
		}

		public static GUIStyle TextStyle => EditorStyles.label;

		public void Draw(Rect position)
		{
			var buttonPosition = prefixLabel.text.Length > 0 ? EditorGUI.PrefixLabel(position, prefixLabel) : position;

			// EditorGUI.PrefixLabel(Rect, GUIContent) doesn't draw the label immediately; it stores it and draws it only
			// once the next control requests a control ID. The button itself is drawn using GUI.Label, which never does
			// that, so without this a prefix label drawn right before the button (by us or the caller) would carry over
			// to some unrelated control further down - getting drawn in the wrong place (possibly outside the Init
			// section), with that control's enabled state, or getting replaced by the next field's prefix label.
			// The ID is keyboard focusable, so that clicking the prefix label selects the field, just like with
			// built-in controls.
			int controlId = GUIUtility.GetControlID(FocusType.Keyboard, buttonPosition);

			var iconRect = buttonPosition;
			iconRect.width = ADD_ICON_WIDTH;
			iconRect.x -= 1f;
			iconRect.y += 1f;

			var colorWas = GUI.color;
			GUI.color = Color.white;

			var clickableRect = iconRect;
			clickableRect.width += 4f;

			#if DEV_MODE
			if(Event.current.alt)
			{
				var color = Color.cyan;
				color.a = 0.5f;
				EditorGUI.DrawRect(clickableRect, color);
			}
			#endif

			// GUI.Button only reports a click if the MouseUp event arrives at a control with the same control ID that
			// received MouseDown, and if the rect calculated during MouseDown matches where the icon was painted.
			// Neither is guaranteed inside inspectors that get repainted and re-laid out often, which made some clicks
			// get ignored seemingly at random. So handle the click directly on MouseDown instead, like popup menus do.
			var currentEvent = Event.current;
			var clicked = false;
			if(currentEvent.type is EventType.Repaint)
			{
				lastPaintedClickableRect = clickableRect;
				lastPaintedScreenRect = GUIUtility.GUIToScreenRect(buttonPosition);
			}
			else if(currentEvent.type is EventType.MouseDown && currentEvent.button == 0 && GUI.enabled
				&& (clickableRect.Contains(currentEvent.mousePosition) || lastPaintedClickableRect.Contains(currentEvent.mousePosition)))
			{
				// Consume the event so that adjacent controls, like an Object field, can't also react to it.
				currentEvent.Use();
				clicked = true;
			}
			else if(currentEvent.type is EventType.KeyDown && GUI.enabled && GUIUtility.keyboardControl == controlId
				&& currentEvent.keyCode is KeyCode.Space or KeyCode.Return or KeyCode.KeypadEnter)
			{
				currentEvent.Use();
				clicked = true;
			}

			GUI.Label(iconRect, GUIContent.none, "PopupCurveDropdown");
			if(buttonLabel.text.Length > 0)
			{
				var labelRect = buttonPosition;
				labelRect.x += ADD_ICON_WIDTH + 4f;
				labelRect.width -= ADD_ICON_WIDTH;

				if(AnyPropertyDrawer.TryGetNullArgumentGuardBasedControlTint(out Color setGUIColor))
				{
					GUI.color = setGUIColor;
				}

				GUI.Label(labelRect, buttonLabel, TextStyle);
			}

			GUI.color = colorWas;
			if(clicked)
			{
				EditorGUIUtility.editingTextField = false;
				GUIUtility.keyboardControl = controlId;
				openDropdown(lastPaintedScreenRect.width > 0f ? GUIUtility.ScreenToGUIRect(lastPaintedScreenRect) : buttonPosition);
			}
		}

		public Rect DrawPrefixLabel(Rect position) => prefixLabel.text.Length > 0 ? EditorGUI.PrefixLabel(position, prefixLabel) : position;

		public void OpenDropdown(Rect buttonPosition) => openDropdown(buttonPosition);
	}
}