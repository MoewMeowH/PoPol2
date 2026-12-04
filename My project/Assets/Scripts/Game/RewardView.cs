using ChessRogue.Core;
using UnityEngine;
using UnityEngine.UI;

// 보상 3개 중 1개 (후보가 모자라면 있는 만큼)
public class RewardView : MonoBehaviour
{
    private const int MaxOptions = 3;

    private readonly Button[] m_Buttons = new Button[MaxOptions];
    private readonly Text[] m_Labels = new Text[MaxOptions];
    private RunMgr m_Run;

    public void Build(RunMgr run)
    {
        m_Run = run;
        UiKit.Stretch((RectTransform)transform);
        gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        Text title = UiKit.Label("Title", transform, 40, TextAnchor.MiddleCenter, Color.white);
        UiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(900, 80));
        title.text = "보상 선택";

        for (int i = 0; i < MaxOptions; i++)
        {
            Button b = UiKit.MakeButton($"Option_{i}", transform, "", new Vector2(700, 100), out Text label);
            UiKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80 - i * 130), new Vector2(700, 100));
            int index = i;
            b.onClick.AddListener(() => m_Run.SelectReward(index));
            m_Buttons[i] = b;
            m_Labels[i] = label;
        }
    }

    public void Show(RewardOption[] offers, RunState run)
    {
        gameObject.SetActive(true);
        for (int i = 0; i < MaxOptions; i++)
        {
            bool has = i < offers.Length;
            m_Buttons[i].gameObject.SetActive(has);
            if (has)
                m_Labels[i].text = Describe(offers[i], run);
        }
    }

    public void Hide() => gameObject.SetActive(false);

    public static string Describe(RewardOption o, RunState run)
    {
        if (o.Kind == RewardKind.Upgrade)
        {
            return o.Upgrade == UpgradeId.PawnCharge
                ? "업그레이드 · 폰 '돌진'\n폰이 한 칸 앞의 적도 잡는다"
                : "업그레이드 · 룩 '알레킨'\n세로 [룩·룩·퀸(뒤)] 대형이면 줄 위의 적을 모두 관통";
        }

        foreach (RosterEntry e in run.Roster)
        {
            if (e.Id == o.RosterId)
                return $"교체 · {e.Start}의 {KindName(e.Kind)} → {KindName(o.To)}";
        }

        return "교체";
    }

    public static string KindName(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Pawn: return "폰";
            case PieceKind.Knight: return "나이트";
            case PieceKind.Bishop: return "비숍";
            case PieceKind.Rook: return "룩";
            case PieceKind.Queen: return "퀸";
            case PieceKind.King: return "킹";
            case PieceKind.Wazir: return "와지르(W)";
            case PieceKind.Nightrider: return "나이트라이더(H)";
            default: return kind.ToString();
        }
    }
}
