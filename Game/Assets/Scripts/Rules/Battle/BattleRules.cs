namespace ChessRogue.Rules.Battle
{
    /// <summary>전투 진행 수치.</summary>
    public static class BattleRules
    {
        /// <summary>이만큼의 라운드 동안 잡기도 보호막 깨기도 없으면 모두 돌격이 시작된다.</summary>
        public const int QuietRoundsBeforeAllOut = 3;

        /// <summary>이 라운드까지 끝나지 않으면 남은 말의 가치 합으로 판정한다.</summary>
        public const int RoundLimit = 30;
    }
}
