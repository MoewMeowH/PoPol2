using System;
using System.Threading;
using ChessRogue.Core;
using ChessRogue.Core.Ai;
using UnityEngine;

// 전투 한 판의 상태와 AI 차례를 가진다. 상태는 메인 스레드에서만 바꾼다.
// AI는 상태 사본으로 백그라운드에서 탐색하고, 돌아온 결과는 전투 번호 · 상태 버전 · 탐색 번호가 모두 같을 때만 적용한다.
public class BattleMgr : ManagerBase
{
    private const int AiBudgetMs = 1000;

    public event Action StateChanged;
    public event Action<BattleOutcome> BattleEnded;

    private readonly MoveList m_Pseudo = new MoveList();
    private readonly MoveList m_Legal = new MoveList();
    private readonly GameState m_Scratch = new GameState();
    private GameState m_State;
    private GameState m_Next = new GameState();
    private RepetitionHistory m_History;
    private BattleDef m_Def;
    private System.Random m_Rng;
    private int m_BattleId;
    private int m_StateVersion;
    private int m_SearchId;
    private CancellationTokenSource m_SearchCts;

    public GameState Current => m_State;
    public BattleDef Definition => m_Def;
    public BattleOutcome Outcome { get; private set; }
    public bool HasLastMove { get; private set; }
    public Move LastMove { get; private set; }
    public bool IsAiThinking => m_SearchCts != null;

    // 차례인 쪽의 합법 수 (읽기만)
    public MoveList LegalMoves => m_Legal;

    public bool IsPlayerTurn =>
        m_State != null && Outcome == BattleOutcome.Ongoing && m_State.ToMove == Side.White && !IsAiThinking;

    protected override Awaitable InitInternalAsync(CancellationToken token = default)
    {
        return Helpers.CompletedAwaitable();
    }

    protected override void ReleaseInternal()
    {
        StopBattle();
    }

    public void StartBattle(BattleDef def, RunState run, int seed)
    {
        CancelSearch();
        m_BattleId++;
        m_Def = def;
        m_Rng = new System.Random(seed);
        m_State = BattleSetup.Create(def, run);
        m_History = new RepetitionHistory();
        m_History.Push(m_State.Hash);
        HasLastMove = false;
        m_StateVersion++;
        RefreshLegalAndOutcome();
        StateChanged?.Invoke();
    }

    // 전투를 끝낸다 (새 판 · 해제). 화면 알림은 보내지 않는다 — 판 초기화는 RunMgr.RunReset이 알린다.
    public void StopBattle()
    {
        CancelSearch();
        m_BattleId++;
        m_State = null;
        m_Def = null;
        m_History = null;
        m_Rng = null;
        HasLastMove = false;
        m_Legal.Clear();
    }

    public bool TryPlayerMove(Sq from, Sq to)
    {
        if (!IsPlayerTurn)
            return false;

        for (int i = 0; i < m_Legal.Count; i++)
        {
            Move m = m_Legal[i];
            if (m.From == from && m.To == to)
            {
                Commit(m);
                return true;
            }
        }

        return false;
    }

    private void Commit(Move move)
    {
        StepResult step = Transition.Apply(m_State, move, m_Next);
        GameState prev = m_State;
        m_State = m_Next;
        m_Next = prev;
        m_StateVersion++;
        LastMove = move;
        HasLastMove = true;

        if (step == StepResult.Continue)
        {
            m_History.Push(m_State.Hash);
            RefreshLegalAndOutcome();
        }
        else
        {
            Outcome = ChessRogue.Core.Outcome.FromStep(step);
            m_Legal.Clear();
        }

        StateChanged?.Invoke();

        if (Outcome != BattleOutcome.Ongoing)
        {
            BattleEnded?.Invoke(Outcome);
            return;
        }

        if (m_State.ToMove == Side.Black)
            RunAiTurn();
    }

    private void RefreshLegalAndOutcome()
    {
        MoveGen.GenerateLegal(m_State, m_Scratch, m_Pseudo, m_Legal);
        Outcome = ChessRogue.Core.Outcome.Evaluate(m_State, m_History, m_Legal);
    }

    private async void RunAiTurn()
    {
        CancelSearch();
        int battleId = m_BattleId;
        int version = m_StateVersion;
        int searchId = ++m_SearchId;
        GameState snapshot = m_State.Clone();
        RepetitionHistory history = m_History.Clone(0);
        AiPersonality ai = m_Def.Ai;
        int seed = m_Rng.Next();

        var cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        m_SearchCts = cts;
        StateChanged?.Invoke();

        SearchResult result = default;
        bool cancelled = false;
        Exception error = null;
        try
        {
            await Awaitable.BackgroundThreadAsync();
            try
            {
                result = new Search().Run(snapshot, history, ai, AiBudgetMs, seed, cts.Token);
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
            catch (Exception e)
            {
                error = e;
            }

            await Awaitable.MainThreadAsync();
        }
        finally
        {
            if (ReferenceEquals(m_SearchCts, cts))
                m_SearchCts = null;
            cts.Dispose();
        }

        if (!this)
            return;

        // 취소 · 지난 전투의 결과는 오류든 아니든 버린다
        if (cancelled || battleId != m_BattleId || version != m_StateVersion || searchId != m_SearchId)
            return;

        if (m_State == null || Outcome != BattleOutcome.Ongoing || m_State.ToMove != Side.Black)
            return;

        Move chosen = result.Chosen;
        if (error != null || result.Status == SearchStatus.NoMoves || !m_Legal.Contains(chosen))
        {
            // 판이 멈추지 않도록 첫 합법 수로 대신 둔다
            HLog.Common.Error(error != null ? $"AI search failed: {error}" : $"AI returned an illegal move: {chosen}");
            chosen = m_Legal[0];
        }

        Commit(chosen);
    }

    private void CancelSearch()
    {
        if (m_SearchCts == null)
            return;

        m_SearchCts.Cancel();
        m_SearchCts = null;
    }
}
