using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SoundGuessAnimal3DManager : MonoBehaviour
{
    [System.Serializable]
    public class AnimalRound3D
    {
        public string animalName = "Con Mèo";
        public string prompt = "Nghe xem con gì đang trốn sau rèm nhé!";
        public GameObject animalModel3D;   // Mô hình 3D đặt sau rèm
        public GameObject animalChoiceObject;        
        public AudioClip animalSound;      // Tiếng kêu của con vật
    }

    [Header("Rèm 3D & Các màn chơi")]
    [SerializeField] private Curtain3DAnimation curtain3D;
    [SerializeField] private List<AnimalRound3D> rounds = new List<AnimalRound3D>();
    [SerializeField] private float delayBeforeShowChoices = 0.5f;
    [SerializeField] private float nextRoundDelay = 2.2f;

    [Header("UI Câu hỏi & Nút hình ở dưới")]
    [SerializeField] private float choiceObjectScale = 30f; // Chỉnh lớn/nhỏ tùy kích thước nút & prefab/UI
    [SerializeField, Range(0.3f, 1.0f)] private float fillButtonRatio = 0.75f;
[SerializeField] private float choiceObjectZ = -50f;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private GameObject choicesPanel;
    [SerializeField] private List<Button> imageChoiceButtons = new List<Button>();
    [SerializeField] private Button replaySoundButton; // Tùy chọn: Nút nghe lại tiếng

    [Header("Âm thanh")]
    [SerializeField] private AudioSource animalAudioSource;
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip startRoundSound;

    private int currentRoundIndex;
    private bool waitingForAnswer;
    private AnimalRound3D currentRound;
    private readonly List<GameObject> spawnedChoiceObjects = new List<GameObject>();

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

        // 1. Đóng kín rèm trước khi đổi con vật
        if (curtain3D != null) curtain3D.SetClosedInstant();

        // 2. Ẩn tất cả con vật 3D, chỉ bật đúng con vật của màn hiện tại
        foreach (var r in rounds)
        {
            if (r != null && r.animalModel3D != null)
            {
                r.animalModel3D.SetActive(false);
            }
        }
        if (currentRound.animalModel3D != null)
        {
            currentRound.animalModel3D.SetActive(true);
        }

        // 3. Cập nhật UI
        if (titleText != null) titleText.text = $"Màn {currentRoundIndex + 1}";
        if (promptText != null) promptText.text = currentRound.prompt;
        if (feedbackText != null) feedbackText.text = "Lắng nghe thật kỹ nhé...";
        if (choicesPanel != null) choicesPanel.SetActive(false);

        StartCoroutine(StartRoundRoutine(currentRound));
    }

    private IEnumerator StartRoundRoutine(AnimalRound3D round)
    {
        if (uiAudioSource != null && startRoundSound != null)
        {
            uiAudioSource.PlayOneShot(startRoundSound);
            yield return new WaitForSeconds(Mathf.Min(startRoundSound.length, 1.0f));
        }

        PlayCurrentAnimalSound();
        yield return new WaitForSeconds(delayBeforeShowChoices);

        ShowChoices(round);
    }

    public void PlayCurrentAnimalSound()
    {
        if (animalAudioSource != null && currentRound != null && currentRound.animalSound != null)
        {
            animalAudioSource.Stop();
            animalAudioSource.PlayOneShot(currentRound.animalSound);
        }
    }

    private void ShowChoices(AnimalRound3D correctRound)
{
    
    waitingForAnswer = true;
    if (choicesPanel != null) choicesPanel.SetActive(true);
    if (feedbackText != null) feedbackText.text = "Bé chọn đúng con vật ở dưới nhé!";

    // Xóa các object đáp án của màn trước (nếu có)
    foreach (var obj in spawnedChoiceObjects)
    {
        if (obj != null) Destroy(obj);
    }
    spawnedChoiceObjects.Clear();

    // Chia màu không trùng nhau cho 3 nút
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

    // Lấy danh sách đáp án (1 đúng + các con khác làm nhiễu)
    List<AnimalRound3D> pool = new List<AnimalRound3D> { correctRound };
    foreach (var r in rounds)
    {
        if (r == null || r == correctRound || r.animalChoiceObject == null) continue;
        if (!pool.Exists(x => x.animalChoiceObject == r.animalChoiceObject)) pool.Add(r);
    }

    List<AnimalRound3D> distractors = new List<AnimalRound3D>(pool);
    distractors.Remove(correctRound);
    ShuffleList(distractors);

    List<AnimalRound3D> options = new List<AnimalRound3D> { correctRound };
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

    AnimalRound3D option = options[i];

    if (option.animalChoiceObject != null)
{
    GameObject spawned = Instantiate(option.animalChoiceObject, btn.transform);
    spawned.SetActive(true);
    spawned.transform.localRotation = Quaternion.identity;

    // Tự động scale & căn giữa vừa đúng kích thước nút
    FitModelToButton(spawned, btn.GetComponent<RectTransform>(), fillButtonRatio, choiceObjectZ);

    ChoiceSpin3D spinner = spawned.GetComponent<ChoiceSpin3D>();
    if (spinner == null)
    {
        spinner = spawned.AddComponent<ChoiceSpin3D>();
    }

    foreach (Graphic g in spawned.GetComponentsInChildren<Graphic>(true))
    {
        g.raycastTarget = false;
    }

    spawnedChoiceObjects.Add(spawned);
}
    btn.interactable = true;
    btn.onClick.RemoveAllListeners();
    btn.onClick.AddListener(() => OnChooseAnswer(btn, option, correctRound));
}
}

private void FitModelToButton(GameObject model, RectTransform buttonRect, float fillRatio, float localZ)
{
    Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
    if (renderers.Length == 0 || buttonRect == null) return;

    model.transform.localScale = Vector3.one;
    model.transform.localPosition = Vector3.zero;

    Bounds bounds = renderers[0].bounds;
    for (int i = 1; i < renderers.Length; i++)
    {
        bounds.Encapsulate(renderers[i].bounds);
    }

    Vector2 btnSize = buttonRect.rect.size;
    float targetSize = Mathf.Min(btnSize.x, btnSize.y) * fillRatio;

    Vector3 parentLossy = buttonRect.lossyScale;
    float modelMaxWorld = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
    if (modelMaxWorld <= 0.0001f) return;

    float parentAvgScale = (Mathf.Abs(parentLossy.x) + Mathf.Abs(parentLossy.y)) * 0.5f;
    float finalScale = (targetSize * parentAvgScale) / modelMaxWorld;

    model.transform.localScale = Vector3.one * finalScale;

    // Đưa bounds.center về đúng tâm của buttonRect (bỏ qua lệch tâm X, Y)
    Vector3 worldDelta = bounds.center - buttonRect.position;
    Vector3 localDelta = buttonRect.InverseTransformVector(worldDelta);
    model.transform.localPosition = new Vector3(-localDelta.x, -localDelta.y, localZ);
}
    private Image FindIconImage(Button btn)
    {
        foreach (Image img in btn.GetComponentsInChildren<Image>(true))
        {
            if (img != null && img.gameObject != btn.gameObject) return img;
        }
        return null;
    }

    private void OnChooseAnswer(Button clickedBtn, AnimalRound3D chosen, AnimalRound3D correct)
    {
        Debug.Log("Clicked button");
        if (!waitingForAnswer) return;

        JuicyButtonEffect eff = clickedBtn != null ? clickedBtn.GetComponent<JuicyButtonEffect>() : null;

        if (chosen == correct || chosen.animalName == correct.animalName)
        {
            waitingForAnswer = false;
            foreach (Button btn in imageChoiceButtons)
            {
                if (btn != null) btn.interactable = false;
            }

            if (eff != null) eff.PlayCorrectEffect();
            if (feedbackText != null) feedbackText.text = $"Đúng rồi! Đó là {correct.animalName}!";

            // Mở rèm 3D khoe con vật
            if (curtain3D != null) curtain3D.OpenCurtain();

            StartCoroutine(NextRoundRoutine());
        }
        else
        {
            if (eff != null) eff.PlayWrongEffect();
            if (feedbackText != null) feedbackText.text = "Chưa đúng rồi, bé nghe lại và đoán lại nhé!";
            PlayCurrentAnimalSound(); // Phát lại tiếng con vật để bé dễ đoán
        }
    }

    private IEnumerator NextRoundRoutine()
    {
        yield return new WaitForSeconds(nextRoundDelay);

        if (currentRoundIndex + 1 < rounds.Count)
        {
            LoadRound(currentRoundIndex + 1);
        }
        else
        {
            if (choicesPanel != null) choicesPanel.SetActive(false);
            if (feedbackText != null) feedbackText.text = "Hoan hô! Bé đã đoán đúng hết các con vật rồi!";
        }
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            int r = Random.Range(i, list.Count);
            (list[i], list[r]) = (list[r], list[i]);
        }
    }
}