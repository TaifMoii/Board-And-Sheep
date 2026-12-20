using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(Button))]
public class JuicyButtonEffect : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("Hiệu ứng Scale")]
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float pressedScale = 0.90f;
    [SerializeField] private float animSpeed = 16f;

    [Header("Hiệu ứng nảy nhẹ khi bấm (Pop)")]
    [SerializeField] private bool popOnClick = true;
    [SerializeField] private float popScale = 1.14f;
    [SerializeField] private float popDuration = 0.12f;

    [Header("Chuyển động lơ lửng nhẹ (Float)")]
    [SerializeField] private bool enableFloat = true;
    [SerializeField] private float floatAmplitude = 6f;
    [SerializeField] private float floatFrequency = 2.2f;

    [Header("Rung lắc khi chọn sai (Shake)")]
    [SerializeField] private float shakeDuration = 0.35f;
    [SerializeField] private float shakeStrength = 12f;
    [SerializeField] private Color wrongTintColor = new Color(0.95f, 0.25f, 0.25f, 1f);

    [Header("Sáng / Nhấp nháy khi chọn đúng (Celebrate)")]
    [SerializeField] private float correctBlinkDuration = 0.65f;
    [SerializeField] private int blinkCount = 3;
    [SerializeField] private float correctHighlightScale = 1.18f;
    [SerializeField] private Color correctBrightColor = new Color(1f, 0.96f, 0.55f, 1f);

    [Header("Random màu sắc")]
    [SerializeField] private bool randomizeOnEnable = false;
    [SerializeField] private bool randomizeOnClick = false;
    [SerializeField] private bool colorizeTextToo = false;
    [SerializeField] private Color[] colorPalette = new Color[]
    {
        new Color(1.00f, 0.42f, 0.42f), // Đỏ san hô
        new Color(1.00f, 0.72f, 0.22f), // Vàng cam
        new Color(0.25f, 0.78f, 0.48f), // Xanh lá tươi
        new Color(0.28f, 0.65f, 1.00f), // Xanh da trời
        new Color(0.68f, 0.45f, 0.98f), // Tím pastel
        new Color(1.00f, 0.48f, 0.76f)  // Hồng kẹo ngọt
    };

    [Header("Âm thanh (Tùy chọn)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private AudioClip correctSound;
    [SerializeField] private AudioClip wrongSound;

    private Button button;
    private RectTransform rectTransform;
    private Image targetImage;
    private TMP_Text targetText;

    private Vector3 initialScale;
    private Vector3 targetScale;
    private Vector2 baseAnchoredPos;
    private Color baseImageColor;
    private Color baseTextColor;

    private bool isHovered;
    private bool isPressed;
    private int lastColorIndex = -1;
    private float floatPhaseOffset;

    private Coroutine popRoutine;
    private Coroutine feedbackRoutine;

    private void Awake()
    {
        button = GetComponent<Button>();
        rectTransform = GetComponent<RectTransform>();
        targetImage = GetComponent<Image>();
        targetText = GetComponentInChildren<TMP_Text>();

        initialScale = transform.localScale;
        targetScale = initialScale;
        if (rectTransform != null)
        {
            baseAnchoredPos = rectTransform.anchoredPosition;
        }
        if (targetImage != null)
        {
            baseImageColor = targetImage.color;
        }
        if (targetText != null)
        {
            baseTextColor = targetText.color;
        }

        floatPhaseOffset = Random.Range(0f, Mathf.PI * 2f);
        button.onClick.AddListener(OnButtonClicked);
    }

    private void OnEnable()
    {
        isHovered = false;
        isPressed = false;
        transform.localScale = initialScale;
        targetScale = initialScale;

        if (rectTransform != null)
        {
            rectTransform.anchoredPosition = baseAnchoredPos;
        }

        if (randomizeOnEnable)
        {
            ApplyRandomColor();
        }
        else if (targetImage != null)
        {
            targetImage.color = baseImageColor;
        }
    }

    private void Update()
    {
        if (enableFloat && rectTransform != null && feedbackRoutine == null)
        {
            float yOffset = Mathf.Sin((Time.unscaledTime * floatFrequency) + floatPhaseOffset) * floatAmplitude;
            rectTransform.anchoredPosition = baseAnchoredPos + new Vector2(0f, yOffset);
        }

        if (popRoutine == null && feedbackRoutine == null)
        {
            transform.localScale = Vector3.Lerp(
                transform.localScale,
                targetScale,
                Time.unscaledDeltaTime * animSpeed
            );
        }
    }

    /// <summary>Chia màu khác nhau cho từng nút trong danh sách (tránh trùng màu).</summary>
    public static void RandomizeDistinctColors(IList<JuicyButtonEffect> buttons)
    {
        if (buttons == null || buttons.Count == 0) return;

        Color[] palette = null;
        foreach (var btn in buttons)
        {
            if (btn != null && btn.colorPalette != null && btn.colorPalette.Length > 0)
            {
                palette = btn.colorPalette;
                break;
            }
        }

        if (palette == null || palette.Length == 0)
        {
            foreach (var btn in buttons)
            {
                if (btn != null) btn.ApplyRandomColor();
            }
            return;
        }

        List<int> indices = new List<int>();
        for (int i = 0; i < palette.Length; i++)
        {
            indices.Add(i);
        }

        for (int i = 0; i < indices.Count; i++)
        {
            int randIdx = Random.Range(i, indices.Count);
            (indices[i], indices[randIdx]) = (indices[randIdx], indices[i]);
        }

        for (int i = 0; i < buttons.Count; i++)
        {
            var btn = buttons[i];
            if (btn == null) continue;

            int paletteIdx = indices[i % indices.Count];
            Color chosen = palette[paletteIdx];
            btn.lastColorIndex = paletteIdx;

            if (btn.targetImage != null)
            {
                float alpha = btn.targetImage.color.a;
                btn.targetImage.color = new Color(chosen.r, chosen.g, chosen.b, alpha);
                btn.baseImageColor = btn.targetImage.color;
            }

            if (btn.colorizeTextToo && btn.targetText != null)
            {
                btn.targetText.color = Color.Lerp(chosen, Color.white, 0.75f);
                btn.baseTextColor = btn.targetText.color;
            }
        }
    }

    public void PlayCorrectEffect()
    {
        if (audioSource != null && correctSound != null)
        {
            audioSource.PlayOneShot(correctSound);
        }

        StartFeedbackRoutine(CorrectBlinkRoutine());
    }

    public void PlayWrongEffect()
    {
        if (audioSource != null && wrongSound != null)
        {
            audioSource.PlayOneShot(wrongSound);
        }

        StartFeedbackRoutine(WrongShakeRoutine());
    }

    private void StartFeedbackRoutine(IEnumerator routine)
    {
        if (feedbackRoutine != null)
        {
            StopCoroutine(feedbackRoutine);
        }
        feedbackRoutine = StartCoroutine(routine);
    }

    private IEnumerator CorrectBlinkRoutine()
    {
        Color originalColor = targetImage != null ? targetImage.color : baseImageColor;
        Vector3 originalScale = initialScale;
        Vector3 peakScale = initialScale * correctHighlightScale;

        float totalDuration = Mathf.Max(0.15f, correctBlinkDuration);
        int pulses = Mathf.Max(1, blinkCount);
        float pulseDuration = totalDuration / pulses;

        for (int i = 0; i < pulses; i++)
        {
            float half = pulseDuration * 0.5f;
            float t = 0f;

            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / half);
                transform.localScale = Vector3.Lerp(originalScale, peakScale, p);
                if (targetImage != null)
                {
                    targetImage.color = Color.Lerp(originalColor, correctBrightColor, p);
                }
                yield return null;
            }

            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / half);
                transform.localScale = Vector3.Lerp(peakScale, originalScale, p);
                if (targetImage != null)
                {
                    targetImage.color = Color.Lerp(correctBrightColor, originalColor, p);
                }
                yield return null;
            }
        }

        transform.localScale = targetScale;
        if (targetImage != null)
        {
            targetImage.color = originalColor;
        }
        feedbackRoutine = null;
    }

    private IEnumerator WrongShakeRoutine()
    {
        Color originalColor = targetImage != null ? targetImage.color : baseImageColor;
        float elapsed = 0f;

        if (targetImage != null)
        {
            targetImage.color = wrongTintColor;
        }

        while (elapsed < shakeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / shakeDuration);
            float damping = 1f - progress;
            float offsetX = Mathf.Sin(elapsed * 55f) * shakeStrength * damping;

            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = baseAnchoredPos + new Vector2(offsetX, 0f);
            }

            yield return null;
        }

        if (rectTransform != null)
        {
            rectTransform.anchoredPosition = baseAnchoredPos;
        }
        if (targetImage != null)
        {
            targetImage.color = originalColor;
        }

        feedbackRoutine = null;
    }

    public void ApplyRandomColor()
    {
        Color chosen = PickNextRandomColor();

        if (targetImage != null)
        {
            Color current = targetImage.color;
            targetImage.color = new Color(chosen.r, chosen.g, chosen.b, current.a);
            baseImageColor = targetImage.color;
        }

        if (colorizeTextToo && targetText != null)
        {
            targetText.color = Color.Lerp(chosen, Color.white, 0.75f);
            baseTextColor = targetText.color;
        }
    }

    private Color PickNextRandomColor()
    {
        if (colorPalette != null && colorPalette.Length > 0)
        {
            if (colorPalette.Length == 1)
            {
                lastColorIndex = 0;
                return colorPalette[0];
            }

            int idx = Random.Range(0, colorPalette.Length);
            if (idx == lastColorIndex)
            {
                idx = (idx + 1) % colorPalette.Length;
            }
            lastColorIndex = idx;
            return colorPalette[idx];
        }

        return Random.ColorHSV(0f, 1f, 0.55f, 0.85f, 0.85f, 1f);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        if (!isPressed)
        {
            targetScale = initialScale * hoverScale;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        if (!isPressed)
        {
            targetScale = initialScale;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isPressed = true;
        if (popRoutine != null)
        {
            StopCoroutine(popRoutine);
            popRoutine = null;
        }
        targetScale = initialScale * pressedScale;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isPressed = false;
        targetScale = isHovered ? initialScale * hoverScale : initialScale;
    }

    private void OnButtonClicked()
    {
        if (randomizeOnClick)
        {
            ApplyRandomColor();
        }

        if (audioSource != null && clickSound != null)
        {
            audioSource.PlayOneShot(clickSound);
        }

        if (popOnClick)
        {
            if (popRoutine != null) StopCoroutine(popRoutine);
            popRoutine = StartCoroutine(PopRoutine());
        }
    }

    private IEnumerator PopRoutine()
    {
        Vector3 peakScale = initialScale * popScale;
        Vector3 endScale = isHovered ? initialScale * hoverScale : initialScale;

        float half = popDuration * 0.5f;
        float t = 0f;

        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            transform.localScale = Vector3.Lerp(initialScale * pressedScale, peakScale, t / half);
            yield return null;
        }

        t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            transform.localScale = Vector3.Lerp(peakScale, endScale, t / half);
            yield return null;
        }

        transform.localScale = endScale;
        targetScale = endScale;
        popRoutine = null;
    }
}