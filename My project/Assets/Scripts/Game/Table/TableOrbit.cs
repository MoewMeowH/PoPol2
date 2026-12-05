using UnityEngine;

// 카메라 틀(rig)을 판 가운데 기준으로 돌린다. 끄는 동안 각도를 더하고, 놓으면 기본 자세(TableLayout.Fit이 놓은 자리)로 돌아온다.
public class TableOrbit : MonoBehaviour
{
    private const float DegreesPerScreen = 180f; // 화면 높이만큼 끌면 이만큼 돈다
    private const float YawLimit = 60f;
    private const float PitchDown = -20f;
    private const float PitchUp = 25f;
    private const float MinPitch = 20f;
    private const float MaxPitch = 85f;
    private const float ReturnSpeed = 12f; // 지수 감쇠 속도 (약 0.3초에 거의 복귀)

    private Vector3 m_BasePos;
    private Quaternion m_BaseRot;
    private float m_BasePitch;
    private float m_Yaw;
    private float m_Pitch;
    private bool m_Held;

    // Fit이 틀을 놓은 직후에 부른다
    public void SetBase()
    {
        m_BasePos = transform.position;
        m_BaseRot = transform.rotation;
        m_BasePitch = m_BaseRot.eulerAngles.x;
    }

    public void Drag(Vector2 screenDelta)
    {
        m_Held = true;
        float k = DegreesPerScreen / Mathf.Max(1, Screen.height);
        m_Yaw = Mathf.Clamp(m_Yaw + screenDelta.x * k, -YawLimit, YawLimit);
        float lo = Mathf.Max(PitchDown, MinPitch - m_BasePitch);
        float hi = Mathf.Min(PitchUp, MaxPitch - m_BasePitch);
        m_Pitch = Mathf.Clamp(m_Pitch - screenDelta.y * k, lo, hi);
    }

    public void Release() => m_Held = false;

    private void LateUpdate()
    {
        if (!m_Held)
        {
            float decay = Mathf.Exp(-ReturnSpeed * Time.deltaTime);
            m_Yaw *= decay;
            m_Pitch *= decay;
        }

        // 위아래: 기본 자세의 오른쪽 축, 좌우: 세계 위축 — 둘 다 판 가운데 기준
        Quaternion pitch = Quaternion.AngleAxis(m_Pitch, m_BaseRot * Vector3.right);
        Quaternion rot = Quaternion.AngleAxis(m_Yaw, Vector3.up) * pitch;
        Vector3 pivot = TableStage.BoardCenter;
        transform.SetPositionAndRotation(pivot + rot * (m_BasePos - pivot), rot * m_BaseRot);
    }
}
