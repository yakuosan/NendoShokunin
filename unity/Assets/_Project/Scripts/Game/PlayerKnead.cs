using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 主人公の「こねる」（T-010）。こねるボタンを押している間、時間を 0.3倍にし、歩きを遅くする。
    /// 離すと、選んだ型と大きさで道具を作る（作る動きの時間 buildSeconds のあとで手に持つ）。
    /// </summary>
    public class PlayerKnead : MonoBehaviour, ISimulated
    {
        public KneadLogic Logic { get; private set; }
        public ToolInstance Held { get; private set; }
        public int ToolsMade { get; private set; }
        public System.Action<ToolInstance, ToolInstance> OnToolMade; // (新しい道具, 落とした前の道具)

        PlayerClay clay;
        PlayerMotor motor;
        bool wasDown;
        float buildTimer = -1;
        ToolInstance pending;

        void Start()
        {
            clay = GetComponent<PlayerClay>();
            motor = GetComponent<PlayerMotor>();
            Logic = new KneadLogic(Tune.Data.knead, clay.Gauge, Molds.Starting);
            SimLoop.Instance?.Register(this);
        }

        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            var t = Tune.Data.knead;
            var loop = SimLoop.Instance;
            bool down = input.Has(Buttons.Knead);
            float realDt = dt / Mathf.Max(0.01f, loop != null ? loop.TimeScale : 1f);

            if (buildTimer >= 0)
            {
                buildTimer -= dt;
                if (buildTimer < 0) { ToolsMade++; Equip(pending); Fx.Made?.Invoke(transform.position); }
            }

            var hp = GetComponent<PlayerHealth>();
            bool canAct = hp == null || hp.CanAct;
            if (down && !wasDown && canAct && Logic.Begin())
            {
                if (loop) loop.TimeScale = t.timeScale;
                motor.SpeedScale = Tune.Data.player.kneadWalkSpeed / Tune.Data.player.walkSpeed;
            }
            if (Logic.Active)
            {
                Logic.Hold(realDt, input.selX, input.selY);
                if (!down || Logic.TimedOut) Finish();
            }
            wasDown = down;
        }

        void Finish()
        {
            var tool = Logic.Release(Tune.Data);
            if (SimLoop.Instance) SimLoop.Instance.TimeScale = 1f;
            motor.SpeedScale = 1f;
            if (tool == null) return;
            pending = tool;
            buildTimer = Tune.Data.knead.buildSeconds;
        }

        /// <summary>攻撃を受けたら、こねるのを取り消す（粘土は減らない）。</summary>
        public void Interrupt()
        {
            if (!Logic.Active) return;
            Logic.Cancel();
            if (SimLoop.Instance) SimLoop.Instance.TimeScale = 1f;
            motor.SpeedScale = 1f;
        }

        /// <summary>道具を手に持つ（作ったとき、落ちた道具を拾ったとき）。</summary>
        public void Equip(ToolInstance tool)
        {
            var old = Held;
            Held = tool;
            buildTimer = -1;
            OnToolMade?.Invoke(tool, old);
        }

        /// <summary>道具が崩れたとき（T-011）。</summary>
        public void ClearHeld() => Held = null;
    }
}
