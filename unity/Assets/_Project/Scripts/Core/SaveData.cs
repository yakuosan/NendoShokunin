using System;
using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>
    /// 保存データ（設計 9、R-SAVE-03、T-114）。PlayerPrefs に JSON で入れる（WebGL では IndexedDB に入る）。
    /// 設計 9 の形から変えた所：色の泉は「取り戻した泉の名前の並び」にした（JsonUtility は辞書を書けないため。中身は同じ）。
    /// 練習は「終わった段の名前の並び」（tutorialSeen）。
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        [Serializable] public class Tool { public string type = ""; public int size; public int usesLeft; }
        [Serializable] public class Stats { public int enemies; public int toolsMade; public float playSeconds; }
        [Serializable]
        public class Settings
        {
            public string lang = "";        // "" はブラウザの言語で決める（T-116）
            public float bgm = 0.7f, se = 0.8f, look = 1f;
            public string quality = "auto";
        }

        public int version = CurrentVersion;
        public string lastSpring = "";
        public int hearts = 3;
        public int clay;
        public Tool heldTool = new Tool();
        public List<string> molds = new List<string>();
        public List<string> fountains = new List<string>();
        public List<string> drops = new List<string>();
        public List<string> regions = new List<string>();   // 行ったことのある地方（地図）。T-115 で足した
        public List<string> springs = new List<string>();   // 触れた粘土の泉（地図）。T-115 で足した
        public Stats stats = new Stats();
        public List<string> tutorialSeen = new List<string>();
        public bool cleared;                                 // にごり王を倒した（T-204 で足した。古い保存では false）
        public Settings settings = new Settings();

        public bool TutorialDone => tutorialSeen.Contains(TutorialStep.Exit.ToString().ToLowerInvariant());
    }

    /// <summary>保存データの読み書き先（ゲームでは PlayerPrefs、テストではメモリ）。</summary>
    public interface ISaveStore
    {
        string Read();
        void Write(string json);
        void Delete();
    }

    public sealed class MemorySaveStore : ISaveStore
    {
        public string Json;
        public int Writes;
        public string Read() => Json;
        public void Write(string json) { Json = json; Writes++; }
        public void Delete() => Json = null;
    }

    public enum LoadStatus { None, Ok, Broken, OtherVersion }

    /// <summary>保存データと、ゲームの進み具合（GameProgress）の行き来。壊れた値は直すか、捨てる。
    /// JSON への書き出しと読み込みは Unity の JsonUtility で行う（Nendo.Game の SaveSystem）。</summary>
    public static class SaveCodec
    {
        /// <summary>読んだデータを確かめる。版が違えば OtherVersion、ありえない形なら Broken（どちらも「はじめから」）。
        /// 範囲の外の値は直す。</summary>
        public static LoadStatus Check(SaveData d, int maxHearts, int maxClay, out SaveData data)
        {
            data = null;
            if (d == null) return LoadStatus.Broken;
            if (d.version != SaveData.CurrentVersion) return d.version > 0 ? LoadStatus.OtherVersion : LoadStatus.Broken;
            // 値を正しい範囲へ（手で書きかえられた、途中で切れた などに備える）
            d.lastSpring = d.lastSpring ?? "";
            d.hearts = Math.Max(1, Math.Min(maxHearts, d.hearts));
            d.clay = Math.Max(0, Math.Min(maxClay, d.clay));
            d.molds = Filter(d.molds, m => Molds.IndexOf(m) >= 0, Molds.Ring.Length);
            d.fountains = Filter(d.fountains, f => !string.IsNullOrEmpty(f), GameProgress.TotalFountains);
            d.drops = Filter(d.drops, s => !string.IsNullOrEmpty(s), GameProgress.TotalDrops);
            d.tutorialSeen = Filter(d.tutorialSeen, s => !string.IsNullOrEmpty(s), 16);
            d.regions = Filter(d.regions, s => !string.IsNullOrEmpty(s), 8);
            d.springs = Filter(d.springs, s => !string.IsNullOrEmpty(s), 32);
            if (d.heldTool == null || Molds.IndexOf(d.heldTool.type) < 0 || d.heldTool.size < 0 || d.heldTool.size > 2 || d.heldTool.usesLeft == 0)
                d.heldTool = new SaveData.Tool();
            if (d.stats == null) d.stats = new SaveData.Stats();
            if (d.settings == null) d.settings = new SaveData.Settings();
            data = d;
            return LoadStatus.Ok;
        }

        static List<string> Filter(List<string> src, Func<string, bool> ok, int max)
        {
            var list = new List<string>();
            if (src == null) return list;
            foreach (var s in src) if (ok(s) && !list.Contains(s) && list.Count < max) list.Add(s);
            return list;
        }

        /// <summary>いまの状態を保存データにする。</summary>
        public static SaveData Capture(GameProgress p, int hearts, int clay, ToolInstance held, TutorialStep tutorial, SaveData.Settings settings = null)
        {
            var d = new SaveData
            {
                lastSpring = p.LastSpring ?? "",
                hearts = hearts,
                clay = clay,
                molds = new List<string>(p.OwnedMolds),
                fountains = new List<string>(p.RestoredFountains),
                drops = new List<string>(p.CollectedDrops),
                regions = new List<string>(p.VisitedRegions),
                springs = new List<string>(p.TouchedSprings),
                stats = new SaveData.Stats { enemies = p.EnemiesDefeated, toolsMade = p.ToolsMade, playSeconds = p.PlaySeconds },
                settings = settings ?? new SaveData.Settings(),
                cleared = p.Cleared,
            };
            d.molds.Sort(string.CompareOrdinal);
            d.fountains.Sort(string.CompareOrdinal);
            d.drops.Sort(string.CompareOrdinal);
            d.regions.Sort(string.CompareOrdinal);
            d.springs.Sort(string.CompareOrdinal);
            if (held != null) d.heldTool = new SaveData.Tool { type = held.type, size = held.size, usesLeft = held.usesLeft };
            for (var s = TutorialStep.Move; s < tutorial && s < TutorialStep.Done; s++) d.tutorialSeen.Add(s.ToString().ToLowerInvariant());
            return d;
        }

        /// <summary>保存データを、進み具合に入れる（新しい GameProgress に）。</summary>
        public static void Apply(SaveData d, GameProgress p)
        {
            foreach (var m in d.molds) p.UnlockMold(m);
            foreach (var f in d.fountains) p.RestoreFountain(f);
            foreach (var s in d.drops) p.CollectDrop(s);
            p.LastSpring = d.lastSpring;
            foreach (var r in d.regions) p.Visit(r);
            foreach (var s in d.springs) p.TouchSpring(s);
            if (!string.IsNullOrEmpty(d.lastSpring)) p.TouchSpring(d.lastSpring);
            p.EnemiesDefeated = d.stats.enemies;
            p.ToolsMade = d.stats.toolsMade;
            p.PlaySeconds = d.stats.playSeconds;
            p.Cleared = d.cleared;
        }

        public static ToolInstance HeldTool(SaveData d) =>
            d.heldTool != null && !string.IsNullOrEmpty(d.heldTool.type) ? new ToolInstance(d.heldTool.type, d.heldTool.size, d.heldTool.usesLeft) : null;
    }
}
