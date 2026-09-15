// -----------------------------------------------------------------------------
//  Inp.cs — a tiny input layer that works with the OLD Input Manager and with
//  the NEW Input System package, whichever the project is configured for.
//  (Unity throws an exception if you call Input.GetAxis while the project is set
//  to "Input System Package (New)" only — this file avoids that completely.)
// -----------------------------------------------------------------------------
using UnityEngine;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace FootballLife.Match
{
    public static class Inp
    {
        public static float Horizontal
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current; if (kb == null) return 0f;
                float v = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v += 1f;
                return v;
#else
                float v = 0f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v += 1f;
                return v;
#endif
            }
        }

        public static float Vertical
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current; if (kb == null) return 0f;
                float v = 0f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                return v;
#else
                float v = 0f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
                return v;
#endif
            }
        }

        public static bool Sprint
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.leftShiftKey.isPressed;
#else
                return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
            }
        }

        public static bool PassPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.spaceKey.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.Space);
#endif
            }
        }

        public static bool ShootPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.eKey.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.E);
#endif
            }
        }

        public static bool CrossPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.cKey.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.C);
#endif
            }
        }

        public static bool TacklePressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.fKey.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.F);
#endif
            }
        }

        public static bool SwitchPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && (kb.qKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame);
#else
                return Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Tab);
#endif
            }
        }

        public static bool CameraTogglePressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.vKey.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.V);
#endif
            }
        }

        public static bool DebugTogglePressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.f1Key.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.F1);
#endif
            }
        }

        public static bool SlowMotionPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.xKey.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.X);
#endif
            }
        }

        public static bool PausePressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var kb = Keyboard.current;
                return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.Escape);
#endif
            }
        }
    }
}
