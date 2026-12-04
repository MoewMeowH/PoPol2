using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 카메라를 저해상도 렌더 텍스처로 그리고, 프레임 끝에 디더링 셰이더로 화면 크기 텍스처에 확대해 RawImage로 보여 준다.
// 화면 크기가 바뀌면 다시 만든다. 화면 좌표 → 판 레이도 여기서 만든다.
public class LowResPresenter : MonoBehaviour
{
    // 저해상도 화면의 짧은 변 픽셀 수
    private const int ShortSide = 216;

    private Camera m_Cam;
    private RawImage m_Image;
    private Material m_Mat;
    private RenderTexture m_Low;
    private RenderTexture m_Out;
    private int m_Width;
    private int m_Height;

    public event Action Resized;

    public Camera Cam => m_Cam;

    public void Init(Camera cam, RawImage image)
    {
        m_Cam = cam;
        m_Image = image;
        m_Mat = new Material(Resources.Load<Shader>("Shaders/LowResDither"));
        Rebuild();
        StartCoroutine(BlitLoop());
    }

    private void Update()
    {
        if (Screen.width != m_Width || Screen.height != m_Height)
            Rebuild();
    }

    private void Rebuild()
    {
        Release();
        m_Width = Mathf.Max(1, Screen.width);
        m_Height = Mathf.Max(1, Screen.height);
        float aspect = (float)m_Width / m_Height;
        int lw = aspect >= 1f ? Mathf.RoundToInt(ShortSide * aspect) : ShortSide;
        int lh = aspect >= 1f ? ShortSide : Mathf.RoundToInt(ShortSide / aspect);

        m_Low = new RenderTexture(lw, lh, 24) { filterMode = FilterMode.Point, name = "TableLow" };
        m_Out = new RenderTexture(m_Width, m_Height, 0) { filterMode = FilterMode.Point, name = "TableOut" };
        m_Cam.targetTexture = m_Low;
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
            if (m_Low && m_Out)
                Graphics.Blit(m_Low, m_Out, m_Mat);
        }
    }

    // 화면 좌표 → 저해상도 픽셀 중심 → 카메라 레이
    public Ray ScreenRay(Vector2 screen)
    {
        float vx = Mathf.Clamp01(screen.x / m_Width);
        float vy = Mathf.Clamp01(screen.y / m_Height);
        vx = (Mathf.Floor(vx * m_Low.width) + 0.5f) / m_Low.width;
        vy = (Mathf.Floor(vy * m_Low.height) + 0.5f) / m_Low.height;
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
        if (m_Low)
        {
            m_Low.Release();
            Destroy(m_Low);
        }

        if (m_Out)
        {
            m_Out.Release();
            Destroy(m_Out);
        }

        m_Low = null;
        m_Out = null;
    }

    private void OnDestroy()
    {
        Release();
        if (m_Mat)
            Destroy(m_Mat);
    }
}
