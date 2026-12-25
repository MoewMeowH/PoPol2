using System;
using System.Collections.Generic;
using ChessRogue.Rules.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessRogue.View
{
    /// <summary>전투 화면의 UI: 행동 순서 막대, 알림과 결과, 배속 · 건너뛰기 · 다시 보기 · 다른 전투.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BattleHud : MonoBehaviour
    {
        private static readonly int[] Speeds = { 1, 2, 4 };

        private readonly List<Label> _orderRows = new List<Label>();
        private readonly List<Button> _speedButtons = new List<Button>();
        private IReadOnlyList<int> _shownOrder;
        private Label _round;
        private VisualElement _order;
        private Label _allOut;
        private Label _banner;
        private Label _result;
        private Button _skip;
        private Label _seed;

        public event Action<int> SpeedChosen;
        public event Action SkipClicked;
        public event Action ReplayClicked;
        public event Action NextClicked;

        private void OnEnable()
        {
            // UIDocument는 켜질 때마다 화면을 새로 만들므로 요소도 그때마다 다시 찾는다.
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _round = root.Q<Label>("round");
            _order = root.Q("order");
            _allOut = root.Q<Label>("all-out");
            _banner = root.Q<Label>("banner");
            _result = root.Q<Label>("result");
            _skip = root.Q<Button>("skip");
            _seed = root.Q<Label>("seed");
            _skip.clicked += () => SkipClicked?.Invoke();
            root.Q<Button>("replay").clicked += () => ReplayClicked?.Invoke();
            root.Q<Button>("next").clicked += () => NextClicked?.Invoke();

            _speedButtons.Clear();
            foreach (int speed in Speeds)
            {
                Button button = root.Q<Button>($"speed-{speed}");
                button.clicked += () => SpeedChosen?.Invoke(speed);
                _speedButtons.Add(button);
            }
            _shownOrder = null;
        }

        public void ShowSpeed(int speed)
        {
            for (int i = 0; i < Speeds.Length; i++)
                _speedButtons[i].EnableInClassList("speed--selected", Speeds[i] == speed);
        }

        public void ShowSeed(ulong seed)
        {
            _seed.text = $"시드 {seed}";
        }

        /// <summary>판 상태에 맞춘다. current는 지금 보여 주는 사건이고, 없으면 null.</summary>
        public void Refresh(BoardState state, BattleEvent current)
        {
            _round.text = state.Round == 0 ? "전투 준비" : $"{state.Round}라운드";
            RefreshOrder(state);
            SetVisible(_allOut, state.AllOut);
            _banner.text = Banner(current);
            SetVisible(_banner, _banner.text.Length > 0);
            SetVisible(_result, state.End != null);
            if (state.End != null)
                _result.text = Result(state.End);
            _skip.SetEnabled(state.End == null);
        }

        private void RefreshOrder(BoardState state)
        {
            if (_shownOrder != state.Order)
            {
                _shownOrder = state.Order;
                _order.Clear();
                _orderRows.Clear();
                foreach (int id in state.Order)
                {
                    var row = new Label();
                    row.AddToClassList("order-row");
                    row.AddToClassList(state.Units[id].Side == Side.Player ? "order-row--player" : "order-row--enemy");
                    _order.Add(row);
                    _orderRows.Add(row);
                }
            }

            int acting = -1;
            for (int i = 0; i < _shownOrder.Count; i++)
            {
                if (_shownOrder[i] == state.ActingUnit)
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

        private static string Banner(BattleEvent current) => current switch
        {
            KingFell e => e.Side == Side.Player ? "우리 킹이 잡혔다!" : "적 킹을 잡았다!",
            AllOutStarted _ => "모두 돌격!",
            _ => "",
        };

        private static string Result(BattleEnded end)
        {
            string winner = end.Winner switch
            {
                Side.Player => "승리",
                Side.Enemy => "패배",
                _ => "무승부",
            };
            string reason = end.Reason == EndReason.Wipeout ? "전멸" : "판정";
            return $"{winner}\n<size=40%>{reason} · {end.Rounds}라운드</size>";
        }

        private static void SetVisible(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
