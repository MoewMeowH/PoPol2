using System.Collections.Generic;
using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>판 바닥에 칠하는 표시: 갈 수 있는 칸, 놓을 칸, 차례인 말의 칸과 지나온 자취.</summary>
    public sealed class BoardMarks : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField, Tooltip("바닥에 눕힌 한 칸짜리 판")] private Renderer markPrefab;
        [SerializeField] private Color moveColor = Color.green;
        [SerializeField] private Color captureColor = Color.green;
        [SerializeField] private Color dropColor = Color.white;
        [SerializeField, Tooltip("행동 순서 목록의 차례 색(--accent)과 같게 둔다")] private Color actingColor = Color.yellow;
        [SerializeField] private Color trailColor = Color.yellow;
        [SerializeField, Tooltip("한 칸을 1로 본 크기")] private float cellSize = 0.92f;
        [SerializeField] private float trailWidth = 0.3f;

        private readonly List<Renderer> _moves = new List<Renderer>();
        private MaterialPropertyBlock _block;
        private Renderer _drop;
        private Renderer _acting;
        private Renderer _origin;
        private Renderer _trail;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _drop = Create(dropColor);
            _acting = Create(actingColor);
            _origin = Create(trailColor);
            _trail = Create(trailColor);
        }

        public void ShowMoves(BattleBoard board, List<Cell> cells)
        {
            ClearMoves();
            for (int i = 0; i < cells.Count; i++)
            {
                if (i == _moves.Count)
                    _moves.Add(Create(moveColor));
                Paint(_moves[i], board[cells[i]] == null ? moveColor : captureColor);
                PutOnCell(_moves[i], cells[i], 0.01f);
            }
        }

        public void ClearMoves()
        {
            foreach (Renderer mark in _moves)
                mark.gameObject.SetActive(false);
        }

        /// <summary>끌고 있는 말이 놓일 칸. 없으면 null.</summary>
        public void ShowDrop(Cell? cell)
        {
            _drop.gameObject.SetActive(false);
            if (cell.HasValue)
                PutOnCell(_drop, cell.Value, 0.02f);
        }

        /// <summary>사건 하나를 보여 주는 동안의 차례 표시. state는 이 사건까지 적용된 판이고, 사건이 없으면 null.</summary>
        public void ShowTurn(BattleEvent battleEvent, BoardState state)
        {
            _acting.gameObject.SetActive(false);
            _origin.gameObject.SetActive(false);
            _trail.gameObject.SetActive(false);
            if (battleEvent == null || state.ActingUnit < 0)
                return;

            PutOnCell(_acting, state.Units[state.ActingUnit].Cell, 0.02f);
            if (battleEvent is Moved move)
                ShowTrail(move.From, move.To);
            else if (battleEvent is Captured capture)
                ShowTrail(capture.From, capture.To);
        }

        private void ShowTrail(Cell from, Cell to)
        {
            PutOnCell(_origin, from, 0.02f);
            Vector3 start = BoardView.Position(from);
            Vector3 path = BoardView.Position(to) - start;
            Transform trail = _trail.transform;
            trail.localPosition = start + path * 0.5f + Vector3.up * 0.03f;
            trail.localRotation = Quaternion.LookRotation(Vector3.down, path);
            trail.localScale = new Vector3(trailWidth, path.magnitude, 1f);
            _trail.gameObject.SetActive(true);
        }

        private Renderer Create(Color color)
        {
            Renderer mark = Instantiate(markPrefab, transform);
            Paint(mark, color);
            mark.gameObject.SetActive(false);
            return mark;
        }

        private void Paint(Renderer mark, Color color)
        {
            _block.SetColor(ColorId, color);
            mark.SetPropertyBlock(_block);
        }

        private void PutOnCell(Renderer mark, Cell cell, float height)
        {
            mark.transform.localPosition = BoardView.Position(cell) + Vector3.up * height;
            mark.transform.localScale = new Vector3(cellSize, cellSize, 1f);
            mark.gameObject.SetActive(true);
        }
    }
}
