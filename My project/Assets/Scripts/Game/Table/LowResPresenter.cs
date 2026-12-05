using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 뒤 카메라(장면 전체)를 저해상도 렌더 텍스처로, 앞 카메라(판 · 말)를 화면 크기 렌더 텍스처로 그리고,
// 프레임 끝에 뒤 그림을 디더링 셰이더로 확대하면서 앞 그림을 덮어 화면 크기 텍스처에 담아 RawImage로 보여 준다.
// 화면 크기가 바뀌면 다시 만든다. 화면 좌표 → 판 레이도 여기서 만든다.
public class LowResPresenter : MonoBehaviour
{
    private static readonly int LevelsId = Shader.PropertyToID("_Levels");
    private static readonly int DitherStrengthId = Shader.PropertyToID("_DitherStrength");
    private static readonly int FrontTexId = Shader.PropertyToID("_FrontTex");

    // 플레이 중 인스펙터(TableScreen 오브젝트)에서 바꿔 보며 고른다
    [SerializeField, Range(120, 540), Tooltip("저해상도 화면의 짧은 변 픽셀 수")]
    private int m_ShortSide = 216;
    [SerializeField, Range(0f, 1f)]
    private float m_DitherStrength = 0.4f;
    [SerializeField, Range(2f, 32f), Tooltip("밝기 단계 수")]
    private float m_Levels = 16f;

    private int m_BuiltShortSide;
    private Camera m_Cam;
    private Camera m_FrontCam;
    private RawImage m_Image;
    private Material m_Mat;
    private RenderTexture m_Low;
    private RenderTexture m_Front;
    private RenderTexture m_Out;
    private int m_Width;
    private int m_Height;

    public event Action Resized;

    public Camera Cam => m_Cam;

    public void Init(Camera cam, Camera frontCam, RawImage image)
    {
        m_Cam = cam;
        m_FrontCam = frontCam;
        m_Image = image;
        m_Mat = new Material(Resources.Load<Shader>("Shaders/LowResDither"));
        Rebuild();
        StartCoroutine(BlitLoop());
    }

    private void Update()
    {
        if (Screen.width != m_Width || Screen.height != m_Height || m_ShortSide != m_BuiltShortSide)
            Rebuild();
    }

    // 시야각은 TableLayout.Fit이 뒤 카메라에만 넣는다
    private void LateUpdate()
    {
        m_FrontCam.fieldOfView = m_Cam.fieldOfView;
    }

    private void Rebuild()
    {
        Release();
        m_Width = Mathf.Max(1, Screen.width);
        m_Height = Mathf.Max(1, Screen.height);
        m_BuiltShortSide = m_ShortSide;
        float aspect = (float)m_Width / m_Height;
        int lw = aspect >= 1f ? Mathf.RoundToInt(m_ShortSide * aspect) : m_ShortSide;
        int lh = aspect >= 1f ? m_ShortSide : Mathf.RoundToInt(m_ShortSide / aspect);

        m_Low = new RenderTexture(lw, lh, 24) { filterMode = FilterMode.Point, name = "TableLow" };
        m_Front = new RenderTexture(m_Width, m_Height, 24) { filterMode = FilterMode.Point, name = "TableFront" };
        m_Out = new RenderTexture(m_Width, m_Height, 0) { filterMode = FilterMode.Point, name = "TableOut" };
        m_Cam.targetTexture = m_Low;
        m_FrontCam.targetTexture = m_Front;
        m_Image.texture = m_Out;
        Resized?.Invoke();
    }

    // 카메라 렌더가 끝난 뒤 확대한다 (한 프레임 늦게 보임)
    private IEnumerator BlitLoop()
    {
        var wait = new WaitForEndOfFrame();
        while (true)
        {
            yield return wait;
            if (m_Low && m_Front && m_Out)
            {
                m_Mat.SetFloat(LevelsId, m_Levels);
                m_Mat.SetFloat(DitherStrengthId, m_DitherStrength);
                m_Mat.SetTexture(FrontTexId, m_Front);
                Graphics.Blit(m_Low, m_Out, m_Mat);
            }
        }
    }

    // 화면 좌표 → 카메라 레이 (판은 화면 해상도로 그리므로 누른 위치 그대로)
    public Ray ScreenRay(Vector2 screen)
    {
        float vx = Mathf.Clamp01(screen.x / m_Width);
        float vy = Mathf.Clamp01(screen.y / m_Height);
        return m_Cam.ViewportPointToRay(new Vector3(vx, vy, 0f));
    }

    // 월드 위치 → 화면 좌표 (HUD 라벨용)
    public Vector2 WorldToScreen(Vector3 world)
    {
        Vector3 vp = m_Cam.WorldToViewportPoint(world);
        return new Vector2(vp.x * m_Width, vp.y * m_Height);
    }

    private void Release()
    {
        if (m_Cam)
            m_Cam.targetTexture = null;
        if (m_FrontCam)
            m_FrontCam.targetTexture = null;
        if (m_Low)
        {
            m_Low.Release();
            Destroy(m_Low);
        }

        if (m_Front)
        {
            m_Front.Release();
            Destroy(m_Front);
        }

        if (m_Out)
        {
            m_Out.Release();
            Destroy(m_Out);
        }

        m_Low = null;
        m_Front = null;
        m_Out = null;
    }

    private void OnDestroy()
    {
        Release();
        if (m_Mat)
            Destroy(m_Mat);
    }
}
