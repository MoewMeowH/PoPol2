using System;
using ChessRogue.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public readonly struct CardData
{
    public readonly string Kind;
    public readonly string Body;
    public readonly Color Band;

    public CardData(string kind, string body, Color band)
    {
        Kind = kind;
        Body = body;
        Band = band;
    }
}

// 카드 최대 3장 중 하나를 고른다 (맵 방 · 보상 · 이벤트 선택지): 튀어 오르며 등장, 대기 중 살짝 흔들림, 올리면 커짐, 눌러 고름.
// 고르면 다음 Show까지 잠근다. 등장이 끝나기 전 클릭 · 지난 목록에서 시작한 누름은 버린다.
public class CardChoiceView : MonoBehaviour
{
    private const int MaxCards = 3;
    private const float Spacing = 340f;

    private readonly CardItem[] m_Cards = new CardItem[MaxCards];
    private Text m_Title;
    private ChoiceToken m_Token;
    private Func<ChoiceToken, int, bool> m_OnPick;
    private bool m_Locked = true;

    public ChoiceToken Token => m_Token;

    public static CardChoiceView Build(Transform parent)
    {
        RectTransform rt = UiKit.Rect("CardChoice", parent);
        UiKit.Stretch(rt);
        var view = rt.gameObject.AddComponent<CardChoiceView>();
        rt.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        view.m_Title = UiKit.Label("Title", rt, 44, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.5f));
        UiKit.Place(view.m_Title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(900f, 80f));

        for (int i = 0; i < MaxCards; i++)
            view.m_Cards[i] = CardItem.Build(rt, view, i);

        rt.gameObject.SetActive(false);
        return view;
    }

    public void Show(string title, CardData[] cards, ChoiceToken token, Func<ChoiceToken, int, bool> onPick)
    {
        gameObject.SetActive(true);
        m_Title.text = title;
        m_Token = token;
        m_OnPick = onPick;
        m_Locked = false;

        int n = Mathf.Min(cards.Length, MaxCards);
        for (int i = 0; i < MaxCards; i++)
        {
            bool has = i < n;
            m_Cards[i].gameObject.SetActive(has);
            if (!has)
                continue;

            float x = (i - (n - 1) * 0.5f) * Spacing;
            m_Cards[i].Present(cards[i].Kind, cards[i].Body, cards[i].Band, new Vector2(x, -20f), i * 0.09f);
        }
    }

    public void Hide()
    {
        m_Locked = true;
        gameObject.SetActive(false);
    }

    // pressedToken = 누름을 시작한 때의 목록
    public void Pick(int index, ChoiceToken pressedToken)
    {
        if (m_Locked || m_OnPick == null || pressedToken != m_Token)
            return;

        m_Locked = true;
        if (!m_OnPick(pressedToken, index) && m_Token == pressedToken)
            m_Locked = false;
    }
}

public class CardItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerClickHandler
{
    private const float AppearTime = 0.35f;

    private Text m_Kind;
    private Text m_Body;
    private Image m_Band;
    private CardChoiceView m_View;
    private int m_Index;
    private ChoiceToken m_PressedToken;
    private bool m_Pressed;
    private float m_ShownAt;
    private float m_Delay;
    private float m_Seed;
    private bool m_Hover;

    // 등장 연출이 끝났는가 (그 전 클릭은 버린다)
    private bool Ready => Time.unscaledTime - m_ShownAt - m_Delay >= AppearTime;

    public static CardItem Build(Transform parent, CardChoiceView view, int index)
    {
        Image bg = UiKit.Panel("Card", parent, new Color(0.11f, 0.1f, 0.13f));
        bg.rectTransform.sizeDelta = new Vector2(300f, 420f);
        bg.gameObject.AddComponent<Outline>().effectColor = new Color(0.85f, 0.7f, 0.35f);

        var card = bg.gameObject.AddComponent<CardItem>();
        card.m_View = view;
        card.m_Index = index;
        card.m_Seed = UnityEngine.Random.Range(0f, 10f);

        card.m_Band = UiKit.Panel("Band", bg.transform, Color.gray);
        UiKit.Place(card.m_Band.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(268f, 64f));
        card.m_Band.raycastTarget = false;

        card.m_Kind = UiKit.Label("Kind", card.m_Band.transform, 30, TextAnchor.MiddleCenter, Color.white);
        UiKit.Stretch(card.m_Kind.rectTransform);

        card.m_Body = UiKit.Label("Body", bg.transform, 24, TextAnchor.UpperCenter, new Color(0.92f, 0.9f, 0.85f));
        UiKit.Place(card.m_Body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(260f, 290f));
        return card;
    }

    public void Present(string kind, string body, Color band, Vector2 pos, float delay)
    {
        var rt = (RectTransform)transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        m_Kind.text = kind;
        m_Body.text = body;
        m_Band.color = band;
        m_Delay = delay;
        m_ShownAt = Time.unscaledTime;
        m_Hover = false;
        m_Pressed = false;
        transform.localScale = Vector3.zero;
    }

    private void Update()
    {
        float t = (Time.unscaledTime - m_ShownAt - m_Delay) / AppearTime;
        float appear = t <= 0f ? 0f : t >= 1f ? 1f : EaseOutBack(t);
        float hover = m_Hover ? 1.08f : 1f;
        transform.localScale = Vector3.one * (appear * hover);
        float wobble = m_Hover ? 0f : Mathf.Sin(Time.unscaledTime * 1.7f + m_Seed) * 2.5f;
        transform.localRotation = Quaternion.Euler(0f, 0f, wobble);
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    public void OnPointerEnter(PointerEventData e) => m_Hover = true;

    public void OnPointerExit(PointerEventData e) => m_Hover = false;

    public void OnPointerDown(PointerEventData e)
    {
        m_Pressed = Ready;
        m_PressedToken = m_View.Token;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (!m_Pressed || !Ready)
            return;
        m_Pressed = false;
        m_View.Pick(m_Index, m_PressedToken);
    }
}
