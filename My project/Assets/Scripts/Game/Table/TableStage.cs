using System.Collections.Generic;
using ChessRogue.Core;
using UnityEngine;
using UnityEngine.Rendering;

// 칸 하나 — 클릭 레이캐스트가 맞히는 대상
public class TableCell : MonoBehaviour
{
    public int Index;
}

// 3D 무대: 어두운 방 · 탁자 · 8×8 판 · 말 · 오브젝트 · 맞은편 적. 모두 코드로 만든다 (임시 도형).
public class TableStage : MonoBehaviour
{
    public static readonly Vector3 BoardCenter = new Vector3(3.5f, 0f, 3.5f);

    // 판 · 말 · 판 위 오브젝트 레이어 — 앞 카메라가 이것만 화면 해상도로 그린다 (TagManager 이름 "Board")
    public const int BoardLayer = 6;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private static readonly Color LightSquare = new Color(0.78f, 0.72f, 0.6f);
    private static readonly Color DarkSquare = new Color(0.45f, 0.38f, 0.31f);
    private static readonly Color WhitePiece = new Color(0.92f, 0.88f, 0.78f);
    private static readonly Color BlackPiece = new Color(0.5f, 0.12f, 0.09f);
    private static readonly Color Brass = new Color(0.72f, 0.54f, 0.23f);
    private static readonly Color WhiteAccent = new Color(0.24f, 0.15f, 0.08f);
    private static readonly Color BlackAccent = new Color(0.1f, 0.1f, 0.12f);
    private static readonly Color PieceEye = new Color(0.03f, 0.02f, 0.02f);

    // 성주 흉상: 모델 원점 = 탁자 윗면, 모델 앞은 +Z라 180° 돌려 플레이어 쪽을 보게 한다
    private const float CastellanScale = 0.85f;

    // 플레이 중 인스펙터(TableStage 오브젝트)에서 바꿔 보며 고른다
    [SerializeField, Range(0f, 0.5f), Tooltip("주변광 밝기 (푸른 기는 유지)")]
    private float m_Ambient = 0.3f;
    [SerializeField, Range(0f, 100f)]
    private float m_SpotIntensity = 75f;
    [SerializeField, Range(0f, 2f)]
    private float m_FillIntensity = 0.4f;

    private readonly Renderer[] m_Cells = new Renderer[64];
    private readonly GameObject[] m_Pieces = new GameObject[64];
    private readonly Piece[] m_PieceInfo = new Piece[64];
    private readonly GameObject[] m_Objects = new GameObject[64];
    private readonly ObjKind[] m_ObjInfo = new ObjKind[64];
    private readonly List<Material> m_Materials = new List<Material>();
    private MaterialPropertyBlock m_Block;
    private Material m_Template;
    private PieceSkin m_White;
    private PieceSkin m_Black;
    private Material m_Wall;
    private Material m_Bomb;
    private Transform m_PieceRoot;
    private Transform m_Opponent;
    private Material m_OpponentMat;
    private GameObject m_Castellan;
    private Light m_Fill;

    public Light Spot { get; private set; }

    public static Vector3 CellPos(int index) => new Vector3(index & 7, 0.05f, index >> 3);

    public static TableStage Build(Transform parent)
    {
        var go = new GameObject("TableStage");
        go.transform.SetParent(parent, false);
        var stage = go.AddComponent<TableStage>();
        stage.BuildWorld();
        return stage;
    }

    private void BuildWorld()
    {
        m_Block = new MaterialPropertyBlock();

        // 기본 머티리얼(URP Lit)을 본으로 쓴다 — Shader.Find 없이 빌드에도 들어 있는 셰이더
        GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        m_Template = probe.GetComponent<Renderer>().sharedMaterial;
        DestroyImmediate(probe);

        Material brass = Mat(Brass);
        Material eye = Mat(PieceEye);
        m_White = new PieceSkin { Body = Mat(WhitePiece), Trim = brass, Accent = Mat(WhiteAccent), Eye = eye };
        m_Black = new PieceSkin { Body = Mat(BlackPiece), Trim = brass, Accent = Mat(BlackAccent), Eye = eye };
        m_Wall = Mat(new Color(0.22f, 0.22f, 0.25f));
        m_Bomb = Mat(new Color(0.12f, 0.1f, 0.1f));

        RenderSettings.ambientMode = AmbientMode.Flat;

        // 탁자 · 판 테두리
        Block("Table", Mat(new Color(0.16f, 0.1f, 0.06f)), new Vector3(3.5f, -0.45f, 4.5f), new Vector3(14f, 0.8f, 14f));
        Block("Frame", Mat(new Color(0.1f, 0.07f, 0.05f)), new Vector3(3.5f, -0.02f, 3.5f), new Vector3(8.8f, 0.1f, 8.8f)).layer = BoardLayer;

        Material light = Mat(LightSquare);
        Material dark = Mat(DarkSquare);
        for (int i = 0; i < 64; i++)
        {
            int x = i & 7, y = i >> 3;
            GameObject cell = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cell.name = $"Cell_{Sq.FromIndex(i)}";
            cell.transform.SetParent(transform, false);
            cell.transform.localPosition = new Vector3(x, 0f, y);
            cell.transform.localScale = new Vector3(0.98f, 0.1f, 0.98f);
            cell.layer = BoardLayer;
            var r = cell.GetComponent<Renderer>();
            r.sharedMaterial = (x + y) % 2 == 0 ? dark : light;
            cell.AddComponent<TableCell>().Index = i;
            m_Cells[i] = r;
        }

        m_PieceRoot = new GameObject("Pieces").transform;
        m_PieceRoot.SetParent(transform, false);

        // 위에서 비추는 스포트라이트 + 앞쪽 약한 채움광 (흑 말이 어두운 칸에 묻히지 않게)
        var spotGo = new GameObject("Spot");
        spotGo.transform.SetParent(transform, false);
        spotGo.transform.position = new Vector3(3.5f, 10f, 2.5f);
        spotGo.transform.LookAt(BoardCenter + new Vector3(0f, 0f, 1f));
        Spot = spotGo.AddComponent<Light>();
        Spot.type = LightType.Spot;
        Spot.range = 30f;
        Spot.spotAngle = 85f;
        Spot.color = new Color(1f, 0.9f, 0.76f);
        Spot.shadows = LightShadows.Hard;

        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(transform, false);
        fillGo.transform.rotation = Quaternion.Euler(40f, 10f, 0f);
        m_Fill = fillGo.AddComponent<Light>();
        m_Fill.type = LightType.Directional;
        m_Fill.color = new Color(0.75f, 0.75f, 0.85f);

        ApplyLighting();
        BuildOpponent();
    }

    private void ApplyLighting()
    {
        RenderSettings.ambientLight = new Color(m_Ambient, m_Ambient, m_Ambient * 1.4f);
        Spot.intensity = m_SpotIntensity;
        m_Fill.intensity = m_FillIntensity;
    }

    private void OnValidate()
    {
        if (Spot)
            ApplyLighting();
    }

    // 맞은편에 앉은 적 (실루엣). 전투마다 크기 · 색만 바꾼다.
    private void BuildOpponent()
    {
        var root = new GameObject("Opponent");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = OpponentPos;
        m_Opponent = root.transform;
        m_OpponentMat = Mat(new Color(0.14f, 0.13f, 0.15f));
        Material eye = Mat(new Color(1f, 0.85f, 0.4f));

        // 탁자 너머에 앉은 키 (탁자 윗면 y = 0)
        PieceModels.Part(root, PrimitiveType.Capsule, m_OpponentMat, new Vector3(0f, 0.6f, 0f), new Vector3(3f, 1.6f, 1.6f));
        PieceModels.Part(root, PrimitiveType.Sphere, m_OpponentMat, new Vector3(0f, 2.3f, 0f), new Vector3(1.4f, 1.5f, 1.3f));
        PieceModels.Part(root, PrimitiveType.Sphere, eye, new Vector3(-0.28f, 2.4f, -0.6f), new Vector3(0.18f, 0.1f, 0.1f));
        PieceModels.Part(root, PrimitiveType.Sphere, eye, new Vector3(0.28f, 2.4f, -0.6f), new Vector3(0.18f, 0.1f, 0.1f));

        // 뒤에서 비추는 붉은 테두리 조명 — 검은 배경에서 실루엣이 보이게
        var rimGo = new GameObject("OpponentRim");
        rimGo.transform.SetParent(root.transform, false);
        rimGo.transform.localPosition = new Vector3(0f, 3.5f, 2.5f);
        var rim = rimGo.AddComponent<Light>();
        rim.type = LightType.Point;
        rim.range = 7f;
        rim.intensity = 8f;
        rim.color = new Color(0.9f, 0.25f, 0.15f);

        // 보스(성주) 흉상: 실루엣과 같은 자리, 보스 전투에서만 보인다. 실루엣 크기 조절을 받지 않게 무대에 직접 붙인다.
        m_Castellan = Instantiate(Resources.Load<GameObject>("Art/Foes/foe_castellan"), transform, false);
        m_Castellan.transform.localPosition = OpponentPos;
        m_Castellan.transform.localRotation = Quaternion.Euler(0, 180, 0);
        m_Castellan.transform.localScale = Vector3.one * CastellanScale;
        m_Castellan.SetActive(false);
    }

    public static readonly Vector3 OpponentPos = new Vector3(3.5f, 0f, 9.8f);

    public void SetOpponent(BattleDef def)
    {
        bool boss = def == BattleDefs.Castellan;
        m_Opponent.localScale = boss ? new Vector3(1.25f, 1.25f, 1.25f) : Vector3.one;
        m_OpponentMat.SetColor(BaseColorId, boss ? new Color(0.12f, 0.06f, 0.05f) : new Color(0.05f, 0.05f, 0.06f));

        // 보스면 실루엣 도형을 숨기고 흉상을 보인다 (테두리 조명은 남긴다)
        foreach (Renderer r in m_Opponent.GetComponentsInChildren<Renderer>(true))
            r.enabled = !boss;
        m_Castellan.SetActive(boss);
    }

    // 상태와 다른 칸만 다시 만든다 (애니메이션이 끝난 뒤 정리용)
    public void SyncAll(GameState s)
    {
        for (int i = 0; i < 64; i++)
        {
            Piece want = s.Cells[i];
            Piece have = m_PieceInfo[i];
            bool same = m_Pieces[i] && !want.IsEmpty && want.Kind == have.Kind && want.Side == have.Side;
            if (!same)
            {
                if (m_Pieces[i])
                    Destroy(m_Pieces[i]);
                m_Pieces[i] = null;
                m_PieceInfo[i] = default;
                if (!want.IsEmpty)
                {
                    m_Pieces[i] = PieceModels.Build(want.Kind, want.Side, want.Side == Side.White ? m_White : m_Black, m_PieceRoot);
                    SetBoardLayer(m_Pieces[i]);
                    m_PieceInfo[i] = want;
                }
            }

            if (m_Pieces[i])
                m_Pieces[i].transform.localPosition = CellPos(i);

            ObjKind obj = s.Objs[i].Kind;
            if (m_ObjInfo[i] != obj || (obj != ObjKind.None && !m_Objects[i]))
            {
                if (m_Objects[i])
                    Destroy(m_Objects[i]);
                m_Objects[i] = obj == ObjKind.None ? null : BuildObject(obj, i);
                m_ObjInfo[i] = obj;
            }

            if (m_Objects[i])
                m_Objects[i].transform.localPosition = CellPos(i);
        }
    }

    // 새 판: 말 · 오브젝트 · 칸 색을 모두 비운다
    public void ClearBoard()
    {
        for (int i = 0; i < 64; i++)
        {
            if (m_Pieces[i])
                Destroy(m_Pieces[i]);
            m_Pieces[i] = null;
            m_PieceInfo[i] = default;

            if (m_Objects[i])
                Destroy(m_Objects[i]);
            m_Objects[i] = null;
            m_ObjInfo[i] = ObjKind.None;

            PaintCell(i, null, 0f);
        }
    }

    private GameObject BuildObject(ObjKind kind, int index)
    {
        var root = new GameObject(kind.ToString());
        root.transform.SetParent(m_PieceRoot, false);
        if (kind == ObjKind.Wall)
        {
            PieceModels.Part(root, PrimitiveType.Cube, m_Wall, new Vector3(0f, 0.35f, 0f), new Vector3(0.96f, 0.7f, 0.96f));
        }
        else
        {
            PieceModels.Part(root, PrimitiveType.Sphere, m_Bomb, new Vector3(0f, 0.3f, 0f), new Vector3(0.5f, 0.5f, 0.5f));
            PieceModels.Part(root, PrimitiveType.Cylinder, m_Wall, new Vector3(0f, 0.6f, 0f), new Vector3(0.08f, 0.08f, 0.08f));
        }

        SetBoardLayer(root);
        return root;
    }

    private static void SetBoardLayer(GameObject root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = BoardLayer;
    }

    public GameObject PieceAt(int index) => m_Pieces[index];

    public GameObject ObjectAt(int index) => m_Objects[index];

    // 애니메이션: 말 그림을 다른 칸으로 옮긴다 (기록만, 위치는 애니메이션이 움직임)
    public void MovePieceRecord(int from, int to)
    {
        m_Pieces[to] = m_Pieces[from];
        m_PieceInfo[to] = m_PieceInfo[from];
        m_Pieces[from] = null;
        m_PieceInfo[from] = default;
    }

    public void MoveObjectRecord(int from, int to)
    {
        m_Objects[to] = m_Objects[from];
        m_ObjInfo[to] = m_ObjInfo[from];
        m_Objects[from] = null;
        m_ObjInfo[from] = ObjKind.None;
    }

    // 잡히거나 터진 말: 기록에서 떼어 내고 그림은 돌려준다 (날려 보낸 뒤 호출자가 지움)
    public GameObject DetachPiece(int index)
    {
        GameObject go = m_Pieces[index];
        m_Pieces[index] = null;
        m_PieceInfo[index] = default;
        return go;
    }

    public GameObject DetachObject(int index)
    {
        GameObject go = m_Objects[index];
        m_Objects[index] = null;
        m_ObjInfo[index] = ObjKind.None;
        return go;
    }

    public void PaintCell(int index, Color? overlay, float amount)
    {
        int x = index & 7, y = index >> 3;
        Color c = (x + y) % 2 == 0 ? DarkSquare : LightSquare;
        if (overlay.HasValue)
            c = Color.Lerp(c, overlay.Value, amount);
        m_Block.SetColor(BaseColorId, c);
        m_Cells[index].SetPropertyBlock(m_Block);
    }

    private Material Mat(Color c)
    {
        var m = new Material(m_Template);
        m.SetColor(BaseColorId, c);
        m_Materials.Add(m);
        return m;
    }

    private void OnDestroy()
    {
        foreach (Material m in m_Materials)
            Destroy(m);
        m_Materials.Clear();
    }

    private GameObject Block(string name, Material mat, Vector3 pos, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }
}
