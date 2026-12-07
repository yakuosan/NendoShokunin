using NUnit.Framework;
using Nendo.Core;

namespace Nendo.Tests
{
    public class TouchLayoutTests
    {
        [Test] // R-UX-02：常に出るボタンは、使う・こねる・ジャンプの3つと、メニュー1つだけ
        public void Buttons_AreThreeActionsPlusMenu()
        {
            Assert.AreEqual(4, TouchLayout.Buttons.Length);
            int actions = 0, menu = 0;
            foreach (var b in TouchLayout.Buttons)
            {
                if (b.Zone == TouchZone.Menu) menu++;
                else if (b.Zone == TouchZone.Use || b.Zone == TouchZone.Knead || b.Zone == TouchZone.Jump) actions++;
                else Assert.Fail("ほかのボタンがある: " + b.Zone);
            }
            Assert.AreEqual(3, actions);
            Assert.AreEqual(1, menu);
        }

        [Test] // R-UX-10：ボタンは直径 140px 以上、右半分にあり、重ならない
        public void Buttons_AreBigEnough_OnRight_NotOverlapping()
        {
            var bs = TouchLayout.Buttons;
            for (int i = 0; i < bs.Length; i++)
            {
                Assert.GreaterOrEqual(bs[i].Diameter, 140f, bs[i].Zone.ToString());
                Assert.Less(bs[i].FromRight + bs[i].Diameter / 2, TouchLayout.RefW / 2, "右半分");
                Assert.GreaterOrEqual(bs[i].FromRight - bs[i].Diameter / 2, 0f, "画面の中");
                Assert.LessOrEqual(bs[i].FromBottom + bs[i].Diameter / 2, TouchLayout.RefH, "画面の中");
                for (int j = i + 1; j < bs.Length; j++)
                {
                    float dx = bs[i].FromRight - bs[j].FromRight, dy = bs[i].FromBottom - bs[j].FromBottom;
                    float need = (bs[i].Diameter + bs[j].Diameter) / 2 * TouchLayout.HitSlop;
                    Assert.Greater(dx * dx + dy * dy, need * need, $"{bs[i].Zone} と {bs[j].Zone} が近すぎる");
                }
            }
        }

        [Test] // 設計 4：左半分はスティック、右半分は視点、ボタンの上はそのボタン
        public void Classify_Zones()
        {
            float w = 2340, h = 1080; // 横長のスマホ
            Assert.AreEqual(TouchZone.Stick, TouchLayout.Classify(300, 400, w, h));
            Assert.AreEqual(TouchZone.Look, TouchLayout.Classify(1500, 700, w, h));
            foreach (var b in TouchLayout.Buttons)
            {
                TouchLayout.Center(b, w, h, out var x, out var y);
                Assert.AreEqual(b.Zone, TouchLayout.Classify(x, y, w, h), b.Zone.ToString());
            }
            // 小さい画面でも同じ割り当て
            foreach (var b in TouchLayout.Buttons)
            {
                TouchLayout.Center(b, 800, 360, out var x, out var y);
                Assert.AreEqual(b.Zone, TouchLayout.Classify(x, y, 800, 360), b.Zone.ToString());
            }
        }

        [Test]
        public void Stick_IsClampedToOne()
        {
            TouchLayout.StickValue(0, 1000, 1080, out var mx, out var my);
            Assert.AreEqual(0f, mx, 1e-5f);
            Assert.AreEqual(1f, my, 1e-5f);
            TouchLayout.StickValue(60, 0, 1080, out mx, out my);
            Assert.AreEqual(0.5f, mx, 1e-5f);
        }
    }
}
