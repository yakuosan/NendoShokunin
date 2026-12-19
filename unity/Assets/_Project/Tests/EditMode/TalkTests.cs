using System.Collections.Generic;
using System.IO;
using Nendo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Nendo.Tests
{
    /// <summary>T-113：村人の会話（R-WORLD-04、設計 4.3）。</summary>
    public class TalkTests
    {
        static TextTable Table() => TextTable.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/text.csv")));

        [Test] // R-WORLD-04：会話は3行以内。吹き出しの幅に収まる（日本語 18字、英語 38字まで）
        public void AllPages_AtMostThreeLines()
        {
            var t = Table();
            int pages = 0;
            foreach (var key in t.Keys)
            {
                if (!key.StartsWith("talk.") || key.StartsWith("talk.name.")) continue;
                pages++;
                foreach (var lang in new[] { TextTable.Lang.Ja, TextTable.Lang.En })
                {
                    var lines = TalkRules.Lines(t.Get(key, lang));
                    Assert.LessOrEqual(lines.Length, TalkRules.MaxLines, $"{key} ({lang})");
                    foreach (var l in lines)
                        Assert.LessOrEqual(l.Length, lang == TextTable.Lang.Ja ? 18 : 38, $"{key} ({lang}) の行が長い：{l}");
                }
            }
            Assert.Greater(pages, 10);
        }

        [Test] // どの村人も、どの話題にも文があり、名前がある
        public void EveryTopic_HasText()
        {
            var t = Table();
            foreach (var kv in TalkRules.Villagers)
            {
                Assert.IsTrue(t.Has(kv.Value.nameKey), kv.Value.nameKey);
                foreach (var topic in kv.Value.topics)
                    Assert.Greater(TalkRules.Pages(t, kv.Key, topic.Id, TextTable.Lang.Ja).Count, 0, $"{kv.Key}.{topic.Id}");
            }
        }

        [Test] // 次の目的を伝える：進み具合で話が変わる
        public void Topic_FollowsProgress()
        {
            var p = new GameProgress();
            Assert.AreEqual("scoop", TalkRules.TopicFor("oyakata", new TalkContext(p, TutorialStep.Move)));
            Assert.AreEqual("tools", TalkRules.TopicFor("oyakata", new TalkContext(p, TutorialStep.Fight)));
            Assert.AreEqual("fountain", TalkRules.TopicFor("oyakata", new TalkContext(p, TutorialStep.Done)));
            Assert.AreEqual("ladder_where", TalkRules.TopicFor("gate", new TalkContext(p, TutorialStep.Done)));
            Assert.AreEqual("river", TalkRules.TopicFor("river", new TalkContext(p, TutorialStep.Done)));
            p.UnlockMold("ladder");
            Assert.AreEqual("ladder_use", TalkRules.TopicFor("gate", new TalkContext(p, TutorialStep.Done)));
            Assert.AreEqual("boss", TalkRules.TopicFor("river", new TalkContext(p, TutorialStep.Done)));
            p.RestoreFountain("green");
            Assert.AreEqual("thanks", TalkRules.TopicFor("oyakata", new TalkContext(p, TutorialStep.Done)));
            Assert.AreEqual("green", TalkRules.TopicFor("gate", new TalkContext(p, TutorialStep.Done)));
            Assert.AreEqual("thanks", TalkRules.TopicFor("river", new TalkContext(p, TutorialStep.Done)));
            Assert.IsNull(TalkRules.TopicFor("nobody", new TalkContext(p, TutorialStep.Done)));
        }

        [Test] // 近づく（2.5m 以内）と出る → 自動でページを送る → 読み終わると消える → 離れるまで出ない
        public void Logic_ShowsAdvancesAndHides()
        {
            var secs = new List<float> { 3f, 2f };
            var l = new TalkLogic();
            l.Tick(3f, 0.1f, secs);
            Assert.IsFalse(l.Showing, "2.5m より遠いと出ない");
            l.Tick(2.4f, 0.1f, secs);
            Assert.IsTrue(l.Showing);
            Assert.IsTrue(l.JustOpened);
            Assert.AreEqual(0, l.Page);
            for (int i = 0; i < 29; i++) l.Tick(3f, 0.1f, secs);   // 少し下がっても（3.5m まで）続く
            Assert.AreEqual(0, l.Page);
            l.Tick(3f, 0.2f, secs);
            Assert.AreEqual(1, l.Page, "3秒で次のページ（ボタンなしで送る）");
            for (int i = 0; i < 21; i++) l.Tick(1f, 0.1f, secs);
            Assert.IsFalse(l.Showing, "読み終わると消える（R-UX-07）");
            Assert.IsTrue(l.Finished);
            l.Tick(1f, 1f, secs);
            Assert.IsFalse(l.Showing, "そばにいても、もう一度は出ない");
            l.Tick(4f, 0.1f, secs);
            l.Tick(2f, 0.1f, secs);
            Assert.IsTrue(l.Showing, "いったん離れて戻ると、また話す");
        }

        [Test] // ページを出しておく時間は、文の長さで 2.5〜6秒
        public void PageSeconds_ByLength()
        {
            Assert.AreEqual(TalkRules.MinPageSeconds, TalkRules.PageSeconds("はい", TextTable.Lang.Ja));
            Assert.AreEqual(TalkRules.MaxPageSeconds, TalkRules.PageSeconds(new string('あ', 80), TextTable.Lang.Ja));
            float ja = TalkRules.PageSeconds("崖の上に、色の泉があるよ。|でも、でっかい にごり兵が|守っているんだ…", TextTable.Lang.Ja);
            Assert.That(ja, Is.InRange(4f, 6f));
            float en = TalkRules.PageSeconds("There's a color fountain up the cliff.|But a giant Murk soldier|is guarding it...", TextTable.Lang.En);
            Assert.That(en, Is.InRange(4f, 6f));
        }
    }
}
