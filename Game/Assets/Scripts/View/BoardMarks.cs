using System.Collections.Generic;
using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>판 바닥의 표시: 갈 수 있는 칸, 놓을 칸, 내 진영과 킹 보호막, 차례인 말의 칸과 지나온 자취.</summary>
    public sealed class BoardMarks : MonoBehaviour
    {
        private const int TrailDots = 5;

        [SerializeField, Tooltip("바닥에 눕힌 한 칸짜리 판")] private Renderer markPrefab;
        [SerializeField, Tooltip("내 진영 두 줄의 테두리")] private GameObject home;
        [SerializeField] private Material kingShield;
        [SerializeField, Tooltip("갈 수 있는 빈 칸")] private Material move;
        [SerializeField, Tooltip("적을 잡을 수 있는 칸. 점은 그 적의 받침에 가려서 테두리로 그린다")] private Material capture;
        [SerializeField, Tooltip("가면 적에게 잡힐 수 있는 칸")] private Material danger;
        [SerializeField] private Material drop;
        [SerializeField, Tooltip("지금 차례이거나 고른 말의 칸")] private Material turn;
        [SerializeField] private Material origin;
        [SerializeField] private Material trail;

        private readonly List<Renderer> _moves = new List<Renderer>();
        private readonly List<Renderer> _kingShields = new List<Renderer>();
        private readonly Renderer[] _trail = new Renderer[TrailDots];
        private Renderer _selected;
        private Renderer _drop;
        private Renderer _acting;
        private Renderer _origin;

        private void Awake()
        {
            _selected = Create(turn, 1);
            _acting = Create(turn, 1);
            _origin = Create(origin, 1);
            _drop = Create(drop, 2);
            for (int i = 0; i < TrailDots; i++)
                _trail[i] = Create(trail, 2);
        }

        /// <summary>배치하는 동안 내 진영과, 내 킹이 보호막을 주는 칸을 보인다.</summary>
        public void ShowDeployment(BattleBoard board)
        {
            HideDeployment();
            home.SetActive(true);
            BattleUnit king = board.FindKing(Side.Player);
            if (king == null)
                return;

            int count = 0;
            for (int x = king.Cell.X - 1; x <= king.Cell.X + 1; x++)
            {
                for (int y = king.Cell.Y - 1; y <= king.Cell.Y + 1; y++)
                {
                    var cell = new Cell(x, y);
                    if (!board.Contains(cell))
                        continue;
                    if (count == _kingShields.Count)
                        _kingShields.Add(Create(kingShield, 0));
                    PutOnCell(_kingShields[count++], cell);
                }
            }
        }

        public void HideDeployment()
        {
            home.SetActive(false);
            Hide(_kingShields);
        }

        /// <summary>말의 칸과 그 말이 갈 수 있는 칸. 내 말이면 갔을 때 적에게 잡힐 수 있는 칸을 빗금으로 가른다.</summary>
        public void ShowMoves(BattleBoard board, BattleUnit unit)
        {
            ClearMoves();
            PutOnCell(_selected, unit.Cell);
            List<Cell> cells = board.GetMoves(unit);
            for (int i = 0; i < cells.Count; i++)
            {
                if (i == _moves.Count)
                    _moves.Add(Create(move, 2));
                _moves[i].sharedMaterial = IsDangerous(board, unit, cells[i]) ? danger : board[cells[i]] == null ? move : capture;
                PutOnCell(_moves[i], cells[i]);
            }
        }

        private static bool IsDangerous(BattleBoard board, BattleUnit unit, Cell cell)
        {
            // 빗금은 늘 내 말이 위험하다는 뜻이다.
            if (unit.Side != Side.Player)
                return false;
            // 보호막을 깬 말은 제자리에 남는다. 배치 중인 판에는 킹 보호막이 아직 없어 받을 말인지도 본다.
            BattleUnit target = board[cell];
            bool staysPut = target != null && (target.HasShield || board.GetsKingShield(target));
            return board.IsThreatenedAt(unit, staysPut ? unit.Cell : cell);
        }

        public void ClearMoves()
        {
            _selected.gameObject.SetActive(false);
            Hide(_moves);
        }

        /// <summary>끌고 있는 말이 놓일 칸. 없으면 null.</summary>
        public void ShowDrop(Cell? cell)
        {
            _drop.gameObject.SetActive(false);
            if (cell.HasValue)
                PutOnCell(_drop, cell.Value);
        }

        /// <summary>사건 하나를 보여 주는 동안의 차례 표시. state는 이 사건까지 적용된 판이고, 사건이 없으면 null.</summary>
        public void ShowTurn(BattleEvent battleEvent, BoardState state)
        {
            _acting.gameObject.SetActive(false);
            _origin.gameObject.SetActive(false);
            Hide(_trail);
            if (battleEvent == null || state.ActingUnit < 0)
                return;

            PutOnCell(_acting, state.Units[state.ActingUnit].Cell);
            if (battleEvent is Moved moved)
                ShowTrail(moved.From, moved.To);
            else if (battleEvent is Captured captured)
                ShowTrail(captured.From, captured.To);
        }

        // 가는 쪽으로 갈수록 큰 점.
        private void ShowTrail(Cell from, Cell to)
        {
            PutOnCell(_origin, from);
            for (int i = 0; i < TrailDots; i++)
            {
                Vector3 position = Vector3.Lerp(BoardView.Position(from), BoardView.Position(to), (i + 1f) / (TrailDots + 1f));
                Put(_trail[i], position, 0.14f + 0.023f * i);
            }
        }

        private Renderer Create(Material material, int order)
        {
            Renderer mark = Instantiate(markPrefab, transform);
            mark.sharedMaterial = material;
            // 모두 같은 높이에 누워 있어 겹치는 차례를 정해 준다.
            mark.sortingOrder = order;
            mark.gameObject.SetActive(false);
            return mark;
        }

        private static void Hide(IReadOnlyList<Renderer> marks)
        {
            for (int i = 0; i < marks.Count; i++)
                marks[i].gameObject.SetActive(false);
        }

        private static void PutOnCell(Renderer mark, Cell cell) => Put(mark, BoardView.Position(cell), 1f);

        private static void Put(Renderer mark, Vector3 position, float size)
        {
            mark.transform.localPosition = position + Vector3.up * 0.01f;
            mark.transform.localScale = new Vector3(size, size, 1f);
            mark.gameObject.SetActive(true);
        }
    }
}
