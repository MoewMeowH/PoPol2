namespace ChessRogue.Core
{
    public enum BattleOutcome : byte
    {
        Ongoing = 0,
        WhiteWin,
        BlackWin
    }

    public static class Outcome
    {
        public static BattleOutcome FromStep(StepResult step) =>
            step == StepResult.WhiteWin ? BattleOutcome.WhiteWin :
            step == StepResult.BlackWin ? BattleOutcome.BlackWin :
            BattleOutcome.Ongoing;

        // 차례인 쪽의 합법 수 목록을 받아 판정한다. 무승부(스테일메이트 · 3회 반복 · 50수)는 플레이어(백) 패배.
        // history의 마지막 항목은 현재 위치여야 한다.
        public static BattleOutcome Evaluate(GameState state, RepetitionHistory history, MoveList legalMoves)
        {
            if (legalMoves.Count == 0)
            {
                if (Attacks.InCheck(state, state.ToMove))
                    return state.ToMove == Side.White ? BattleOutcome.BlackWin : BattleOutcome.WhiteWin;
                return BattleOutcome.BlackWin;
            }

            // 노출된 적 킹을 잡을 수 있으면 무승부 규칙보다 먼저다
            for (int i = 0; i < legalMoves.Count; i++)
            {
                if ((legalMoves[i].Flags & MoveFlags.KingCapture) != 0)
                    return BattleOutcome.Ongoing;
            }

            if (IsDrawByRule(state, history))
                return BattleOutcome.BlackWin;

            return BattleOutcome.Ongoing;
        }

        public static bool IsDrawByRule(GameState state, RepetitionHistory history) =>
            state.HalfmoveClock >= 100 || history.CountOf(state.Hash, state.HalfmoveClock + 1) >= 3;
    }
}
