using System;
using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>いま話していることを選ぶための、ゲームの進み具合。</summary>
    public struct TalkContext
    {
        public GameProgress Progress;
        public TutorialStep Step;   // 練習の段（村の外では Done）
        public TalkContext(GameProgress progress, TutorialStep step) { Progress = progress; Step = step; }
        public bool Before(TutorialStep s) => Step < s;
        public bool Has(string mold) => Progress != null && Progress.HasMold(mold);
        public bool Restored(string fountain) => Progress != null && Progress.HasFountain(fountain);
    }

    /// <summary>
    /// 村人の会話（R-WORLD-04、設計 4.3、T-113）。
    /// 近づく（2.5m 以内）と頭の上に吹き出し。1ページは3行まで。続きのページは自動で送る（UI_SPEC の決めたこと 5）。
    /// 最後のページを読み終わると消え、いったん離れるまでは出ない（R-UX-07「数秒で消える」）。
    /// 文の表のキー：talk.&lt;村人&gt;.&lt;話題&gt;.&lt;ページ 1〜&gt;。行の区切りは「|」。
    /// </summary>
    public static class TalkRules
    {
        public const float Radius = 2.5f;          // 設計 4.3
        public const float LeaveRadius = 3.5f;     // SPEC-QUESTION: Q024 離れたと数える距離（仕様にない。行き来で点滅しないよう、出る距離より少し遠く）
        public const int MaxLines = 3;             // R-WORLD-04
        // SPEC-QUESTION: Q024 1ページを出しておく時間（仕様にない。読む速さの目安：日本語 1字 0.11秒、英語 1字 0.05秒、2.5〜6秒）
        public const float MinPageSeconds = 2.5f, MaxPageSeconds = 6f, BaseSeconds = 1.2f;
        public const float SecondsPerCharJa = 0.11f, SecondsPerCharEn = 0.05f;

        public static string[] Lines(string page) => page.Split('|');
        public static string Display(string page) => page.Replace("|", "\n");

        public static float PageSeconds(string page, TextTable.Lang lang)
        {
            int n = 0;
            foreach (char c in page) if (c != '|' && c != ' ' && c != '　') n++;
            float per = lang == TextTable.Lang.Ja ? SecondsPerCharJa : SecondsPerCharEn;
            float s = BaseSeconds + n * per;
            return s < MinPageSeconds ? MinPageSeconds : s > MaxPageSeconds ? MaxPageSeconds : s;
        }

        /// <summary>話題（上から順に見て、最初に当てはまるもの）。</summary>
        public sealed class Topic
        {
            public readonly string Id;
            public readonly Func<TalkContext, bool> When;
            public Topic(string id, Func<TalkContext, bool> when) { Id = id; When = when; }
        }

        /// <summary>村人ごとの名前（文の表のキー）と話題。次の目的を伝える。</summary>
        public static readonly Dictionary<string, (string nameKey, Topic[] topics)> Villagers = new Dictionary<string, (string, Topic[])>
        {
            // 親方：村の出発点のそば。練習の間は手ほどき、外に出たら色の泉を頼む
            ["oyakata"] = ("talk.name.oyakata", new[]
            {
                new Topic("scoop", c => c.Before(TutorialStep.Smash)),
                new Topic("tools", c => c.Before(TutorialStep.Done)),
                new Topic("thanks", c => c.Restored("green")),
                new Topic("fountain", c => true),
            }),
            // 井戸の村人：的あての前は的のこと、外に出たら崖の上の泉と番人のこと
            ["well"] = ("talk.name.villager", new[]
            {
                new Topic("target", c => c.Before(TutorialStep.Jump)),
                new Topic("green", c => c.Restored("green")),
                new Topic("guard", c => true),
            }),
            // 門の村人：はしごの型のありか → はしごの使い方 → 色が戻った
            ["gate"] = ("talk.name.villager", new[]
            {
                new Topic("green", c => c.Restored("green")),
                new Topic("ladder_use", c => c.Has("ladder")),
                new Topic("ladder_where", c => true),
            }),
            // 地方1の入口の村人：でか兵の倒し方と、滝の裏の隠れた型
            ["river"] = ("talk.name.villager", new[]
            {
                new Topic("thanks", c => c.Restored("green")),
                new Topic("boss", c => c.Has("ladder")),
                new Topic("river", c => true),
            }),
        };

        public static string TopicFor(string villager, TalkContext c)
        {
            if (!Villagers.TryGetValue(villager, out var v)) return null;
            foreach (var t in v.topics) if (t.When(c)) return t.Id;
            return null;
        }

        /// <summary>話題のページ（文の表に talk.村人.話題.1, .2 … とある分）。</summary>
        public static List<string> Pages(TextTable table, string villager, string topic, TextTable.Lang lang)
        {
            var list = new List<string>();
            for (int i = 1; table.Has($"talk.{villager}.{topic}.{i}"); i++) list.Add(table.Get($"talk.{villager}.{topic}.{i}", lang));
            return list;
        }
    }

    /// <summary>1人の村人の吹き出しの動き（近づく → ページを自動で送る → 消える → 離れるまで待つ）。</summary>
    public sealed class TalkLogic
    {
        public bool Showing { get; private set; }
        public int Page { get; private set; }
        public float PageTime { get; private set; }
        public bool Finished { get; private set; }   // 読み終わった（離れるまで出ない）
        public bool JustOpened { get; private set; }

        /// <summary>pageSeconds：ページごとの出しておく時間。話題が変わったら Reset。</summary>
        public void Tick(float distance, float dt, IReadOnlyList<float> pageSeconds)
        {
            JustOpened = false;
            if (distance > TalkRules.LeaveRadius) { Showing = false; Finished = false; Page = 0; PageTime = 0; return; }
            if (!Showing)
            {
                if (Finished || distance > TalkRules.Radius || pageSeconds == null || pageSeconds.Count == 0) return;
                Showing = true; JustOpened = true; Page = 0; PageTime = 0;
                return;
            }
            PageTime += dt;
            if (PageTime < pageSeconds[Page]) return;
            if (Page + 1 < pageSeconds.Count) { Page++; PageTime = 0; return; }
            Showing = false; Finished = true;
        }

        public void Reset() { Showing = false; Finished = false; Page = 0; PageTime = 0; }
    }
}
