using System;
using System.Text;
using ChessRogue.Core;
using UnityEngine;
using UnityEngine.UI;

// 평면 화면의 선택 목록 (맵 방 · 보상 · 이벤트 선택지, 최대 3개). 글자 만들기 도우미도 여기 둔다 (탁자 카드와 공용).
public class RewardView : MonoBehaviour
{
    private const int MaxOptions = 3;

    // 목록이 바뀐 직후의 연타를 막는 시간
    private const float InputDelay = 0.35f;

    private readonly Button[] m_Buttons = new Button[MaxOptions];
    private readonly Text[] m_Labels = new Text[MaxOptions];
    private Text m_Title;
    private ChoiceToken m_Token;
    private Func<ChoiceToken, int, bool> m_OnPick;
    private float m_ShownAt;
    private bool m_Locked = true;

    public void Build()
    {
        UiKit.Stretch((RectTransform)transform);
        gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        m_Title = UiKit.Label("Title", transform, 40, TextAnchor.MiddleCenter, Color.white);
        UiKit.Place(m_Title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(900, 80));

        for (int i = 0; i < MaxOptions; i++)
        {
            Button b = UiKit.MakeButton($"Option_{i}", transform, "", new Vector2(700, 100), out Text label);
            UiKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80 - i * 130), new Vector2(700, 100));
            int index = i;
            b.onClick.AddListener(() => OnClicked(index));
            m_Buttons[i] = b;
            m_Labels[i] = label;
        }
    }

    public void Show(string title, string[] labels, ChoiceToken token, Func<ChoiceToken, int, bool> onPick)
    {
        gameObject.SetActive(true);
        m_Title.text = title;
        m_Token = token;
        m_OnPick = onPick;
        m_ShownAt = Time.unscaledTime;
        m_Locked = false;
        for (int i = 0; i < MaxOptions; i++)
        {
            bool has = i < labels.Length;
            m_Buttons[i].gameObject.SetActive(has);
            if (has)
                m_Labels[i].text = labels[i];
        }
    }

    public void Hide()
    {
        m_Locked = true;
        gameObject.SetActive(false);
    }

    // 받아들이면 다음 Show까지 잠근다. 거절되면 같은 목록이 그대로라 다시 연다.
    private void OnClicked(int index)
    {
        if (m_Locked || m_OnPick == null || Time.unscaledTime - m_ShownAt < InputDelay)
            return;

        m_Locked = true;
        ChoiceToken token = m_Token;
        if (!m_OnPick(token, index) && m_Token == token)
            m_Locked = false;
    }

    // ---- 글자 ----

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

    public static string RoomKindName(RoomKind kind)
    {
        switch (kind)
        {
            case RoomKind.Elite: return "엘리트";
            case RoomKind.Event: return "이벤트";
            default: return "전투";
        }
    }

    public static string EventName(EventId ev) => ev == EventId.Forge ? "대장간" : "화약고";

    public static string EventSummary(EventId ev) =>
        ev == EventId.Forge ? "말 하나를 한 급 위로 바꾼다" : "다음 전투에 폭탄 하나,\n이기면 보상 하나 더";

    // 방 카드 본문: 적 이름 · 구성 · 적 업그레이드, 이벤트면 이름 · 한 줄 설명
    public static string DescribeRoom(Room room)
    {
        if (room.Kind == RoomKind.Event)
            return $"{EventName(room.Event)}\n{EventSummary(room.Event)}";

        var sb = new StringBuilder();
        sb.AppendLine(room.Battle.Name);
        sb.AppendLine(EnemySummary(room.Battle));
        string ups = EnemyUpgrades(room.Battle.EnemyUpgrades);
        if (ups.Length > 0)
            sb.AppendLine(ups);
        if (room.Battle.Rules.BombSchedule.Length > 0)
            sb.AppendLine("폭탄이 떨어진다");
        return sb.ToString().TrimEnd();
    }

    public static string DescribeEventOption(EventOption option, RunState run)
    {
        switch (option.Action)
        {
            case EventAction.ForgeSwap: return Describe(option.Swap, run);
            case EventAction.PowderKegAccept: return "받기 · 다음 전투 시작 때 e5에 폭탄(2턴)\n이기면 보상 하나 더";
            default: return "지나가기";
        }
    }

    // 예: "킹 1 · 나이트 4 · 폰 3"
    public static string EnemySummary(BattleDef def)
    {
        PieceKind[] order = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight, PieceKind.Pawn };
        var sb = new StringBuilder();
        foreach (PieceKind kind in order)
        {
            int n = 0;
            foreach (PiecePlacement p in def.Enemy)
            {
                if (p.Kind == kind)
                    n++;
            }

            if (n == 0)
                continue;
            if (sb.Length > 0)
                sb.Append(" · ");
            sb.Append(KindName(kind)).Append(' ').Append(n);
        }

        return sb.ToString();
    }

    public static string EnemyUpgrades(UpgradeSet ups)
    {
        if (ups.Has(UpgradeId.PawnCharge) && ups.Has(UpgradeId.Alekhine))
            return "적 업그레이드: 폰 '돌진' · 룩 '알레킨'";
        if (ups.Has(UpgradeId.PawnCharge))
            return "적 업그레이드: 폰 '돌진'";
        if (ups.Has(UpgradeId.Alekhine))
            return "적 업그레이드: 룩 '알레킨'";
        return "";
    }

    // 맵 · 보상 · 이벤트 목록 제목
    public static string ChoiceTitle(RunState run)
    {
        switch (run.Stage)
        {
            case RunStage.Map: return $"{run.Floor + 1}층 / {ActMap.Floors} — 방을 고르세요";
            case RunStage.Event: return EventName(run.CurrentRoom.Event);
            case RunStage.Reward: return run.PendingPicks > 1 ? $"보상을 고르세요 ({run.PendingPicks}번 남음)" : "보상을 하나 고르세요";
            default: return "";
        }
    }

    // 지금 단계의 진행 줄: "3층 / 8 · 엘리트", "보스" 등
    public static string ProgressLine(RunState run)
    {
        if (run.Stage == RunStage.Boss || run.Floor >= ActMap.Floors)
            return "보스";
        string where = $"{run.Floor + 1}층 / {ActMap.Floors}";
        if (run.Stage == RunStage.Battle || run.Stage == RunStage.Reward || run.Stage == RunStage.Event)
            where += " · " + RoomKindName(run.CurrentRoom.Kind);
        return where;
    }

    public static string PowderKegLine(RunState run)
    {
        if (run.PowderKegInBattle)
            return "화약고 적용 중 — 이기면 보상 하나 더";
        if (run.PowderKeg)
            return "화약고 대기 — 다음 전투에 폭탄 · 보상 하나 더";
        return "";
    }
}
