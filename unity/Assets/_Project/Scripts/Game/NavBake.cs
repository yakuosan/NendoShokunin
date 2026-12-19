using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Nendo.Game
{
    /// <summary>
    /// 敵が歩ける所（NavMesh）を、地方ごとに焼く（T-120、AI Navigation 1.1.6）。
    /// 地方の形はプログラムで作るので、作り終わったときに、その地方の当たり（地面・壁・家・柵・岩）から焼く。
    /// 主人公・敵・拾う物・置いた道具は焼く材料に入れない（NavMeshModifier で外す）。
    /// 地方をしまうと（SetActive）、その地方の歩ける所も消え、出し直すとまた使える（NavMeshSurface の決まり）。
    /// </summary>
    public static class NavBake
    {
        public const float VoxelSize = 0.15f;   // SPEC-QUESTION: Q026 焼く細かさ（仕様にない。歩く道の幅と、焼く時間の兼ね合い）

        public static float LastBakeMs { get; private set; }

        public static NavMeshSurface Bake(Transform root)
        {
            var s = root.GetComponent<NavMeshSurface>();
            if (s == null) s = root.gameObject.AddComponent<NavMeshSurface>();
            s.collectObjects = CollectObjects.Children;
            s.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            s.overrideVoxelSize = true;
            s.voxelSize = VoxelSize;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            s.BuildNavMesh();
            LastBakeMs = (float)sw.Elapsed.TotalMilliseconds;
            Debug.Log($"[nav] baked {root.name} in {LastBakeMs:F1}ms");
            return s;
        }

        /// <summary>この物は、歩ける所を焼く材料に入れない（動く物）。</summary>
        public static void Ignore(GameObject go)
        {
            var m = go.GetComponent<NavMeshModifier>();
            if (m == null) m = go.AddComponent<NavMeshModifier>();
            m.ignoreFromBuild = true;
        }

        static readonly NavMeshPath path = new NavMeshPath();

        /// <summary>
        /// from から to への、次に向かう所（曲がり角）。歩ける所がない・道が見つからないときは false（まっすぐ向かう）。
        /// </summary>
        public static bool NextCorner(Vector3 from, Vector3 to, out Vector3 corner)
        {
            corner = to;
            if (!NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(to, out var b, 2.5f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid) return false;
            var cs = path.corners;
            for (int i = 1; i < cs.Length; i++)
            {
                var d = cs[i] - from; d.y = 0;
                if (d.sqrMagnitude > 0.3f * 0.3f) { corner = cs[i]; return true; }
            }
            corner = cs.Length > 0 ? cs[cs.Length - 1] : to;
            return true;
        }
    }
}
