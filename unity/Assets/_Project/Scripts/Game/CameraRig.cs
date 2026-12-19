using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 試作用の三人称カメラ（見た目だけ。ゲームの結果には関わらない）。
    /// ⑥ で Cinemachine に置き換える（設計 1.3）。
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public Transform Target;
        public float Distance = 5.5f;   // SPEC-QUESTION: Q003 カメラの距離と高さ（仕様にない。仮の値）
        public float Height = 1.4f;
        Vector3 smoothPos;
        Transform follow;
        static float trauma;   // 画面の揺れ（T-015）。0〜1。見た目だけ

        public static void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        void LateUpdate()
        {
            if (!Target || SimLoop.Instance == null) return;
            // 向き：本物の操作なら毎フレームの値（マウスはフレームごとに足している）。再生のときは使った入力
            var input = SimLoop.Instance.LastInput;
            float yaw = input.camYaw, pitch = input.camPitch;
            if (SimLoop.Instance.Source is LiveInput live) { yaw = live.Yaw; pitch = live.Pitch; }
            var rot = Quaternion.Euler(pitch, yaw, 0);
            // 位置：ステップのあいだで混ぜた見た目（Smooth）を追う
            if (follow == null || follow.parent != Target) { var s = Target.Find("Smooth"); follow = s != null ? s : Target; }
            var focus = follow.position + Vector3.up * Height;
            var want = focus - rot * Vector3.forward * Distance;
            // 壁にめりこまない
            if (Physics.SphereCast(focus, 0.25f, (want - focus).normalized, out var hit, Distance, ~0, QueryTriggerInteraction.Ignore))
                want = focus + (want - focus).normalized * Mathf.Max(0.8f, hit.distance - 0.1f);
            smoothPos = smoothPos == Vector3.zero ? want : Vector3.Lerp(smoothPos, want, 1f - Mathf.Exp(-12f * Time.deltaTime));
            var rotLook = Quaternion.LookRotation(focus - smoothPos);
            if (trauma > 0)
            {
                float s = trauma * trauma, t = Time.unscaledTime * 25f;
                var shakeEuler = new Vector3(Mathf.PerlinNoise(t, 1.3f) - 0.5f, Mathf.PerlinNoise(2.1f, t) - 0.5f, Mathf.PerlinNoise(t, 7.7f) - 0.5f) * (6f * s);
                rotLook *= Quaternion.Euler(shakeEuler);
                trauma = Mathf.Max(0, trauma - 1.8f * Time.deltaTime);
            }
            transform.SetPositionAndRotation(smoothPos, rotLook);
        }
    }
}
