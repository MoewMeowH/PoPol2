using System;
using System.Threading;
using ChessRogue.Core;
using UnityEngine;

// 판 진행: 폰 무리 → 보상 → 성주 → 결과
public class RunMgr : ManagerBase
{
    public event Action StageChanged;

    private System.Random m_Rng;
    private BattleMgr m_Battle;

    public RunState Run { get; private set; }
    public RewardOption[] Offers { get; private set; } = new RewardOption[0];

    protected override Awaitable InitInternalAsync(CancellationToken token = default)
    {
        return Helpers.CompletedAwaitable();
    }

    protected override void ReleaseInternal()
    {
        if (m_Battle)
            m_Battle.BattleEnded -= OnBattleEnded;
        m_Battle = null;
        Run = null;
    }

    public void StartRun()
    {
        if (!m_Battle)
        {
            if (!Managers.TryGet(out m_Battle))
                throw new InvalidOperationException("BattleMgr not ready");
            m_Battle.BattleEnded += OnBattleEnded;
        }

        int seed = Environment.TickCount;
        m_Rng = new System.Random(seed);
        Run = new RunState(seed);
        EnterBattle(RunStage.Battle, BattleDefs.PawnHorde);
    }

    public void SelectReward(int index)
    {
        if (Run == null || Run.Stage != RunStage.Reward || index < 0 || index >= Offers.Length)
            return;
        if (!Rewards.TryApply(Run, Offers[index]))
            return;

        EnterBattle(RunStage.Boss, BattleDefs.Castellan);
    }

    private void EnterBattle(RunStage stage, BattleDef def)
    {
        Run.Stage = stage;
        Offers = new RewardOption[0];
        StageChanged?.Invoke();
        m_Battle.StartBattle(def, Run, m_Rng.Next());
    }

    private void OnBattleEnded(BattleOutcome outcome)
    {
        if (outcome != BattleOutcome.WhiteWin)
        {
            Run.Stage = RunStage.Defeat;
            StageChanged?.Invoke();
            return;
        }

        if (Run.Stage == RunStage.Battle)
        {
            Offers = Rewards.Roll(Run, m_Rng);
            if (Offers.Length == 0)
            {
                EnterBattle(RunStage.Boss, BattleDefs.Castellan);
                return;
            }

            Run.Stage = RunStage.Reward;
            StageChanged?.Invoke();
            return;
        }

        if (Run.Stage == RunStage.Boss)
        {
            Run.Stage = RunStage.Victory;
            StageChanged?.Invoke();
        }
    }
}
