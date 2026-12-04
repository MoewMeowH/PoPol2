using UnityEngine;
using UnityEngine.UI;

// 승리 / 패배 + 다시 시작
public class ResultView : MonoBehaviour
{
    private Text m_Title;

    public void Build(RunMgr run)
    {
        UiKit.Stretch((RectTransform)transform);
        gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        m_Title = UiKit.Label("Title", transform, 64, TextAnchor.MiddleCenter, Color.white);
        UiKit.Place(m_Title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(900, 120));

        Button restart = UiKit.MakeButton("Restart", transform, "다시 시작", new Vector2(320, 90), out _);
        UiKit.Place((RectTransform)restart.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(320, 90));
        restart.onClick.AddListener(run.StartRun);
    }

    public void Show(bool victory)
    {
        gameObject.SetActive(true);
        m_Title.text = victory ? "승리!" : "패배";
    }

    public void Hide() => gameObject.SetActive(false);
}
