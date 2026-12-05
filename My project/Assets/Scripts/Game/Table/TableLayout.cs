using UnityEngine;

// 화면 비율에 따라 카메라 틀(rig)을 놓는다. 판 네 귀퉁이(말 높이 포함)가 화면의 안전 영역 안에 들어오는 가장 가까운 거리를 찾는다.
// 카메라는 틀의 자식이고, 흔들림은 카메라의 로컬 위치만 쓴다 (배치와 흔들림이 서로 덮어쓰지 않게).
public static class TableLayout
{
    private const float Fov = 38f;

    public static bool IsPortrait(int width, int height) => height > width;

    public static void Fit(Camera cam, Transform rig, bool portrait, float aspect)
    {
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        cam.fieldOfView = Fov;
        cam.aspect = aspect;
        rig.rotation = Quaternion.Euler(portrait ? 60f : 45f, 0f, 0f);

        // 세로: 위 · 아래 띠는 HUD, 가로: 양옆은 HUD
        Rect safe = portrait ? new Rect(0.03f, 0.2f, 0.94f, 0.58f) : new Rect(0.2f, 0.05f, 0.6f, 0.86f);
        Vector3 forward = rig.forward;

        float lo = 3f, hi = 60f;
        for (int i = 0; i < 32; i++)
        {
            float mid = (lo + hi) * 0.5f;
            rig.position = TableStage.BoardCenter - forward * mid;
            if (Fits(cam, safe))
                hi = mid;
            else
                lo = mid;
        }

        rig.position = TableStage.BoardCenter - forward * hi;

        // 판 가운데를 안전 영역 가운데로 옮긴다 (틀의 위 방향으로 평행 이동)
        Vector3 vp = cam.WorldToViewportPoint(TableStage.BoardCenter);
        float wantY = safe.center.y;
        float worldPerViewport = 2f * hi * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
        rig.position -= rig.up * ((wantY - vp.y) * worldPerViewport);
    }

    private static bool Fits(Camera cam, Rect safe)
    {
        for (int i = 0; i < 8; i++)
        {
            float x = (i & 1) == 0 ? -0.5f : 7.5f;
            float z = (i & 2) == 0 ? -0.5f : 7.5f;
            float y = (i & 4) == 0 ? 0f : 0.9f;
            if (!Inside(cam, safe, new Vector3(x, y, z)))
                return false;
        }

        // 맞은편 적의 머리까지 보이게 (화면 위 가장자리 조금 아래까지 허용)
        Rect upper = new Rect(safe.x, safe.y, safe.width, 0.95f - safe.y);
        return Inside(cam, upper, OpponentHead);
    }

    private static readonly Vector3 OpponentHead = TableStage.OpponentPos + new Vector3(0f, 3f, 0f);

    private static bool Inside(Camera cam, Rect r, Vector3 world)
    {
        Vector3 vp = cam.WorldToViewportPoint(world);
        return vp.z > 0f && r.Contains(new Vector2(vp.x, vp.y));
    }
}
