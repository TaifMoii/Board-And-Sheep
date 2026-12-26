using UnityEngine;

namespace RaoCuu.Gameplay
{
    /// <summary>Một hạt bụi bay ra, nhỏ dần, mờ dần rồi tự hủy.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class DustPuff : MonoBehaviour
    {
        const float Duration = 0.4f;
        SpriteRenderer sprite;
        Vector3 velocity;
        float startSize, startAlpha, timer;

        public void Init(float cellSize)
        {
            sprite = GetComponent<SpriteRenderer>();
            startAlpha = sprite.color.a;
            startSize = Random.Range(0.08f, 0.18f) * cellSize;
            velocity = (Vector3)(Random.insideUnitCircle * (1.2f * cellSize));
            transform.localScale = Vector3.one * startSize;
        }

        void Update()
        {
            timer += Time.deltaTime;
            float left = 1f - Mathf.Clamp01(timer / Duration);
            transform.localPosition += velocity * (left * Time.deltaTime);
            transform.localScale = Vector3.one * (startSize * left);
            var c = sprite.color;
            c.a = startAlpha * left;
            sprite.color = c;
            if (left <= 0f) Destroy(gameObject);
        }
    }
}
