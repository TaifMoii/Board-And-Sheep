using System;
using System.Collections.Generic;
using UnityEngine;

namespace RaoCuu.Gameplay
{
    /// <summary>
    /// Phát âm thanh khi đặt rào, gỡ rào, thắng màn và khi chạm giới hạn rào.
    /// Để trống các ô AudioClip thì dùng âm "cộc" tạo bằng code, nên có tiếng ngay mà chưa cần file âm thanh.
    /// Muốn dùng âm riêng thì kéo AudioClip vào ô tương ứng. Tôn trọng cài đặt Âm thanh Bật/Tắt đã lưu.
    /// Cảnh cần có đúng một AudioListener (Main Camera mặc định đã có).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameAudio : MonoBehaviour
    {
        [SerializeField] GameController game;

        [Header("Âm thanh (để trống sẽ dùng âm tạo bằng code)")]
        [SerializeField] AudioClip placeClip;
        [SerializeField] AudioClip removeClip;
        [SerializeField] AudioClip winClip;
        [SerializeField] AudioClip limitClip;

        [Header("Cài đặt")]
        [SerializeField, Range(0f, 1f)] float volume = 0.8f;
        [Tooltip("Mỗi lần phát lệch cao độ ngẫu nhiên một chút để khỏi nhàm khi đặt nhiều rào liên tiếp.")]
        [SerializeField, Range(0f, 0.3f)] float pitchVariation = 0.08f;
        [Tooltip("Khoảng cách tối thiểu (giây) giữa hai tiếng, tránh dồn tiếng khi kéo ngón tay nhanh.")]
        [SerializeField, Range(0f, 0.2f)] float minInterval = 0.03f;

        const int PoolSize = 6;

        readonly List<AudioClip> generatedClips = new List<AudioClip>();
        AudioSource[] pool;
        AudioSource music;
        [SerializeField, Range(0f, 1f)] float musicVolume = 0.35f;
        int nextSource;
        float lastPlayTime = -10f;
        int lastFenceCount;

        /// <summary>true nếu người chơi đang bật âm thanh (cài đặt được lưu cùng tiến độ).</summary>
        public bool SoundOn => game == null || game.Save == null || game.Save.Data.soundOn;

        /// <summary>GameUI dùng để chỉ định GameController khi tự thêm component này lúc chạy.</summary>
        public void Bind(GameController controller)
        {
            game = controller;
        }

        void Awake()
        {
            var root = new GameObject("Audio Sources");
            root.transform.SetParent(transform, false);

            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var source = root.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f; // âm 2D
                pool[i] = source;
            }

            // Nhạc nền nằm trong Assets/Resources nên chạy được cả trên WebGL
            music = root.AddComponent<AudioSource>();
            music.clip = Resources.Load<AudioClip>("bgm_meadow");
            music.loop = true;
            music.playOnAwake = false;
            music.spatialBlend = 0f;
            music.volume = musicVolume;
            music.Play();

            if (placeClip == null) placeClip = Track(ProceduralSfx.Place());
            if (removeClip == null) removeClip = Track(ProceduralSfx.Remove());
            if (winClip == null) winClip = Track(ProceduralSfx.Win());
            if (limitClip == null) limitClip = Track(ProceduralSfx.Limit());
        }

        void Start()
        {
            if (game == null) game = GetComponent<GameController>();
            if (game == null)
            {
                Debug.LogError("GameAudio cần một GameController (đặt cùng object hoặc kéo vào ô Game).", this);
                enabled = false;
                return;
            }

            game.LevelStarted += OnLevelStarted;
            game.FenceCountChanged += OnFenceCountChanged;
            game.Solved += OnSolved;
            game.FenceLimitHit += OnFenceLimitHit;
        }

        void OnDestroy()
        {
            if (game != null)
            {
                game.LevelStarted -= OnLevelStarted;
                game.FenceCountChanged -= OnFenceCountChanged;
                game.Solved -= OnSolved;
                game.FenceLimitHit -= OnFenceLimitHit;
            }

            foreach (var clip in generatedClips)
                if (clip != null) Destroy(clip);
            generatedClips.Clear();
        }

        // Nút Âm thanh Bật/Tắt áp dụng cho cả nhạc nền
        void Update()
        {
            if (music != null) music.mute = !SoundOn;
        }

        // ---------- Sự kiện game ----------

        void OnLevelStarted(Data.LevelData level)
        {
            // Đặt lại bộ đếm để việc nạp/restart level không bị tính là "gỡ rào".
            lastFenceCount = 0;
        }

        void OnFenceCountChanged(int used, int max)
        {
            // Số rào tăng là đặt (kể cả redo và gợi ý), giảm là gỡ (kể cả undo).
            if (used > lastFenceCount) Play(placeClip, 1f);
            else if (used < lastFenceCount) Play(removeClip, 1f);

            lastFenceCount = used;
        }

        void OnSolved()
        {
            Play(winClip, 1f, throttle: false);
        }

        void OnFenceLimitHit()
        {
            Play(limitClip, 1f, throttle: false);
        }

        // ---------- Phát âm ----------

        /// <summary>Phát thử tiếng đặt rào (dùng khi vừa bật lại âm thanh trong menu).</summary>
        public void PlayPlace()
        {
            Play(placeClip, 1f, throttle: false);
        }

        void Play(AudioClip clip, float basePitch, bool throttle = true)
        {
            if (clip == null || pool == null || !SoundOn) return;

            float now = Time.unscaledTime;
            if (throttle && now - lastPlayTime < minInterval) return;
            lastPlayTime = now;

            // Mỗi tiếng dùng một AudioSource riêng (xoay vòng) để đổi cao độ không làm méo tiếng đang phát.
            var source = pool[nextSource];
            nextSource = (nextSource + 1) % pool.Length;

            source.clip = clip;
            source.volume = volume;
            source.pitch = basePitch * (1f + UnityEngine.Random.Range(-pitchVariation, pitchVariation));
            source.Play();
        }

        AudioClip Track(AudioClip clip)
        {
            generatedClips.Add(clip);
            return clip;
        }
    }

    /// <summary>Âm thanh đơn giản tạo bằng code: tiếng cộc gỗ, tiếng gỡ nhẹ, tiếng thắng, tiếng báo hết rào.</summary>
    static class ProceduralSfx
    {
        const int SampleRate = 44100;

        static AudioClip Build(string clipName, float seconds, float loudness, Func<float, float> sample)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];

            float peak = 0.0001f;
            for (int i = 0; i < count; i++)
            {
                data[i] = sample(i / (float)SampleRate);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            // Chuẩn hoá về mức to nhỏ mong muốn, rồi giảm dần 5ms cuối để không bị tiếng "tách".
            float gain = loudness / peak;
            int fade = Mathf.Min(count, SampleRate / 200);
            for (int i = 0; i < count; i++)
            {
                float g = gain;
                int fromEnd = count - 1 - i;
                if (fromEnd < fade) g *= fromEnd / (float)fade;
                data[i] *= g;
            }

            var clip = AudioClip.Create(clipName, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Tiếng cộc khi đóng cọc hàng rào: một cú click ngắn cộng thân gỗ trầm tắt nhanh.</summary>
        public static AudioClip Place()
        {
            var rng = new System.Random(1);
            return Build("fence_place", 0.14f, 0.9f, t =>
            {
                float click = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 350f);
                float body = Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-t * 28f);
                float overtone = Mathf.Sin(2f * Mathf.PI * 610f * t) * Mathf.Exp(-t * 60f) * 0.4f;
                return click * 0.7f + body + overtone;
            });
        }

        /// <summary>Tiếng gỡ rào: cao hơn, nhẹ hơn và ngắn hơn tiếng đặt.</summary>
        public static AudioClip Remove()
        {
            var rng = new System.Random(2);
            return Build("fence_remove", 0.09f, 0.55f, t =>
            {
                float click = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 500f) * 0.5f;
                float body = Mathf.Sin(2f * Mathf.PI * 420f * t) * Mathf.Exp(-t * 45f);
                return click + body;
            });
        }

        /// <summary>Bốn nốt đi lên (Đô, Mi, Sol, Đô cao) khi qua màn.</summary>
        public static AudioClip Win()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            const float noteLength = 0.11f;

            return Build("level_win", noteLength * 4f + 0.35f, 0.7f, t =>
            {
                int index = Mathf.Min((int)(t / noteLength), notes.Length - 1);
                float local = t - index * noteLength;
                float f = notes[index];
                float attack = Mathf.Min(1f, local * 300f);
                float envelope = Mathf.Exp(-local * 12f) * attack;
                float tone = Mathf.Sin(2f * Mathf.PI * f * local) + 0.3f * Mathf.Sin(2f * Mathf.PI * f * 2f * local);
                return tone * envelope;
            });
        }

        /// <summary>Tiếng trầm ngắn báo đã hết số rào cho phép.</summary>
        public static AudioClip Limit()
        {
            return Build("fence_limit", 0.2f, 0.6f, t =>
            {
                float square = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 120f * t));
                float sub = Mathf.Sin(2f * Mathf.PI * 60f * t);
                return (square * 0.5f + sub) * Mathf.Exp(-t * 9f);
            });
        }
    }
}
