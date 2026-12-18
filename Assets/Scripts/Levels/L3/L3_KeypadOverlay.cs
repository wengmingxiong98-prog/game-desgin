// SWE 305 House Arrest - Level 3
// Lightweight keypad modal for Parents' Bedroom Safe & Garage Gate passcode entry.
// Supports both mouse clicks and keyboard digits (New Input System compatible).

using System;
using UnityEngine;

namespace HouseArrest.L3
{
    public class L3_KeypadOverlay : MonoBehaviour
    {
        private bool _isOpen;
        private string _title = "输入密码";
        private string _hint = "";
        private string _expectedCode = "";
        private string _entered = "";
        private string _feedback = "";
        private Action _onSuccess;
        private Action _onCancel;

        public bool IsOpen => _isOpen;

        public void Open(string title, string expectedCode, string hint, Action onSuccess, Action onCancel = null)
        {
            _title = title;
            _expectedCode = expectedCode ?? "";
            _hint = hint ?? "";
            _entered = "";
            _feedback = "";
            _onSuccess = onSuccess;
            _onCancel = onCancel;
            _isOpen = true;
        }

        public void Close()
        {
            _isOpen = false;
            _entered = "";
            _feedback = "";
            _onSuccess = null;
            _onCancel = null;
        }

        private void Cancel()
        {
            var callback = _onCancel;
            Close();
            callback?.Invoke();
        }

        private void Update()
        {
            if (!_isOpen) return;

            if (L3_InputHelper.EscapePressedThisFrame())
            {
                L3_InputHelper.ConsumeEscapeThisFrame();
                Cancel();
                return;
            }

            if (L3_InputHelper.BackspacePressedThisFrame() && _entered.Length > 0)
            {
                _entered = _entered.Substring(0, _entered.Length - 1);
            }

            if (L3_InputHelper.TryGetDigitPressedThisFrame(out int digit) && _entered.Length < 8)
            {
                _entered += digit.ToString();
            }

            if (L3_InputHelper.EnterPressedThisFrame())
            {
                Submit();
            }
        }

        private void Submit()
        {
            if (_entered == _expectedCode)
            {
                var callback = _onSuccess;
                Close();
                callback?.Invoke();
            }
            else
            {
                _feedback = "密码错误，请重试";
                _entered = "";
            }
        }

        private void OnGUI()
        {
            GUI.depth = -50;
            GameUIFont.Apply(); if (!_isOpen) return;

            float w = 320f;
            float h = 340f;
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.Box(box, "");
            GUILayout.BeginArea(new Rect(box.x + 14f, box.y + 12f, w - 28f, h - 24f));

            GUILayout.Label($"<b>{_title}</b>");
            if (!string.IsNullOrEmpty(_hint))
            {
                GUILayout.Label($"线索提示：{_hint}");
            }

            GUILayout.Space(6f);
            GUILayout.Box(string.IsNullOrEmpty(_entered) ? "----" : _entered, GUILayout.Height(34f));

            if (!string.IsNullOrEmpty(_feedback))
            {
                GUI.color = Color.red;
                GUILayout.Label(_feedback);
                GUI.color = Color.white;
            }

            GUILayout.Space(6f);
            int[] digits = { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
            for (int row = 0; row < 3; row++)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < 3; col++)
                {
                    int d = digits[row * 3 + col];
                    if (GUILayout.Button(d.ToString(), GUILayout.Height(36f)) && _entered.Length < 8)
                    {
                        _entered += d.ToString();
                    }
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("清除", GUILayout.Height(36f))) _entered = "";
            if (GUILayout.Button("0", GUILayout.Height(36f)) && _entered.Length < 8) _entered += "0";
            if (GUILayout.Button("确认", GUILayout.Height(36f))) Submit();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            if (GUILayout.Button("取消 (ESC)", GUILayout.Height(28f)))
            {
                Cancel();
            }

            GUILayout.EndArea();
        }
    }
}
