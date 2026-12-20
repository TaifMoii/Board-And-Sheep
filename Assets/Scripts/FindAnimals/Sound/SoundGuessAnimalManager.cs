using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SoundGuessAnimalManager : MonoBehaviour
{
    [System.Serializable]
    public class AnimalSoundRound
    {
        public string animalName = "Con Mèo";
        public string prompt = "Bé nghe xem tiếng kêu của con vật nào nhé!";
        public Sprite animalSprite;
        public AudioClip animalSound;
    }

    [Header("Danh sách màn chơi (Nghe tiếng -> Đoán hình)")]
    [SerializeField] private List<AnimalSoundRound> rounds = new List<AnimalSoundRound>();
    [SerializeField] private float delayBeforeEnableChoices = 0.6f;
    [SerializeField] private float nextRoundDelay = 1.8f;

    [Header("Hiển thị hình & Rèm / Gợi ý (Tùy chọn)")]
    [SerializeField] private Image revealImage;          // Hiện rõ hình con vật khi bé đoán đúng
    [SerializeField] private GameObject mysteryMarkObj;   // Dấu "?" khi đang đố
    [SerializeField] private Button replaySoundButton;   // Nút nghe lại tiếng con vật (tùy chọn)

    [Header("UI Câu hỏi & Nút hình đáp án")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private GameObject choicesPanel;
    [SerializeField] private List<Button> imageChoiceButtons = new List<Button>();

    [Header("Âm thanh màn chơi & câu hỏi")]
    [SerializeField] private AudioSource animalAudioSource;
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip startRoundSound;
    [SerializeField] private AudioClip showQuestionSound;

    private int currentRoundIndex;
    private bool waitingForAnswer;
    private AnimalSoundRound currentRound;

    private void Awake()
    {
        if (replaySoundButton != null)
        {
            replaySoundButton.onClick.AddListener(PlayCurrentAnimalSound);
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
        currentRound = rounds[currentRoundIndex];
        waitingForAnswer = false;

        if (titleText != null) titleText.text = $"Màn {currentRoundIndex + 1}";
        if (promptText != null) promptText.text = currentRound.prompt;
        if (feedbackText != null) feedbackText.text = "Lắng nghe thật kỹ nhé...";

        if (revealImage != null)
        {
            revealImage.sprite = currentRound.animalSprite;
            revealImage.gameObject.SetActive(false);
        }
        if (mysteryMarkObj != null) mysteryMarkObj.SetActive(true);
        if (choicesPanel != null) choicesPanel.SetActive(false);

        StartCoroutine(StartRoundSequence(currentRound));
    }

    private IEnumerator StartRoundSequence(AnimalSoundRound round)
    {
        if (uiAudioSource != null && startRoundSound != null)
        {
            uiAudioSource.PlayOneShot(startRoundSound);
            yield return new WaitForSeconds(Mathf.Min(startRoundSound.length, 1.2f));
        }

        PlayCurrentAnimalSound();
        yield return new WaitForSeconds(delayBeforeEnableChoices);

        ShowImageChoices(round);
    }

    public void PlayCurrentAnimalSound()
    {
        if (animalAudioSource != null && currentRound != null && currentRound.animalSound != null)
        {
            animalAudioSource.Stop();
            animalAudioSource.PlayOneShot(currentRound.animalSound);
        }
    }

    private void ShowImageChoices(AnimalSoundRound correctRound)
    {
        if (imageChoiceButtons == null || imageChoiceButtons.Count == 0) return;

        waitingForAnswer = true;
        if (choicesPanel != null) choicesPanel.SetActive(true);
        if (feedbackText != null) feedbackText.text = "Bé chọn đúng hình con vật nhé!";

        if (uiAudioSource != null && showQuestionSound != null)
        {
            uiAudioSource.PlayOneShot(showQuestionSound);
        }

        // Chia màu nền không trùng nhau cho các nút
        List<JuicyButtonEffect> effects = new List<JuicyButtonEffect>();
        foreach (Button btn in imageChoiceButtons)
        {
            if (btn != null)
            {
                JuicyButtonEffect eff = btn.GetComponent<JuicyButtonEffect>();
                if (eff != null) effects.Add(eff);
            }
        }
        JuicyButtonEffect.RandomizeDistinctColors(effects);

        // Gom các lựa chọn (ưu tiên lấy từ các màn khác)
        List<AnimalSoundRound> pool = new List<AnimalSoundRound>();
        if (correctRound.animalSprite != null) pool.Add(correctRound);

        foreach (var r in rounds)
        {
            if (r == null || r == correctRound || r.animalSprite == null) continue;
            if (!pool.Exists(item => item.animalSprite == r.animalSprite))
            {
                pool.Add(r);
            }
        }

        List<AnimalSoundRound> distractors = new List<AnimalSoundRound>(pool);
        distractors.Remove(correctRound);
        ShuffleList(distractors);

        List<AnimalSoundRound> options = new List<AnimalSoundRound> { correctRound };
        int takeCount = Mathf.Min(imageChoiceButtons.Count, pool.Count);
        for (int i = 0; i < distractors.Count && options.Count < takeCount; i++)
        {
            options.Add(distractors[i]);
        }
        ShuffleList(options);

        for (int i = 0; i < imageChoiceButtons.Count; i++)
        {
            Button btn = imageChoiceButtons[i];
            if (btn == null) continue;

            bool active = i < options.Count;
            btn.gameObject.SetActive(active);
            if (!active) continue;

            AnimalSoundRound option = options[i];
            Image icon = FindChoiceIconImage(btn);
            if (icon != null)
            {
                icon.sprite = option.animalSprite;
                icon.preserveAspect = true;
            }

            btn.interactable = true;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => OnChooseAnimalImage(btn, option, correctRound));
        }
    }

    private Image FindChoiceIconImage(Button btn)
    {
        // Tìm Image con (không phải chính Image nền của Button) để gán hình con vật
        Image[] imgs = btn.GetComponentsInChildren<Image>(true);
        foreach (Image img in imgs)
        {
            if (img != null && img.gameObject != btn.gameObject)
            {
                return img;
            }
        }
        return null;
    }

    private void OnChooseAnimalImage(Button clickedButton, AnimalSoundRound chosen, AnimalSoundRound correct)
    {
        if (!waitingForAnswer) return;

        JuicyButtonEffect effect = clickedButton != null ? clickedButton.GetComponent<JuicyButtonEffect>() : null;

        if (chosen == correct || chosen.animalName == correct.animalName)
        {
            waitingForAnswer = false;
            foreach (Button btn in imageChoiceButtons)
            {
                if (btn != null) btn.interactable = false;
            }

            if (effect != null) effect.PlayCorrectEffect();
            if (mysteryMarkObj != null) mysteryMarkObj.SetActive(false);
            if (revealImage != null) revealImage.gameObject.SetActive(true);
            if (feedbackText != null) feedbackText.text = $"Đúng rồi! Đó là {correct.animalName}!";

            StartCoroutine(NextRoundAfter(nextRoundDelay));
        }
        else
        {
            if (effect != null) effect.PlayWrongEffect();
            if (feedbackText != null) feedbackText.text = $"Chưa phải {chosen.animalName}, bé nghe lại nhé!";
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
            if (feedbackText != null) feedbackText.text = "Hoan hô! Bé đã đoán đúng hết các con vật!";
        }
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            int randIdx = Random.Range(i, list.Count);
            (list[i], list[randIdx]) = (list[randIdx], list[i]);
        }
    }
}