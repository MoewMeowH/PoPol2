using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using ChessRogue.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// 판 화면을 누른 위치 · 끈 양을 넘겨 준다 (마우스 · 터치 공용, 위에 있는 UI가 먼저 받는다)
// 끌기로 끝난 누름은 클릭으로 보내지 않는다 — 입력 모듈이 클릭 · 끌기 끝을 보내는 순서와 무관하게 포인터마다 직접 둔 표시로 가른다.
// 카메라는 처음 끌기 시작한 포인터 하나만 움직인다 (두 손가락이면 나머지는 무시).
public class BoardInput : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const int NoPointer = int.MinValue;

    private readonly HashSet<int> m_Dragged = new HashSet<int>();
    private int m_Orbiting = NoPointer;

    public event Action<Vector2> Clicked;
    public event Action<Vector2> Dragged;
    public event Action DragEnded;

    public void OnPointerDown(PointerEventData e) => m_Dragged.Remove(e.pointerId);

    public void OnPointerClick(PointerEventData e)
    {
        if (!m_Dragged.Contains(e.pointerId))
            Clicked?.Invoke(e.position);
    }

    public void OnBeginDrag(PointerEventData e)
    {
        m_Dragged.Add(e.pointerId);
        if (m_Orbiting == NoPointer)
            m_Orbiting = e.pointerId;
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId == m_Orbiting)
            Dragged?.Invoke(e.delta);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (e.pointerId != m_Orbiting)
            return;
        m_Orbiting = NoPointer;
        DragEnded?.Invoke();
    }
}

// 탁자 2.5D 화면의 진입점. 상태가 바뀔 때마다 사본을 줄에 쌓고, 연출을 순서대로 재생한 뒤 판을 상태에 맞춘다.
public class TableUI : MonoBehaviour
{
    private const float MoveTime = 0.28f;
    private const float FlyTime = 0.45f;

    private static readonly Color SelectedColor = new Color(0.98f, 0.82f, 0.25f);
    private static readonly Color TargetColor = new Color(0.35f, 0.85f, 0.45f);
    private static readonly Color ThreatColor = new Color(0.9f, 0.2f, 0.2f);
    private static readonly Color LastMoveColor = new Color(0.4f, 0.6f, 1f);

    // 선택 카드 띠 색
    private static readonly Color BattleBand = new Color(0.35f, 0.2f, 0.16f);
    private static readonly Color EliteBand = new Color(0.6f, 0.12f, 0.1f);
    private static readonly Color EventBand = new Color(0.2f, 0.4f, 0.22f);
    private static readonly Color UpgradeBand = new Color(0.45f, 0.25f, 0.6f);
    private static readonly Color SwapBand = new Color(0.15f, 0.45f, 0.45f);
    private static readonly Color SkipBand = new Color(0.3f, 0.3f, 0.32f);

    private struct Frame
    {
        public GameState State;
        public bool Reset;
        public Move Move;
    }

    private readonly Queue<Frame> m_Queue = new Queue<Frame>();
    private RunMgr m_Run;
    private BattleMgr m_Battle;
    private TableStage m_Stage;
    private LowResPresenter m_Presenter;
    private TableHud m_Hud;
    private CardChoiceView m_Cards;
    private ResultView m_Result;
    private CanvasScaler m_Scaler;
    private Transform m_Rig;
    private TableOrbit m_Orbit;
    private bool m_StagePending;
    private GameState m_Shown;
    private bool m_Animating;
    private int m_Selected = -1;
    private ulong m_LastHash;
    private Move m_LastMove;

    // 새 판마다 올린다 — 돌던 연출이 지난 판의 상태를 다시 그리지 않게
    private int m_Epoch;

    public static TableUI Create(RunMgr run, BattleMgr battle)
    {
        if (!FindAnyObjectByType<EventSystem>())
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        // 씬의 기본 조명 · 카메라는 탁자 화면에서 쓰지 않는다 (어두운 방)
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type == LightType.Directional)
                l.enabled = false;
        }

        if (Camera.main)
        {
            Camera.main.cullingMask = 0;
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = Color.black;
        }

        var ui = new GameObject("TableUI").AddComponent<TableUI>();
        ui.Build(run, battle);
        return ui;
    }

    private void Build(RunMgr run, BattleMgr battle)
    {
        m_Run = run;
        m_Battle = battle;
        m_Stage = TableStage.Build(transform);

        // 배치는 틀(rig)이, 흔들림은 카메라 로컬 위치가 맡는다
        m_Rig = new GameObject("CameraRig").transform;
        m_Rig.SetParent(transform, false);
        m_Orbit = m_Rig.gameObject.AddComponent<TableOrbit>();
        var cam = new GameObject("TableCamera").AddComponent<Camera>();
        cam.transform.SetParent(m_Rig, false);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 80f;
        // 판 · 말은 앞 카메라만 그린다 — 뒤(저해상도)에도 그리면 선명한 윤곽 바깥에 저해상도 블록이 비친다.
        // 판 밖 탁자에 떨어지는 판 · 말 그림자는 같이 빠지지만, 스포트가 판 바로 위라 테두리 안에 떨어져 거의 없다.
        cam.cullingMask = ~(1 << TableStage.BoardLayer);

        // 판 · 말만 화면 해상도로 덮어 그리는 앞 카메라 (뒤 카메라의 자식이라 흔들림 · 돌리기를 같이 받는다)
        var boardCam = new GameObject("TableBoardCamera").AddComponent<Camera>();
        boardCam.transform.SetParent(cam.transform, false);
        boardCam.cullingMask = 1 << TableStage.BoardLayer;
        boardCam.clearFlags = CameraClearFlags.SolidColor;
        boardCam.backgroundColor = Color.clear;
        boardCam.nearClipPlane = cam.nearClipPlane;
        boardCam.farClipPlane = cam.farClipPlane;

        Canvas screen = MakeCanvas("TableScreen", 0, out _);
        var raw = UiKit.Rect("View", screen.transform).gameObject.AddComponent<RawImage>();
        UiKit.Stretch(raw.rectTransform);
        var input = raw.gameObject.AddComponent<BoardInput>();
        input.Clicked += OnBoardClicked;
        input.Dragged += m_Orbit.Drag;
        input.DragEnded += m_Orbit.Release;

        m_Presenter = screen.gameObject.AddComponent<LowResPresenter>();

        Canvas hud = MakeCanvas("TableHud", 10, out m_Scaler);
        var hudRect = (RectTransform)hud.transform;
        m_Hud = TableHud.Build(hudRect, m_Presenter);
        m_Cards = CardChoiceView.Build(hudRect);
        m_Result = UiKit.Rect("Result", hudRect).gameObject.AddComponent<ResultView>();
        m_Result.Build(run);
        m_Result.Hide();

        m_Presenter.Resized += OnResized;
        m_Presenter.Init(cam, boardCam, raw);

        m_Run.RunReset += OnRunReset;
        m_Run.StageChanged += OnStageChanged;
        m_Battle.StateChanged += OnStateChanged;
    }

    private void OnDestroy()
    {
        if (m_Run)
        {
            m_Run.RunReset -= OnRunReset;
            m_Run.StageChanged -= OnStageChanged;
        }

        if (m_Battle)
            m_Battle.StateChanged -= OnStateChanged;
    }

    private Canvas MakeCanvas(string name, int order, out CanvasScaler scaler)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private void OnResized()
    {
        bool portrait = TableLayout.IsPortrait(Screen.width, Screen.height);
        TableLayout.Fit(m_Presenter.Cam, m_Rig, portrait, (float)Screen.width / Mathf.Max(1, Screen.height));
        m_Orbit.SetBase();
        m_Scaler.referenceResolution = portrait ? new Vector2(1080f, 1920f) : new Vector2(1920f, 1080f);
        m_Hud.Layout(portrait);
    }

    // ---- 상태 → 연출 줄 ----

    private void OnStateChanged()
    {
        GameState s = m_Battle.Current;
        if (s == null)
            return;

        if (!m_Battle.HasLastMove)
        {
            // 새 전투: 줄을 비우고 판을 바로 맞춘다
            m_Queue.Clear();
            m_Selected = -1;
            m_Queue.Enqueue(new Frame { State = s.Clone(), Reset = true });
            m_LastHash = s.Hash;
            m_LastMove = default;
        }
        else if (s.Hash != m_LastHash || !m_Battle.LastMove.Equals(m_LastMove))
        {
            m_Queue.Enqueue(new Frame { State = s.Clone(), Move = m_Battle.LastMove });
            m_LastHash = s.Hash;
            m_LastMove = m_Battle.LastMove;
        }

        if (!m_Animating)
            StartCoroutine(PlayQueue());
        RefreshHud();
    }

    private IEnumerator PlayQueue()
    {
        int epoch = m_Epoch;
        m_Animating = true;
        Paint();
        while (m_Queue.Count > 0)
        {
            Frame f = m_Queue.Dequeue();
            if (f.Reset || m_Shown == null)
            {
                m_Stage.SetOpponent(m_Battle.Definition);
            }
            else
            {
                yield return AnimateMove(m_Shown, f.State, f.Move);
                if (epoch != m_Epoch)
                {
                    // 연출 중에 새 판이 시작됐다 — 판은 OnRunReset이 이미 비웠다
                    m_Animating = false;
                    if (m_StagePending)
                        OnStageChanged();
                    yield break;
                }
            }

            m_Shown = f.State;
            m_Stage.SyncAll(m_Shown);
            m_Hud.SetBomb(m_Shown);
        }

        m_Animating = false;
        Paint();
        RefreshHud();
        if (m_StagePending)
            OnStageChanged();
    }

    private IEnumerator AnimateMove(GameState prev, GameState next, Move m)
    {
        int epoch = m_Epoch;
        int from = m.From.Index, to = m.To.Index;
        Side mover = prev.ToMove;
        int bombAfter = prev.FindBomb();

        if ((m.Flags & MoveFlags.PushBomb) != 0)
        {
            int dest = (m.To.Y + Math.Sign(m.To.Y - m.From.Y)) * 8 + m.To.X + Math.Sign(m.To.X - m.From.X);
            GameObject bomb = m_Stage.ObjectAt(to);
            m_Stage.MoveObjectRecord(to, dest);
            bombAfter = dest;
            if (bomb)
                yield return TableAnimator.Move(bomb.transform, TableStage.CellPos(to), TableStage.CellPos(dest), MoveTime, 0.15f);
        }
        else
        {
            ulong mask = m.CaptureMask;
            for (int i = 0; mask != 0; i++, mask >>= 1)
            {
                if ((mask & 1) != 0)
                    StartCoroutine(TableAnimator.FlyAway(m_Stage.DetachPiece(i), (TableStage.CellPos(i) - TableStage.CellPos(from)).normalized * 2f, FlyTime));
            }

            GameObject piece = m_Stage.PieceAt(from);
            m_Stage.MovePieceRecord(from, to);
            if ((m.Flags & MoveFlags.Castle) != 0)
            {
                int rank = m.From.Y * 8;
                bool kingSide = m.To.X == 6;
                int rookFrom = rank + (kingSide ? 7 : 0), rookTo = rank + (kingSide ? 5 : 3);
                GameObject rook = m_Stage.PieceAt(rookFrom);
                m_Stage.MovePieceRecord(rookFrom, rookTo);
                if (rook)
                    StartCoroutine(TableAnimator.Move(rook.transform, TableStage.CellPos(rookFrom), TableStage.CellPos(rookTo), MoveTime, 0.3f));
            }

            if (piece)
                yield return TableAnimator.Move(piece.transform, TableStage.CellPos(from), TableStage.CellPos(to), MoveTime, 0.45f);
        }

        // 이동 중에 새 판이 시작됐으면 직전 판의 폭발 연출을 하지 않는다
        if (epoch != m_Epoch)
            yield break;

        // 흑이 둔 뒤 터진 폭탄: 섬광 · 흔들림 · 3×3 말 날리기
        // 터진 칸에 같은 턴 끝 일정 폭탄이 새로 놓일 수 있다 (새 폭탄은 타이머가 1보다 크다)
        Obj after = bombAfter >= 0 ? next.Objs[bombAfter] : default;
        if (mover == Side.Black && bombAfter >= 0 && prev.Objs[prev.FindBomb()].Timer <= 1 && (after.Kind != ObjKind.Bomb || after.Timer > 1))
        {
            Destroy(m_Stage.DetachObject(bombAfter));
            int bx = bombAfter & 7, by = bombAfter >> 3;
            for (int y = by - 1; y <= by + 1; y++)
            {
                for (int x = bx - 1; x <= bx + 1; x++)
                {
                    if (!Sq.InBoard(x, y))
                        continue;
                    int i = y * 8 + x;
                    GameObject victim = m_Stage.DetachPiece(i);
                    if (victim)
                        StartCoroutine(TableAnimator.FlyAway(victim, (TableStage.CellPos(i) - TableStage.CellPos(bombAfter)) * 2f, FlyTime * 1.4f));
                }
            }

            StartCoroutine(TableAnimator.Flash(m_Stage.Spot, m_Stage.Spot.intensity * 4f, 0.35f));
            yield return TableAnimator.Shake(m_Presenter.Cam.transform, 0.35f, 0.25f);
        }
    }

    // ---- 입력 ----

    private void OnBoardClicked(Vector2 screenPos)
    {
        if (m_Animating || m_Queue.Count > 0 || !m_Battle.IsPlayerTurn || m_Shown == null)
            return;

        int index = -1;
        if (Physics.Raycast(m_Presenter.ScreenRay(screenPos), out RaycastHit hit, 100f) && hit.collider.TryGetComponent(out TableCell cell))
            index = cell.Index;

        if (index >= 0 && m_Selected >= 0 && m_Battle.TryPlayerMove(Sq.FromIndex(m_Selected), Sq.FromIndex(index)))
        {
            m_Selected = -1;
            return;
        }

        Piece p = index >= 0 ? m_Shown.Cells[index] : default;
        m_Selected = !p.IsEmpty && p.Side == Side.White && m_Selected != index ? index : -1;
        Paint();
        RefreshHud();
    }

    // ---- 칸 색 · 글자 ----

    private void Paint()
    {
        if (m_Shown == null)
            return;

        bool idle = !m_Animating && m_Queue.Count == 0;
        MoveList legal = m_Battle.LegalMoves;
        for (int i = 0; i < 64; i++)
        {
            Color? c = null;
            float amount = 0f;
            if (idle && Attacks.IsAttacked(m_Shown, i, Side.Black))
            {
                c = ThreatColor;
                amount = 0.18f;
            }

            if (m_Battle.HasLastMove && (m_Battle.LastMove.From.Index == i || m_Battle.LastMove.To.Index == i))
            {
                c = LastMoveColor;
                amount = 0.3f;
            }

            if (idle && m_Selected >= 0 && IsTarget(legal, m_Selected, i))
            {
                c = TargetColor;
                amount = 0.65f;
            }

            if (i == m_Selected)
            {
                c = SelectedColor;
                amount = 0.8f;
            }

            m_Stage.PaintCell(i, c, amount);
        }
    }

    private static bool IsTarget(MoveList legal, int from, int to)
    {
        for (int i = 0; i < legal.Count; i++)
        {
            if (legal[i].From.Index == from && legal[i].To.Index == to)
                return true;
        }

        return false;
    }

    private void RefreshHud()
    {
        GameState s = m_Battle.Current;
        RunState run = m_Run.Run;
        if (run == null)
            return;

        // 전투 중이 아니면 (맵 · 이벤트 · 보상 · 결과) 판 진행만 보인다 — 직전 전투 이름을 섞지 않는다
        bool inBattle = (run.Stage == RunStage.Battle || run.Stage == RunStage.Boss) && s != null && m_Battle.Definition != null;

        var sb = new StringBuilder();
        if (inBattle)
        {
            sb.AppendLine($"<b>{m_Battle.Definition.Name}</b>  {RewardView.ProgressLine(run)}");
            sb.AppendLine($"턴 {s.CompletedTurns + 1} · 50수 시계 {s.HalfmoveClock}/100");
            string enemyUps = RewardView.EnemyUpgrades(m_Battle.Definition.EnemyUpgrades);
            if (enemyUps.Length > 0)
                sb.AppendLine(enemyUps);
        }
        else
        {
            sb.AppendLine($"<b>{RewardView.ProgressLine(run)}</b>");
        }

        if (run.Upgrades.Has(UpgradeId.PawnCharge))
            sb.AppendLine("· 폰 '돌진'");
        if (run.Upgrades.Has(UpgradeId.Alekhine))
            sb.AppendLine("· 룩 '알레킨'");
        string keg = RewardView.PowderKegLine(run);
        if (keg.Length > 0)
            sb.AppendLine(keg);
        m_Hud.SetInfo(sb.ToString());

        if (!inBattle)
        {
            m_Hud.SetStatus("");
            return;
        }

        string status;
        if (m_Battle.Outcome != BattleOutcome.Ongoing)
            status = m_Battle.Outcome == BattleOutcome.WhiteWin ? "승리" : "패배";
        else if (m_Battle.IsAiThinking || s.ToMove == Side.Black)
            status = "<color=#ff9a6a>상대가 생각하는 중…</color>";
        else if (Attacks.InCheck(s, Side.White))
            status = "<color=#ff5050>체크!</color>";
        else if (m_Selected >= 0 && m_Shown != null && !m_Shown.Cells[m_Selected].IsEmpty)
            status = RewardView.KindName(m_Shown.Cells[m_Selected].Kind);
        else
            status = "내 차례";
        m_Hud.SetStatus(status);
    }

    private void OnStageChanged()
    {
        RunState run = m_Run.Run;
        if (run == null)
            return;

        // 맵 · 이벤트 · 보상 · 결과는 마지막 수 연출이 끝난 뒤에 띄운다
        bool choice = run.Stage == RunStage.Map || run.Stage == RunStage.Event || run.Stage == RunStage.Reward;
        bool overlay = choice || run.Stage == RunStage.Victory || run.Stage == RunStage.Defeat;
        if (overlay && (m_Animating || m_Queue.Count > 0))
        {
            m_StagePending = true;
            return;
        }

        m_StagePending = false;
        if (choice)
            m_Cards.Show(RewardView.ChoiceTitle(run), BuildCards(m_Run.Flow), m_Run.Flow.Choice, Pick);
        else
            m_Cards.Hide();

        if (run.Stage == RunStage.Victory || run.Stage == RunStage.Defeat)
            m_Result.Show(run.Stage == RunStage.Victory);
        else
            m_Result.Hide();

        RefreshHud();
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

    private static CardData[] BuildCards(RunFlow flow)
    {
        RunState run = flow.Run;
        switch (run.Stage)
        {
            case RunStage.Map:
            {
                ReadOnlySpan<Room> rooms = run.Map.Floor(run.Floor);
                var cards = new CardData[rooms.Length];
                for (int i = 0; i < rooms.Length; i++)
                {
                    Room r = rooms[i];
                    Color band = r.Kind == RoomKind.Elite ? EliteBand : r.Kind == RoomKind.Event ? EventBand : BattleBand;
                    cards[i] = new CardData(RewardView.RoomKindName(r.Kind), RewardView.DescribeRoom(r), band);
                }

                return cards;
            }
            case RunStage.Event:
            {
                ReadOnlySpan<EventOption> options = flow.EventOptions;
                var cards = new CardData[options.Length];
                for (int i = 0; i < options.Length; i++)
                {
                    EventOption o = options[i];
                    bool skip = o.Action == EventAction.Skip;
                    cards[i] = new CardData(skip ? "지나가기" : "받기", RewardView.DescribeEventOption(o, run), skip ? SkipBand : EventBand);
                }

                return cards;
            }
            default:
            {
                ReadOnlySpan<RewardOption> offers = flow.Offers;
                var cards = new CardData[offers.Length];
                for (int i = 0; i < offers.Length; i++)
                {
                    RewardOption o = offers[i];
                    bool upgrade = o.Kind == RewardKind.Upgrade;
                    cards[i] = new CardData(upgrade ? "업그레이드" : "교체", RewardView.Describe(o, run), upgrade ? UpgradeBand : SwapBand);
                }

                return cards;
            }
        }
    }

    // 새 판: 연출 줄 · 판 · 선택 · 폭탄 표시 · 오버레이를 비운다 (돌던 연출은 m_Epoch로 멈춘다)
    private void OnRunReset()
    {
        m_Epoch++;
        m_Queue.Clear();
        m_StagePending = false;
        m_Shown = null;
        m_Selected = -1;
        m_LastHash = 0;
        m_LastMove = default;
        m_Stage.ClearBoard();
        m_Stage.SetOpponent(null);
        m_Hud.SetBomb(null);
        m_Cards.Hide();
        m_Result.Hide();
    }
}
