using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SingleSheepQuizManager : MonoBehaviour
{
    [System.Serializable]
    public class RoundData
    {
        public string title = "Màn 1";
        public string prompt = "Đếm xem chú cừu nhảy qua hàng rào mấy lần nhé!";
        [Min(1)] public int targetJumpCount = 3;
        [Min(0.5f)] public float sheepWalkSpeed = 2.6f;
    }

    [Header("1 chú cừu & các màn chơi")]
    [SerializeField] private SingleSheepLoopCounter sheep;
    [SerializeField] private List<RoundData> rounds = new List<RoundData>();
    [SerializeField] private float delayBeforeShowChoices = 0.8f;

    [Header("UI cho bé")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private GameObject choicesPanel;
    [SerializeField] private List<Button> numberButtons = new List<Button>();

    [Header("Âm thanh màn chơi & câu hỏi")]
    [SerializeField] private AudioSource sfxAudioSource;
    [SerializeField] private AudioClip startRoundSound;      // Phát khi bắt đầu màn / bắt đầu lượt đếm
    [SerializeField] private AudioClip showQuestionSound;    // Phát khi hiện câu hỏi / bảng chọn đáp án

    private int currentRoundIndex;
    private int currentJumpCount;
    private bool waitingForAnswer;

    private void OnEnable()
    {
        if (sheep != null)
        {
            sheep.OnJumpedOneFence += HandleSheepJumped;
        }
    }

    private void OnDisable()
    {
        if (sheep != null)
        {
            sheep.OnJumpedOneFence -= HandleSheepJumped;
        }
    }

    private void Start()
    {
        LoadRound(0);
    }

    public void LoadRound(int index)
    {
        if (rounds == null || rounds.Count == 0) return;

        currentRoundIndex = Mathf.Clamp(index, 0, rounds.Count - 1);
        RoundData round = rounds[currentRoundIndex];

        currentJumpCount = 0;
        waitingForAnswer = false;

        if (titleText != null) titleText.text = round.title;
        if (promptText != null) promptText.text = round.prompt;
        if (feedbackText != null) feedbackText.text = "Mình bắt đầu đếm số cừu nhảy qua hàng rào nhé";
        if (choicesPanel != null) choicesPanel.SetActive(false);

        PlaySfx(startRoundSound);

        if (sheep != null)
        {
            //sheep.SetWalkSpeed(round.sheepWalkSpeed);
            sheep.ResetForNewRound(teleportToStart: true);
        }
    }

    private void HandleSheepJumped()
    {
        if (waitingForAnswer) return;
        if (rounds == null || rounds.Count == 0) return;

        currentRoundIndex = Mathf.Clamp(currentRoundIndex, 0, rounds.Count - 1);
        currentJumpCount++;
        RoundData round = rounds[currentRoundIndex];

        if (currentJumpCount >= round.targetJumpCount)
        {
            StartCoroutine(FinishRoundAndShowChoices(currentJumpCount));
        }
    }

    private IEnumerator FinishRoundAndShowChoices(int correctCount)
    {
        yield return new WaitForSeconds(delayBeforeShowChoices);

        if (sheep != null)
        {
            sheep.SetCanMove(false);
        }

        ShowNumberChoices(correctCount);
    }

    private void ShowNumberChoices(int correctAnswer)
    {
        if (numberButtons == null || numberButtons.Count == 0) return;

        waitingForAnswer = true;
        if (choicesPanel != null) choicesPanel.SetActive(true);
        if (feedbackText != null) feedbackText.text = "Bé đếm được bao nhiêu con cừu nhảy qua hàng rào";

        PlaySfx(showQuestionSound);

        List<JuicyButtonEffect> effects = new List<JuicyButtonEffect>();
        foreach (Button btn in numberButtons)
        {
            if (btn != null)
            {
                JuicyButtonEffect eff = btn.GetComponent<JuicyButtonEffect>();
                if (eff != null) effects.Add(eff);
            }
        }
        JuicyButtonEffect.RandomizeDistinctColors(effects);

        HashSet<int> pool = new HashSet<int> { Mathf.Max(1, correctAnswer) };
        int guard = 0;
        while (pool.Count < numberButtons.Count && guard < 40)
        {
            int offset = Random.Range(-2, 3);
            int candidate = Mathf.Max(1, correctAnswer + offset);
            pool.Add(candidate);
            guard++;
        }

        List<int> options = new List<int>(pool);
        for (int i = 0; i < options.Count; i++)
        {
            int randIdx = Random.Range(i, options.Count);
            (options[i], options[randIdx]) = (options[randIdx], options[i]);
        }

        for (int i = 0; i < numberButtons.Count; i++)
        {
            Button btn = numberButtons[i];
            if (btn == null) continue;

            int value = i < options.Count ? options[i] : correctAnswer;
            TMP_Text label = btn.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = value.ToString();

            btn.interactable = true;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => OnChooseNumber(btn, value, correctAnswer));
        }
    }

    private void OnChooseNumber(Button clickedButton, int chosen, int correct)
    {
        if (!waitingForAnswer) return;

        JuicyButtonEffect effect = clickedButton != null ? clickedButton.GetComponent<JuicyButtonEffect>() : null;

        if (chosen == correct)
        {
            waitingForAnswer = false;
            foreach (Button btn in numberButtons)
            {
                if (btn != null) btn.interactable = false;
            }

            if (effect != null) effect.PlayCorrectEffect();
            if (feedbackText != null)
            {
                feedbackText.text = $"Giỏi quá! Chú cừu đã nhảy {correct} lần!";
            }

            StartCoroutine(NextRoundAfter(1.8f));
        }
        else
        {
            if (effect != null) effect.PlayWrongEffect();
            if (feedbackText != null)
            {
                feedbackText.text = $"Số {chosen} chưa đúng, bé đếm lại nhé!";
            }
        }
    }

    private IEnumerator NextRoundAfter(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (currentRoundIndex + 1 < rounds.Count)
        {
            LoadRound(currentRoundIndex + 1);
        }
        else
        {
            if (choicesPanel != null) choicesPanel.SetActive(false);
            if (feedbackText != null) feedbackText.text = "Hoan hô! Bé đã hoàn thành hết các màn!";
        }
    }

    private void PlaySfx(AudioClip clip)
    {
        if (sfxAudioSource != null && clip != null)
        {
            sfxAudioSource.PlayOneShot(clip);
        }
    }
}