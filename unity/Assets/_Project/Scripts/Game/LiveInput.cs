using Nendo.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nendo.Game
{
    /// <summary>本物の操作（PC：WASD・マウス・Space・左右クリック・Esc）を InputFrame にする（設計 4）。</summary>
    public class LiveInput : IInputSource
    {
        public float Yaw, Pitch = 15f;
        public float LookSensitivity = 0.12f;   // SPEC-QUESTION: Q002 視点の速さの初期値（設定で変える。仮の値）
        public Vector2 TouchMove;                // スマホのスティック（T-008 で入れる）
        public Vector2 TouchLook;
        public int TouchButtons;
        public Vector2 TouchSel;

        public bool TryNext(out InputFrame f)
        {
            f = default;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 move = TouchMove;
            Vector2 look = TouchLook;
            int buttons = TouchButtons;
            Vector2 sel = TouchSel;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1;
                if (kb.sKey.isPressed) move.y -= 1;
                if (kb.dKey.isPressed) move.x += 1;
                if (kb.aKey.isPressed) move.x -= 1;
                if (kb.spaceKey.isPressed) buttons |= (int)Buttons.Jump;
                if (kb.escapeKey.isPressed) buttons |= (int)Buttons.Menu;
            }
            if (mouse != null)
            {
                var d = mouse.delta.ReadValue();
                bool knead = mouse.rightButton.isPressed;
                if (knead) sel += d; else look += d * LookSensitivity * 10f;
                if (mouse.leftButton.isPressed) buttons |= (int)Buttons.Use;
                if (knead) buttons |= (int)Buttons.Knead;
            }
            Yaw += look.x * 0.1f;
            Pitch = Mathf.Clamp(Pitch - look.y * 0.1f, -20f, 60f);
            f.moveX = Mathf.Clamp(move.x, -1, 1);
            f.moveY = Mathf.Clamp(move.y, -1, 1);
            f.camYaw = Yaw;
            f.camPitch = Pitch;
            f.selX = sel.x;
            f.selY = sel.y;
            f.buttons = buttons;
            TouchLook = Vector2.zero;
            TouchSel = Vector2.zero;
            return true;
        }
    }
}
