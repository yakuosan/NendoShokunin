using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>
    /// 進み具合（R-SAVE-01, 03、設計 9）：持っている型、取ったしずく、取り戻した色の泉、最後に触った粘土の泉。
    /// 保存（T-114）はこの中身を書き出す。
    /// </summary>
    public sealed class GameProgress
    {
        public const int TotalFountains = 4;   // 色の泉 各20%
        public const int TotalDrops = 20;      // 色のしずく 各1%

        readonly HashSet<string> molds = new HashSet<string>(Molds.Starting);
        readonly HashSet<string> drops = new HashSet<string>();
        readonly HashSet<string> fountains = new HashSet<string>();
        public string LastSpring;
        // 地図（R-UI-04）：行ったことのある地方と、触れた粘土の泉
        readonly HashSet<string> regions = new HashSet<string> { "0" };
        readonly HashSet<string> springs = new HashSet<string>();
        public IEnumerable<string> VisitedRegions => regions;
        public IEnumerable<string> TouchedSprings => springs;
        public bool Visited(string region) => regions.Contains(region);
        public bool Touched(string spring) => springs.Contains(spring);
        public bool Visit(string region) => !string.IsNullOrEmpty(region) && regions.Add(region);
        public bool TouchSpring(string spring) => !string.IsNullOrEmpty(spring) && springs.Add(spring);
        // そのほかの記録（R-SAVE-02）
        public int EnemiesDefeated;
        public int ToolsMade;
        public float PlaySeconds;
        /// <summary>にごり王を倒した（エンディングを見た。T-204）。</summary>
        public bool Cleared;

        public IEnumerable<string> OwnedMolds => molds;
        public IEnumerable<string> RestoredFountains => fountains;
        public IEnumerable<string> CollectedDrops => drops;
        public int DropCount => drops.Count;
        public int FountainCount => fountains.Count;
        public int MoldCount => molds.Count;

        public bool HasMold(string id) => molds.Contains(id);
        public bool HasDrop(string id) => drops.Contains(id);
        public bool HasFountain(string id) => fountains.Contains(id);

        /// <summary>はじめて取ったときだけ true。</summary>
        public bool UnlockMold(string id) => Molds.IndexOf(id) >= 0 && molds.Add(id);
        public bool CollectDrop(string id) => drops.Count < TotalDrops ? drops.Add(id) : false;
        public bool RestoreFountain(string id) => fountains.Count < TotalFountains ? fountains.Add(id) : false;

        /// <summary>取り戻した色の割合（%）。泉 20% × 4、しずく 1% × 20。</summary>
        public int ColorPercent => fountains.Count * 20 + drops.Count;
    }
}
