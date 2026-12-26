using UnityEngine;

namespace RaoCuu.Gameplay
{
    /// <summary>
    /// Hành vi của một con cừu trong ô của nó: gặm cỏ, đi lại, ngủ và nhảy mừng.
    /// Chỉ là hình ảnh, không ảnh hưởng tới luật chơi.
    /// </summary>
    public sealed class SheepIdle : MonoBehaviour
    {
        enum State { Graze, Walk, Sleep, Cheer }

        State state;
        Vector3 home, baseScale, from, to, position;
        float cellSize = 1f;
        float timer, duration, phase, facing = 1f;

        /// <summary>Gọi sau khi đã đặt vị trí và tỉ lệ của cừu.</summary>
        public void Init(float size)
        {
            cellSize = size;
            home = position = transform.localPosition;
            baseScale = transform.localScale;
            phase = Random.value * 10f;
            facing = Random.value < 0.5f ? -1f : 1f;
            Enter(State.Graze);
        }

        public void Cheer() => Enter(State.Cheer);

        /// <summary>Đi sang ô mới.</summary>
        public void MoveTo(Vector3 newHome)
        {
            home = newHome;
            state = State.Walk;
            timer = 0f;
            duration = 0.4f;
            from = position;
            to = newHome;
            if (Mathf.Abs(to.x - from.x) > 0.01f * cellSize) facing = Mathf.Sign(to.x - from.x);
        }

        void Enter(State next)
        {
            state = next;
            timer = 0f;
            switch (next)
            {
                case State.Graze: duration = Random.Range(1.5f, 4f); break;
                case State.Sleep: duration = Random.Range(3f, 6f); break;
                case State.Cheer: duration = 1.2f; break;
                case State.Walk:
                    duration = 1.2f;
                    from = position;
                    // Đi rất gần tâm ô để không đè lên hàng rào
                    to = home + new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(-0.08f, 0.08f), 0f) * cellSize;
                    if (Mathf.Abs(to.x - from.x) > 0.01f * cellSize) facing = Mathf.Sign(to.x - from.x);
                    break;
            }
        }

        void Update()
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float lift = 0f;
            float squash = 0f;

            switch (state)
            {
                case State.Graze:
                    squash = Mathf.Max(0f, Mathf.Sin((Time.time + phase) * 4f)) * 0.06f;
                    break;
                case State.Walk:
                    position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                    lift = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f)) * 0.04f;
                    break;
                case State.Sleep:
                    squash = 0.1f + Mathf.Sin((Time.time + phase) * 2f) * 0.03f;
                    break;
                case State.Cheer:
                    lift = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * 0.18f;
                    break;
            }

            transform.localPosition = position + Vector3.up * (lift * cellSize);
            transform.localScale = new Vector3(
                baseScale.x * facing * (1f + squash * 0.5f),
                baseScale.y * (1f - squash),
                baseScale.z);

            if (timer < duration) return;

            if (state == State.Graze) Enter(Random.value < 0.75f ? State.Walk : State.Sleep);
            else Enter(State.Graze);
        }
    }
}
