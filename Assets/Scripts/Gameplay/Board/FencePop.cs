using UnityEngine;

namespace RaoCuu.Gameplay
{
    /// <summary>Thanh rào phình to rồi nảy về kích thước gốc khi vừa được đặt.</summary>
    public sealed class FencePop : MonoBehaviour
    {
        const float Duration = 0.25f;
        Vector3 baseScale;
        float timer;

        void Awake() => baseScale = transform.localScale;

        public void Play()
        {
            timer = 0f;
            enabled = true;
        }

        void Update()
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / Duration);
            float bounce = 1f + Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * 0.45f;
            transform.localScale = new Vector3(baseScale.x * bounce, baseScale.y * bounce, baseScale.z);
            if (t >= 1f) enabled = false;
        }
    }
}
