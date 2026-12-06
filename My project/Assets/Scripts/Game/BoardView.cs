using ChessRogue.Core;
using UnityEngine;
using UnityEngine.UI;

// 8×8 칸 버튼. 상태가 바뀔 때만 다시 그린다 (Update 없음).
public class BoardView : MonoBehaviour
{
    private const float CellSize = 96f;

    private static readonly Color Light = new Color(0.93f, 0.87f, 0.75f);
    private static readonly Color Dark = new Color(0.71f, 0.53f, 0.39f);
    private static readonly Color WallColor = new Color(0.35f, 0.35f, 0.38f);
    private static readonly Color BombColor = new Color(0.95f, 0.55f, 0.15f);
    private static readonly Color SelectedColor = new Color(0.98f, 0.85f, 0.25f);
    private static readonly Color TargetColor = new Color(0.45f, 0.80f, 0.45f);
    private static readonly Color ThreatColor = new Color(0.90f, 0.30f, 0.30f);
    private static readonly Color LastMoveColor = new Color(0.45f, 0.65f, 0.95f);

    private readonly Image[] m_Cells = new Image[64];
    private readonly Text[] m_Labels = new Text[64];
    private readonly Outline[] m_Outlines = new Outline[64];
    private readonly bool[] m_Threat = new bool[64];
    private BattleMgr m_Battle;
    private int m_Selected = -1;

    public void Build(BattleMgr battle)
    {
        m_Battle = battle;
        var rt = (RectTransform)transform;
        rt.sizeDelta = new Vector2(CellSize * 8, CellSize * 8);

        for (int i = 0; i < 64; i++)
        {
            int x = i & 7, y = i >> 3;
            Image cell = UiKit.Panel($"Cell_{Sq.FromIndex(i)}", transform, Light);
            UiKit.Place(cell.rectTransform, Vector2.zero, Vector2.zero, new Vector2(x * CellSize, y * CellSize), new Vector2(CellSize, CellSize));
            int index = i;
            cell.gameObject.AddComponent<Button>().onClick.AddListener(() => OnCellClicked(index));

            Text label = UiKit.Label("Piece", cell.transform, 44, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(label.rectTransform);
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(2, -2);

            m_Cells[i] = cell;
            m_Labels[i] = label;
            m_Outlines[i] = outline;
        }

        m_Battle.StateChanged += Refresh;
    }

    private void OnDestroy()
    {
        if (m_Battle)
            m_Battle.StateChanged -= Refresh;
    }

    private void OnCellClicked(int index)
    {
        GameState s = m_Battle.Current;
        if (s == null || !m_Battle.IsPlayerTurn)
            return;

        if (m_Selected >= 0 && m_Battle.TryPlayerMove(Sq.FromIndex(m_Selected), Sq.FromIndex(index)))
        {
            m_Selected = -1;
            return;
        }

        Piece p = s.Cells[index];
        m_Selected = !p.IsEmpty && p.Side == Side.White && m_Selected != index ? index : -1;
        Refresh();
    }

    // 새 판: 빈 판으로 되돌린다
    public void Clear()
    {
        m_Selected = -1;
        for (int i = 0; i < 64; i++)
        {
            int x = i & 7, y = i >> 3;
            m_Cells[i].color = (x + y) % 2 == 0 ? Dark : Light;
            SetLabel(m_Labels[i], m_Outlines[i], default, default);
        }
    }

    public void Refresh()
    {
        GameState s = m_Battle.Current;
        if (s == null)
            return;

        if (!m_Battle.IsPlayerTurn)
            m_Selected = -1;

        // 적이 공격하는 칸 (위협 표시)
        for (int i = 0; i < 64; i++)
            m_Threat[i] = Attacks.IsAttacked(s, i, Side.Black);

        MoveList legal = m_Battle.LegalMoves;
        for (int i = 0; i < 64; i++)
        {
            int x = i & 7, y = i >> 3;
            Color c = (x + y) % 2 == 0 ? Dark : Light;
            Obj obj = s.Objs[i];
            if (obj.Kind == ObjKind.Wall)
                c = WallColor;
            else if (obj.Kind == ObjKind.Bomb)
                c = BombColor;

            if (m_Threat[i])
                c = Color.Lerp(c, ThreatColor, 0.35f);
            if (m_Battle.HasLastMove && (m_Battle.LastMove.From.Index == i || m_Battle.LastMove.To.Index == i))
                c = Color.Lerp(c, LastMoveColor, 0.45f);
            if (m_Selected >= 0 && IsTarget(legal, m_Selected, i))
                c = Color.Lerp(c, TargetColor, 0.6f);
            if (i == m_Selected)
                c = SelectedColor;

            m_Cells[i].color = c;
            SetLabel(m_Labels[i], m_Outlines[i], s.Cells[i], obj);
        }
    }

    private static bool IsTarget(MoveList legal, int from, int to)
    {
        for (int i = 0; i < legal.Count; i++)
        {
            if (legal[i].From.Index == from && legal[i].To.Index == to)
                return true;
        }

        return false;
    }

    private static void SetLabel(Text label, Outline outline, Piece piece, Obj obj)
    {
        if (!piece.IsEmpty)
        {
            label.text = PieceDefs.Get(piece.Kind).Letter.ToString();
            bool white = piece.Side == Side.White;
            label.color = white ? Color.white : Color.black;
            outline.effectColor = white ? Color.black : Color.white;
            return;
        }

        if (obj.Kind == ObjKind.Bomb)
        {
            label.text = obj.Timer.ToString();
            label.color = Color.black;
            outline.effectColor = Color.white;
            return;
        }

        label.text = obj.Kind == ObjKind.Wall ? "#" : "";
        label.color = Color.white;
        outline.effectColor = Color.black;
    }
}
