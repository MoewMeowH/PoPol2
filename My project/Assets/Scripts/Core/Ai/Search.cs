using System;
using System.Diagnostics;
using System.Threading;

namespace ChessRogue.Core.Ai
{
    public enum SearchStatus : byte
    {
        Completed,   // 최대 깊이까지 끝냄 또는 승패가 정해짐
        TimedOut,    // 예산이 다 돼 마지막으로 끝낸 깊이의 결과
        NoMoves      // 둘 수 있는 수가 없음
    }

    public readonly struct SearchResult
    {
        public readonly SearchStatus Status;
        public readonly Move Best;
        public readonly Move Second;
        public readonly bool HasSecond;
        public readonly int CompletedDepth;

        // 실수 확률을 적용해 고른 수
        public readonly Move Chosen;

        public SearchResult(SearchStatus status, Move best, Move second, bool hasSecond, int depth, Move chosen)
        {
            Status = status;
            Best = best;
            Second = second;
            HasSecond = hasSecond;
            CompletedDepth = depth;
            Chosen = chosen;
        }
    }

    // 네가맥스 + 알파베타 + 반복 심화 + 정지 탐색. 깊이별 상태 사본(Copy-Make).
    // 한 인스턴스는 한 스레드에서 한 번에 하나의 탐색만 한다 (요청마다 새로 만든다).
    public sealed class Search
    {
        private const int Inf = 1000000;
        private const int Mate = 100000;

        // 무승부(= 백 패배)로 흑이 이기는 점수. 메이트보다 조금 낮게 둔다.
        private const int RuleWin = 90000;

        private const int CheckEveryNodes = 256;

        private readonly int m_MaxDepth;
        private readonly int m_MaxQuiescence;
        private readonly int m_MaxPly;
        private readonly GameState[] m_States;
        private readonly MoveList[] m_Pseudo;
        private readonly MoveList[] m_Legal;
        private readonly GameState m_Scratch = new GameState();
        private readonly MoveList m_RootMoves = new MoveList();
        private int[] m_RootScores = new int[256];
        private readonly Stopwatch m_Watch = new Stopwatch();

        private RepetitionHistory m_History;
        private AiPersonality m_Personality;
        private CancellationToken m_Token;
        private long m_BudgetMs;
        private int m_Nodes;

        public Search(int maxDepth = 12, int maxQuiescence = 6)
        {
            m_MaxDepth = maxDepth;
            m_MaxQuiescence = maxQuiescence;
            m_MaxPly = maxDepth + maxQuiescence + 2;
            m_States = new GameState[m_MaxPly + 1];
            m_Pseudo = new MoveList[m_MaxPly + 1];
            m_Legal = new MoveList[m_MaxPly + 1];
            for (int i = 0; i <= m_MaxPly; i++)
            {
                m_States[i] = new GameState();
                m_Pseudo[i] = new MoveList();
                m_Legal[i] = new MoveList();
            }
        }

        // root · history는 호출자 소유 사본이다 (메인 스레드 상태가 아님). 취소면 OperationCanceledException.
        public SearchResult Run(GameState root, RepetitionHistory history, AiPersonality personality, int budgetMs, int seed, CancellationToken token)
        {
            m_Watch.Restart();
            m_Personality = personality;
            m_Token = token;
            m_BudgetMs = budgetMs;
            m_Nodes = 0;
            m_History = history.Clone(m_MaxPly + 8);
            root.CopyTo(m_States[0]);
            token.ThrowIfCancellationRequested();

            MoveGen.GenerateLegal(m_States[0], m_Scratch, m_Pseudo[0], m_RootMoves);
            int n = m_RootMoves.Count;
            if (n == 0)
                return new SearchResult(SearchStatus.NoMoves, default, default, false, 0, default);
            if (m_RootScores.Length < n)
                m_RootScores = new int[n];

            OrderCapturesFirst(m_RootMoves, m_States[0]);

            // 첫 깊이를 끝내기 전에 시간이 다 되면 첫 합법 수
            Move best = m_RootMoves[0], second = default;
            bool hasSecond = false;
            int completedDepth = 0;
            SearchStatus status = SearchStatus.Completed;

            for (int depth = 1; depth <= m_MaxDepth; depth++)
            {
                // 다음 깊이는 보통 앞 깊이보다 훨씬 오래 걸린다
                if (depth > 1 && m_Watch.ElapsedMilliseconds * 2 >= m_BudgetMs)
                {
                    status = SearchStatus.TimedOut;
                    break;
                }

                try
                {
                    SearchRoot(depth);
                }
                catch (SearchTimeoutException)
                {
                    status = SearchStatus.TimedOut;
                    break;
                }

                completedDepth = depth;
                SortRootByScore(n);
                best = m_RootMoves[0];
                hasSecond = n > 1;
                second = hasSecond ? m_RootMoves[1] : default;

                if (Math.Abs(m_RootScores[0]) >= RuleWin - 1000)
                    break; // 승패가 정해짐
            }

            Move chosen = best;
            if (hasSecond && personality.BlunderChance > 0 && new Random(seed).NextDouble() < personality.BlunderChance)
                chosen = second;

            return new SearchResult(status, best, second, hasSecond, completedDepth, chosen);
        }

        // 실수 확률이 있으면 1 · 2위 점수가 정확하도록 하한 = 지금까지의 2위 점수, 없으면 1위 점수로 탐색한다
        private void SearchRoot(int depth)
        {
            GameState s = m_States[0];
            bool needSecond = m_Personality.BlunderChance > 0;
            int bestScore = -Inf, secondScore = -Inf;
            for (int i = 0; i < m_RootMoves.Count; i++)
            {
                int floor = needSecond ? secondScore : bestScore;
                int score = ScoreMove(s, m_RootMoves[i], 0, depth - 1, -Inf, -floor);
                m_RootScores[i] = score;
                if (score > bestScore)
                {
                    secondScore = bestScore;
                    bestScore = score;
                }
                else if (score > secondScore)
                {
                    secondScore = score;
                }
            }
        }

        // 수를 두고 자식 점수를 부모(차례인 쪽) 관점으로
        private int ScoreMove(GameState s, in Move m, int ply, int depth, int childAlpha, int childBeta, bool quiescence = false, int qDepth = 0)
        {
            GameState child = m_States[ply + 1];
            // 탐색하는 수는 모두 GenerateLegal을 거친 합법 수
            StepResult step = Transition.Apply(s, m, child, knownLegal: true);
            if (step == StepResult.WhiteWin || step == StepResult.BlackWin)
            {
                Side winner = step == StepResult.WhiteWin ? Side.White : Side.Black;
                return winner == s.ToMove ? Mate - ply - 1 : -(Mate - ply - 1);
            }

            m_History.Push(child.Hash);
            try
            {
                return quiescence
                    ? -Quiesce(ply + 1, qDepth + 1, childAlpha, childBeta)
                    : -Negamax(ply + 1, depth, childAlpha, childBeta);
            }
            finally
            {
                m_History.Pop();
            }
        }

        private int Negamax(int ply, int depth, int alpha, int beta)
        {
            Tick();
            GameState s = m_States[ply];

            MoveList moves = m_Legal[ply];

            // Outcome.Evaluate와 같은 순서: 메이트 · 스테일메이트 → 노출 킹 잡기 → 무승부 규칙
            if (Outcome.IsDrawByRule(s, m_History))
            {
                MoveGen.GenerateLegal(s, m_Scratch, m_Pseudo[ply], moves);
                if (moves.Count == 0)
                    return Attacks.InCheck(s, s.ToMove) ? -(Mate - ply) : RuleScore(s, ply);
                if (!HasKingCapture(moves))
                    return RuleScore(s, ply);
            }

            if (depth <= 0 || ply >= m_MaxPly - m_MaxQuiescence - 1)
                return Quiesce(ply, 0, alpha, beta);

            MoveGen.GenerateLegal(s, m_Scratch, m_Pseudo[ply], moves);
            if (moves.Count == 0)
                return Attacks.InCheck(s, s.ToMove) ? -(Mate - ply) : RuleScore(s, ply);

            OrderCapturesFirst(moves, s);
            int best = -Inf;
            for (int i = 0; i < moves.Count; i++)
            {
                int score = ScoreMove(s, moves[i], ply, depth - 1, -beta, -alpha);
                if (score > best)
                    best = score;
                if (score > alpha)
                    alpha = score;
                if (alpha >= beta)
                    break;
            }

            return best;
        }

        // 체크가 아니면 잡는 수만, 체크면 모든 회피를 본다. 깊이 상한에서는 정적 평가 (메이트로 판정하지 않음).
        private int Quiesce(int ply, int qDepth, int alpha, int beta)
        {
            Tick();
            GameState s = m_States[ply];
            bool inCheck = Attacks.InCheck(s, s.ToMove);

            int stand = Evaluator.Evaluate(s, m_Personality);
            if (qDepth >= m_MaxQuiescence || ply >= m_MaxPly - 1)
                return stand;

            if (!inCheck)
            {
                if (stand >= beta)
                    return stand;
                if (stand > alpha)
                    alpha = stand;
            }

            MoveList moves = m_Legal[ply];
            MoveGen.GenerateLegal(s, m_Scratch, m_Pseudo[ply], moves, capturesOnly: !inCheck);
            if (moves.Count == 0)
                return inCheck ? -(Mate - ply) : alpha;

            OrderCapturesFirst(moves, s);
            int best = inCheck ? -Inf : stand;
            for (int i = 0; i < moves.Count; i++)
            {
                int score = ScoreMove(s, moves[i], ply, 0, -beta, -alpha, quiescence: true, qDepth: qDepth);
                if (score > best)
                    best = score;
                if (score > alpha)
                    alpha = score;
                if (alpha >= beta)
                    break;
            }

            return best;
        }

        private static bool HasKingCapture(MoveList moves)
        {
            for (int i = 0; i < moves.Count; i++)
            {
                if ((moves[i].Flags & MoveFlags.KingCapture) != 0)
                    return true;
            }

            return false;
        }

        // 무승부 규칙 = 흑 승리
        private static int RuleScore(GameState s, int ply) =>
            s.ToMove == Side.Black ? RuleWin - ply : -(RuleWin - ply);

        private void Tick()
        {
            if (++m_Nodes % CheckEveryNodes != 0)
                return;
            m_Token.ThrowIfCancellationRequested();
            if (m_Watch.ElapsedMilliseconds >= m_BudgetMs)
                throw new SearchTimeoutException();
        }

        // 잡는 수를 앞으로 (잡히는 말 가치가 큰 순)
        private static void OrderCapturesFirst(MoveList moves, GameState s)
        {
            int front = 0;
            for (int i = 0; i < moves.Count; i++)
            {
                if (moves[i].IsCapture)
                    moves.Swap(i, front++);
            }

            for (int i = 1; i < front; i++)
            {
                for (int j = i; j > 0 && VictimValue(moves[j], s) > VictimValue(moves[j - 1], s); j--)
                    moves.Swap(j, j - 1);
            }
        }

        private static int VictimValue(in Move m, GameState s)
        {
            if ((m.Flags & MoveFlags.KingCapture) != 0)
                return int.MaxValue;
            int sum = 0;
            ulong mask = m.CaptureMask;
            for (int i = 0; mask != 0; i++, mask >>= 1)
            {
                if ((mask & 1) != 0)
                    sum += PieceDefs.Get(s.Cells[i].Kind).Value;
            }

            return sum;
        }

        // 루트 수를 점수 내림차순으로 (다음 깊이의 순서 · 1 · 2위)
        private void SortRootByScore(int n)
        {
            for (int i = 1; i < n; i++)
            {
                for (int j = i; j > 0 && m_RootScores[j] > m_RootScores[j - 1]; j--)
                {
                    int t = m_RootScores[j];
                    m_RootScores[j] = m_RootScores[j - 1];
                    m_RootScores[j - 1] = t;
                    m_RootMoves.Swap(j, j - 1);
                }
            }
        }

        private sealed class SearchTimeoutException : Exception
        {
        }
    }
}
