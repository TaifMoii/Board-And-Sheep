using System.Collections;
using UnityEngine;

public class Curtain3DAnimation : MonoBehaviour
{
    public enum SingleSlideDirection
    {
        Right,
        Left
    }

    [Header("1 cụm rèm (nếu rèm liền khối)")]
    [SerializeField] private Transform singleCurtain;
    [SerializeField] private SingleSlideDirection singleDirection = SingleSlideDirection.Right;
    [SerializeField] private float singleSlideDistanceX = 2.5f;

    [Header("Hoặc 2 cánh rèm 3D (trượt tách sang 2 bên)")]
    [SerializeField] private Transform leftCurtain;
    [SerializeField] private Transform rightCurtain;
    [SerializeField] private float twoCurtainOpenDistanceX = 2.2f;

    [Header("Thời gian & Trạng thái")]
    [SerializeField] private float duration = 0.65f;
    [SerializeField] private bool startClosed = true;

    [Header("Âm thanh rèm (Tùy chọn)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;

    private Vector3 singleClosedPos, singleOpenPos;
    private Vector3 leftClosedPos, leftOpenPos;
    private Vector3 rightClosedPos, rightOpenPos;
    private Coroutine animRoutine;

    private void Awake()
    {
        if (singleCurtain != null)
        {
            singleClosedPos = singleCurtain.localPosition;
            float sign = singleDirection == SingleSlideDirection.Right ? 1f : -1f;
            singleOpenPos = singleClosedPos + Vector3.right * (sign * Mathf.Abs(singleSlideDistanceX));
        }

        if (leftCurtain != null)
        {
            leftClosedPos = leftCurtain.localPosition;
            leftOpenPos = leftClosedPos + Vector3.left * Mathf.Abs(twoCurtainOpenDistanceX);
        }

        if (rightCurtain != null)
        {
            rightClosedPos = rightCurtain.localPosition;
            rightOpenPos = rightClosedPos + Vector3.right * Mathf.Abs(twoCurtainOpenDistanceX);
        }

        if (startClosed) SetClosedInstant();
        else SetOpenInstant();
    }

    [ContextMenu("Test Open")]
    public void OpenCurtain()
    {
        PlaySound(openSound);
        StartAnim(true);
    }

    [ContextMenu("Test Close")]
    public void CloseCurtain()
    {
        PlaySound(closeSound);
        StartAnim(false);
    }

    public void SetClosedInstant()
    {
        if (animRoutine != null) StopCoroutine(animRoutine);
        if (singleCurtain != null) singleCurtain.localPosition = singleClosedPos;
        if (leftCurtain != null) leftCurtain.localPosition = leftClosedPos;
        if (rightCurtain != null) rightCurtain.localPosition = rightClosedPos;
    }

    public void SetOpenInstant()
    {
        if (animRoutine != null) StopCoroutine(animRoutine);
        if (singleCurtain != null) singleCurtain.localPosition = singleOpenPos;
        if (leftCurtain != null) leftCurtain.localPosition = leftOpenPos;
        if (rightCurtain != null) rightCurtain.localPosition = rightOpenPos;
    }

    private void StartAnim(bool open)
    {
        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(AnimateRoutine(open));
    }

    private IEnumerator AnimateRoutine(bool open)
    {
        Vector3 sSingle = singleCurtain != null ? singleCurtain.localPosition : Vector3.zero;
        Vector3 sLeft = leftCurtain != null ? leftCurtain.localPosition : Vector3.zero;
        Vector3 sRight = rightCurtain != null ? rightCurtain.localPosition : Vector3.zero;

        Vector3 tSingle = open ? singleOpenPos : singleClosedPos;
        Vector3 tLeft = open ? leftOpenPos : leftClosedPos;
        Vector3 tRight = open ? rightOpenPos : rightClosedPos;

        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, duration);

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));

            if (singleCurtain != null) singleCurtain.localPosition = Vector3.Lerp(sSingle, tSingle, t);
            if (leftCurtain != null) leftCurtain.localPosition = Vector3.Lerp(sLeft, tLeft, t);
            if (rightCurtain != null) rightCurtain.localPosition = Vector3.Lerp(sRight, tRight, t);
            yield return null;
        }

        if (singleCurtain != null) singleCurtain.localPosition = tSingle;
        if (leftCurtain != null) leftCurtain.localPosition = tLeft;
        if (rightCurtain != null) rightCurtain.localPosition = tRight;
        animRoutine = null;
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}