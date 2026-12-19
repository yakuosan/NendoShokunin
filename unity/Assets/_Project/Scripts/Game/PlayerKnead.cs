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
        /// <summary>はじめから持っている道具（続きから遊ぶとき。Start で持たせる）。</summary>
        public ToolInstance StartTool;
        /// <summary>数字キーかホイールで型を選んだ（HUD に短く出す。見た目だけ）。</summary>
        public static System.Action<int> Picked;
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
            // 持っている型は進み具合から（続きから遊ぶとき、保存した型がそろう。T-114）
            var owned = GameState.Instance != null ? GameState.Instance.Progress.OwnedMolds : Molds.Starting;
            Logic = new KneadLogic(Tune.Data.knead, clay.Gauge, owned);
            if (StartTool != null) { Equip(StartTool); StartTool = null; }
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

            // 数字キー：こねていない時は、その型を「すぐ作る」（前に作った大きさ）。こねている途中なら、型を選ぶだけ
            // ホイール：型を選ぶだけ（右クリックの長押しで、大きさを決めて作る）
            bool picked = false;
            if (input.pick >= 1 && input.pick <= Molds.Ring.Length)
            {
                int idx = input.pick - 1;
                if (!Logic.Active && buildTimer < 0) QuickMake(idx);
                else picked = Logic.Pick(idx);
            }
            if (input.wheel != 0) picked |= Logic.Cycle(input.wheel);
            if (picked) Picked?.Invoke(Logic.Selected);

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

        /// <summary>すぐ作る。同じ型・同じ大きさをもう持っていれば作らない（粘土をむだにしない）。</summary>
        void QuickMake(int idx)
        {
            var hp = GetComponent<PlayerHealth>();
            if (hp != null && !hp.CanAct) return;
            if (!Logic.Owns(idx)) return;
            if (Held != null && Held.type == Molds.Ring[idx] && Held.size == Logic.RememberedSize(idx)) { Picked?.Invoke(idx); return; }
            var tool = Logic.QuickMake(idx, Tune.Data);
            if (tool == null) { Picked?.Invoke(idx); NotEnoughClay?.Invoke(idx); return; }
            Picked?.Invoke(idx);
            QuickMades++;
            pending = tool;
            buildTimer = Tune.Data.knead.buildSeconds;
        }

        public int QuickMades { get; private set; }
        /// <summary>すぐ作ろうとしたが、粘土が小の分もなかった（HUD に知らせる）。</summary>
        public static System.Action<int> NotEnoughClay;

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
