namespace ChessRogue.Core.Ai
{
    // 적 성격 = 평가 가중치 묶음 + 실수 확률. 생성 뒤 바뀌지 않는다.
    public sealed class AiPersonality
    {
        public static readonly AiPersonality PawnHorde = new AiPersonality(
            "pawn_horde", centerWeight: 4, pawnAdvanceWeight: 12, kingShelterWeight: 6, bombWeight: 100, blunderChance: 0.2);

        public static readonly AiPersonality Castellan = new AiPersonality(
            "castellan", centerWeight: 6, pawnAdvanceWeight: 6, kingShelterWeight: 12, bombWeight: 100, blunderChance: 0.0);

        // 공격형 (포크) — 중앙 · 상대 킹 쪽
        public static readonly AiPersonality Cavalry = new AiPersonality(
            "cavalry", centerWeight: 10, pawnAdvanceWeight: 4, kingShelterWeight: 6, bombWeight: 100, blunderChance: 0.15,
            kingAttackWeight: 6, kingDefenseWeight: 2);

        // 수비형 — 말을 자기 킹 곁에 둔다
        public static readonly AiPersonality Fortress = new AiPersonality(
            "fortress", centerWeight: 4, pawnAdvanceWeight: 2, kingShelterWeight: 16, bombWeight: 100, blunderChance: 0.15,
            kingAttackWeight: 0, kingDefenseWeight: 8);

        // 킹 사냥형
        public static readonly AiPersonality Assassins = new AiPersonality(
            "assassins", centerWeight: 4, pawnAdvanceWeight: 2, kingShelterWeight: 4, bombWeight: 100, blunderChance: 0.15,
            kingAttackWeight: 12, kingDefenseWeight: 0);

        // 엘리트 '돌격 폰 무리'
        public static readonly AiPersonality EliteHorde = new AiPersonality(
            "elite_horde", centerWeight: 4, pawnAdvanceWeight: 14, kingShelterWeight: 6, bombWeight: 100, blunderChance: 0.05,
            kingAttackWeight: 2, kingDefenseWeight: 2);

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

        // 내 말(폰 · 킹 제외)이 상대 킹에 가까울수록 가산: (7 - 체비셰프 거리) × 가중치
        public int KingAttackWeight { get; }

        // 내 말(폰 · 킹 제외)이 내 킹에 가까울수록 가산: (7 - 체비셰프 거리) × 가중치
        public int KingDefenseWeight { get; }

        public AiPersonality(string id, int centerWeight, int pawnAdvanceWeight, int kingShelterWeight, int bombWeight, double blunderChance)
            : this(id, centerWeight, pawnAdvanceWeight, kingShelterWeight, bombWeight, blunderChance, 0, 0)
        {
        }

        public AiPersonality(string id, int centerWeight, int pawnAdvanceWeight, int kingShelterWeight, int bombWeight, double blunderChance,
            int kingAttackWeight, int kingDefenseWeight)
        {
            Id = id;
            CenterWeight = centerWeight;
            PawnAdvanceWeight = pawnAdvanceWeight;
            KingShelterWeight = kingShelterWeight;
            BombWeight = bombWeight;
            BlunderChance = blunderChance;
            KingAttackWeight = kingAttackWeight;
            KingDefenseWeight = kingDefenseWeight;
        }
    }
}
