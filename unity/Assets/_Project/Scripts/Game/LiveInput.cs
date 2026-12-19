using Nendo.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nendo.Game
{
    /// <summary>本物の操作（PC：WASD・マウス・Space・左右クリック・Esc）を InputFrame にする（設計 4）。</summary>
    /// <summary>毎フレーム呼ぶ入力（ステップの間に押されたキーをためておく）。</summary>
    public interface IPerFrameInput { void Poll(); }

    public class LiveInput : IInputSource, IPerFrameInput
    {
        int pendingPick, pendingWheel;
        Vector2 pendingSel;

        /// <summary>数字キー（1〜9）とホイールを、次のステップまでためる（こねる間は時間がゆっくりで、ステップの間が長い）。</summary>
        public void Poll()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < 9; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) pendingPick = i + 1;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                // マウスの動き：こねる間は型を選ぶ量、それ以外は見回す（毎フレーム足す。カメラも毎フレームこの向きを使う）
                var d = mouse.delta.ReadValue();
                if (mouse.rightButton.isPressed) pendingSel += d;
                else
                {
                    var look = d * LookSensitivity * 10f;
                    Yaw += look.x * 0.1f;
                    Pitch = Mathf.Clamp(Pitch - look.y * 0.1f, -20f, 60f);
                }
                float s = mouse.scroll.ReadValue().y;
                if (s > 0.01f) pendingWheel -= 1;        // ホイールを上へ：前の型（円形メニューを反時計回り）
                else if (s < -0.01f) pendingWheel += 1;  // 下へ：次の型
            }
        }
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
                // マウスの動きは Poll で毎フレームためてある（見回すのは Yaw・Pitch に足し済み）
                bool knead = Held(mouse.rightButton);
                sel += pendingSel;
                pendingSel = Vector2.zero;
                if (Held(mouse.leftButton)) buttons |= (int)Buttons.Use;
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
            f.pick = pendingPick;
            f.wheel = System.Math.Sign(pendingWheel);
            pendingPick = 0;
            pendingWheel = 0;
            return true;
        }
    }
}
