using System;
using System.Threading;
using ChessRogue.Core;
using UnityEngine;

// 판 진행: 1막 8층 맵 → 성주 → 결과. 진행 규칙은 Core의 RunFlow가 갖고, 여기서는 전투 시작과 알림만 한다.
public class RunMgr : ManagerBase
{
    // 새 판이 시작됐다 — 화면은 판 · 연출 · 오버레이를 비운다 (StageChanged보다 먼저)
    public event Action RunReset;
    public event Action StageChanged;

    private BattleMgr m_Battle;
    private RunFlow m_Flow;
    private int m_RunId;

    public RunState Run => m_Flow?.Run;
    public RunFlow Flow => m_Flow;

    protected override Awaitable InitInternalAsync(CancellationToken token = default)
    {
        return Helpers.CompletedAwaitable();
    }

    protected override void ReleaseInternal()
    {
        if (m_Battle)
            m_Battle.BattleEnded -= OnBattleEnded;
        m_Battle = null;
        m_Flow = null;
    }

    public void StartRun()
    {
        if (!m_Battle)
        {
            if (!Managers.TryGet(out m_Battle))
                throw new InvalidOperationException("BattleMgr not ready");
            m_Battle.BattleEnded += OnBattleEnded;
        }

        m_Battle.StopBattle();
        m_Flow = new RunFlow(Environment.TickCount, ++m_RunId);
        RunReset?.Invoke();
        StageChanged?.Invoke();
    }

    // 화면의 선택 목록에서 부른다. 받아들였으면 true.
    public bool SelectRoom(ChoiceToken token, int index) => m_Flow != null && Apply(m_Flow.SelectRoom(token, index));

    public bool SelectReward(ChoiceToken token, int index) => m_Flow != null && Apply(m_Flow.SelectReward(token, index));

    public bool SelectEventOption(ChoiceToken token, int index) => m_Flow != null && Apply(m_Flow.SelectEventOption(token, index));

    private void OnBattleEnded(BattleOutcome outcome)
    {
        if (m_Flow != null)
            Apply(m_Flow.OnBattleEnded(outcome));
    }

    private bool Apply(FlowResult result)
    {
        if (!result.Accepted)
            return false;

        if (result.Launch.HasBattle)
            m_Battle.StartBattle(result.Launch.Def, m_Flow.Run, result.Launch.Seed);
        StageChanged?.Invoke();
        return true;
    }
}
