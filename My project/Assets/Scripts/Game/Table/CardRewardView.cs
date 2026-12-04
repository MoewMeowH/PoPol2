using System;
using ChessRogue.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 보상 3장을 카드로 보여 준다: 튀어 오르며 등장, 대기 중 살짝 흔들림, 올리면 커짐, 눌러 고름
public class CardRewardView : MonoBehaviour
{
    private const int MaxCards = 3;
    private const float Spacing = 340f;

    private readonly CardItem[] m_Cards = new CardItem[MaxCards];
    private RunMgr m_Run;

    public static CardRewardView Build(Transform parent, RunMgr run)
    {
        RectTransform rt = UiKit.Rect("CardReward", parent);
        UiKit.Stretch(rt);
        var view = rt.gameObject.AddComponent<CardRewardView>();
        view.m_Run = run;
        rt.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        Text title = UiKit.Label("Title", rt, 44, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.5f));
        UiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(900f, 80f));
        title.text = "보상을 하나 고르세요";

        for (int i = 0; i < MaxCards; i++)
        {
            int index = i;
            view.m_Cards[i] = CardItem.Build(rt, () => view.m_Run.SelectReward(index));
        }

        rt.gameObject.SetActive(false);
        return view;
    }

    public void Show(RewardOption[] offers, RunState run)
    {
        gameObject.SetActive(true);
        int n = Mathf.Min(offers.Length, MaxCards);
        for (int i = 0; i < MaxCards; i++)
        {
            bool has = i < n;
            m_Cards[i].gameObject.SetActive(has);
            if (!has)
                continue;

            RewardOption o = offers[i];
            string kind = o.Kind == RewardKind.Upgrade ? "업그레이드" : "교체";
            Color band = o.Kind == RewardKind.Upgrade ? new Color(0.45f, 0.25f, 0.6f) : new Color(0.15f, 0.45f, 0.45f);
            float x = (i - (n - 1) * 0.5f) * Spacing;
            m_Cards[i].Present(kind, RewardView.Describe(o, run), band, new Vector2(x, -20f), i * 0.09f);
        }
    }

    public void Hide() => gameObject.SetActive(false);
}

public class CardItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private const float AppearTime = 0.35f;

    private Text m_Kind;
    private Text m_Body;
    private Image m_Band;
    private Action m_OnClick;
    private float m_ShownAt;
    private float m_Delay;
    private float m_Seed;
    private bool m_Hover;

    public static CardItem Build(Transform parent, Action onClick)
    {
        Image bg = UiKit.Panel("Card", parent, new Color(0.11f, 0.1f, 0.13f));
        bg.rectTransform.sizeDelta = new Vector2(300f, 420f);
        bg.gameObject.AddComponent<Outline>().effectColor = new Color(0.85f, 0.7f, 0.35f);

        var card = bg.gameObject.AddComponent<CardItem>();
        card.m_OnClick = onClick;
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

    public void OnPointerClick(PointerEventData e) => m_OnClick?.Invoke();
}
