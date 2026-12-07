using UnityEngine;

/// <summary>
/// 屏幕震动：叠加在相机位置上，镜头会自己回到原位。
/// 由 Fx.Shake() 自动挂到主相机上，不需要手动添加。
/// </summary>
[DisallowMultipleComponent]
public class CameraShake : MonoBehaviour
{
    float amplitude;
    float duration;
    float elapsed;
    Vector3 basePosition;
    bool active;

    public void Play(float amp, float dur)
    {
        if (!active)
        {
            basePosition = transform.position;
            active = true;
            elapsed = 0f;
            amplitude = amp;
            duration = Mathf.Max(0.01f, dur);
            return;
        }

        amplitude = Mathf.Max(amplitude, amp);
        duration = Mathf.Max(duration, dur);
    }

    void LateUpdate()
    {
        if (!active) return;

        elapsed += Time.deltaTime;
        float k = 1f - Mathf.Clamp01(elapsed / duration);

        if (k <= 0f)
        {
            transform.position = basePosition;
            active = false;
            return;
        }

        Vector2 offset = Random.insideUnitCircle * (amplitude * k);
        transform.position = basePosition + new Vector3(offset.x, offset.y * 0.7f, 0f);
    }

    void OnDisable()
    {
        if (!active) return;

        transform.position = basePosition;
        active = false;
    }
}
