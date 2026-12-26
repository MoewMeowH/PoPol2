using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace ChessRogue.View.Tests
{
    /// <summary>실제 씬에서 배치 → 전투 → 재도전 → 다음 상대가 이어지는지 단추를 눌러 본다. 상대는 시험이 직접 만든다.</summary>
    public sealed class EncounterFlowTests
    {
        // 룩을 수비로 두면 지고, 룩을 퀸과 같은 줄로 옮기면 먼저 잡아 이긴다.
        private static readonly Encounter Hard = Create("어려운 상대", PieceKind.Queen);

        // 처음 배치로도 이긴다.
        private static readonly Encounter Easy = Create("쉬운 상대", PieceKind.Rook);

        private EncounterFlow _flow;
        private BattlePlayer _player;
        private VisualElement _ui;
        private int _started;

        [UnityTest]
        public IEnumerator 지면_배치가_남고_고쳐서_이기면_다음으로_가고_마지막을_이기면_끝_화면이_나온다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            _flow.Begin(new[] { Hard, Easy });
            Assert.That(IsShown("start"), Is.True);
            Assert.That(IsShown("skip"), Is.False);

            _flow.Deployment.SetStance(1, Stance.Guard);
            string placed = Describe(_flow.Deployment);
            Click("start");
            yield return null;
            Click("skip");
            yield return null;
            Assert.That(_player.State.End.Winner, Is.EqualTo(Side.Enemy));
            Assert.That((IsShown("edit"), IsShown("next"), IsShown("cleared")), Is.EqualTo((true, false, false)));

            Click("replay");
            yield return null;
            Assert.That(_player.IsPlaying, Is.True);
            Assert.That(IsShown("result-card"), Is.False);
            Click("skip");
            yield return null;

            Click("edit");
            yield return null;
            Assert.That(_flow.Index, Is.EqualTo(0));
            Assert.That(Describe(_flow.Deployment), Is.EqualTo(placed));
            Assert.That(ShownPositions(), Is.EquivalentTo(_flow.Deployment.ToSetup().Units.Select(unit => BoardView.Position(unit.Cell))));

            _flow.Deployment.Move(1, new Cell(0, 0));
            Click("start");
            yield return null;
            Click("skip");
            yield return null;
            Assert.That(_player.State.End.Winner, Is.EqualTo(Side.Player));
            Assert.That((IsShown("edit"), IsShown("next"), IsShown("cleared")), Is.EqualTo((false, true, false)));

            Click("next");
            yield return null;
            Assert.That(_flow.Index, Is.EqualTo(1));
            Click("start");
            yield return null;
            Click("skip");
            yield return null;
            Assert.That(_player.State.End.Winner, Is.EqualTo(Side.Player));
            Assert.That((IsShown("result-card"), IsShown("cleared")), Is.EqualTo((false, true)));

            Click("restart");
            yield return null;
            Assert.That(_flow.Index, Is.EqualTo(0));
            Assert.That((IsShown("start"), IsShown("cleared")), Is.EqualTo((true, false)));
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 비기면_다음으로_가지_않고_고치러_간다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            _flow.Begin(new[] { Easy, Easy });
            var end = new BattleEnded(null, EndReason.Judged, 30);
            _player.Play(new BattleResult(_flow.Deployment.ToSetup(), new BattleEvent[] { end }, end));
            Click("skip");
            yield return null;

            Assert.That((IsShown("edit"), IsShown("next")), Is.EqualTo((true, false)));
            Click("edit");
            yield return null;
            Assert.That(_flow.Index, Is.EqualTo(0));
            Assert.That(IsShown("start"), Is.True);

            // 단추를 거치지 않고 튼 전투도 마지막 상대를 이기면 끝 화면이다.
            _flow.NextEncounter();
            end = new BattleEnded(Side.Player, EndReason.Wipeout, 1);
            _player.Play(new BattleResult(_flow.Deployment.ToSetup(), new BattleEvent[] { end }, end));
            Click("skip");
            yield return null;
            Assert.That((IsShown("next"), IsShown("cleared")), Is.EqualTo((false, true)));
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 지면_가장_많이_잡은_적을_짚고_배치를_고쳐도_남다가_다음_상대에서_사라진다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            Encounter encounter = Mirror(Side.Player);
            _flow.Begin(new[] { encounter, Easy });
            // 앞 상대의 말은 프레임 끝에 사라진다.
            yield return null;
            string goal = _ui.Q<Label>("goal").text;
            Assert.That(CaptureBadges.Shown(), Is.Empty);

            // 0~2번이 내 킹 · 폰 · 룩, 3~5번이 적 킹 · 폰 · 룩이다.
            Play(new BattleEvent[]
            {
                new Captured(4, 1, new Cell(3, 6), new Cell(4, 1)),
                new Captured(4, 2, new Cell(4, 1), new Cell(5, 0)),
                new Promoted(4, PieceKind.Queen),
                new Captured(5, 0, new Cell(7, 7), new Cell(4, 0)),
            }, Side.Enemy);
            Click("skip");
            yield return null;
            Assert.That(_ui.Q<Label>("result-top").text, Is.EqualTo("가장 많이 잡은 적: 퀸이 된 폰 · 내 말 2개"));
            Assert.That(IsShown("result-top"), Is.True);
            Assert.That(CaptureBadges.Shown(), Is.EquivalentTo(new[] { $"{new Cell(5, 0)} 2", $"{new Cell(4, 0)} 1" }));

            Click("edit");
            yield return null;
            AssertBlamed();
            Drag(_flow.Deployment.Army[2].Cell, new Cell(0, 0));
            Assert.That(_flow.Deployment.Army[2].Cell, Is.EqualTo(new Cell(0, 0)));
            AssertBlamed();
            Press(new Cell(0, 0));
            Release(new Cell(0, 0));
            Click("stance-escort");
            AssertBlamed();
            var hud = Object.FindAnyObjectByType<BattleHud>();
            hud.gameObject.SetActive(false);
            hud.gameObject.SetActive(true);
            _ui = hud.GetComponent<UIDocument>().rootVisualElement;
            AssertBlamed();

            // 짚을 적이 없는 판을 새로 지면 지난 표시가 남지 않는다.
            Play(new BattleEvent[] { new Captured(5, 0, new Cell(7, 7), new Cell(4, 0)) }, null);
            Assert.That(_ui.Q<Label>("goal").text, Is.EqualTo(goal), "전투 중에는 지난 전투를 말하지 않는다");
            Click("skip");
            yield return null;
            Assert.That(IsShown("result-top"), Is.False);
            Click("edit");
            yield return null;
            Assert.That(CaptureBadges.Shown(), Is.Empty);
            Assert.That(_ui.Q<Label>("goal").text, Is.EqualTo(goal));

            var twice = new BattleEvent[]
            {
                new Captured(4, 1, new Cell(3, 6), new Cell(4, 1)),
                new Captured(4, 2, new Cell(4, 1), new Cell(5, 0)),
            };
            Play(twice, null);
            Click("skip");
            yield return null;
            Assert.That(IsShown("result-top"), Is.True, "비겨도 짚는다");
            Click("edit");
            yield return null;
            Assert.That(CaptureBadges.Shown(), Is.Not.Empty);

            Play(twice, Side.Player);
            Click("skip");
            yield return null;
            Assert.That(IsShown("result-top"), Is.False, "이기면 짚지 않는다");
            Click("next");
            yield return null;
            Assert.That(CaptureBadges.Shown(), Is.Empty);
            Assert.That(_ui.Q<Label>("goal").text, Is.EqualTo(goal));
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 마우스로_옮기고_자리를_바꾸고_성향을_정한다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            _flow.Begin(new[] { Easy });
            yield return null;
            Cell king = _flow.Deployment.Army[0].Cell;
            Cell rook = _flow.Deployment.Army[1].Cell;
            Assert.That(ShieldCells(), Is.EqualTo(new[] { rook }), "킹 옆의 룩이 보호막을 받는다");

            var far = new Cell(0, 1);
            Drag(rook, far);
            Assert.That(_flow.Deployment.Army[1].Cell, Is.EqualTo(far));
            Assert.That(ShownPositions(), Does.Contain(BoardView.Position(far)));
            Assert.That(ShieldCells(), Is.Empty, "킹에게서 멀어지면 방패가 사라진다");

            Drag(far, king);
            Assert.That((_flow.Deployment.Army[0].Cell, _flow.Deployment.Army[1].Cell), Is.EqualTo((far, king)));

            Drag(king, new Cell(3, 4));
            Assert.That(_flow.Deployment.Army[1].Cell, Is.EqualTo(king), "진영 밖에 놓으면 돌아온다");
            Assert.That(ShownPositions(), Does.Contain(BoardView.Position(king)));

            Press(king);
            Release(king);
            Assert.That(IsShown("stance-menu"), Is.True);
            Click("stance-guard");
            Assert.That(_flow.Deployment.Army[1].Stance, Is.EqualTo(Stance.Guard));
            Assert.That(IsShown("stance-menu"), Is.False);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 빈_곳을_눌러_메뉴를_닫으면_강조와_이동_칸도_사라진다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            _flow.Begin(new[] { Easy });
            yield return null;
            Cell rook = _flow.Deployment.Army[1].Cell;
            var empty = new Cell(0, 3);

            Press(rook);
            Release(rook);
            Hover(empty);
            for (int i = 0; i < 5; i++)
                yield return null;
            Assert.That(IsShown("stance-menu"), Is.True);
            Assert.That(Marked(MoveMarks), Is.Not.Empty, "메뉴를 연 말은 마우스가 떠나도 이동 칸이 보인다");

            Press(empty);
            Release(empty);
            Assert.That(IsShown("stance-menu"), Is.False);
            Assert.That(Marked(MoveMarks), Is.Empty);
            Assert.That(_ui.Query(className: "order-row--highlighted").ToList(), Is.Empty);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 배치_중에_내_진영과_보호막_칸이_보이고_이동_칸은_위험과_잡기를_가른다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            _flow.Begin(new[] { Hard });
            yield return null;
            var king = new Cell(3, 0);
            var rook = new Cell(4, 0);
            Assert.That((_flow.Deployment.Army[0].Cell, _flow.Deployment.Army[1].Cell), Is.EqualTo((king, rook)));

            Bounds home = Object.FindAnyObjectByType<BoardMarks>().transform.Find("Home").GetComponent<Renderer>().bounds;
            for (int x = -1; x <= 8; x++)
            {
                for (int y = -1; y <= 8; y++)
                {
                    var cell = new Cell(x, y);
                    Vector3 position = BoardView.Position(cell);
                    position.y = home.center.y;
                    Assert.That(home.Contains(position), Is.EqualTo(Deployment.IsMyZone(cell)), cell.ToString());
                }
            }
            Assert.That(Marked("MarkKingShield"), Is.EquivalentTo(Cells((2, 0), (3, 0), (4, 0), (2, 1), (3, 1), (4, 1))));

            // 퀸은 (0,7)에서 맨 윗줄과 (7,0)까지의 대각선을 노린다.
            Press(rook);
            Release(rook);
            Assert.That(Marked("MarkTurn"), Is.EqualTo(new[] { rook }));
            Assert.That(Marked("MarkDanger"), Is.EquivalentTo(Cells((4, 3), (4, 7), (7, 0))));
            Assert.That(Marked("MarkMove"), Is.EquivalentTo(Cells((4, 1), (4, 2), (4, 4), (4, 5), (4, 6), (5, 0), (6, 0))));
            Assert.That(Marked("MarkCapture"), Is.Empty);

            // 퀸과 같은 줄에 서면 가는 길은 위험해도 퀸을 잡은 칸은 안전하다.
            var corner = new Cell(0, 0);
            Drag(rook, corner);
            Press(corner);
            Release(corner);
            Assert.That(Marked("MarkCapture"), Is.EqualTo(Cells((0, 7))));
            Assert.That(Marked("MarkDanger"), Is.EquivalentTo(Cells((0, 1), (0, 2), (0, 3), (0, 4), (0, 5), (0, 6))));
            Assert.That(Marked("MarkMove"), Is.EquivalentTo(Cells((1, 0), (2, 0))));
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 적_말에_올리면_내_말이_노리는_칸도_빗금이_아니다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            _flow.Begin(new[] { Hard });
            yield return null;
            // 룩이 퀸과 같은 줄에 서면 퀸이 내려올 칸을 모두 노린다.
            Drag(new Cell(4, 0), new Cell(0, 0));
            var queen = new Cell(0, 7);
            Hover(queen);
            for (int i = 0; i < 5; i++)
                yield return null;

            Assert.That(Marked("MarkTurn"), Is.EqualTo(new[] { queen }));
            Assert.That(Marked("MarkDanger"), Is.Empty);
            Assert.That(Marked("MarkCapture"), Is.EqualTo(Cells((0, 0))));
            Assert.That(Marked("MarkMove"), Is.EquivalentTo(Cells(
                (0, 1), (0, 2), (0, 3), (0, 4), (0, 5), (0, 6),
                (1, 7), (2, 7), (3, 7), (4, 7), (5, 7), (6, 7), (7, 7),
                (1, 6), (2, 5), (3, 4), (4, 3), (5, 2), (6, 1), (7, 0))));
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 보호막이_있는_적의_칸은_제자리에서_잡힐_수_있는지로_가른다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            // 내 룩은 (4,0)에서 (4,6)의 폰을 친다. 비숍은 룩의 제자리를, 적 룩은 폰의 칸을 노린다.
            var king = new UnitSetup(Side.Enemy, PieceKind.King, Stance.Guard, new Cell(4, 7));
            var bishop = new UnitSetup(Side.Enemy, PieceKind.Bishop, Stance.Guard, new Cell(0, 4));
            var rook = new UnitSetup(Side.Enemy, PieceKind.Rook, Stance.Guard, new Cell(0, 6));
            var pawn = new UnitSetup(Side.Enemy, PieceKind.Pawn, Stance.Guard, new Cell(4, 6));
            var shielded = new UnitSetup(Side.Enemy, PieceKind.Pawn, Stance.Guard, new Cell(4, 6), hasShield: true);
            var cases = new (string at, string mark, UnitSetup[] enemies)[]
            {
                ("킹 보호막을 받을 적, 제자리 안전", "MarkCapture", new[] { pawn, king }),
                ("킹 보호막을 받을 적, 제자리 위험", "MarkDanger", new[] { pawn, king, bishop }),
                ("보호막이 있는 적, 제자리 안전", "MarkCapture", new[] { shielded, rook }),
                ("보호막이 있는 적, 제자리 위험", "MarkDanger", new[] { shielded, bishop }),
                ("보호막 없는 적, 도착 칸 안전", "MarkCapture", new[] { pawn, bishop }),
                ("보호막 없는 적, 도착 칸 위험", "MarkDanger", new[] { pawn, rook }),
            };
            var wrong = new List<string>();
            for (int i = 0; i < cases.Length; i++)
            {
                _flow.Begin(new[] { new Encounter(cases[i].at, cases[i].enemies, new[] { PieceKind.King, PieceKind.Rook }, 2) });
                // 앞 상대의 말은 프레임 끝에 사라진다.
                yield return null;
                Press(new Cell(4, 0));
                Release(new Cell(4, 0));
                string mark = new[] { "MarkMove", "MarkCapture", "MarkDanger" }.Single(name => Marked(name).Contains(new Cell(4, 6)));
                if (mark != cases[i].mark)
                    wrong.Add($"{cases[i].at}: {mark}");
            }
            Assert.That(wrong, Is.Empty);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 끄는_중에_전투가_시작되면_놓아도_배치가_그대로다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            _flow.Begin(new[] { Easy });
            yield return null;
            string placed = Describe(_flow.Deployment);
            Cell rook = _flow.Deployment.Army[1].Cell;

            Press(rook);
            Hover(new Cell(6, 0));
            Assert.That(Marked("MarkDrop"), Is.EqualTo(new[] { new Cell(6, 0) }));
            Click("start");
            Hover(new Cell(7, 0));
            Release(new Cell(7, 0));

            Assert.That(Describe(_flow.Deployment), Is.EqualTo(placed));
            Assert.That(MarkCount(), Is.EqualTo(0), "놓을 칸도 내 진영도 남지 않는다");
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 배치에서_보인_순서와_보호막이_전투의_시작과_같다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            foreach (Encounter encounter in Encounters.All.Prepend(Mirror(Side.Player)).Prepend(Mirror(Side.Enemy)))
            {
                _flow.Begin(new[] { encounter });
                // 앞 상대의 말은 프레임 끝에 사라진다.
                yield return null;
                AssertPreviewMatchesBattle(encounter);

                // 킹을 구석으로 옮기면 보호막을 받을 말이 달라진다.
                int king = encounter.Army.ToList().IndexOf(PieceKind.King);
                Drag(_flow.Deployment.Army[king].Cell, new Cell(0, 0));
                Assert.That(_flow.Deployment.Army[king].Cell, Is.EqualTo(new Cell(0, 0)), encounter.Name);
                AssertPreviewMatchesBattle(encounter);
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator UI를_껐다_켜도_한_번만_눌리고_화면이_다시_채워진다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            _flow.Begin(new[] { Easy });
            var hud = Object.FindAnyObjectByType<BattleHud>();
            int rows = Order().Length;

            // 컴포넌트만 껐다 켜면 요소는 그대로고, 오브젝트를 껐다 켜면 요소가 새로 만들어진다.
            hud.enabled = false;
            hud.enabled = true;
            yield return null;
            Assert.That(Order().Length, Is.EqualTo(rows));

            hud.gameObject.SetActive(false);
            yield return null;
            hud.gameObject.SetActive(true);
            _ui = hud.GetComponent<UIDocument>().rootVisualElement;
            yield return null;
            Assert.That(Order().Length, Is.EqualTo(rows));
            Assert.That(IsShown("start"), Is.True);

            hud.enabled = false;
            hud.enabled = true;
            Assert.That(Order().Length, Is.EqualTo(rows));
            _started = 0;
            _player.Started += CountStart;
            Click("start");
            yield return null;
            Assert.That(_started, Is.EqualTo(1));

            // 꺼진 동안에도 전투는 흘러간다.
            for (int i = 0; i < 100000 && _player.State.Round == 0; i++)
                yield return null;
            hud.gameObject.SetActive(false);
            for (int i = 0; i < 100000 && _player.State.ActingUnit < 0; i++)
                yield return null;
            hud.gameObject.SetActive(true);
            _ui = hud.GetComponent<UIDocument>().rootVisualElement;
            Assert.That((_player.State.Round, _player.State.ActingUnit), Is.Not.EqualTo((1, -1)));
            Assert.That(_player.IsPlaying, Is.True);
            Assert.That(Order().Length, Is.EqualTo(_player.State.Order.Count));
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (Application.isPlaying)
                yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        private void Find()
        {
            _flow = Object.FindAnyObjectByType<EncounterFlow>();
            _player = Object.FindAnyObjectByType<BattlePlayer>();
            _ui = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        }

        private void Play(BattleEvent[] events, Side? winner)
        {
            var end = new BattleEnded(winner, EndReason.Wipeout, 1);
            _player.Play(new BattleResult(_flow.Deployment.ToSetup(), events.Append(end).ToArray(), end));
        }

        // 표시는 지난 전투에서 움직인 칸이 아니라 그 적이 처음 서 있는 칸에 달린다.
        private void AssertBlamed()
        {
            Assert.That(CaptureBadges.Shown(), Is.EqualTo(new[] { $"{new Cell(3, 6)} 2" }));
            Assert.That(_ui.Q<Label>("goal").text, Is.EqualTo("지난번 퀸이 된 폰이 내 말 2개를 잡음"));
        }

        // 지역 변수를 잡는 람다는 재생 모드로 들어갈 때 사라져 필드로 센다.
        private void CountStart() => _started++;

        private void Click(string name)
        {
            Assert.That(IsShown(name), Is.True, $"{name} 단추가 보여야 누를 수 있다");
            var button = _ui.Q<Button>(name);
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        private bool IsShown(string name)
        {
            VisualElement shown = _ui.Q(name);
            Assert.That(shown, Is.Not.Null, $"{name} 요소가 없다");
            for (VisualElement element = shown; element != null; element = element.parent)
            {
                if (element.style.display == DisplayStyle.None)
                    return false;
            }
            return true;
        }

        // 말의 발이 닿는 칸 가운데를 누른다. 그림 말고 칸으로 잡아도 같은 말이어야 한다.
        private void Hover(Cell cell) => Send(cell, EventType.MouseMove);

        private void Press(Cell cell) => Send(cell, EventType.MouseDown);

        private void Release(Cell cell) => Send(cell, EventType.MouseUp);

        private void Drag(Cell from, Cell to)
        {
            Press(from);
            Hover(to);
            Release(to);
        }

        private void Send(Cell cell, EventType type)
        {
            Vector2 view = Camera.main.WorldToViewportPoint(BoardView.Position(cell));
            Rect screen = _ui.panel.visualTree.worldBound;
            var mouse = new Event
            {
                type = type,
                button = 0,
                mousePosition = new Vector2(view.x * screen.width, (1f - view.y) * screen.height),
            };
            EventBase pointer = type switch
            {
                EventType.MouseDown => PointerDownEvent.GetPooled(mouse),
                EventType.MouseUp => PointerUpEvent.GetPooled(mouse),
                _ => PointerMoveEvent.GetPooled(mouse),
            };
            using (pointer)
            {
                VisualElement surface = _ui.Q("board-input");
                pointer.target = surface;
                surface.SendEvent(pointer);
            }
        }

        private void AssertPreviewMatchesBattle(Encounter encounter)
        {
            BattleResult battle = BattleSimulator.Run(_flow.Deployment.ToSetup());
            var units = battle.Setup.Units;

            Assert.That(ShieldCells(), Is.EquivalentTo(battle.Events.OfType<ShieldGranted>().Select(e => units[e.UnitId].Cell)), encounter.Name);
            Assert.That(Order(), Is.EqualTo(battle.Events.OfType<RoundStarted>().First().Order.Select(id =>
                $"{units[id].Side} {PieceLabels.Symbol(units[id].Kind)} {PieceLabels.Name(units[id].Kind)}")), encounter.Name);
            Assert.That(_ui.Q<Label>("first-side").text, Does.Contain(BattleSimulator.FirstSide(encounter.Seed) == Side.Player ? "파랑" : "빨강"), encounter.Name);
        }

        private string[] Order() => _ui.Q("order").Children().Cast<Label>()
            .Select(row => $"{(row.ClassListContains("order-row--player") ? Side.Player : Side.Enemy)} {row.text}").ToArray();

        private static Cell[] ShieldCells() => Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None)
            .Where(view => view.transform.Find("Standee/ShieldBadge").gameObject.activeSelf)
            .Select(view => BoardView.CellAt(view.transform.localPosition)).ToArray();

        private static int MarkCount() =>
            Object.FindAnyObjectByType<BoardMarks>().transform.Cast<Transform>().Count(mark => mark.gameObject.activeSelf);

        // 고른 말의 칸과 그 말이 갈 수 있는 칸.
        private static readonly string[] MoveMarks = { "MarkTurn", "MarkMove", "MarkCapture", "MarkDanger" };

        private static Cell[] Marked(params string[] materials) =>
            Object.FindAnyObjectByType<BoardMarks>().GetComponentsInChildren<Renderer>()
                .Where(mark => materials.Contains(mark.sharedMaterial.name))
                .Select(mark => BoardView.CellAt(mark.transform.localPosition)).ToArray();

        private static Cell[] Cells(params (int x, int y)[] cells) => cells.Select(cell => new Cell(cell.x, cell.y)).ToArray();

        private static Vector3[] ShownPositions() =>
            Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None).Select(view => view.transform.localPosition).ToArray();

        private static string Describe(Deployment deployment) =>
            string.Join(" ", deployment.Army.Select(unit => $"{unit.Kind} {unit.Cell} {unit.Stance}"));

        // 양쪽에 같은 종류가 있어야 누가 먼저인지가 순서에 드러난다.
        private static Encounter Mirror(Side first)
        {
            ulong seed = 0;
            while (BattleSimulator.FirstSide(seed) != first)
                seed++;
            return new Encounter($"{first} 먼저", new[]
            {
                new UnitSetup(Side.Enemy, PieceKind.King, Stance.Guard, new Cell(3, 7)),
                new UnitSetup(Side.Enemy, PieceKind.Pawn, Stance.Assault, new Cell(3, 6)),
                new UnitSetup(Side.Enemy, PieceKind.Rook, Stance.Assault, new Cell(7, 7)),
            }, new[] { PieceKind.King, PieceKind.Pawn, PieceKind.Rook }, seed);
        }

        private static Encounter Create(string name, PieceKind enemy) => new Encounter(name,
            new[] { new UnitSetup(Side.Enemy, enemy, Stance.Assault, new Cell(0, 7)) }, new[] { PieceKind.King, PieceKind.Rook }, 2);
    }
}
