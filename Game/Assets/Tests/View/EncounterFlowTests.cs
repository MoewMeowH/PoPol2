using System.Collections;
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
        // 처음 배치로는 지고, 룩을 퀸과 같은 줄에 두면 먼저 잡아 이긴다.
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

            _flow.Deployment.SetStance(0, Stance.Escort);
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
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator 배치에서_보인_순서와_보호막이_전투의_시작과_같다()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            yield return new EnterPlayMode();
            yield return null;
            Find();
            foreach (Encounter encounter in Encounters.All)
            {
                _flow.Begin(new[] { encounter });
                // 앞 상대의 말은 프레임 끝에 사라진다.
                yield return null;
                string[] order = Order();
                int shields = ShieldCount();
                BattleResult battle = BattleSimulator.Run(_flow.Deployment.ToSetup());

                Assert.That(shields, Is.EqualTo(battle.Events.OfType<ShieldGranted>().Count()), encounter.Name);
                Assert.That(order, Is.EqualTo(battle.Events.OfType<RoundStarted>().First().Order.Select(id =>
                    $"{PieceLabels.Symbol(battle.Setup.Units[id].Kind)} {PieceLabels.Name(battle.Setup.Units[id].Kind)}")), encounter.Name);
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
            _started = 0;
            _player.Started += CountStart;
            Click("start");
            yield return null;
            Assert.That(_started, Is.EqualTo(1));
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
            for (VisualElement element = _ui.Q(name); element != null; element = element.parent)
            {
                if (element.style.display == DisplayStyle.None)
                    return false;
            }
            return true;
        }

        private string[] Order() => _ui.Q("order").Children().Cast<Label>().Select(row => row.text).ToArray();

        private static int ShieldCount() =>
            Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None).Count(view => view.transform.Find("Standee/ShieldBadge").gameObject.activeSelf);

        private static Vector3[] ShownPositions() =>
            Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None).Select(view => view.transform.localPosition).ToArray();

        private static string Describe(Deployment deployment) =>
            string.Join(" ", deployment.Army.Select(unit => $"{unit.Kind} {unit.Cell} {unit.Stance}"));

        private static Encounter Create(string name, PieceKind enemy) => new Encounter(name,
            new[] { new UnitSetup(Side.Enemy, enemy, Stance.Assault, new Cell(0, 7)) }, new[] { PieceKind.King, PieceKind.Rook }, 2);
    }
}
