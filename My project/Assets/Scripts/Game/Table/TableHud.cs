using ChessRogue.Core;
using UnityEngine;
using UnityEngine.UI;

// 탁자 화면 위 글자: 전투 정보(가로 = 왼쪽, 세로 = 위), 차례 · 상태(가로 = 위 가운데, 세로 = 아래), 폭탄 남은 턴
public class TableHud : MonoBehaviour
{
    private Text m_Info;
    private Text m_Status;
    private Text m_Bomb;
    private RectTransform m_Canvas;
    private LowResPresenter m_Presenter;
    private Vector3 m_BombWorld;
    private bool m_HasBomb;

    public static TableHud Build(RectTransform canvas, LowResPresenter presenter)
    {
        RectTransform rt = UiKit.Rect("Hud", canvas);
        UiKit.Stretch(rt);
        var hud = rt.gameObject.AddComponent<TableHud>();
        hud.m_Canvas = canvas;
        hud.m_Presenter = presenter;

        hud.m_Info = UiKit.Label("Info", rt, 26, TextAnchor.UpperLeft, new Color(0.9f, 0.88f, 0.82f));
        hud.m_Info.supportRichText = true;
        hud.m_Status = UiKit.Label("Status", rt, 40, TextAnchor.MiddleCenter, Color.white);
        hud.m_Status.supportRichText = true;
        hud.m_Status.gameObject.AddComponent<Outline>().effectColor = Color.black;

        hud.m_Bomb = UiKit.Label("BombTimer", rt, 46, TextAnchor.MiddleCenter, new Color(1f, 0.45f, 0.2f));
        hud.m_Bomb.rectTransform.sizeDelta = new Vector2(120f, 80f);
        hud.m_Bomb.gameObject.AddComponent<Outline>().effectColor = Color.black;
        return hud;
    }

    public void Layout(bool portrait)
    {
        if (portrait)
        {
            UiKit.Place(m_Info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(980f, 320f));
            UiKit.Place(m_Status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(980f, 100f));
        }
        else
        {
            // 왼쪽 위 구석은 콘솔 패키지의 FPS 표시가 쓴다
            UiKit.Place(m_Info.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -170f), new Vector2(380f, 760f));
            // 위쪽은 맞은편 적 자리
            UiKit.Place(m_Status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(900f, 80f));
        }
    }

    public void SetInfo(string text) => m_Info.text = text;

    public void SetStatus(string text) => m_Status.text = text;

    public void SetBomb(GameState shown)
    {
        m_HasBomb = false;
        if (shown == null)
            return;

        int bomb = shown.FindBomb();
        if (bomb < 0)
            return;

        m_HasBomb = true;
        m_BombWorld = TableStage.CellPos(bomb) + Vector3.up * 1.1f;
        m_Bomb.text = shown.Objs[bomb].Timer.ToString();
    }

    // 카메라가 흔들려도 폭탄 숫자가 따라가게 매 프레임
    private void LateUpdate()
    {
        m_Bomb.enabled = m_HasBomb;
        if (!m_HasBomb)
            return;

        Vector2 screen = m_Presenter.WorldToScreen(m_BombWorld);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Canvas, screen, null, out Vector2 local))
        {
            m_Bomb.rectTransform.anchorMin = m_Bomb.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            m_Bomb.rectTransform.anchoredPosition = local;
        }
    }
}
