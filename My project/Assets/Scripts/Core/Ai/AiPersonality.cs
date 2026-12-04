namespace ChessRogue.Core.Ai
{
    // 적 성격 = 평가 가중치 묶음 + 실수 확률. 생성 뒤 바뀌지 않는다.
    public sealed class AiPersonality
    {
        public static readonly AiPersonality PawnHorde = new AiPersonality(
            "pawn_horde", centerWeight: 4, pawnAdvanceWeight: 12, kingShelterWeight: 6, bombWeight: 100, blunderChance: 0.2);

        public static readonly AiPersonality Castellan = new AiPersonality(
            "castellan", centerWeight: 6, pawnAdvanceWeight: 6, kingShelterWeight: 12, bombWeight: 100, blunderChance: 0.0);

        public string Id { get; }

        // 중앙에 가까운 말 (폰 · 킹 제외) 칸당 가산
        public int CenterWeight { get; }

        // 폰이 한 행 나아갈 때마다 가산
        public int PawnAdvanceWeight { get; }

        // 킹 주변 8칸의 내 말 하나당 가산
        public int KingShelterWeight { get; }

        // 폭발 직전 폭탄 범위 안 말 가치에 곱하는 비율 (퍼센트)
        public int BombWeight { get; }

        // 걸리면 최선 대신 차선의 수를 둔다
        public double BlunderChance { get; }

        public AiPersonality(string id, int centerWeight, int pawnAdvanceWeight, int kingShelterWeight, int bombWeight, double blunderChance)
        {
            Id = id;
            CenterWeight = centerWeight;
            PawnAdvanceWeight = pawnAdvanceWeight;
            KingShelterWeight = kingShelterWeight;
            BombWeight = bombWeight;
            BlunderChance = blunderChance;
        }
    }
}
