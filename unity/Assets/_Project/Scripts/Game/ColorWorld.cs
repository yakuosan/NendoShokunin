using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 色を奪われた世界と、色が戻る演出（T-105、R-WORLD-03、R-ART-02、設計 7.3）。
    /// 色の輪の広がりは固定ステップで進め（ゲームの中身）、毎フレーム、その半径を質感に渡す。
    /// </summary>
    public class ColorWorld : MonoBehaviour, ISimulated
    {
        public static ColorWorld Instance { get; private set; }
        public ColorRestoreLogic Logic { get; } = new ColorRestoreLogic();
        public bool GreyWorld = true;          // 色を奪われた世界の決まりを使うか
        public float Edge = 6f;                // 境目のぼかしの幅（m）SPEC-QUESTION: Q016 仕様にない。仮の値
        public static System.Action<Vector3> OnRestored;

        static readonly int SpotsId = Shader.PropertyToID("_ColorSpots");
        static readonly int GlowId = Shader.PropertyToID("_ColorSpotGlow");
        static readonly int GreyOnId = Shader.PropertyToID("_NendoGreyOn");
        static readonly int EdgeId = Shader.PropertyToID("_ColorEdge");
        readonly Vector4[] spots = new Vector4[ColorRestoreLogic.MaxSpots];
        readonly Vector4[] glows = new Vector4[ColorRestoreLogic.MaxSpots];

        void Awake() => Instance = this;
        void Start() => SimLoop.Instance?.Register(this);
        void OnDisable()
        {
            SimLoop.Instance?.Unregister(this);
            Shader.SetGlobalFloat(GreyOnId, 0f);   // ほかの場面に灰色が残らないように
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>色の泉を取り戻した。泉から radius まで、4秒かけて色が広がる。</summary>
        public bool Restore(string springId, Vector3 at, float radius, bool instant = false)
        {
            if (!Logic.Restore(springId, at.x, at.z, radius, instant)) return false;
            if (!instant)
            {
                Fx.RaiseColorReturn(at);
                OnRestored?.Invoke(at);
            }
            Push();
            return true;
        }

        public void SimStep(in InputFrame input, float dt) => Logic.Step(dt);

        void LateUpdate() => Push();

        public void Push()
        {
            for (int i = 0; i < spots.Length; i++) { spots[i] = Vector4.zero; glows[i] = Vector4.zero; }
            for (int i = 0; i < Logic.Spots.Count && i < spots.Length; i++)
            {
                var s = Logic.Spots[i];
                spots[i] = new Vector4(s.X, 0, s.Z, s.Radius);
                glows[i] = new Vector4(s.Done ? 0 : 1, 0, 0, 0);
            }
            Shader.SetGlobalVectorArray(SpotsId, spots);
            Shader.SetGlobalVectorArray(GlowId, glows);
            Shader.SetGlobalFloat(GreyOnId, GreyWorld ? 1f : 0f);
            Shader.SetGlobalFloat(EdgeId, Edge);
        }
    }
}
