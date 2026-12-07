using System.Collections.Generic;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>自動の狙いの相手になるもの（敵、的）。</summary>
    public interface ITargetable : IHittable
    {
        /// <summary>狙う点（体のまん中）。</summary>
        Vector3 AimPoint { get; }
        /// <summary>印を出す高さ（頭の上）。</summary>
        Vector3 MarkerPoint { get; }
    }

    /// <summary>狙える相手の一覧。登録した順に並ぶ（結果を毎回同じにするため）。</summary>
    public static class Targets
    {
        static readonly List<ITargetable> all = new List<ITargetable>();
        public static IReadOnlyList<ITargetable> All => all;
        public static void Add(ITargetable t) { if (!all.Contains(t)) all.Add(t); }
        public static void Remove(ITargetable t) => all.Remove(t);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnLoad() => all.Clear();
    }
}
