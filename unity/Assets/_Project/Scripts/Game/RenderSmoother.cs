using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 見た目のなめらかさ（カメラのガクガク対策）。ゲームは固定ステップ（50回/秒）で進み、画面は 60回/秒などで描くので、
    /// そのままだと主人公がフレームごとに「2ステップ進む・止まる」をくり返して見える。
    /// 直前の2つのステップの位置と向きのあいだを、次のステップまでの進み具合（SimLoop.Alpha）で混ぜて、見た目の子（Smooth）だけを動かす。
    /// 当たりと物理は親（主人公の体）のまま。ゲームの結果は変わらない。
    /// </summary>
    [DefaultExecutionOrder(-100)]   // カメラ（CameraRig）より先に動かす
    public class RenderSmoother : MonoBehaviour, ISimulated
    {
        public Transform Smooth;
        public const float SnapDistance = 3f;   // これより大きく動いたら（復活など）混ぜずに飛ぶ
        Rigidbody body;
        Vector3 prevPos, curPos;
        Quaternion prevRot = Quaternion.identity, curRot = Quaternion.identity;
        bool has;

        void Start()
        {
            body = GetComponent<Rigidbody>();
            prevPos = curPos = Pos();   // はじめから混ぜる（最初のステップの前後で見た目が戻らないように）
            prevRot = curRot = Rot();
            has = true;
            SimLoop.Instance?.Register(this);
            started = true;
        }

        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        /// <summary>ステップの始め（物理で動く前）の位置 = 1つ前のステップの終わり。</summary>
        public void SimStep(in InputFrame input, float dt)
        {
            prevPos = Pos();
            prevRot = Rot();
            has = true;
        }

        Vector3 Pos() => body != null ? body.position : transform.position;
        Quaternion Rot() => body != null ? body.rotation : transform.rotation;

        void LateUpdate()
        {
            var loop = SimLoop.Instance;
            if (loop != null) Apply(loop.Alpha);
        }

        /// <summary>見た目を、1つ前と今のステップのあいだの a（0〜1）の所に置く。テストからも呼ぶ。</summary>
        public void Apply(float a)
        {
            if (Smooth == null) return;
            curPos = Pos();
            curRot = Rot();
            if (!has || (curPos - prevPos).sqrMagnitude > SnapDistance * SnapDistance)
            {
                Smooth.localPosition = Vector3.zero;
                Smooth.localRotation = Quaternion.identity;
                return;
            }
            var pos = Vector3.Lerp(prevPos, curPos, a);
            var rot = Quaternion.Slerp(prevRot, curRot, a);
            Smooth.SetPositionAndRotation(pos, rot);
        }

        /// <summary>主人公の見た目を、Smooth の下へ入れる（Greybox.SpawnPlayer から）。</summary>
        public static Transform Attach(GameObject player)
        {
            var smooth = new GameObject("Smooth").transform;
            smooth.SetParent(player.transform, false);
            player.AddComponent<RenderSmoother>().Smooth = smooth;
            return smooth;
        }
    }
}
