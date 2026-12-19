using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>固定ステップで進むもの。登録した順に、毎ステップ呼ばれる。</summary>
    public interface ISimulated
    {
        void SimStep(in InputFrame input, float dt);
    }

    /// <summary>入力の出どころ（本物の操作か、記録の再生か）。</summary>
    public interface IInputSource
    {
        bool TryNext(out InputFrame frame);
    }

    /// <summary>
    /// ゲーム全体を固定ステップ（0.02秒）で進める（R-TECH-04、設計 10）。
    /// ゆっくりにするときも 1ステップの長さは変えず、1秒あたりのステップの数を減らす。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class SimLoop : MonoBehaviour
    {
        public const float Step = 0.02f;
        public static SimLoop Instance { get; private set; }

        public IInputSource Source;
        public InputRecording Recording;     // null でなければ、使った入力をここに記録する
        public float TimeScale = 1f;         // こねる中は 0.3（R-CLAY-05）
        public bool Paused;
        public int StepCount { get; private set; }
        public InputFrame LastInput { get; private set; }
        public Rng Rng { get; private set; } = new Rng(12345);
        /// <summary>進める物理の世界。テストでは、毎回まっさらな世界を使う。</summary>
        public PhysicsScene PhysicsWorld;

        readonly List<ISimulated> items = new List<ISimulated>();
        float accumulator;
        float hitStop;   // 当たった瞬間に止める時間（現実の秒）。ステップを遅らせるだけで、結果は変わらない

        /// <summary>ヒットストップ（T-015）。長い方を残す。</summary>
        public void HitStop(float realSeconds) => hitStop = Mathf.Max(hitStop, realSeconds);
        public bool InHitStop => hitStop > 0;
        /// <summary>次のステップまでの進み具合（0〜1）。見た目をステップのあいだで混ぜるのに使う（RenderSmoother）。</summary>
        public float Alpha => Mathf.Clamp01(accumulator / Step);
        const int MaxStepsPerFrame = 5;

        void Awake()
        {
            Instance = this;
            Physics.simulationMode = SimulationMode.Script;
            PhysicsWorld = gameObject.scene.GetPhysicsScene();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Register(ISimulated s)
        {
            if (!items.Contains(s)) items.Add(s);
        }

        public void Unregister(ISimulated s) => items.Remove(s);

        public void ResetSeed(uint seed) => Rng = new Rng(seed);

        void Update()
        {
            if (Paused || Source == null) return;
            (Source as IPerFrameInput)?.Poll();   // ステップのないフレームの入力も取りこぼさない
            if (hitStop > 0) { hitStop -= Time.unscaledDeltaTime; return; }
            accumulator += Time.unscaledDeltaTime * TimeScale;
            int n = 0;
            while (accumulator >= Step && n < MaxStepsPerFrame)
            {
                accumulator -= Step;
                if (!StepOnce()) { accumulator = 0; break; }
                n++;
            }
            if (n == MaxStepsPerFrame) accumulator = 0; // 重いときは遅れを捨てる
        }

        /// <summary>1ステップ進める。入力がもうないときは false。テストからも直接呼ぶ。</summary>
        public bool StepOnce()
        {
            if (Source == null || !Source.TryNext(out var input)) return false;
            LastInput = input;
            Recording?.frames.Add(input);
            for (int i = 0; i < items.Count; i++) items[i].SimStep(input, Step);
            PhysicsWorld.Simulate(Step);
            StepCount++;
            return true;
        }
    }

    /// <summary>記録を順に流す入力。</summary>
    public class ReplayInput : IInputSource
    {
        readonly IList<InputFrame> frames;
        int index;
        public ReplayInput(IList<InputFrame> frames) { this.frames = frames; }
        public bool TryNext(out InputFrame frame)
        {
            if (index >= frames.Count) { frame = default; return false; }
            frame = frames[index++];
            return true;
        }
    }
}
