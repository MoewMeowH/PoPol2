using System;
using System.Collections.Generic;
using static ChessRogue.Rules.Battle.PieceKind;

namespace ChessRogue.Rules.Battle
{
    /// <summary>차례로 싸우는 상대 목록. 판은 8×8이고 적은 위 두 줄에 선다.</summary>
    public static class Encounters
    {
        // BattleSimulator.FirstSide가 Player · Enemy인 시드
        const ulong PlayerFirst = 2;
        const ulong EnemyFirst = 0;

        public static IReadOnlyList<Encounter> All { get; } = new[]
        {
            Create("폰 무리", PlayerFirst,
                ".  .  .  Pa Pa Kg .  .",
                ".  .  .  Pa Pa .  .  .",
                King, Knight, Pawn, Pawn, Pawn),
            Create("기병대", PlayerFirst,
                ".  Na .  Kg .  .  Na .",
                ".  .  .  Pa .  Pa .  .",
                King, Knight, Pawn, Pawn, Pawn, Pawn),
            // 요새는 나와서 싸움을 거는 말이 있어야 한다. 지키기만 하면 서로 기다리다 모두 돌격이 된다.
            Create("요새", PlayerFirst,
                ".  .  .  .  .  .  Rg Kg",
                ".  .  .  Pa .  .  Pa Pg",
                King, Knight, Bishop, Pawn, Pawn, Pawn),
            Create("암살단", PlayerFirst,
                "Ba .  Kg .  .  .  .  Ba",
                ".  .  Pa .  .  Pa .  Na",
                King, Knight, Bishop, Pawn, Pawn, Pawn, Pawn),
            Create("큰 폰 무리", PlayerFirst,
                ".  .  .  Pa Kg .  .  .",
                ".  .  Pa Pa Pa Na Pa Pa",
                King, Knight, Bishop, Pawn, Pawn, Pawn, Pawn, Pawn),
            Create("큰 기병대", EnemyFirst,
                ".  .  Na Kg Na Na .  .",
                ".  Pa .  Pa Pa .  Pa .",
                King, Knight, Bishop, Rook, Pawn, Pawn, Pawn, Pawn),
            Create("큰 요새", PlayerFirst,
                "Rg .  Ba Kg Na .  .  Rg",
                ".  .  Pg Pg Pg .  .  .",
                King, Knight, Knight, Bishop, Rook, Pawn, Pawn, Pawn, Pawn),
            Create("큰 암살단", PlayerFirst,
                "Ba .  Na Qa Kg Na .  Ba",
                "Pa .  .  Pa .  .  .  Pa",
                King, Knight, Knight, Bishop, Bishop, Rook, Pawn, Pawn, Pawn, Pawn),
        };

        // 적 배치는 위에서 본 그림이다. 칸마다 말(P N B R Q K)과 성향(a 돌격 · g 수비 · e 호위), 빈 칸은 점.
        static Encounter Create(string name, ulong seed, string backRow, string frontRow, params PieceKind[] army)
        {
            var enemies = new List<UnitSetup>();
            AddRow(enemies, backRow, 7);
            AddRow(enemies, frontRow, 6);
            return new Encounter(name, enemies, army, seed);
        }

        static void AddRow(List<UnitSetup> enemies, string row, int y)
        {
            string[] cells = row.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (cells.Length != 8)
                throw new ArgumentException($"한 줄은 여덟 칸이다: {row}");
            for (int x = 0; x < cells.Length; x++)
            {
                if (cells[x] != ".")
                    enemies.Add(new UnitSetup(Side.Enemy, KindOf(cells[x][0]), StanceOf(cells[x][1]), new Cell(x, y)));
            }
        }

        static PieceKind KindOf(char letter) => letter switch
        {
            'P' => Pawn,
            'N' => Knight,
            'B' => Bishop,
            'R' => Rook,
            'Q' => Queen,
            'K' => King,
            _ => throw new ArgumentException($"모르는 말 '{letter}'"),
        };

        static Stance StanceOf(char letter) => letter switch
        {
            'a' => Stance.Assault,
            'g' => Stance.Guard,
            'e' => Stance.Escort,
            _ => throw new ArgumentException($"모르는 성향 '{letter}'"),
        };
    }
}
