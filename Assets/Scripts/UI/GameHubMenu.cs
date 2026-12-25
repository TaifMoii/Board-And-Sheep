using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RaoCuu.Gameplay
{
    /// <summary>
    /// Menu chọn game: hiện mỗi game là một thẻ lớn, bấm vào thì mở scene của game đó.
    /// Gắn script này lên một GameObject trống trong scene "Hub", rồi điền tên scene của từng game trong Inspector.
    /// Mọi giao diện được dựng bằng code nên không cần Canvas hay prefab. Mỗi scene game phải có trong
    /// File > Build Profiles > Scene List thì mới mở được.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameHubMenu : MonoBehaviour
    {
        [Serializable]
        public sealed class GameEntry
        {
            public string title = "Game";

            [TextArea(1, 3)]
            public string description;

            [Tooltip("Tên scene của game (đúng như tên file .unity, không có đuôi). Để trống thì thẻ hiện 'Sắp ra mắt'.")]
            public string sceneName;

            [Tooltip("Tuỳ chọn. Để trống sẽ hiện số thứ tự.")]
            public Sprite icon;

            public Color color = new Color(0.25f, 0.45f, 0.30f, 1f);
        }

        [SerializeField] string hubTitle = "Chọn game";

        [SerializeField]
        List<GameEntry> games = new List<GameEntry>
        {
            new GameEntry
            {
                title = "Rào Cừu",
                description = "Kẻ hàng rào chia đất, mỗi ô đất đúng một con cừu.",
                sceneName = "FenceGame",
                color = new Color(0.25f, 0.55f, 0.32f, 1f)
            },
            new GameEntry
            {
                title = "Game 2",
                description = "Điền tên game và tên scene trong Inspector.",
                sceneName = "",
                color = new Color(0.25f, 0.45f, 0.70f, 1f)
            },
            new GameEntry
            {
                title = "Game 3",
                description = "Điền tên game và tên scene trong Inspector.",
                sceneName = "",
                color = new Color(0.80f, 0.50f, 0.22f, 1f)
            }
        };

        [Tooltip("Tuỳ chọn. Để trống sẽ dùng font mặc định. Nếu chữ có dấu bị lỗi ô vuông, gán font hỗ trợ tiếng Việt.")]
        [SerializeField] Font font;

        [SerializeField] Vector2 referenceResolution = new Vector2(1080f, 1920f);

        static readonly Color BgColor = new Color(0.10f, 0.20f, 0.13f, 1f);
        static readonly Color LockedColor = new Color(0.22f, 0.30f, 0.24f, 1f);
        static readonly Color GoldColor = new Color(1f, 0.84f, 0.29f, 1f);

        Font uiFont;
        RectTransform safeRoot;
        Text toastText;
        Coroutine toastRoutine;
        Rect lastSafeArea;

        // Dựng giao diện trong Start (không phải Awake) để EventSystem có sẵn trong scene kịp bật lên.
        void Start()
        {
            uiFont = UiKit.ResolveFont(font);
            UiKit.EnsureEventSystem();
            Build();
        }

        void Update()
        {
            if (safeRoot != null && Screen.safeArea != lastSafeArea)
            {
                lastSafeArea = Screen.safeArea;
                UiKit.ApplySafeArea(safeRoot);
            }
        }

        void Build()
        {
            var canvas = UiKit.NewCanvas(transform, referenceResolution, 10);

            var background = UiKit.NewImage("Background", canvas.transform, BgColor);
            UiKit.Stretch(background.rectTransform);

            safeRoot = UiKit.NewRect("SafeRoot", canvas.transform);
            UiKit.Stretch(safeRoot);
            lastSafeArea = Screen.safeArea;
            UiKit.ApplySafeArea(safeRoot);

            var column = UiKit.NewColumn(safeRoot, 40f);

            var title = UiKit.NewText(uiFont, column, "Title", hubTitle, 100, GoldColor);
            UiKit.Fixed(title, 900f, 220f);

            for (int i = 0; i < games.Count; i++)
                BuildCard(column, games[i], i);

            // Dòng thông báo lỗi ở đáy màn hình.
            toastText = UiKit.NewText(uiFont, safeRoot, "Toast", string.Empty, 38, new Color(1f, 0.6f, 0.5f, 1f));
            var toastRect = toastText.rectTransform;
            toastRect.anchorMin = new Vector2(0f, 0f);
            toastRect.anchorMax = new Vector2(1f, 0f);
            toastRect.pivot = new Vector2(0.5f, 0f);
            toastRect.anchoredPosition = new Vector2(0f, 60f);
            toastRect.sizeDelta = new Vector2(-100f, 160f);
        }

        void BuildCard(Transform parent, GameEntry entry, int index)
        {
            bool available = !string.IsNullOrEmpty(entry.sceneName);

            var card = UiKit.NewImage($"Card_{index + 1}", parent, available ? entry.color : LockedColor);
            UiKit.Fixed(card, 920f, 320f);

            var row = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleLeft;
            row.spacing = 36f;
            row.padding = new RectOffset(36, 36, 30, 30);
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;

            // Biểu tượng (hoặc số thứ tự nếu chưa có icon).
            var badge = UiKit.NewImage("Icon", card.transform, new Color(1f, 1f, 1f, 0.18f));
            badge.raycastTarget = false;
            UiKit.Fixed(badge, 220f, 220f);
            if (entry.icon != null)
            {
                badge.sprite = entry.icon;
                badge.color = Color.white;
                badge.preserveAspect = true;
            }
            else
            {
                var number = UiKit.NewText(uiFont, badge.transform, "Number", (index + 1).ToString(), 120, Color.white);
                UiKit.Stretch(number.rectTransform);
            }

            // Cột chữ: tên game và mô tả.
            var texts = UiKit.NewRect("Texts", card.transform);
            var column = texts.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childAlignment = TextAnchor.MiddleLeft;
            column.spacing = 12f;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            var columnLayout = texts.gameObject.AddComponent<LayoutElement>();
            columnLayout.flexibleWidth = 1f;
            columnLayout.preferredHeight = 240f;

            var title = UiKit.NewText(uiFont, texts, "Title", entry.title, 62, Color.white, TextAnchor.MiddleLeft);
            UiKit.Fixed(title, 0f, 90f);

            string description = available ? entry.description : "Sắp ra mắt";
            var body = UiKit.NewText(uiFont, texts, "Description", description, 36,
                                     new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperLeft);
            UiKit.Fixed(body, 0f, 120f);

            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.interactable = available;
            button.onClick.AddListener(() => OpenGame(entry));
        }

        void OpenGame(GameEntry entry)
        {
            if (string.IsNullOrEmpty(entry.sceneName)) return;

            if (!Application.CanStreamedLevelBeLoaded(entry.sceneName))
            {
                string message = $"Không mở được scene '{entry.sceneName}'. Hãy kiểm tra tên scene và thêm nó vào Build Profiles > Scene List.";
                Debug.LogError(message, this);
                ShowToast(message);
                return;
            }

            SceneManager.LoadScene(entry.sceneName);
        }

        void ShowToast(string message)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        IEnumerator ToastRoutine(string message)
        {
            toastText.text = message;
            yield return new WaitForSecondsRealtime(4f);
            toastText.text = string.Empty;
            toastRoutine = null;
        }
    }
}
