// SWE 305 House Arrest - Level 3
// Compatible with Unity 6 New Input System (activeInputHandler = 1) and Legacy Input Manager.

using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HouseArrest.L3
{
    /// <summary>
    /// Input wrapper for L3 whitebox testing and keypad UI.
    /// Works seamlessly when only New Input System is enabled in ProjectSettings.
    /// </summary>
    public static class L3_InputHelper
    {
        public static Vector2 GetMoveVector()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return Vector2.zero;

            float x = 0f;
            float y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            Vector2 v = new Vector2(x, y);
            return v.sqrMagnitude > 1f ? v.normalized : v;
#else
            Vector2 v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            return v.sqrMagnitude > 1f ? v.normalized : v;
#endif
        }

        public static bool IsSneaking()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
#else
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
        }

        public static bool InteractPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return SearchUIState.InteractPressed;
#else
            return Input.GetKeyDown(KeyCode.E);
#endif
        }

        public static bool HidePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.fKey.wasPressedThisFrame || kb.hKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.H);
#endif
        }

        private static int _escapeConsumedFrame = -1;

        public static bool EscapePressedThisFrame()
        {
            if (_escapeConsumedFrame == Time.frameCount) return false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        public static void ConsumeEscapeThisFrame()
        {
            _escapeConsumedFrame = Time.frameCount;
            SearchUIState.MarkModalEscape();
        }

        public static bool BackspacePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.backspaceKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Backspace);
#endif
        }

        public static bool EnterPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        }

        public static bool TryGetDigitPressedThisFrame(out int digit)
        {
            digit = -1;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) { digit = 0; return true; }
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) { digit = 1; return true; }
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) { digit = 2; return true; }
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) { digit = 3; return true; }
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) { digit = 4; return true; }
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) { digit = 5; return true; }
            if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) { digit = 6; return true; }
            if (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame) { digit = 7; return true; }
            if (kb.digit8Key.wasPressedThisFrame || kb.numpad8Key.wasPressedThisFrame) { digit = 8; return true; }
            if (kb.digit9Key.wasPressedThisFrame || kb.numpad9Key.wasPressedThisFrame) { digit = 9; return true; }
            return false;
#else
            for (int i = 0; i <= 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + i) || Input.GetKeyDown(KeyCode.Keypad0 + i))
                {
                    digit = i;
                    return true;
                }
            }
            return false;
#endif
        }
    }
}
