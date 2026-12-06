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

    // 전투 시작 때 판에 놓인 폭탄
    public readonly struct BombPlacement
    {
        public readonly Sq At;
        public readonly sbyte Timer;

        public BombPlacement(Sq at, int timer)
        {
            At = at;
            Timer = (sbyte)timer;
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
        public UpgradeSet EnemyUpgrades { get; }
        public BombPlacement? StartBomb { get; }

        public BattleDef(string id, string name, PiecePlacement[] enemy, Sq[] walls, BattleRules rules, AiPersonality ai)
            : this(id, name, enemy, walls, rules, ai, default, null)
        {
        }

        public BattleDef(string id, string name, PiecePlacement[] enemy, Sq[] walls, BattleRules rules, AiPersonality ai,
            UpgradeSet enemyUpgrades, BombPlacement? startBomb)
        {
            Id = id;
            Name = name;
            m_Enemy = (PiecePlacement[])enemy.Clone();
            m_Walls = (Sq[])walls.Clone();
            Rules = rules;
            Ai = ai;
            EnemyUpgrades = enemyUpgrades;
            StartBomb = startBomb;
        }

        // 같은 정의에 시작 폭탄만 더한 사본 (화약고). 원본은 그대로다.
        public BattleDef WithStartBomb(BombPlacement bomb) =>
            new BattleDef(Id, Name, m_Enemy, m_Walls, Rules, Ai, EnemyUpgrades, bomb);
    }

    public static class BattleDefs
    {
        // 화약고 폭탄: 전투 시작 때 e5, 타이머 2
        public static readonly BombPlacement PowderKegBomb = new BombPlacement(Sq.Parse("e5"), 2);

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

        // 일반 전투 '기병대': 킹 + 나이트 4 + 폰 3
        public static readonly BattleDef Cavalry = new BattleDef(
            "cavalry", "기병대",
            new[]
            {
                new PiecePlacement(PieceKind.King, "e8"),
                new PiecePlacement(PieceKind.Knight, "b8"), new PiecePlacement(PieceKind.Knight, "c8"),
                new PiecePlacement(PieceKind.Knight, "f8"), new PiecePlacement(PieceKind.Knight, "g8"),
                new PiecePlacement(PieceKind.Pawn, "d7"), new PiecePlacement(PieceKind.Pawn, "e7"),
                new PiecePlacement(PieceKind.Pawn, "f7")
            },
            new Sq[0], BattleRules.Empty, AiPersonality.Cavalry);

        // 일반 전투 '요새': 캐슬링한 모양 (킹 g8 — 캐슬링 권리 없음) + 룩 2 + 폰 4
        public static readonly BattleDef Fortress = new BattleDef(
            "fortress", "요새",
            new[]
            {
                new PiecePlacement(PieceKind.King, "g8"),
                new PiecePlacement(PieceKind.Rook, "e8"), new PiecePlacement(PieceKind.Rook, "f8"),
                new PiecePlacement(PieceKind.Pawn, "a7"), new PiecePlacement(PieceKind.Pawn, "f7"),
                new PiecePlacement(PieceKind.Pawn, "g7"), new PiecePlacement(PieceKind.Pawn, "h7")
            },
            new Sq[0], BattleRules.Empty, AiPersonality.Fortress);

        // 일반 전투 '암살단': 킹 + 퀸 + 비숍 2 + 폰 2
        public static readonly BattleDef Assassins = new BattleDef(
            "assassins", "암살단",
            new[]
            {
                new PiecePlacement(PieceKind.King, "e8"), new PiecePlacement(PieceKind.Queen, "d8"),
                new PiecePlacement(PieceKind.Bishop, "c8"), new PiecePlacement(PieceKind.Bishop, "f8"),
                new PiecePlacement(PieceKind.Pawn, "c7"), new PiecePlacement(PieceKind.Pawn, "f7")
            },
            new Sq[0], BattleRules.Empty, AiPersonality.Assassins);

        // 엘리트 '돌격 폰 무리': 폰 무리 + h7, 적 업그레이드 '돌진', 폭탄 고정 일정
        public static readonly BattleDef EliteHorde = new BattleDef(
            "elite_horde", "돌격 폰 무리",
            new[]
            {
                new PiecePlacement(PieceKind.King, "e8"),
                new PiecePlacement(PieceKind.Pawn, "a7"), new PiecePlacement(PieceKind.Pawn, "b7"),
                new PiecePlacement(PieceKind.Pawn, "c7"), new PiecePlacement(PieceKind.Pawn, "d7"),
                new PiecePlacement(PieceKind.Pawn, "e7"), new PiecePlacement(PieceKind.Pawn, "f7"),
                new PiecePlacement(PieceKind.Pawn, "g7"), new PiecePlacement(PieceKind.Pawn, "h7")
            },
            new Sq[0],
            new BattleRules(
                new[]
                {
                    new BombEvent(2, Sq.Parse("d5"), 2), new BombEvent(6, Sq.Parse("e4"), 2),
                    new BombEvent(10, Sq.Parse("d4"), 2)
                },
                0, new Sq[0]),
            AiPersonality.EliteHorde,
            new UpgradeSet(0).With(UpgradeId.PawnCharge), null);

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

        private static readonly BattleDef[] s_Normals = { PawnHorde, Cavalry, Fortress, Assassins };
        private static readonly BattleDef[] s_Elites = { EliteHorde };

        public static ReadOnlySpan<BattleDef> Normals => s_Normals;
        public static ReadOnlySpan<BattleDef> Elites => s_Elites;
    }

    public static class BattleSetup
    {
        // 명단 16개를 시작 칸에, 적 · 성벽 · 시작 폭탄 · 규칙을 놓는다. 잡힌 말은 명단대로 다시 나온다.
        public static GameState Create(BattleDef def, RunState run)
        {
            var s = new GameState();
            foreach (RosterEntry e in run.Roster)
                s.Cells[e.Start.Index] = new Piece(e.Kind, Side.White, false, e.Id);

            foreach (PiecePlacement p in def.Enemy)
                s.Cells[p.At.Index] = new Piece(p.Kind, Side.Black);

            foreach (Sq w in def.Walls)
                s.Objs[w.Index] = new Obj(ObjKind.Wall);

            if (def.StartBomb.HasValue)
            {
                BombPlacement bomb = def.StartBomb.Value;
                if (!s.IsVacant(bomb.At.Index))
                    throw new InvalidOperationException($"{def.Id}: start bomb square {bomb.At} is occupied");
                s.Objs[bomb.At.Index] = new Obj(ObjKind.Bomb, bomb.Timer);
            }

            s.Upgrades[(int)Side.White] = run.Upgrades;
            s.Upgrades[(int)Side.Black] = def.EnemyUpgrades;
            s.Rules = def.Rules;
            s.ToMove = Side.White;
            s.RecomputeHash();
            return s;
        }
    }
}
