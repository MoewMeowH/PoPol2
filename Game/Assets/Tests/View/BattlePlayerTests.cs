using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChessRogue.View.Tests
{
    /// <summary>실제 전투 씬을 재생해 끝의 판이 규칙이 낸 사건의 결과와 같은지 본다.</summary>
    public sealed class BattlePlayerTests
    {
        [UnityTest]
        public IEnumerator 끝까지_재생한_판과_건너뛴_판이_규칙_결과와_같다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();

            var player = Object.FindAnyObjectByType<BattlePlayer>();
            Time.captureDeltaTime = 0.05f;
            foreach (ArmySize size in new[] { ArmySize.Five, ArmySize.Ten })
            {
                for (ulong seed = 1; seed <= 3; seed++)
                {
                    string at = $"시드 {seed} {size}";
                    BattleResult battle = BattleSimulator.Run(RandomBattle.Create(seed, size));
                    var expected = new BoardState(battle.Setup);
                    foreach (BattleEvent battleEvent in battle.Events)
                        expected.Apply(battleEvent);

                    player.Play(battle);
                    player.SetSpeed(4);
                    // 재생이 끝나지 않으면 시험이 멈추지 않으므로 프레임 수를 막아 둔다 (프레임마다 전투 0.2초).
                    for (int frame = 0; frame < 1000 && player.IsPlaying; frame++)
                        yield return null;
                    Assert.That(player.IsPlaying, Is.False, at);
                    AssertSame(player.State, expected, battle, at + " 재생");

                    player.Replay();
                    Assert.That(player.IsPlaying, Is.True, at + " 다시 보기");
                    Assert.That(Describe(player.State), Is.EqualTo(Describe(new BoardState(battle.Setup))), at + " 다시 보기");
                    Assert.That(CaptureBadges.Shown(), Is.Empty, at + " 다시 보기");
                    yield return null;
                    player.Skip();
                    Assert.That(player.IsPlaying, Is.False, at + " 건너뛰기");
                    AssertSame(player.State, expected, battle, at + " 건너뛰기");
                }
            }

            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 잡은_수는_잡는_말이_닿는_순간에_오른다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();

            var player = Object.FindAnyObjectByType<BattlePlayer>();
            Time.captureDeltaTime = 0.05f;
            var end = new BattleEnded(Side.Enemy, EndReason.Wipeout, 1);
            player.Play(new BattleResult(new BattleSetup(8, 8, new[]
            {
                new UnitSetup(Side.Player, PieceKind.King, Stance.Guard, new Cell(0, 0)),
                new UnitSetup(Side.Enemy, PieceKind.Rook, Stance.Assault, new Cell(0, 7)),
            }, seed: 1), new BattleEvent[] { new Captured(1, 0, new Cell(0, 7), new Cell(0, 0)), end }, end));

            for (int frame = 0; frame < 1000 && player.State.Units[1].Captures == 0; frame++)
                yield return null;
            Assert.That(player.State.Units[1].Captures, Is.EqualTo(1));
            Assert.That(CaptureBadges.Shown(), Is.Empty, "아직 달려가는 중이다");

            for (int frame = 0; frame < 1000 && player.IsPlaying && CaptureBadges.Shown().Length == 0; frame++)
                yield return null;
            Assert.That(player.IsPlaying, Is.True, "연출이 끝나기 전에 올라야 한다");
            Assert.That(CaptureBadges.Shown(), Is.EqualTo(new[] { $"{new Cell(0, 0)} 1" }));
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 모두_돌격이_되면_성향_표가_돌격으로_바뀌고_다시_보면_돌아온다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();

            var player = Object.FindAnyObjectByType<BattlePlayer>();
            Time.captureDeltaTime = 0.05f;
            var end = new BattleEnded(null, EndReason.Judged, 30);
            player.Play(new BattleResult(new BattleSetup(8, 8, new[]
            {
                new UnitSetup(Side.Player, PieceKind.King, Stance.Guard, new Cell(0, 0)),
                new UnitSetup(Side.Player, PieceKind.Rook, Stance.Escort, new Cell(1, 0)),
                new UnitSetup(Side.Enemy, PieceKind.Rook, Stance.Assault, new Cell(7, 7)),
                new UnitSetup(Side.Enemy, PieceKind.King, Stance.Guard, new Cell(6, 7)),
            }, seed: 1), new BattleEvent[] { new AllOutStarted(), end }, end));
            // 앞서 있던 말은 프레임 끝에 사라진다.
            yield return null;
            string[] chosen = { "0 StanceGuard", "1 StanceEscort", "6 StanceGuard", "7 StanceAssault" };
            string[] allOut = { "0 StanceAssault", "1 StanceAssault", "6 StanceAssault", "7 StanceAssault" };

            for (int frame = 0; frame < 1000 && !player.State.AllOut; frame++)
                yield return null;
            yield return null;
            Assert.That(player.IsPlaying, Is.True);
            Assert.That(StanceSigns(), Is.EqualTo(allOut), "바뀌는 순간");
            player.Skip();
            Assert.That(StanceSigns(), Is.EqualTo(allOut), "끝난 판");
            player.Replay();
            Assert.That(player.State.AllOut, Is.False);
            Assert.That(StanceSigns(), Is.EqualTo(chosen), "다시 보기");
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (Application.isPlaying)
                yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        private static string[] StanceSigns() => Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None)
            .OrderBy(view => view.transform.localPosition.x)
            .Select(view => $"{BoardView.CellAt(view.transform.localPosition).X} {view.transform.Find("StanceSign").GetComponent<Renderer>().sharedMaterial.name}")
            .ToArray();

        private static void AssertSame(BoardState actual, BoardState expected, BattleResult battle, string at)
        {
            Assert.That(actual.End, Is.SameAs(battle.End), at);
            Assert.That(Describe(actual), Is.EqualTo(Describe(expected)), at);

            IEnumerable<Vector3> shown = Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None).Select(view => view.transform.localPosition);
            IEnumerable<Vector3> living = expected.Units.Where(unit => unit.Alive).Select(unit => new Vector3(unit.Cell.X, 0f, unit.Cell.Y));
            Assert.That(shown, Is.EquivalentTo(living), at + " 화면의 말");

            IEnumerable<string> badges = expected.Units.Where(unit => unit.Alive && unit.Side == Side.Enemy && unit.Captures > 0)
                .Select(unit => $"{unit.Cell} {unit.Captures}");
            Assert.That(CaptureBadges.Shown(), Is.EquivalentTo(badges), at + " 잡은 수 배지");
        }

        private static string[] Describe(BoardState state) =>
            state.Units.Select(unit => $"{unit.Side} {unit.Kind} {unit.Cell} {unit.Alive} {unit.HasShield} {unit.Stunned} {unit.Captures} {unit.CapturedValue}").ToArray();
    }
}
