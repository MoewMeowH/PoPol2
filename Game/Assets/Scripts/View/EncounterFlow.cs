using System.Collections.Generic;
using System.Linq;
using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>배치하고, 싸우고, 지면 고쳐서 다시, 이기면 다음 상대로 가는 흐름.</summary>
    public sealed class EncounterFlow : MonoBehaviour
    {
        [SerializeField] private BoardView board;
        [SerializeField] private BoardMarks marks;
        [SerializeField] private BattleHud hud;
        [SerializeField] private BoardInput input;
        [SerializeField] private BattlePlayer player;

        private IReadOnlyList<Encounter> _encounters;
        private IReadOnlyList<int> _firstOrder;
        private BattleBoard _deployedBoard;
        private BoardState _lastBattle;
        private int _hoveredOnBoard = -1;
        private int _hoveredRow = -1;
        private int _menuUnit = -1;

        /// <summary>몇 번째 상대인가 (0부터).</summary>
        public int Index { get; private set; }

        public Deployment Deployment { get; private set; }
        public bool IsDeploying { get; private set; }

        private void OnEnable()
        {
            input.CanDrag = unit => IsDeploying && Deployment.IsMine(unit);
            input.Hovered += HoverBoard;
            input.Clicked += Click;
            input.Dragged += Drag;
            input.Dropped += Drop;
            input.DragCanceled += CancelDrag;
            hud.RowHovered += HoverRow;
            hud.StanceChosen += SetStance;
            hud.StartClicked += StartBattle;
            hud.EditClicked += EditDeployment;
            hud.NextClicked += NextEncounter;
            hud.RestartClicked += Restart;
            hud.Rebuilt += Redraw;
            player.Started += OnBattleStarted;
        }

        private void OnDisable()
        {
            input.CanDrag = _ => false;
            input.Hovered -= HoverBoard;
            input.Clicked -= Click;
            input.Dragged -= Drag;
            input.Dropped -= Drop;
            input.DragCanceled -= CancelDrag;
            hud.RowHovered -= HoverRow;
            hud.StanceChosen -= SetStance;
            hud.StartClicked -= StartBattle;
            hud.EditClicked -= EditDeployment;
            hud.NextClicked -= NextEncounter;
            hud.RestartClicked -= Restart;
            hud.Rebuilt -= Redraw;
            player.Started -= OnBattleStarted;
        }

        private void Start()
        {
            Begin(Encounters.All);
        }

        /// <summary>상대 목록의 첫 상대부터 시작한다.</summary>
        public void Begin(IReadOnlyList<Encounter> encounters)
        {
            _encounters = encounters;
            ShowEncounter(0);
        }

        public void StartBattle()
        {
            player.Play(BattleSimulator.Run(Deployment.ToSetup()));
        }

        /// <summary>방금 싸운 배치 그대로 돌아온다.</summary>
        private void EditDeployment()
        {
            _lastBattle = player.State;
            StartDeployment();
        }

        private void StartDeployment()
        {
            player.Stop();
            IsDeploying = true;
            _hoveredOnBoard = -1;
            _hoveredRow = -1;
            board.Build(Deployment.ToSetup());
            RefreshDeployment();
        }

        public void NextEncounter() => ShowEncounter(Index + 1);

        private void Restart() => ShowEncounter(0);

        private void ShowEncounter(int index)
        {
            Index = index;
            hud.IsLastEncounter = index == _encounters.Count - 1;
            Deployment = new Deployment(_encounters[index]);
            // 첫 라운드 순서는 자리와 성향에 상관없어 한 번만 구한다.
            BattleResult battle = BattleSimulator.Run(Deployment.ToSetup());
            _firstOrder = battle.Events.OfType<RoundStarted>().First().Order;
            _lastBattle = null;
            StartDeployment();
        }

        private void RefreshDeployment()
        {
            BattleSetup setup = Deployment.ToSetup();
            _deployedBoard = new BattleBoard(setup);
            board.ShowDeployment(setup, _deployedBoard);
            // 배치를 고쳐도 적의 번호는 그대로라 지난 전투의 번호로 짚을 수 있다.
            int top = _lastBattle?.TopEnemyCapturer() ?? -1;
            BoardState.Unit topEnemy = top >= 0 ? _lastBattle.Units[top] : null;
            if (topEnemy != null)
                board.ShowCaptures(top, topEnemy.Captures);
            Encounter encounter = _encounters[Index];
            hud.ShowDeployment(
                $"상대 {Index + 1} / {_encounters.Count} · {encounter.Name}",
                new BoardState(setup), _firstOrder, BattleSimulator.FirstSide(encounter.Seed), topEnemy);
            marks.ShowDeployment(_deployedBoard);
            marks.ShowDrop(null);
            CloseMenu();
            RefreshHighlight();
        }

        private void OnBattleStarted()
        {
            IsDeploying = false;
            marks.HideDeployment();
            marks.ShowDrop(null);
            CloseMenu();
            RefreshHighlight();
        }

        private void Redraw()
        {
            // 처음 켜질 때는 아직 보일 것이 없다.
            if (Deployment == null)
                return;
            _hoveredOnBoard = -1;
            _hoveredRow = -1;
            if (IsDeploying)
                RefreshDeployment();
            else
                player.Redraw();
        }

        private void Click(int unit, Vector2 position)
        {
            bool isSame = unit == _menuUnit;
            CloseMenu();
            if (IsDeploying && !isSame && Deployment.IsMine(unit))
            {
                _menuUnit = unit;
                hud.OpenStanceMenu(position, Deployment.Army[unit].Stance);
            }
            RefreshHighlight();
        }

        private void SetStance(Stance stance)
        {
            Deployment.SetStance(_menuUnit, stance);
            RefreshDeployment();
        }

        private void CloseMenu()
        {
            _menuUnit = -1;
            hud.CloseStanceMenu();
        }

        private void Drag(int unit, Cell cell)
        {
            CloseMenu();
            marks.ClearMoves();
            marks.ShowDrop(Deployment.IsMyZone(cell) ? cell : (Cell?)null);
        }

        private void Drop(int unit, Cell cell)
        {
            Deployment.Move(unit, cell);
            CancelDrag();
        }

        private void CancelDrag()
        {
            marks.ShowDrop(null);
            if (IsDeploying)
                RefreshDeployment();
        }

        private void HoverBoard(int unit)
        {
            _hoveredOnBoard = unit;
            RefreshHighlight();
        }

        private void HoverRow(int unit)
        {
            _hoveredRow = unit;
            RefreshHighlight();
        }

        // 메뉴를 연 말은 마우스가 메뉴로 옮겨 가도 계속 강조한다.
        private void RefreshHighlight()
        {
            int unit = _hoveredRow >= 0 ? _hoveredRow : _hoveredOnBoard >= 0 ? _hoveredOnBoard : _menuUnit;
            board.Highlight(unit);
            hud.HighlightRow(unit);
            if (IsDeploying && unit >= 0)
                marks.ShowMoves(_deployedBoard, _deployedBoard.Units[unit]);
            else
                marks.ClearMoves();
        }
    }
}
