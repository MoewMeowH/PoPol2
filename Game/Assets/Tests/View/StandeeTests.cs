using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ChessRogue.View.Tests
{
    /// <summary>실제 씬에 여섯 종류를 두 편으로 세워 그림 · 표 · 배지 · 누르는 자리 · 화각을 본다.</summary>
    public sealed class StandeeTests
    {
        private static readonly PieceKind[] Kinds = (PieceKind[])Enum.GetValues(typeof(PieceKind));

        private BoardView _board;
        private BoardState _state;
        private UnitView[] _units;

        [UnityTest]
        public IEnumerator 말마다_제_그림과_편_색과_이동_무늬로_선다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Build();
            yield return null;
            FindUnits();

            for (int i = 0; i < _units.Length; i++)
            {
                BoardState.Unit unit = _state.Units[i];
                string at = $"{unit.Side} {unit.Kind}";
                AssertArt(_units[i], unit.Side, unit.Kind);
                Assert.That(MaterialOf(_units[i], "MoveSign").name, Is.EqualTo("Move" + unit.Kind), at);
                Assert.That(MaterialOf(_units[i], "Base").name, Is.EqualTo(unit.Side.ToString()), at);
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 승급하면_반_바퀴_돈_뒤_퀸_그림이_된다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Build();
            yield return null;
            FindUnits();

            foreach (Side side in new[] { Side.Player, Side.Enemy })
            {
                int pawn = _state.Units.ToList().FindIndex(unit => unit.Side == side && unit.Kind == PieceKind.Pawn);
                var promoted = new Promoted(pawn, PieceKind.Queen);
                _board.Show(promoted, _state, 0.45f);
                AssertArt(_units[pawn], side, PieceKind.Pawn);
                _board.Show(promoted, _state, 0.55f);
                AssertArt(_units[pawn], side, PieceKind.Queen);
                Assert.That(MaterialOf(_units[pawn], "MoveSign").name, Is.EqualTo("MoveQueen"));
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 보호막은_그림의_오른쪽_위_잡은_수는_왼쪽_위에_달린다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Build();
            yield return null;
            FindUnits();

            for (int i = 0; i < _units.Length; i++)
            {
                string at = $"{_state.Units[i].Side} {_state.Units[i].Kind}";
                _units[i].ShowShield(1f);
                _units[i].ShowCaptures(3);
                Bounds art = ArtOf(_units[i]).sharedMesh.bounds;
                float height = ArtOf(_units[i]).transform.localScale.y;
                Vector3 shield = _units[i].transform.Find("Standee/ShieldBadge").localPosition;
                Vector3 captures = _units[i].transform.Find("Standee/CaptureBadge").localPosition;

                Assert.That(shield.x, Is.GreaterThan(art.max.x * height), at);
                Assert.That(captures.x, Is.LessThan(art.min.x * height), at);
                Assert.That(shield.y, Is.InRange(height * 0.7f, height), at);
                Assert.That(captures.y, Is.EqualTo(shield.y), at);
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 그림의_끝까지_그_말이_눌리고_그_밖은_그림에_안_닿는다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Build();
            yield return null;
            FindUnits();

            for (int i = 0; i < _units.Length; i++)
            {
                string at = $"{_state.Units[i].Side} {_state.Units[i].Kind}";
                MeshFilter art = ArtOf(_units[i]);
                Vector3[] outline = art.sharedMesh.vertices;
                Vector3 center = art.sharedMesh.bounds.center;
                var ends = new[]
                {
                    outline.OrderBy(point => point.x).First(),
                    outline.OrderBy(point => point.x).Last(),
                    outline.OrderBy(point => point.y).Last(),
                };
                foreach (Vector3 end in ends)
                {
                    Assert.That(_board.UnitAt(RayTo(art, Vector3.Lerp(center, end, 0.95f))), Is.EqualTo(i), $"{at} 안쪽 {end}");
                    Vector3 outside = end;
                    if (end.y == outline.Max(point => point.y))
                        outside.y += 0.1f;
                    else
                        outside = new Vector3(end.x + Mathf.Sign(end.x) * 0.1f, 0.5f, end.z);
                    Assert.That(_units[i].Hit(RayTo(art, outside), out _), Is.False, $"{at} 바깥 {outside}");
                }
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 좁은_화면에서도_판의_좌우가_잘리지_않는다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            Camera camera = Camera.main;

            camera.aspect = 16f / 9f;
            yield return null;
            yield return null;
            Assert.That(Camera.main.fieldOfView, Is.EqualTo(30f).Within(0.001f));
            Camera.main.aspect = 1.6f;
            yield return null;
            yield return null;
            Assert.That(Camera.main.fieldOfView, Is.EqualTo(30f).Within(0.001f));
            float left = FrontLeft();
            Assert.That(left, Is.InRange(0f, 0.5f));
            Camera.main.aspect = 4f / 3f;
            yield return null;
            yield return null;
            Assert.That(Camera.main.fieldOfView, Is.GreaterThan(30f));
            Assert.That(FrontLeft(), Is.EqualTo(left).Within(0.001f));
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (Application.isPlaying)
                yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        // 서로 가리지 않게 한 편을 한 줄에 세우고 두 줄을 떼어 놓는다. 앞서 있던 말은 프레임 끝에 사라진다.
        private void Build()
        {
            var units = new List<UnitSetup>();
            for (int i = 0; i < Kinds.Length; i++)
            {
                units.Add(new UnitSetup(Side.Player, Kinds[i], Stance.Guard, new Cell(i, 1)));
                units.Add(new UnitSetup(Side.Enemy, Kinds[i], Stance.Guard, new Cell(i, 5)));
            }
            var setup = new BattleSetup(8, 8, units, seed: 1);
            _board = Object.FindAnyObjectByType<BoardView>();
            _state = new BoardState(setup);
            _board.Build(setup);
            _board.Sync(_state);
        }

        private void FindUnits()
        {
            UnitView[] shown = _board.GetComponentsInChildren<UnitView>();
            _units = _state.Units.Select(unit => shown.Single(view => BoardView.CellAt(view.transform.localPosition) == unit.Cell)).ToArray();
        }

        private Ray RayTo(MeshFilter art, Vector3 point) =>
            _board.RayAt(Camera.main.WorldToViewportPoint(art.transform.TransformPoint(point)));

        private static void AssertArt(UnitView view, Side side, PieceKind kind)
        {
            string name = kind + (side == Side.Enemy ? "Enemy" : "");
            Material front = ArtOf(view).GetComponent<Renderer>().sharedMaterials[0];
            Assert.That(ArtOf(view).sharedMesh.name, Is.EqualTo(kind.ToString()));
            Assert.That(front.name, Is.EqualTo(name));
            Assert.That(front.mainTexture.name, Is.EqualTo(name));
        }

        private static MeshFilter ArtOf(UnitView view) => view.transform.Find("Standee/Art").GetComponent<MeshFilter>();

        private static Material MaterialOf(UnitView view, string part) => view.transform.Find(part).GetComponent<Renderer>().sharedMaterial;

        private static float FrontLeft() => Camera.main.WorldToViewportPoint(new Vector3(-0.5f, 0f, -0.5f)).x;
    }
}
