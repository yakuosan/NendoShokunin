using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 自動の狙い（T-012、R-INPUT-01, 02）。毎ステップ、今狙う相手を決める（印を出すため）。
    /// 「使う」を押したときは、PlayerToolUse がその場で Evaluate を呼ぶ。
    /// </summary>
    public class PlayerAim : MonoBehaviour, ISimulated
    {
        public ITargetable Current { get; private set; }
        readonly List<AutoAimRules.Candidate> buf = new List<AutoAimRules.Candidate>();
        readonly List<ITargetable> map = new List<ITargetable>();

        void Start() => SimLoop.Instance?.Register(this);
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt) => Current = Evaluate(input.camYaw);

        public ITargetable Evaluate(float camYaw)
        {
            buf.Clear();
            map.Clear();
            var scene = gameObject.scene;
            foreach (var t in Targets.All)
            {
                if (!(t is Component c) || c == null || c.gameObject.scene != scene) continue;
                var p = t.AimPoint;
                buf.Add(new AutoAimRules.Candidate(p.x, p.z, t.Alive));
                map.Add(t);
            }
            var pos = transform.position;
            int i = AutoAimRules.Pick(pos.x, pos.z, camYaw, buf, Tune.Data.aim);
            return i < 0 ? null : map[i];
        }
    }
}
