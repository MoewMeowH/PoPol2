using UnityEngine;
using UnityEngine.UI;

// 프로토 화면을 코드로 만드는 작은 도우미 (임시 도형 · 글자)
public static class UiKit
{
    private static Font s_Font;

    public static Font Font
    {
        get
        {
            if (!s_Font)
                s_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return s_Font;
        }
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static Image Panel(string name, Transform parent, Color color)
    {
        RectTransform rt = Rect(name, parent);
        var image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    public static Text Label(string name, Transform parent, int size, TextAnchor align, Color color)
    {
        RectTransform rt = Rect(name, parent);
        var text = rt.gameObject.AddComponent<Text>();
        text.font = Font;
        text.fontSize = size;
        text.alignment = align;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    public static Button MakeButton(string name, Transform parent, string caption, Vector2 size, out Text label)
    {
        Image bg = Panel(name, parent, new Color(0.22f, 0.25f, 0.32f));
        bg.rectTransform.sizeDelta = size;
        var button = bg.gameObject.AddComponent<Button>();
        label = Label("Label", bg.transform, 24, TextAnchor.MiddleCenter, Color.white);
        Stretch(label.rectTransform);
        label.text = caption;
        return button;
    }
}
