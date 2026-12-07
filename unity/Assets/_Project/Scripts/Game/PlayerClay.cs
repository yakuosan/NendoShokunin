using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>主人公の粘土ゲージ（R-CLAY-01）。</summary>
    public class PlayerClay : MonoBehaviour
    {
        public ClayGauge Gauge { get; private set; }

        void Awake()
        {
            Gauge = new ClayGauge(Tune.Data.clay);
        }
    }
}
