using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 練習の広場の進み方を見て、順番の決まり（TutorialLogic）に知らせる（T-106、設計 7.2）。
    /// 固定ステップで数える（ゲームの中身）。目的の文と操作の説明は、段が変わったときだけ数秒出す（R-UX-07, 08）。
    /// 文の出し方は仮（ちゃんとした表示は T-112 の HUD で作る）。
    /// </summary>
    public class VillageTutorial : MonoBehaviour, ISimulated
    {
        public TutorialLogic Logic { get; } = new TutorialLogic();
        public Village.Layout Layout;
        public PlayerMotor Player;
        public bool ShowText = true;

        PlayerClay clay;
        PlayerKnead knead;
        PlayerToolUse toolUse;
        Vector3 lastPos;
        int lastClay, throwsAtStart, hitsAtStart;

        void Start()
        {
            clay = Player.GetComponent<PlayerClay>();
            knead = Player.GetComponent<PlayerKnead>();
            toolUse = Player.GetComponent<PlayerToolUse>();
            lastPos = Player.transform.position;
            lastClay = clay.Gauge.Amount;
            SimLoop.Instance?.Register(this);
        }

        void OnDisable() => SimLoop.Instance?.Unregister(this);

        int TargetHits()
        {
            int n = 0;
            foreach (var t in Layout.Targets) n += t.Hits;
            return n;
        }

        public void SimStep(in InputFrame input, float dt)
        {
            Logic.Tick(dt);
            var p = Player.transform.position;
            var d = p - lastPos;
            d.y = 0;
            lastPos = p;
            switch (Logic.Step)
            {
                case TutorialStep.Move:
                    Logic.Walk(d.magnitude);
                    break;
                case TutorialStep.Scoop:
                    if (clay.Gauge.Amount > lastClay) Logic.Scooped();
                    break;
                case TutorialStep.Smash:
                    foreach (var f in Layout.Fences) if (f.Broken) { Logic.FenceBroken(); break; }
                    break;
                case TutorialStep.Throw:
                    if (toolUse.Throws > throwsAtStart && TargetHits() > hitsAtStart) Logic.TargetHitByThrow();
                    break;
                case TutorialStep.Jump:
                    if (p.z > Village.TerraceZ + 0.4f && p.y > Village.TerraceHeight * 0.6f) Logic.ReachedHighGround();
                    break;
                case TutorialStep.Fight:
                    if (Layout.PracticeEnemy == null || !Layout.PracticeEnemy.Alive) Logic.PracticeEnemyDefeated();
                    break;
                case TutorialStep.Exit:
                    if (p.z > Village.ExitZ) Logic.ReachedExit();
                    break;
            }
            lastClay = clay.Gauge.Amount;
            if (Logic.JustAdvanced) OnAdvanced();
        }

        void OnAdvanced()
        {
            switch (Logic.Step)
            {
                case TutorialStep.Smash:
                    // 親方からハンマー（中）を受け取る（設計 7.2「はじめのハンマーを受け取って」）
                    var t = Tune.Data.Tool("hammer");
                    knead.Equip(new ToolInstance("hammer", 1, t.uses[1]));
                    Fx.Made?.Invoke(Player.transform.position);
                    break;
                case TutorialStep.Throw:
                    throwsAtStart = toolUse.Throws;
                    hitsAtStart = TargetHits();
                    break;
            }
        }

        // 仮の表示（T-112 で HUD に置きかえる）。基準 1080 の高さで 30px 以上（R-UX-09）
        GUIStyle style;
        void OnGUI()
        {
            if (!ShowText || !Logic.ShowingGoal) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            float k = Screen.height / 1080f;
            style.fontSize = Mathf.RoundToInt(34 * k);
            string goal = Tune.Text.Get(TutorialLogic.GoalKey(Logic.Step));
            var tipKey = TutorialLogic.TipKey(Logic.Step, Application.isMobilePlatform);
            string tip = tipKey != null ? Tune.Text.Get(tipKey) : null;
            var r = new Rect(Screen.width * 0.15f, Screen.height * 0.12f, Screen.width * 0.7f, 60 * k);
            Shadowed(r, goal);
            if (tip != null)
            {
                style.fontSize = Mathf.RoundToInt(28 * k);
                Shadowed(new Rect(r.x, r.y + 64 * k, r.width, 52 * k), tip);
            }
        }

        void Shadowed(Rect r, string s)
        {
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, style);
            GUI.color = Color.white;
            GUI.Label(r, s, style);
        }
    }
}
