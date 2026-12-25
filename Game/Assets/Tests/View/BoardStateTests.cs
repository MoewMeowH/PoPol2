using System;
using System.Collections.Generic;
using ChessRogue.Rules.Battle;
using NUnit.Framework;

namespace ChessRogue.View.Tests
{
    public sealed class BoardStateTests
    {
        private static BoardState NewState() => new BoardState(new BattleSetup(8, 8, new[]
        {
            new UnitSetup(Side.Player, PieceKind.Pawn, Stance.Assault, new Cell(0, 6)),
            new UnitSetup(Side.Enemy, PieceKind.King, Stance.Guard, new Cell(1, 7), hasShield: true),
            new UnitSetup(Side.Enemy, PieceKind.Rook, Stance.Guard, new Cell(7, 7)),
        }, seed: 1));

        [Test]
        public void 처음은_배치_그대로다()
        {
            BoardState state = NewState();

            Assert.That(state.Units[1].Cell, Is.EqualTo(new Cell(1, 7)));
            Assert.That(state.Units[1].HasShield, Is.True);
            Assert.That(state.Units[0].HasShield, Is.False);
            Assert.That(state.Units[0].Alive, Is.True);
            Assert.That(state.Order, Is.Empty);
            Assert.That(state.End, Is.Null);
        }

        [Test]
        public void 라운드가_시작되면_순서가_바뀌고_행동한_말이_지워진다()
        {
            BoardState state = NewState();
            state.Apply(new Waited(0, WaitReason.Held));
            Assert.That(state.ActingUnit, Is.EqualTo(0));

            state.Apply(new RoundStarted(2, new[] { 2, 0, 1 }));

            Assert.That(state.Round, Is.EqualTo(2));
            Assert.That(state.Order, Is.EqualTo(new[] { 2, 0, 1 }));
            Assert.That(state.ActingUnit, Is.EqualTo(-1));
        }

        [Test]
        public void 옮기고_승급하면_칸과_종류가_바뀐다()
        {
            BoardState state = NewState();

            state.Apply(new Moved(0, new Cell(0, 6), new Cell(0, 7)));
            state.Apply(new Promoted(0, PieceKind.Queen));

            Assert.That(state.Units[0].Cell, Is.EqualTo(new Cell(0, 7)));
            Assert.That(state.Units[0].Kind, Is.EqualTo(PieceKind.Queen));
            Assert.That(state.ActingUnit, Is.EqualTo(0));
        }

        [Test]
        public void 잡으면_상대가_사라지고_그_칸으로_간다()
        {
            BoardState state = NewState();

            state.Apply(new Captured(0, 1, new Cell(0, 6), new Cell(1, 7)));

            Assert.That(state.Units[1].Alive, Is.False);
            Assert.That(state.Units[0].Cell, Is.EqualTo(new Cell(1, 7)));
        }

        [Test]
        public void 보호막은_받으면_생기고_깨지면_사라지며_공격한_말은_제자리다()
        {
            BoardState state = NewState();

            state.Apply(new ShieldGranted(2));
            Assert.That(state.Units[2].HasShield, Is.True);
            state.Apply(new ShieldBroken(0, 1));

            Assert.That(state.Units[1].HasShield, Is.False);
            Assert.That(state.Units[1].Alive, Is.True);
            Assert.That(state.Units[0].Cell, Is.EqualTo(new Cell(0, 6)));
        }

        [Test]
        public void 킹이_잡히면_보호막이_사라지고_멈칫은_한_번_쉬면_풀린다()
        {
            BoardState state = NewState();
            state.Apply(new ShieldGranted(2));

            state.Apply(new KingFell(Side.Enemy, new[] { 2 }, new[] { 2 }));
            Assert.That(state.Units[2].HasShield, Is.False);
            Assert.That(state.Units[2].Stunned, Is.True);

            state.Apply(new Waited(2, WaitReason.Stunned));
            Assert.That(state.Units[2].Stunned, Is.False);
        }

        [Test]
        public void 모두_돌격과_끝이_남는다()
        {
            BoardState state = NewState();
            var end = new BattleEnded(null, EndReason.Judged, 30);

            state.Apply(new Waited(0, WaitReason.Held));
            state.Apply(new AllOutStarted());
            state.Apply(end);

            Assert.That(state.AllOut, Is.True);
            Assert.That(state.ActingUnit, Is.EqualTo(-1), "라운드 사이라 아무의 차례도 아니다");
            Assert.That(state.End, Is.SameAs(end));
        }

        [Test]
        public void 잡으면_수와_가치가_쌓이고_보호막을_깨면_그대로다()
        {
            BoardState state = Fight(PieceKind.Rook, PieceKind.Pawn);

            state.Apply(new ShieldBroken(3, 0));
            Assert.That(state.Units[3].Captures, Is.EqualTo(0));

            Capture(state, 3, 0);
            Capture(state, 3, 1);
            Assert.That((state.Units[3].Captures, state.Units[3].CapturedValue),
                Is.EqualTo((2, PieceDef.Of(PieceKind.Rook).Value + PieceDef.Of(PieceKind.Pawn).Value)));
            Assert.That(state.Units[0].Captures, Is.EqualTo(0));
        }

        [Test]
        public void 가장_많이_잡은_적은_수로_고른다()
        {
            BoardState state = Fight(PieceKind.Queen, PieceKind.Queen, PieceKind.Pawn, PieceKind.Pawn, PieceKind.Pawn);
            Capture(state, 6, 0);
            Capture(state, 6, 1);
            Capture(state, 7, 2);
            Capture(state, 7, 3);
            Capture(state, 7, 4);

            Assert.That(state.TopEnemyCapturer(), Is.EqualTo(7));
        }

        [Test]
        public void 수가_같으면_가치가_큰_쪽이고_그것도_같으면_번호가_앞이다()
        {
            BoardState byValue = Fight(PieceKind.Pawn, PieceKind.Pawn, PieceKind.Pawn, PieceKind.Rook);
            Capture(byValue, 5, 0);
            Capture(byValue, 5, 1);
            Capture(byValue, 6, 2);
            Capture(byValue, 6, 3);
            Assert.That(byValue.TopEnemyCapturer(), Is.EqualTo(6));

            BoardState byId = Fight(PieceKind.Pawn, PieceKind.Pawn, PieceKind.Pawn, PieceKind.Pawn);
            Capture(byId, 6, 0);
            Capture(byId, 6, 1);
            Capture(byId, 5, 2);
            Capture(byId, 5, 3);
            Assert.That(byId.TopEnemyCapturer(), Is.EqualTo(5));
        }

        [Test]
        public void 하나만_잡은_적과_내_말은_짚지_않는다()
        {
            BoardState state = Fight(PieceKind.Rook, PieceKind.Pawn);
            Capture(state, 3, 1);
            Capture(state, 0, 3);
            Capture(state, 0, 4);

            Assert.That(state.Units[0].Captures, Is.EqualTo(2));
            Assert.That(state.TopEnemyCapturer(), Is.EqualTo(-1));
        }

        [Test]
        public void 승급한_말은_처음_종류도_적는다()
        {
            BoardState state = NewState();
            Assert.That(PieceLabels.Name(state.Units[0]), Is.EqualTo("폰"));

            state.Apply(new Promoted(0, PieceKind.Queen));

            Assert.That(PieceLabels.Name(state.Units[0]), Is.EqualTo("퀸이 된 폰"));
        }

        [TestCase("퀸이 된 폰", "퀸이 된 폰이")]
        [TestCase("나이트", "나이트가")]
        public void 받침에_맞는_조사를_붙인다(string word, string expected)
        {
            Assert.That(PieceLabels.WithSubjectParticle(word), Is.EqualTo(expected));
        }

        [Test]
        public void 모르는_사건은_조용히_넘기지_않는다()
        {
            Assert.Throws<ArgumentException>(() => NewState().Apply(new UnknownEvent()));
        }

        // 0번부터 내 말 army, 이어서 내 킹, 그 뒤로 적 킹과 적 룩이다.
        private static BoardState Fight(params PieceKind[] army)
        {
            var units = new List<UnitSetup>();
            foreach (PieceKind kind in army)
                units.Add(new UnitSetup(Side.Player, kind, Stance.Assault, new Cell(units.Count, 1)));
            units.Add(new UnitSetup(Side.Player, PieceKind.King, Stance.Guard, new Cell(0, 0)));
            units.Add(new UnitSetup(Side.Enemy, PieceKind.King, Stance.Guard, new Cell(0, 7)));
            units.Add(new UnitSetup(Side.Enemy, PieceKind.Rook, Stance.Assault, new Cell(1, 7)));
            return new BoardState(new BattleSetup(8, 8, units, seed: 1));
        }

        private static void Capture(BoardState state, int unit, int target) =>
            state.Apply(new Captured(unit, target, state.Units[unit].Cell, state.Units[target].Cell));

        private sealed class UnknownEvent : BattleEvent
        {
        }
    }
}
