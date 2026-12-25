using System;
using System.Collections.Generic;
using ChessRogue.Rules.Battle;

namespace ChessRogue.View
{
    /// <summary>사건을 하나씩 적용한 판의 모습. 끝까지 재생한 판과 건너뛴 판이 같도록 화면은 늘 여기에 맞춘다.</summary>
    public sealed class BoardState
    {
        public sealed class Unit
        {
            public Side Side { get; internal set; }
            public PieceKind Kind { get; internal set; }
            public Cell Cell { get; internal set; }
            public bool Alive { get; internal set; }
            public bool HasShield { get; internal set; }

            /// <summary>킹이 잡혀 다음 행동을 쉰다.</summary>
            public bool Stunned { get; internal set; }
        }

        private readonly Unit[] _units;

        public IReadOnlyList<Unit> Units => _units;
        public int Round { get; private set; }
        public IReadOnlyList<int> Order { get; private set; } = Array.Empty<int>();

        /// <summary>이번 라운드에서 마지막으로 행동한 말. 아직 없으면 -1.</summary>
        public int ActingUnit { get; private set; } = -1;

        public bool AllOut { get; private set; }

        /// <summary>전투가 끝나기 전에는 null.</summary>
        public BattleEnded End { get; private set; }

        public BoardState(BattleSetup setup)
        {
            _units = new Unit[setup.Units.Count];
            for (int i = 0; i < _units.Length; i++)
            {
                UnitSetup unit = setup.Units[i];
                _units[i] = new Unit
                {
                    Side = unit.Side,
                    Kind = unit.Kind,
                    Cell = unit.Cell,
                    Alive = true,
                    HasShield = unit.HasShield,
                };
            }
        }

        public void Apply(BattleEvent battleEvent)
        {
            switch (battleEvent)
            {
                case RoundStarted e:
                    Round = e.Round;
                    Order = e.Order;
                    ActingUnit = -1;
                    break;
                case ShieldGranted e:
                    _units[e.UnitId].HasShield = true;
                    break;
                case Moved e:
                    ActingUnit = e.UnitId;
                    _units[e.UnitId].Cell = e.To;
                    break;
                case Captured e:
                    ActingUnit = e.UnitId;
                    _units[e.TargetId].Alive = false;
                    _units[e.UnitId].Cell = e.To;
                    break;
                case ShieldBroken e:
                    ActingUnit = e.UnitId;
                    _units[e.TargetId].HasShield = false;
                    break;
                case Promoted e:
                    _units[e.UnitId].Kind = e.Kind;
                    break;
                case Waited e:
                    ActingUnit = e.UnitId;
                    if (e.Reason == WaitReason.Stunned)
                        _units[e.UnitId].Stunned = false;
                    break;
                case KingFell e:
                    foreach (int id in e.LostShields)
                        _units[id].HasShield = false;
                    foreach (int id in e.Stunned)
                        _units[id].Stunned = true;
                    break;
                case AllOutStarted _:
                    AllOut = true;
                    // 라운드 사이에 나오므로 아무의 차례도 아니다.
                    ActingUnit = -1;
                    break;
                case BattleEnded e:
                    End = e;
                    break;
                default:
                    throw new ArgumentException($"모르는 사건: {battleEvent}", nameof(battleEvent));
            }
        }
    }
}
