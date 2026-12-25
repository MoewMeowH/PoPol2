using System.Collections.Generic;

namespace ChessRogue.Rules.Battle
{
    /// <summary>전투를 끝까지 계산한다. 같은 입력이면 늘 같은 사건 목록이 나온다.</summary>
    public static class BattleSimulator
    {
        public static BattleResult Run(BattleSetup setup) => new Battle(setup).Run();

        /// <summary>첫 라운드에 같은 속도끼리 먼저 움직이는 쪽. 그 뒤로는 라운드마다 바뀐다.</summary>
        public static Side FirstSide(ulong seed) =>
            new DeterministicRng(seed).Next(2) == 0 ? Side.Player : Side.Enemy;

        sealed class Battle
        {
            readonly BattleSetup _setup;
            readonly BattleBoard _board;
            readonly List<BattleEvent> _events = new List<BattleEvent>();

            int _round;
            int _lastFightRound;
            bool _isAllOut;

            public Battle(BattleSetup setup)
            {
                _setup = setup;
                _board = new BattleBoard(setup);
            }

            public BattleResult Run()
            {
                var firstSide = FirstSide(_setup.Seed);
                GrantKingShields();

                for (_round = 1; _round <= BattleRules.RoundLimit; _round++)
                {
                    if (!_isAllOut && _round - 1 - _lastFightRound >= BattleRules.QuietRoundsBeforeAllOut)
                    {
                        _isAllOut = true;
                        _events.Add(new AllOutStarted());
                    }

                    // 같은 속도끼리 먼저 움직이는 쪽은 라운드마다 바뀐다.
                    var order = GetOrder(_round % 2 == 1 ? firstSide : Opponent(firstSide));
                    _events.Add(new RoundStarted(_round, order));
                    foreach (int id in order)
                    {
                        var unit = _board.Units[id];
                        if (!unit.IsAlive)
                            continue;
                        Act(unit);
                        if (!HasSurvivor(Opponent(unit.Side)))
                            return End(unit.Side, EndReason.Wipeout, _round);
                    }
                }
                return End(Judge(), EndReason.Judged, BattleRules.RoundLimit);
            }

            void GrantKingShields()
            {
                foreach (var unit in _board.Units)
                {
                    if (!_board.GetsKingShield(unit))
                        continue;
                    unit.HasShield = true;
                    _events.Add(new ShieldGranted(unit.Id));
                }
            }

            List<int> GetOrder(Side firstSide)
            {
                var order = new List<int>();
                foreach (var unit in _board.Units)
                {
                    if (unit.IsAlive)
                        order.Add(unit.Id);
                }
                order.Sort((a, b) =>
                {
                    var unitA = _board.Units[a];
                    var unitB = _board.Units[b];
                    if (unitA.Def.Speed != unitB.Def.Speed)
                        return unitB.Def.Speed.CompareTo(unitA.Def.Speed);
                    if (unitA.Side != unitB.Side)
                        return unitA.Side == firstSide ? -1 : 1;
                    return a.CompareTo(b);
                });
                return order;
            }

            void Act(BattleUnit unit)
            {
                if (unit.IsStunned)
                {
                    unit.IsStunned = false;
                    _events.Add(new Waited(unit.Id, WaitReason.Stunned));
                    return;
                }

                var destination = UnitBrain.Decide(_board, unit, _isAllOut);
                if (!destination.HasValue)
                {
                    _events.Add(new Waited(unit.Id, WaitReason.Held));
                    return;
                }

                var from = unit.Cell;
                var to = destination.Value;
                var target = _board[to];
                if (target != null)
                    _lastFightRound = _round;

                if (target != null && target.HasShield)
                {
                    target.HasShield = false;
                    _events.Add(new ShieldBroken(unit.Id, target.Id));
                    return;
                }

                _board.Move(unit, to);
                if (target == null)
                    _events.Add(new Moved(unit.Id, from, to));
                else
                    _events.Add(new Captured(unit.Id, target.Id, from, to));

                if (unit.Kind == PieceKind.Pawn && _board.IsLastRow(unit.Side, to))
                {
                    unit.Kind = PieceKind.Queen;
                    _events.Add(new Promoted(unit.Id, unit.Kind));
                }

                if (target != null && target.Kind == PieceKind.King)
                    FallKing(target.Side);
            }

            void FallKing(Side side)
            {
                var lostShields = new List<int>();
                var stunned = new List<int>();
                foreach (var unit in _board.Units)
                {
                    if (!unit.IsAlive || unit.Side != side)
                        continue;
                    if (unit.HasShield)
                    {
                        unit.HasShield = false;
                        lostShields.Add(unit.Id);
                    }
                    unit.IsStunned = true;
                    stunned.Add(unit.Id);
                }
                _events.Add(new KingFell(side, lostShields, stunned));
            }

            bool HasSurvivor(Side side)
            {
                foreach (var unit in _board.Units)
                {
                    if (unit.IsAlive && unit.Side == side)
                        return true;
                }
                return false;
            }

            Side? Judge()
            {
                int lead = 0;
                foreach (var unit in _board.Units)
                {
                    if (unit.IsAlive)
                        lead += unit.Side == Side.Player ? unit.Def.Value : -unit.Def.Value;
                }
                if (lead == 0)
                    return null;
                return lead > 0 ? Side.Player : Side.Enemy;
            }

            BattleResult End(Side? winner, EndReason reason, int rounds)
            {
                var end = new BattleEnded(winner, reason, rounds);
                _events.Add(end);
                return new BattleResult(_setup, _events, end);
            }

            static Side Opponent(Side side) => side == Side.Player ? Side.Enemy : Side.Player;
        }
    }
}
