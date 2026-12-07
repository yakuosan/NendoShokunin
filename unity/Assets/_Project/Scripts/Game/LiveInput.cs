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
        public int TouchButtons;      // 指で押している間のボタン
        public int TouchTapped;       // 次のステップまでに一瞬でも押されたボタン（取りこぼさない）
        public Vector2 TouchSel;

        static bool Held(UnityEngine.InputSystem.Controls.ButtonControl k) =>
            k.isPressed || k.wasPressedThisFrame || k.wasReleasedThisFrame;

        public bool TryNext(out InputFrame f)
        {
            f = default;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 move = TouchMove;
            Vector2 look = TouchLook;
            int buttons = TouchButtons | TouchTapped;
            Vector2 sel = TouchSel;
            if (kb != null)
            {
                // 一瞬だけ押したキーも取りこぼさない（押した／離したフレームも押している扱い）
                if (Held(kb.wKey)) move.y += 1;
                if (Held(kb.sKey)) move.y -= 1;
                if (Held(kb.dKey)) move.x += 1;
                if (Held(kb.aKey)) move.x -= 1;
                if (Held(kb.spaceKey)) buttons |= (int)Buttons.Jump;
                if (Held(kb.escapeKey)) buttons |= (int)Buttons.Menu;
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
            TouchTapped = 0;
            return true;
        }
    }
}
