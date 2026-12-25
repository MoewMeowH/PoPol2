using System;
using System.Collections.Generic;
using System.Linq;
using ChessRogue.Rules.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessRogue.View
{
    /// <summary>화면의 UI: 위쪽 현황과 결과, 행동 순서 막대, 성향 메뉴, 배치와 전투의 단추.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BattleHud : MonoBehaviour
    {
        private const float MenuGap = 16f;
        private const string Goal = "적을 모두 잡으면 승리";

        private static readonly int[] Speeds = { 1, 2, 4 };
        private static readonly Stance[] Stances = { Stance.Assault, Stance.Guard, Stance.Escort };

        private readonly List<Label> _orderRows = new List<Label>();
        private readonly List<Button> _speedButtons = new List<Button>();
        private readonly List<Button> _stanceButtons = new List<Button>();
        private readonly List<(Button Button, Action Handler)> _clicks = new List<(Button, Action)>();
        private IReadOnlyList<int> _shownOrder;
        private int _speed = 1;
        private int _highlighted = -1;

        private VisualElement _root;
        private VisualElement _status;
        private Label _title;
        private Label _goal;
        private VisualElement _counts;
        private Label _playerCount;
        private Label _enemyCount;
        private VisualElement _resultCard;
        private Label _result;
        private Label _resultDetail;
        private Label _resultTop;
        private Button _edit;
        private Button _next;
        private Label _banner;
        private VisualElement _cleared;
        private Label _firstSide;
        private Label _allOut;
        private VisualElement _order;
        private VisualElement _deployControls;
        private VisualElement _battleControls;
        private VisualElement _stanceMenu;

        /// <summary>이번 상대를 이기면 끝 화면을 보인다.</summary>
        public bool IsLastEncounter { get; set; }

        public event Action<int> SpeedChosen;
        public event Action SkipClicked;
        public event Action ReplayClicked;
        public event Action StartClicked;
        public event Action EditClicked;
        public event Action NextClicked;
        public event Action RestartClicked;
        public event Action<Stance> StanceChosen;

        /// <summary>행동 순서 줄에 마우스를 올렸다. 벗어나면 -1.</summary>
        public event Action<int> RowHovered;

        /// <summary>UI가 새로 만들어져 내용이 비었다.</summary>
        public event Action Rebuilt;

        private void OnEnable()
        {
            // UIDocument는 켜질 때마다 화면을 새로 만들므로 요소도 그때마다 다시 찾는다.
            _root = GetComponent<UIDocument>().rootVisualElement;
            _status = _root.Q("status");
            _title = _root.Q<Label>("title");
            _goal = _root.Q<Label>("goal");
            _counts = _root.Q("counts");
            _playerCount = _root.Q<Label>("player-count");
            _enemyCount = _root.Q<Label>("enemy-count");
            _resultCard = _root.Q("result-card");
            _result = _root.Q<Label>("result");
            _resultDetail = _root.Q<Label>("result-detail");
            _resultTop = _root.Q<Label>("result-top");
            _edit = _root.Q<Button>("edit");
            _next = _root.Q<Button>("next");
            _banner = _root.Q<Label>("banner");
            _cleared = _root.Q("cleared");
            _firstSide = _root.Q<Label>("first-side");
            _allOut = _root.Q<Label>("all-out");
            _order = _root.Q("order");
            _deployControls = _root.Q("deploy-controls");
            _battleControls = _root.Q("battle-controls");
            _stanceMenu = _root.Q("stance-menu");

            OnClick(_root.Q<Button>("skip"), () => SkipClicked?.Invoke());
            OnClick(_root.Q<Button>("replay"), () => ReplayClicked?.Invoke());
            OnClick(_root.Q<Button>("cleared-replay"), () => ReplayClicked?.Invoke());
            OnClick(_root.Q<Button>("start"), () => StartClicked?.Invoke());
            OnClick(_edit, () => EditClicked?.Invoke());
            OnClick(_next, () => NextClicked?.Invoke());
            OnClick(_root.Q<Button>("restart"), () => RestartClicked?.Invoke());
            foreach (int speed in Speeds)
            {
                Button button = _root.Q<Button>($"speed-{speed}");
                OnClick(button, () => SpeedChosen?.Invoke(speed));
                _speedButtons.Add(button);
            }
            foreach (Stance stance in Stances)
            {
                Button button = _root.Q<Button>($"stance-{stance.ToString().ToLowerInvariant()}");
                OnClick(button, () => StanceChosen?.Invoke(stance));
                _stanceButtons.Add(button);
            }

            // 꺼진 동안에도 전투가 흘러 옛 목록에 줄이 채워지므로, 켤 때 비워 새로 만들게 한다.
            _order.Clear();
            _orderRows.Clear();
            _shownOrder = null;
            ShowSpeed(_speed);
            CloseStanceMenu();
            Rebuilt?.Invoke();
        }

        private void OnDisable()
        {
            // 이 컴포넌트만 껐다 켜면 요소가 그대로 남아 있어, 떼지 않으면 한 번 눌러도 두 번 불린다.
            foreach ((Button button, Action handler) in _clicks)
                button.clicked -= handler;
            _clicks.Clear();
            _speedButtons.Clear();
            _stanceButtons.Clear();
        }

        public void ShowSpeed(int speed)
        {
            _speed = speed;
            for (int i = 0; i < _speedButtons.Count; i++)
                _speedButtons[i].EnableInClassList("speed--selected", Speeds[i] == speed);
        }

        /// <summary>전투 전 배치 화면. order는 첫 라운드의 행동 순서, topEnemy는 지난 전투에서 내 말을 가장 많이 잡은 적(없으면 null)이다.</summary>
        public void ShowDeployment(string title, BoardState state, IReadOnlyList<int> order, Side firstSide, BoardState.Unit topEnemy)
        {
            ShowPhase(isDeploying: true);
            _title.text = title;
            _goal.text = topEnemy == null
                ? Goal
                : $"지난번 {PieceLabels.WithSubjectParticle(PieceLabels.Name(topEnemy))} 내 말 {topEnemy.Captures}개를 잡음";
            _firstSide.text = $"같은 속도면 {SideName(firstSide)} 먼저";
            RefreshOrder(state, order, -1);
        }

        /// <summary>판 상태에 맞춘다. current는 지금 보여 주는 사건이고, 없으면 null.</summary>
        public void Refresh(BoardState state, BattleEvent current)
        {
            ShowPhase(isDeploying: false);
            _goal.text = Goal;
            _title.text = state.Round == 0 ? "전투 준비" : $"{state.Round}라운드";
            _playerCount.text = $"{SideName(Side.Player)} {CountAlive(state, Side.Player)}";
            _enemyCount.text = $"{SideName(Side.Enemy)} {CountAlive(state, Side.Enemy)}";
            SetVisible(_allOut, state.AllOut);
            _banner.text = Banner(current);
            // 알림은 현황 자리에 잠깐 바꿔 보인다 — 아래에 덧붙이면 맨 윗줄 말을 가린다.
            SetVisible(_banner, _banner.text.Length > 0);
            SetVisible(_status, _banner.text.Length == 0);
            RefreshOrder(state, state.Order, state.ActingUnit);
            if (state.End != null)
                ShowResult(state);
        }

        public void HighlightRow(int unit)
        {
            _highlighted = unit;
            for (int i = 0; i < _orderRows.Count; i++)
                _orderRows[i].EnableInClassList("order-row--highlighted", _shownOrder[i] == unit);
        }

        /// <summary>누른 자리 옆에 성향 메뉴를 연다.</summary>
        public void OpenStanceMenu(Vector2 position, Stance current)
        {
            for (int i = 0; i < Stances.Length; i++)
                _stanceButtons[i].EnableInClassList("stance--selected", Stances[i] == current);
            _stanceMenu.style.left = position.x + MenuGap;
            // 내 말은 화면 아래쪽에 있으니 위로 펼친다.
            _stanceMenu.style.bottom = _root.worldBound.height - position.y;
            SetVisible(_stanceMenu, true);
        }

        public void CloseStanceMenu() => SetVisible(_stanceMenu, false);

        private void OnClick(Button button, Action handler)
        {
            button.clicked += handler;
            _clicks.Add((button, handler));
        }

        private void ShowPhase(bool isDeploying)
        {
            SetVisible(_status, true);
            SetVisible(_counts, !isDeploying);
            SetVisible(_resultCard, false);
            SetVisible(_cleared, false);
            SetVisible(_firstSide, isDeploying);
            SetVisible(_deployControls, isDeploying);
            SetVisible(_battleControls, !isDeploying);
            if (isDeploying)
            {
                SetVisible(_allOut, false);
                SetVisible(_banner, false);
            }
        }

        private void ShowResult(BoardState state)
        {
            BattleEnded end = state.End;
            bool isWon = end.Winner == Side.Player;
            bool isCleared = isWon && IsLastEncounter;
            SetVisible(_status, false);
            SetVisible(_battleControls, false);
            SetVisible(_resultCard, !isCleared);
            SetVisible(_cleared, isCleared);
            _result.text = end.Winner switch
            {
                Side.Player => "승리",
                Side.Enemy => "패배",
                _ => "무승부",
            };
            _resultDetail.text = $"{(end.Reason == EndReason.Wipeout ? "전멸" : "판정")} · {end.Rounds}라운드";
            int top = isWon ? -1 : state.TopEnemyCapturer();
            SetVisible(_resultTop, top >= 0);
            if (top >= 0)
                _resultTop.text = $"가장 많이 잡은 적: {PieceLabels.Name(state.Units[top])} · 내 말 {state.Units[top].Captures}개";
            SetVisible(_edit, !isWon);
            SetVisible(_next, isWon);
        }

        private void RefreshOrder(BoardState state, IReadOnlyList<int> order, int actingUnit)
        {
            if (_shownOrder != order)
            {
                _shownOrder = order;
                _order.Clear();
                _orderRows.Clear();
                foreach (int id in order)
                {
                    var row = new Label();
                    row.AddToClassList("order-row");
                    row.AddToClassList(state.Units[id].Side == Side.Player ? "order-row--player" : "order-row--enemy");
                    row.RegisterCallback<PointerEnterEvent>(_ => RowHovered?.Invoke(id));
                    row.RegisterCallback<PointerLeaveEvent>(_ => RowHovered?.Invoke(-1));
                    _order.Add(row);
                    _orderRows.Add(row);
                }
                // 마우스 아래의 줄이 사라지면 벗어났다는 사건이 오지 않는다.
                RowHovered?.Invoke(-1);
                HighlightRow(_highlighted);
            }

            int acting = -1;
            for (int i = 0; i < _shownOrder.Count; i++)
            {
                if (_shownOrder[i] == actingUnit)
                    acting = i;
            }

            for (int i = 0; i < _orderRows.Count; i++)
            {
                BoardState.Unit unit = state.Units[_shownOrder[i]];
                Label row = _orderRows[i];
                string label = $"{PieceLabels.Symbol(unit.Kind)} {PieceLabels.Name(unit.Kind)}";
                row.text = unit.Alive ? label : $"<s>{label}</s>";
                row.EnableInClassList("order-row--acting", i == acting);
                row.EnableInClassList("order-row--done", i < acting || !unit.Alive);
            }
        }

        private static int CountAlive(BoardState state, Side side) =>
            state.Units.Count(unit => unit.Alive && unit.Side == side);

        private static string SideName(Side side) => side == Side.Player ? "파랑" : "빨강";

        private static string Banner(BattleEvent current) => current switch
        {
            KingFell e => e.Side == Side.Player ? "우리 킹이 잡혔다!" : "적 킹을 잡았다!",
            AllOutStarted _ => "모두 돌격!",
            _ => "",
        };

        private static void SetVisible(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
