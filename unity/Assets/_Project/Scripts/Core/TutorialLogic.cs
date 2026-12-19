namespace Nendo.Core
{
    /// <summary>練習の広場で覚える順番（設計 7.2、R-INPUT-04）。</summary>
    public enum TutorialStep { Move, Scoop, Smash, Throw, Jump, Fight, Exit, Done }

    /// <summary>
    /// 練習の広場の順番（T-106、設計 7.2、R-INPUT-04、R-UX-07, 08）。
    /// 今の段の出来事だけで次へ進む（先の段の出来事は数えない）。段が変わると、目的の文と操作の説明を1回だけ出す。
    /// </summary>
    public sealed class TutorialLogic
    {
        public const float MoveMeters = 3f;       // 歩いたと数える距離 SPEC-QUESTION: Q017 仕様にない。仮の値
        public const float ShowSeconds = 6f;      // 目的の文を出しておく時間（R-UX-07「数秒で消える」）

        public TutorialStep Step { get; private set; } = TutorialStep.Move;
        public float StepTime { get; private set; }
        /// <summary>段が変わった直後に一度だけ true（ハンマーを渡すなど、場面側の合図に使う）。</summary>
        public bool JustAdvanced { get; private set; }
        public float Walked { get; private set; }

        public bool ShowingGoal => Step != TutorialStep.Done && StepTime < ShowSeconds;

        /// <summary>今の段の目的の文（文の表のキー）。</summary>
        public static string GoalKey(TutorialStep s) => s switch
        {
            TutorialStep.Move => "goal.move",
            TutorialStep.Scoop => "goal.scoop",
            TutorialStep.Smash => "goal.fence",
            TutorialStep.Throw => "goal.target",
            TutorialStep.Jump => "goal.jump",
            TutorialStep.Fight => "goal.fight",
            TutorialStep.Exit => "goal.exit",
            _ => null,
        };

        /// <summary>今の段で初めて使う操作の説明（文の表のキー）。ない段は null。</summary>
        public static string TipKey(TutorialStep s, bool touch)
        {
            string k = s switch
            {
                TutorialStep.Move => "tip.move",
                TutorialStep.Smash => "tip.use",
                TutorialStep.Throw => "tip.knead",
                TutorialStep.Jump => "tip.jump",
                _ => null,
            };
            return k == null ? null : touch ? k + ".touch" : k;
        }

        public void Tick(float dt)
        {
            JustAdvanced = false;
            StepTime += dt;
        }

        public void Walk(float meters)
        {
            if (Step != TutorialStep.Move) return;
            Walked += meters;
            if (Walked >= MoveMeters) Advance();
        }

        public void Scooped() { if (Step == TutorialStep.Scoop) Advance(); }
        public void FenceBroken() { if (Step == TutorialStep.Smash) Advance(); }
        public void TargetHitByThrow() { if (Step == TutorialStep.Throw) Advance(); }
        public void ReachedHighGround() { if (Step == TutorialStep.Jump) Advance(); }
        public void PracticeEnemyDefeated() { if (Step == TutorialStep.Fight) Advance(); }
        public void ReachedExit() { if (Step == TutorialStep.Exit) Advance(); }

        /// <summary>練習を終えた形にする（続きから遊ぶとき）。</summary>
        public void Finish() { Step = TutorialStep.Done; StepTime = 0; JustAdvanced = false; }

        void Advance()
        {
            Step++;
            StepTime = 0;
            JustAdvanced = true;
        }
    }
}
