using System;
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
        public void 모르는_사건은_조용히_넘기지_않는다()
        {
            Assert.Throws<ArgumentException>(() => NewState().Apply(new UnknownEvent()));
        }

        private sealed class UnknownEvent : BattleEvent
        {
        }
    }
}
