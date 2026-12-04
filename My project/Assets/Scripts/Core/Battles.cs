using System;
using ChessRogue.Core.Ai;

namespace ChessRogue.Core
{
    public readonly struct PiecePlacement
    {
        public readonly PieceKind Kind;
        public readonly Sq At;

        public PiecePlacement(PieceKind kind, string at)
        {
            Kind = kind;
            At = Sq.Parse(at);
        }
    }

    // 적 쪽(흑) 전투 정의. 생성 뒤 바뀌지 않는다.
    public sealed class BattleDef
    {
        private readonly PiecePlacement[] m_Enemy;
        private readonly Sq[] m_Walls;

        public string Id { get; }
        public string Name { get; }
        public ReadOnlySpan<PiecePlacement> Enemy => m_Enemy;
        public ReadOnlySpan<Sq> Walls => m_Walls;
        public BattleRules Rules { get; }
        public AiPersonality Ai { get; }

        public BattleDef(string id, string name, PiecePlacement[] enemy, Sq[] walls, BattleRules rules, AiPersonality ai)
        {
            Id = id;
            Name = name;
            m_Enemy = (PiecePlacement[])enemy.Clone();
            m_Walls = (Sq[])walls.Clone();
            Rules = rules;
            Ai = ai;
        }
    }

    public static class BattleDefs
    {
        // 일반 전투 '폰 무리': 흑 킹 e8 + 폰 a7~g7
        public static readonly BattleDef PawnHorde = new BattleDef(
            "pawn_horde", "폰 무리",
            new[]
            {
                new PiecePlacement(PieceKind.King, "e8"),
                new PiecePlacement(PieceKind.Pawn, "a7"), new PiecePlacement(PieceKind.Pawn, "b7"),
                new PiecePlacement(PieceKind.Pawn, "c7"), new PiecePlacement(PieceKind.Pawn, "d7"),
                new PiecePlacement(PieceKind.Pawn, "e7"), new PiecePlacement(PieceKind.Pawn, "f7"),
                new PiecePlacement(PieceKind.Pawn, "g7")
            },
            new Sq[0],
            new BattleRules(
                new[] { new BombEvent(4, Sq.Parse("d5"), 2), new BombEvent(8, Sq.Parse("e4"), 2) },
                0, new Sq[0]),
            AiPersonality.PawnHorde);

        // 보스 '성주': 킹 둘레 성벽, 3턴마다 8행에 폰 증원
        public static readonly BattleDef Castellan = new BattleDef(
            "castellan", "성주",
            new[]
            {
                new PiecePlacement(PieceKind.King, "e8"),
                new PiecePlacement(PieceKind.Rook, "a8"), new PiecePlacement(PieceKind.Rook, "h8"),
                new PiecePlacement(PieceKind.Pawn, "b7"), new PiecePlacement(PieceKind.Pawn, "c7"),
                new PiecePlacement(PieceKind.Pawn, "g7"), new PiecePlacement(PieceKind.Pawn, "h7")
            },
            new[] { Sq.Parse("d8"), Sq.Parse("f8"), Sq.Parse("d7"), Sq.Parse("f7") },
            new BattleRules(
                new BombEvent[0],
                3, new[] { Sq.Parse("b8"), Sq.Parse("c8"), Sq.Parse("g8") }),
            AiPersonality.Castellan);
    }

    public static class BattleSetup
    {
        // 명단 16개를 시작 칸에, 적 · 성벽 · 규칙을 놓는다. 잡힌 말은 명단대로 다시 나온다.
        public static GameState Create(BattleDef def, RunState run)
        {
            var s = new GameState();
            foreach (RosterEntry e in run.Roster)
                s.Cells[e.Start.Index] = new Piece(e.Kind, Side.White, false, e.Id);

            foreach (PiecePlacement p in def.Enemy)
                s.Cells[p.At.Index] = new Piece(p.Kind, Side.Black);

            foreach (Sq w in def.Walls)
                s.Objs[w.Index] = new Obj(ObjKind.Wall);

            s.Upgrades[(int)Side.White] = run.Upgrades;
            s.Rules = def.Rules;
            s.ToMove = Side.White;
            s.RecomputeHash();
            return s;
        }
    }
}
