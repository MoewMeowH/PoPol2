using System.Collections;
using UnityEngine;

// 짧은 연출 코루틴 모음 (말 이동 · 날아감 · 흔들림 · 섬광)
public static class TableAnimator
{
    public static IEnumerator Move(Transform t, Vector3 from, Vector3 to, float duration, float arc)
    {
        for (float e = 0f; e < duration; e += Time.deltaTime)
        {
            if (!t)
                yield break;
            float k = Mathf.SmoothStep(0f, 1f, e / duration);
            t.localPosition = Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc);
            yield return null;
        }

        if (t)
            t.localPosition = to;
    }

    // 잡힌 말: 위로 튀며 돌다가 사라진다
    public static IEnumerator FlyAway(GameObject go, Vector3 push, float duration)
    {
        if (!go)
            yield break;
        Transform t = go.transform;
        Vector3 start = t.localPosition;
        Vector3 spin = new Vector3(Random.Range(-720f, 720f), Random.Range(-360f, 360f), Random.Range(-720f, 720f));
        for (float e = 0f; e < duration; e += Time.deltaTime)
        {
            if (!t)
                yield break;
            float k = e / duration;
            t.localPosition = start + push * k + Vector3.up * (4f * k - 3f * k * k);
            t.localRotation = Quaternion.Euler(spin * k);
            t.localScale = Vector3.one * (1f - k * 0.6f);
            yield return null;
        }

        Object.Destroy(go);
    }

    public static IEnumerator Shake(Transform cam, float duration, float magnitude)
    {
        Vector3 basePos = cam.localPosition;
        for (float e = 0f; e < duration; e += Time.deltaTime)
        {
            float k = 1f - e / duration;
            cam.localPosition = basePos + Random.insideUnitSphere * (magnitude * k);
            yield return null;
        }

        cam.localPosition = basePos;
    }

    public static IEnumerator Flash(Light light, float peak, float duration)
    {
        float baseIntensity = light.intensity;
        for (float e = 0f; e < duration; e += Time.deltaTime)
        {
            light.intensity = Mathf.Lerp(peak, baseIntensity, e / duration);
            yield return null;
        }

        light.intensity = baseIntensity;
    }
}
