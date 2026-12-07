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

        void LateUpdate()
        {
            if (!Target || SimLoop.Instance == null) return;
            var input = SimLoop.Instance.LastInput;
            var rot = Quaternion.Euler(input.camPitch, input.camYaw, 0);
            var focus = Target.position + Vector3.up * Height;
            var want = focus - rot * Vector3.forward * Distance;
            // 壁にめりこまない
            if (Physics.SphereCast(focus, 0.25f, (want - focus).normalized, out var hit, Distance, ~0, QueryTriggerInteraction.Ignore))
                want = focus + (want - focus).normalized * Mathf.Max(0.8f, hit.distance - 0.1f);
            smoothPos = smoothPos == Vector3.zero ? want : Vector3.Lerp(smoothPos, want, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            transform.SetPositionAndRotation(smoothPos, Quaternion.LookRotation(focus - smoothPos));
        }
    }
}
