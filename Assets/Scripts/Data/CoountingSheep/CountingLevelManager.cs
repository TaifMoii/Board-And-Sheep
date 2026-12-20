using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class CountingLevelManager : MonoBehaviour
{
    [Header("Danh sách màn chơi")]
    [SerializeField] private List<CountingLevelData> levels = new List<CountingLevelData>();
    [SerializeField] private int startLevelIndex = 0;

    [Header("Spawn cừu & Điểm chạy")]
    [SerializeField] private GameObject sheepPrefab;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Transform endPoint; // Điểm chạm tới sẽ tự hủy cừu (hoặc reset)

    [Header("UI cho trẻ em")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text instructionText;
    [SerializeField] private TMP_Text countedText; // Có thể bật/tắt tùy chế độ (tự đếm hay trẻ tự đếm nhẩm)
    [SerializeField] private bool showLiveCount = true;
    [SerializeField] private GameObject answerPanel; // Bảng nút chọn số đáp án (ví dụ 3 nút số)
    [SerializeField] private Button[] answerButtons;
    [SerializeField] private TMP_Text feedbackText;

    private int currentLevelIndex;
    private int jumpedSheepCount;
    private bool levelFinished;
    private Coroutine spawnRoutine;

    private void Start()
    {
        LoadLevel(startLevelIndex);
    }

    public void LoadLevel(int index)
    {
        if (levels == null || levels.Count == 0) return;

        currentLevelIndex = Mathf.Clamp(index, 0, levels.Count - 1);
        CountingLevelData data = levels[currentLevelIndex];

        jumpedSheepCount = 0;
        levelFinished = false;

        if (answerPanel != null) answerPanel.SetActive(false);
        if (feedbackText != null) feedbackText.text = "";
        if (titleText != null) titleText.text = data.levelTitle;
        if (instructionText != null) instructionText.text = data.instructionText;

        UpdateCountUI();

        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        spawnRoutine = StartCoroutine(SpawnSheepRoutine(data));
    }

    private IEnumerator SpawnSheepRoutine(CountingLevelData data)
    {
        // Sinh đúng số lượng cừu mục tiêu của màn (hoặc có thể random thêm nhiễu nếu muốn)
        for (int i = 0; i < data.targetSheepCount; i++)
        {
            if (levelFinished) yield break;

            GameObject sheepObj = Instantiate(sheepPrefab, spawnPoint.position, spawnPoint.rotation);
            // Nếu có component di chuyển, gán tốc độ phù hợp ở đây
            yield return new WaitForSeconds(data.spawnInterval);
        }

        // Chờ một chút để chú cừu cuối cùng nhảy xong qua rào
        yield return new WaitForSeconds(1.8f);

        if (!levelFinished)
        {
            ShowAnswerChoices(data.targetSheepCount);
        }
    }

    // Gọi hàm này mỗi khi 1 chú cừu nhảy qua hàng rào thành công
    public void NotifySheepJumpedOverFence()
    {
        if (levelFinished) return;

        jumpedSheepCount++;
        UpdateCountUI();
    }

    private void UpdateCountUI()
    {
        if (countedText == null) return;

        countedText.gameObject.SetActive(showLiveCount);
        if (showLiveCount)
        {
            countedText.text = $"Đã nhảy qua: {jumpedSheepCount}";
        }
    }

    private void ShowAnswerChoices(int correctCount)
    {
        if (answerPanel == null || answerButtons == null || answerButtons.Length == 0) return;

        answerPanel.SetActive(true);

        // Tạo danh sách đáp án gồm đáp án đúng + các số gây nhiễu gần đó
        HashSet<int> choices = new HashSet<int> { correctCount };
        int safety = 0;
        while (choices.Count < answerButtons.Length && safety < 50)
        {
            int candidate = Mathf.Max(1, correctCount + UnityEngine.Random.Range(-2, 3));
            choices.Add(candidate);
            safety++;
        }

        List<int> choiceList = new List<int>(choices);
        // Trộn ngẫu nhiên vị trí các nút
        for (int i = 0; i < choiceList.Count; i++)
        {
            int randIdx = UnityEngine.Random.Range(i, choiceList.Count);
            (choiceList[i], choiceList[randIdx]) = (choiceList[randIdx], choiceList[i]);
        }

        for (int i = 0; i < answerButtons.Length; i++)
        {
            int optionValue = i < choiceList.Count ? choiceList[i] : correctCount;
            TMP_Text btnLabel = answerButtons[i].GetComponentInChildren<TMP_Text>();
            if (btnLabel != null) btnLabel.text = optionValue.ToString();

            answerButtons[i].onClick.RemoveAllListeners();
            answerButtons[i].onClick.AddListener(() => OnSelectAnswer(optionValue, correctCount));
        }
    }

    private void OnSelectAnswer(int chosen, int correct)
    {
        if (chosen == correct)
        {
            levelFinished = true;
            if (answerPanel != null) answerPanel.SetActive(false);
            if (feedbackText != null) feedbackText.text = $"Giỏi quá! Có đúng {correct} chú cừu!";
            StartCoroutine(NextLevelAfterDelay(2.0f));
        }
        else
        {
            if (feedbackText != null) feedbackText.text = "Chưa đúng rồi, bé thử đếm lại nhé!";
        }
    }

    private IEnumerator NextLevelAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        int nextIndex = currentLevelIndex + 1;
        if (nextIndex < levels.Count)
        {
            LoadLevel(nextIndex);
        }
        else
        {
            if (feedbackText != null) feedbackText.text = "Bé đã hoàn thành tất cả các màn học đếm!";
        }
    }
}