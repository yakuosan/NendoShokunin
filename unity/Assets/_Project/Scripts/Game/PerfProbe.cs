using System.Collections;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Nendo.Game
{
    /// <summary>
    /// 1フレームの処理の時間を測る（T-016、R-TECH-06）。最初の Update から、描き終わりまで。
    /// 5秒ごとに「平均・最大の時間」と「描いた回数」をコンソールに出す。
    /// 16.7ms 以下なら 60fps、33.3ms 以下なら 30fps を出せる計算になる。
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public class PerfProbe : MonoBehaviour
    {
        readonly Stopwatch sw = new Stopwatch();
        double sum, max;
        int frames;
        float windowStart;

        void Start()
        {
            windowStart = Time.realtimeSinceStartup;
            StartCoroutine(EndOfFrame());
        }

        void Update() => sw.Restart();

        IEnumerator EndOfFrame()
        {
            var wait = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;
                double ms = sw.Elapsed.TotalMilliseconds;
                sum += ms;
                if (ms > max) max = ms;
                frames++;
                float now = Time.realtimeSinceStartup;
                if (now - windowStart >= 5f)
                {
                    Debug.Log($"[perf] frames {frames} in {now - windowStart:F1}s  cpu avg {sum / frames:F2}ms  max {max:F2}ms  screen {Screen.width}x{Screen.height}");
                    sum = max = 0;
                    frames = 0;
                    windowStart = now;
                }
            }
        }
    }
}
