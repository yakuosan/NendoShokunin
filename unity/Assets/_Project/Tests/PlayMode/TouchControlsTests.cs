using System.Collections;
using NUnit.Framework;
using Nendo.Core;
using Nendo.Game;
using Nendo.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>T-008：指で触ったときに、PC と同じ入力になるか（Input System のテスト用の指を使う）。</summary>
    public class TouchControlsTests : InputTestFixture
    {
        Touchscreen ts;
        LiveInput live;
        GameObject go;

        public override void Setup()
        {
            base.Setup();
            ts = InputSystem.AddDevice<Touchscreen>();
            live = new LiveInput();
            go = new GameObject("TouchControls");
            var tc = go.AddComponent<TouchControls>();
            tc.Live = live;
            tc.ForceVisible = true;
        }

        public override void TearDown()
        {
            Object.Destroy(go);
            base.TearDown();
        }

        Vector2 ButtonCenter(TouchZone z)
        {
            foreach (var b in TouchLayout.Buttons)
                if (b.Zone == z)
                {
                    TouchLayout.Center(b, Screen.width, Screen.height, out var x, out var y);
                    return new Vector2(x, y);
                }
            throw new System.ArgumentException();
        }

        [UnityTest] // 左半分をなぞると、スティックで前に進む
        public IEnumerator LeftHalf_Drag_IsStick()
        {
            yield return null;
            var start = new Vector2(Screen.width * 0.15f, Screen.height * 0.3f);
            BeginTouch(1, start);
            yield return null;
            MoveTouch(1, start + new Vector2(0, Screen.height * 0.3f));
            yield return null;
            live.TryNext(out var f);
            Assert.Greater(f.moveY, 0.9f);
            Assert.AreEqual(0f, f.moveX, 0.05f);
            EndTouch(1, start);
            yield return null;
            live.TryNext(out f);
            Assert.AreEqual(0f, f.moveY, 1e-4f, "指を離すと止まる");
        }

        [UnityTest] // 右半分をなぞると、見回す
        public IEnumerator RightHalf_Drag_IsLook()
        {
            yield return null;
            var start = new Vector2(Screen.width * 0.6f, Screen.height * 0.6f);
            BeginTouch(2, start);
            yield return null;
            MoveTouch(2, start + new Vector2(Screen.width * 0.1f, 0));
            yield return null;
            live.TryNext(out var f);
            Assert.Greater(f.camYaw, 1f);
            EndTouch(2, start);
            yield return null;
        }

        [UnityTest] // ボタン：使う・ジャンプ。一瞬のタップも取りこぼさない
        public IEnumerator Buttons_PressAndTap()
        {
            yield return null;
            var use = ButtonCenter(TouchZone.Use);
            BeginTouch(3, use);
            yield return null;
            live.TryNext(out var f);
            Assert.IsTrue(f.Has(Buttons.Use));
            EndTouch(3, use);
            yield return null;
            live.TryNext(out f);
            Assert.IsFalse(f.Has(Buttons.Use));

            // 同じフレームの間に押して離しても、次のステップでジャンプになる
            var jump = ButtonCenter(TouchZone.Jump);
            BeginTouch(4, jump, queueEventOnly: true);
            EndTouch(4, jump, queueEventOnly: true);
            yield return null;
            live.TryNext(out f);
            Assert.IsTrue(f.Has(Buttons.Jump), "一瞬のタップを取りこぼさない");
            live.TryNext(out f);
            Assert.IsFalse(f.Has(Buttons.Jump), "1回だけ");
        }

        [UnityTest] // R-UX-05：こねるを押したまま指をすべらせると、型を選ぶ量になる（視点は動かない）
        public IEnumerator Knead_Slide_SelectsMold()
        {
            yield return null;
            var k = ButtonCenter(TouchZone.Knead);
            BeginTouch(5, k);
            yield return null;
            live.TryNext(out var f0);
            MoveTouch(5, k + new Vector2(80, 60));
            yield return null;
            live.TryNext(out var f);
            Assert.IsTrue(f.Has(Buttons.Knead));
            Assert.Greater(f.selX + f.selY, 50f);
            Assert.AreEqual(f0.camYaw, f.camYaw, 1e-4f, "こねる中の指は視点を動かさない");
            EndTouch(5, k);
            yield return null;
        }
    }
}
