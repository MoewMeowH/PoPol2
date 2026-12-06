using System;
using System.Text;
using ChessRogue.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// 프로토 화면 전체: 판 · 정보 · 보상 · 결과. BootPoint가 매니저 초기화 뒤에 만든다.
public class GameUI : MonoBehaviour
{
    private RunMgr m_Run;
    private BattleMgr m_Battle;
    private BoardView m_Board;
    private RewardView m_Reward;
    private ResultView m_Result;
    private Text m_Info;

    public static GameUI Create(RunMgr run, BattleMgr battle)
    {
        if (!FindAnyObjectByType<EventSystem>())
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        var root = new GameObject("GameUI", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        var ui = root.AddComponent<GameUI>();
        ui.Build(run, battle);
        return ui;
    }

    private void Build(RunMgr run, BattleMgr battle)
    {
        m_Run = run;
        m_Battle = battle;

        UiKit.Stretch(UiKit.Panel("Background", transform, new Color(0.12f, 0.13f, 0.16f)).rectTransform);

        RectTransform boardRt = UiKit.Rect("Board", transform);
        UiKit.Place(boardRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120, 0), Vector2.zero);
        m_Board = boardRt.gameObject.AddComponent<BoardView>();
        m_Board.Build(battle);

        m_Info = UiKit.Label("Info", transform, 28, TextAnchor.UpperLeft, Color.white);
        UiKit.Place(m_Info.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1020, -140), new Vector2(800, 800));

        m_Reward = UiKit.Rect("Reward", transform).gameObject.AddComponent<RewardView>();
        m_Reward.Build();
        m_Reward.Hide();

        m_Result = UiKit.Rect("Result", transform).gameObject.AddComponent<ResultView>();
        m_Result.Build(run);
        m_Result.Hide();

        m_Run.RunReset += OnRunReset;
        m_Run.StageChanged += OnStageChanged;
        m_Battle.StateChanged += RefreshInfo;
    }

    private void OnDestroy()
    {
        if (m_Run)
        {
            m_Run.RunReset -= OnRunReset;
            m_Run.StageChanged -= OnStageChanged;
        }

        if (m_Battle)
            m_Battle.StateChanged -= RefreshInfo;
    }

    private void OnRunReset()
    {
        m_Board.Clear();
        m_Reward.Hide();
        m_Result.Hide();
    }

    private void OnStageChanged()
    {
        RunState run = m_Run.Run;
        if (run == null)
            return;

        if (run.Stage == RunStage.Map || run.Stage == RunStage.Event || run.Stage == RunStage.Reward)
            m_Reward.Show(RewardView.ChoiceTitle(run), BuildLabels(m_Run.Flow), m_Run.Flow.Choice, Pick);
        else
            m_Reward.Hide();

        if (run.Stage == RunStage.Victory || run.Stage == RunStage.Defeat)
            m_Result.Show(run.Stage == RunStage.Victory);
        else
            m_Result.Hide();

        RefreshInfo();
    }

    private void RefreshInfo()
    {
        GameState s = m_Battle.Current;
        RunState run = m_Run.Run;
        if (run == null)
            return;

        // 전투 중이 아니면 판 진행만 보인다 — 직전 전투 이름을 섞지 않는다
        bool inBattle = (run.Stage == RunStage.Battle || run.Stage == RunStage.Boss) && s != null && m_Battle.Definition != null;

        var sb = new StringBuilder();
        if (inBattle)
        {
            sb.AppendLine($"<b>{m_Battle.Definition.Name}</b>   ({RewardView.ProgressLine(run)})");
            sb.AppendLine($"턴 {s.CompletedTurns + 1}   50수 시계 {s.HalfmoveClock}/100");
            string enemyUps = RewardView.EnemyUpgrades(m_Battle.Definition.EnemyUpgrades);
            if (enemyUps.Length > 0)
                sb.AppendLine(enemyUps);
        }
        else
        {
            sb.AppendLine($"<b>{RewardView.ProgressLine(run)}</b>");
        }

        string keg = RewardView.PowderKegLine(run);
        if (keg.Length > 0)
            sb.AppendLine(keg);
        sb.AppendLine();

        if (inBattle)
        {
            if (m_Battle.Outcome != BattleOutcome.Ongoing)
                sb.AppendLine(m_Battle.Outcome == BattleOutcome.WhiteWin ? "전투 승리" : "전투 패배");
            else if (m_Battle.IsAiThinking)
                sb.AppendLine("적이 생각하는 중…");
            else if (s.ToMove == Side.White)
                sb.AppendLine(Attacks.InCheck(s, Side.White) ? "내 차례 — 체크!" : "내 차례");
            sb.AppendLine();
        }

        sb.AppendLine("업그레이드:");
        bool any = false;
        if (run.Upgrades.Has(UpgradeId.PawnCharge))
        {
            sb.AppendLine("  · 폰 '돌진' — 한 칸 앞의 적도 잡음");
            any = true;
        }

        if (run.Upgrades.Has(UpgradeId.Alekhine))
        {
            sb.AppendLine("  · 룩 '알레킨' — 세로 [룩·룩·퀸(뒤)] 대형이면 세로 관통");
            any = true;
        }

        if (!any)
            sb.AppendLine("  (없음)");
        sb.AppendLine();

        sb.AppendLine("규칙:");
        sb.AppendLine("  · 스테일메이트 · 3회 반복 · 50수 = 패배");
        sb.AppendLine("  · 폭탄(주황, 숫자 = 남은 턴): 0이 되면 3×3의 말을 지움");
        sb.AppendLine("    폭탄을 공격하면 반대쪽으로 1칸 밀림");
        sb.AppendLine("  · 성벽(#): 지나갈 수 없음, 점프는 넘음");
        sb.AppendLine("  · 붉은 칸 = 적이 공격하는 칸");
        sb.AppendLine();
        sb.AppendLine("말: K 킹 · Q 퀸 · R 룩 · B 비숍 · N 나이트 · P 폰");
        sb.AppendLine("     W 와지르(상하좌우 1칸) · H 나이트라이더(나이트 점프 반복)");

        m_Info.supportRichText = true;
        m_Info.text = sb.ToString();
    }

    private bool Pick(ChoiceToken token, int index)
    {
        switch (m_Run.Run.Stage)
        {
            case RunStage.Map: return m_Run.SelectRoom(token, index);
            case RunStage.Event: return m_Run.SelectEventOption(token, index);
            case RunStage.Reward: return m_Run.SelectReward(token, index);
            default: return false;
        }
    }

    // 버튼 글: 맵 방 · 이벤트 선택지 · 보상
    private static string[] BuildLabels(RunFlow flow)
    {
        RunState run = flow.Run;
        if (run.Stage == RunStage.Map)
        {
            ReadOnlySpan<Room> rooms = run.Map.Floor(run.Floor);
            var labels = new string[rooms.Length];
            for (int i = 0; i < rooms.Length; i++)
                labels[i] = $"[{RewardView.RoomKindName(rooms[i].Kind)}] {RewardView.DescribeRoom(rooms[i]).Replace("\r", "").Replace('\n', ' ')}";
            return labels;
        }

        if (run.Stage == RunStage.Event)
        {
            ReadOnlySpan<EventOption> options = flow.EventOptions;
            var labels = new string[options.Length];
            for (int i = 0; i < options.Length; i++)
                labels[i] = RewardView.DescribeEventOption(options[i], run);
            return labels;
        }

        ReadOnlySpan<RewardOption> offers = flow.Offers;
        var rewardLabels = new string[offers.Length];
        for (int i = 0; i < offers.Length; i++)
            rewardLabels[i] = RewardView.Describe(offers[i], run);
        return rewardLabels;
    }
}
