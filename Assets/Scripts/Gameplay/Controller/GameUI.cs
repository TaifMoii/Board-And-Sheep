using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using RaoCuu.Data;

namespace RaoCuu.Gameplay
{
    /// <summary>
    /// Toàn bộ giao diện: menu chính, chọn màn, HUD, tạm dừng, màn thắng (có nút "Màn tiếp theo").
    /// Mọi thứ được tạo bằng code lúc chạy: chỉ cần gắn script này lên object Game, không cần tạo
    /// Canvas, EventSystem hay prefab nào. Muốn đổi giao diện đẹp hơn thì sau này thay bằng prefab riêng.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameUI : MonoBehaviour
    {
        [SerializeField] GameController game;

        [Tooltip("Tuỳ chọn. Để trống sẽ dùng font mặc định của Unity. Nếu chữ có dấu bị lỗi ô vuông, gán một font hỗ trợ tiếng Việt.")]
        [SerializeField] Font font;

        [SerializeField] string gameTitle = "Rào Cừu";

        [Tooltip("Tên scene của menu chọn game (GameHubMenu). Nếu scene này có trong Build Profiles thì menu có thêm nút \"Danh sách game\" để quay lại. Để trống để không dùng.")]
        [SerializeField] string hubSceneName = "Hub";

        [Tooltip("Ký tự dùng cho ngôi sao. Đổi thành ★ nếu font bạn dùng hỗ trợ ký tự này.")]
        [SerializeField] string starGlyph = "*";

        [SerializeField] Vector2 referenceResolution = new Vector2(1080f, 1920f);

        // ---------- Màu ----------
        static readonly Color BgColor = new Color(0.10f, 0.20f, 0.13f, 1f);
        static readonly Color DimColor = new Color(0f, 0f, 0f, 0.62f);
        static readonly Color BoxColor = new Color(0.16f, 0.29f, 0.19f, 1f);
        static readonly Color PrimaryColor = new Color(0.30f, 0.70f, 0.35f, 1f);
        static readonly Color NormalColor = new Color(0.25f, 0.45f, 0.30f, 1f);
        static readonly Color LockedColor = new Color(0.20f, 0.28f, 0.22f, 1f);
        static readonly Color GoldColor = new Color(1f, 0.84f, 0.29f, 1f);
        const string GoldHex = "#FFD54A";
        const string DimStarHex = "#587A5E";

        // ---------- Đối tượng UI ----------
        Font uiFont;
        Canvas canvas;
        GameAudio gameAudio;

        RectTransform menuPanel;
        Button playButton;
        Text starsTotalText;
        Button soundMenuButton;

        RectTransform levelsPanel;
        RectTransform levelsContent;

        RectTransform hudRoot;
        Text ruleText;
        Text levelText;
        Text fenceText;
        Button undoButton;
        Button redoButton;
        Button hintButton;

        RectTransform pausePanel;
        Button soundPauseButton;

        RectTransform winPanel;
        Text winTitle;
        Text winStars;
        Text winInfo;
        Text winNewBest;
        Button nextButton;

        Rect lastSafeArea;
        Coroutine flashRoutine;

        // ---------- Vòng đời ----------

        void Awake()
        {
            if (game == null) game = FindFirstObjectByType<GameController>();
            if (game == null)
            {
                Debug.LogError("GameUI cần một GameController trong scene.", this);
                enabled = false;
                return;
            }

            // GameController.Start chạy sau mọi Awake nên giá trị này kịp có hiệu lực.
            game.AutoStart = false;

            uiFont = ResolveFont();

            // Âm thanh: dùng GameAudio đã gắn sẵn nếu có, không thì tự thêm (âm mặc định tạo bằng code).
            gameAudio = GetComponent<GameAudio>();
            if (gameAudio == null) gameAudio = gameObject.AddComponent<GameAudio>();
            gameAudio.Bind(game);

            EnsureEventSystem();
            BuildCanvas();
            BuildMenu();
            BuildLevels();
            BuildHud();
            BuildPause();
            BuildWin();
        }

        void Start()
        {
            if (game == null) return;

            game.LevelStarted += OnLevelStarted;
            game.FenceCountChanged += OnFenceCountChanged;
            game.UndoStateChanged += RefreshButtons;
            game.LevelCompleted += OnLevelCompleted;
            game.FenceLimitHit += OnFenceLimitHit;

            ApplySafeArea();
            ShowMenu();
        }

        void OnDestroy()
        {
            if (game == null) return;

            game.LevelStarted -= OnLevelStarted;
            game.FenceCountChanged -= OnFenceCountChanged;
            game.UndoStateChanged -= RefreshButtons;
            game.LevelCompleted -= OnLevelCompleted;
            game.FenceLimitHit -= OnFenceLimitHit;
        }

        void Update()
        {
            if (Screen.safeArea != lastSafeArea) ApplySafeArea();

#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) OnEscape();
#endif
        }

        // ---------- Điều hướng màn hình ----------

        void SetScreen(bool menu = false, bool levels = false, bool hud = false, bool pause = false, bool win = false)
        {
            menuPanel.gameObject.SetActive(menu);
            levelsPanel.gameObject.SetActive(levels);
            hudRoot.gameObject.SetActive(hud);
            pausePanel.gameObject.SetActive(pause);
            winPanel.gameObject.SetActive(win);
        }

        void ShowMenu()
        {
            if (game.State != GameState.Menu) game.EnterMenu();

            var label = playButton.GetComponentInChildren<Text>();
            label.text = game.Save.TotalStars > 0 ? "Tiếp tục" : "Chơi";

            int maxStars = game.Levels.Count * 3;
            starsTotalText.text = $"Tổng số sao: <color={GoldHex}>{game.Save.TotalStars}</color> / {maxStars}";

            RefreshSoundButtons();
            SetScreen(menu: true);
        }

        void ShowLevels()
        {
            if (game.State != GameState.Menu) game.EnterMenu();

            RebuildLevelButtons();
            SetScreen(levels: true);
        }

        void OnEscape()
        {
            if (game.State == GameState.Playing)
            {
                if (pausePanel.gameObject.activeSelf) OnResumeClicked();
                else OnMenuClicked();
            }
            else if (levelsPanel.gameObject.activeSelf)
            {
                ShowMenu();
            }
            else if (menuPanel.gameObject.activeSelf && HubAvailable)
            {
                OnHubClicked();
            }
        }

        // ---------- Xử lý nút ----------

        bool HubAvailable => !string.IsNullOrEmpty(hubSceneName) && Application.CanStreamedLevelBeLoaded(hubSceneName);

        void OnHubClicked() => SceneManager.LoadScene(hubSceneName);

        void OnSoundClicked()
        {
            bool on = !game.Save.Data.soundOn;
            game.Save.SetSound(on);
            game.Save.Save();
            RefreshSoundButtons();
            if (on) gameAudio.PlayPlace(); // nghe thử ngay khi vừa bật lại
        }

        void RefreshSoundButtons()
        {
            string label = game.Save.Data.soundOn ? "Âm thanh: Bật" : "Âm thanh: Tắt";
            SetButtonLabel(soundMenuButton, label);
            SetButtonLabel(soundPauseButton, label);
        }

        static void SetButtonLabel(Button button, string label)
        {
            if (button == null) return;
            var text = button.GetComponentInChildren<Text>();
            if (text != null) text.text = label;
        }

        void OnPlayClicked() => game.StartLevel(game.ContinueLevelIndex);

        void OnLevelClicked(int index) => game.StartLevel(index);

        void OnMenuClicked()
        {
            if (game.State != GameState.Playing) return;
            game.SetPaused(true);
            RefreshSoundButtons();
            pausePanel.gameObject.SetActive(true);
        }

        void OnResumeClicked()
        {
            game.SetPaused(false);
            pausePanel.gameObject.SetActive(false);
        }

        void OnRestartClicked() => game.RestartLevel(); // LevelStarted sẽ tự đóng các panel

        void OnNextClicked() => game.NextLevel();

        void OnUndoClicked() => game.Undo();

        void OnRedoClicked() => game.Redo();

        void OnHintClicked() => game.UseHint();

        // ---------- Phản ứng với GameController ----------

        void OnLevelStarted(LevelData level)
        {
            SetScreen(hud: true);
            levelText.text = $"Màn {game.CurrentLevelIndex + 1}";
            // Dòng chữ hướng dẫn ở màn 1 và ở màn đầu tiên có sói
            int number = game.CurrentLevelIndex + 1;
            ruleText.text = number == 1
                ? "Chạm vào vạch vàng để đặt rào. Mỗi ô đất chỉ được có đúng 1 con cừu."
                : "Coi chừng sói! Nhốt sói và mỗi con cừu vào một ô đất riêng.";
            ruleText.gameObject.SetActive(number == 1 || number == game.WolfFromLevel);
            RefreshFenceText(game.FencesUsed, game.MaxFences);
            RefreshButtons();
        }

        void OnFenceCountChanged(int used, int max)
        {
            RefreshFenceText(used, max);
        }

        void OnFenceLimitHit()
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashFenceText());
        }

        IEnumerator FlashFenceText()
        {
            fenceText.color = new Color(1f, 0.45f, 0.40f, 1f);
            yield return new WaitForSeconds(0.45f);
            fenceText.color = Color.white;
            flashRoutine = null;
        }

        void OnLevelCompleted(LevelResult result)
        {
            winTitle.text = result.HasNextLevel ? "Hoàn thành!" : "Bạn đã qua tất cả các màn!";
            winStars.text = StarString(result.Stars);

            string info = $"Số rào: {result.FencesUsed}";
            if (result.Level.parFences > 0) info += $"    Par: {result.Level.parFences}";
            if (game.HintsUsed > 0) info += "\nĐã dùng gợi ý (tối đa 2 sao)";
            winInfo.text = info;

            winNewBest.gameObject.SetActive(result.IsNewBest);
            nextButton.gameObject.SetActive(result.HasNextLevel);

            SetScreen(hud: true, win: true);
        }

        void RefreshFenceText(int used, int max)
        {
            if (game.CurrentLevel == null) return;

            string text = $"Rào: {used}" + (max > 0 ? $"/{max}" : "");
            if (game.CurrentLevel.parFences > 0) text += $"    Par: {game.CurrentLevel.parFences}";
            fenceText.text = text;
        }

        void RefreshButtons()
        {
            if (undoButton == null) return;
            undoButton.interactable = game.InputEnabled && game.Commands.CanUndo;
            redoButton.interactable = game.InputEnabled && game.Commands.CanRedo;
            hintButton.interactable = game.InputEnabled;
        }

        string StarString(int stars)
        {
            stars = Mathf.Clamp(stars, 0, 3);
            string earned = string.Empty;
            string missing = string.Empty;
            for (int i = 0; i < stars; i++) earned += starGlyph;
            for (int i = stars; i < 3; i++) missing += starGlyph;
            return $"<color={GoldHex}>{earned}</color><color={DimStarHex}>{missing}</color>";
        }

        // ---------- Dựng giao diện ----------

        void BuildCanvas()
        {
            var go = new GameObject("GameUI Canvas");
            go.transform.SetParent(transform, false);

            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
        }

        void BuildMenu()
        {
            menuPanel = NewPanel("MenuPanel", BgColor);
            var column = NewColumn(menuPanel, 36f);

            var title = NewText(column, "Title", gameTitle, 130, GoldColor);
            Fixed(title, 900f, 260f);

            playButton = NewButton(column, "PlayButton", "Chơi", OnPlayClicked, PrimaryColor, 600f, 160f, 60);
            NewButton(column, "LevelsButton", "Chọn màn", ShowLevels, NormalColor, 600f, 160f, 60);
            soundMenuButton = NewButton(column, "SoundButton", "Âm thanh", OnSoundClicked, NormalColor, 600f, 120f, 48);
            if (HubAvailable)
                NewButton(column, "HubButton", "Danh sách game", OnHubClicked, NormalColor, 600f, 120f, 48);

            starsTotalText = NewText(column, "StarsTotal", string.Empty, 46, Color.white);
            Fixed(starsTotalText, 900f, 100f);
        }

        void BuildLevels()
        {
            levelsPanel = NewPanel("LevelsPanel", BgColor);

            var title = NewText(levelsPanel, "Title", "Chọn màn", 80, GoldColor);
            var titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -70f);
            titleRect.sizeDelta = new Vector2(0f, 140f);

            // Vùng cuộn chứa lưới nút level.
            var scrollRect = NewRect("Scroll", levelsPanel);
            Stretch(scrollRect, new Vector2(40f, 240f), new Vector2(-40f, -230f));
            var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();

            var viewport = NewRect("Viewport", scrollRect);
            Stretch(viewport);
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f); // trong suốt nhưng vẫn nhận thao tác kéo
            viewport.gameObject.AddComponent<RectMask2D>();

            levelsContent = NewRect("Content", viewport);
            levelsContent.anchorMin = new Vector2(0f, 1f);
            levelsContent.anchorMax = new Vector2(1f, 1f);
            levelsContent.pivot = new Vector2(0.5f, 1f);
            levelsContent.anchoredPosition = Vector2.zero;
            levelsContent.sizeDelta = Vector2.zero;

            var grid = levelsContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(170f, 190f);
            grid.spacing = new Vector2(22f, 22f);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.padding = new RectOffset(10, 10, 10, 10);

            var fitter = levelsContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = levelsContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var back = NewButton(levelsPanel, "BackButton", "Quay lại", ShowMenu, NormalColor, 520f, 130f, 52);
            var backRect = back.GetComponent<RectTransform>();
            backRect.anchorMin = new Vector2(0.5f, 0f);
            backRect.anchorMax = new Vector2(0.5f, 0f);
            backRect.pivot = new Vector2(0.5f, 0f);
            backRect.anchoredPosition = new Vector2(0f, 70f);
            backRect.sizeDelta = new Vector2(520f, 130f);
        }

        void RebuildLevelButtons()
        {
            for (int i = levelsContent.childCount - 1; i >= 0; i--)
                Destroy(levelsContent.GetChild(i).gameObject);

            for (int i = 0; i < game.Levels.Count; i++)
            {
                int index = i; // bắt biến cho lambda
                bool unlocked = game.IsUnlocked(i);
                int stars = game.GetStars(i);

                string label = unlocked && stars > 0
                    ? $"{i + 1}\n{StarString(stars)}"
                    : $"{i + 1}";

                Color color = !unlocked ? LockedColor : (stars > 0 ? NormalColor : PrimaryColor);
                var button = NewButton(levelsContent, $"Level_{i + 1}", label, () => OnLevelClicked(index), color, 170f, 190f, 54);
                button.interactable = unlocked;

                if (!unlocked)
                {
                    var text = button.GetComponentInChildren<Text>();
                    text.color = new Color(1f, 1f, 1f, 0.35f);
                }
            }
        }

        void BuildHud()
        {
            hudRoot = NewRect("HudRoot", canvas.transform);
            Stretch(hudRoot);
            hudRoot.gameObject.SetActive(false);

            // Thanh trên: tên màn, số rào, nút Menu.
            var top = NewRect("TopBar", hudRoot);
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = new Vector2(1f, 1f);
            top.pivot = new Vector2(0.5f, 1f);
            top.anchoredPosition = Vector2.zero;
            top.sizeDelta = new Vector2(0f, 140f);
            ConfigureRow(top, 20f, new RectOffset(30, 30, 20, 20));

            levelText = NewText(top, "LevelText", string.Empty, 52, Color.white, TextAnchor.MiddleLeft);
            Fixed(levelText, 270f, 100f);

            fenceText = NewText(top, "FenceText", string.Empty, 42, Color.white, TextAnchor.MiddleCenter);
            var fenceLayout = fenceText.gameObject.AddComponent<LayoutElement>();
            fenceLayout.flexibleWidth = 1f;
            fenceLayout.preferredHeight = 100f;

            NewButton(top, "MenuButton", "Menu", OnMenuClicked, NormalColor, 220f, 100f, 44);

            // Dòng nhắc luật, nằm ngay dưới thanh trên
            ruleText = NewText(hudRoot, "RuleText", "Coi chừng sói! Nhốt sói và mỗi con cừu vào một ô đất riêng.", 40, GoldColor);
            var rule = ruleText.rectTransform;
            rule.anchorMin = new Vector2(0f, 1f);
            rule.anchorMax = new Vector2(1f, 1f);
            rule.pivot = new Vector2(0.5f, 1f);
            rule.anchoredPosition = new Vector2(0f, -140f);
            rule.sizeDelta = new Vector2(-60f, 120f);

            // Thanh dưới: Undo, Redo, Chơi lại, Gợi ý.
            var bottom = NewRect("BottomBar", hudRoot);
            bottom.anchorMin = new Vector2(0f, 0f);
            bottom.anchorMax = new Vector2(1f, 0f);
            bottom.pivot = new Vector2(0.5f, 0f);
            bottom.anchoredPosition = Vector2.zero;
            bottom.sizeDelta = new Vector2(0f, 180f);
            ConfigureRow(bottom, 20f, new RectOffset(20, 20, 30, 30));

            undoButton = NewButton(bottom, "UndoButton", "Undo", OnUndoClicked, NormalColor, 230f, 120f, 44);
            redoButton = NewButton(bottom, "RedoButton", "Redo", OnRedoClicked, NormalColor, 230f, 120f, 44);
            NewButton(bottom, "RestartButton", "Chơi lại", OnRestartClicked, NormalColor, 230f, 120f, 40);
            hintButton = NewButton(bottom, "HintButton", "Gợi ý", OnHintClicked, PrimaryColor, 230f, 120f, 44);
        }

        void BuildPause()
        {
            pausePanel = NewPanel("PausePanel", DimColor);
            var box = NewBox(pausePanel, 780f, 1060f);

            var title = NewText(box, "Title", "Tạm dừng", 70, GoldColor);
            Fixed(title, 680f, 120f);

            NewButton(box, "ResumeButton", "Tiếp tục", OnResumeClicked, PrimaryColor, 640f, 130f, 52);
            NewButton(box, "RestartButton", "Chơi lại", OnRestartClicked, NormalColor, 640f, 130f, 52);
            NewButton(box, "LevelsButton", "Chọn màn", ShowLevels, NormalColor, 640f, 130f, 52);
            soundPauseButton = NewButton(box, "SoundButton", "Âm thanh", OnSoundClicked, NormalColor, 640f, 130f, 48);
            NewButton(box, "MenuButton", "Về menu", ShowMenu, NormalColor, 640f, 130f, 52);
        }

        void BuildWin()
        {
            winPanel = NewPanel("WinPanel", DimColor);
            var box = NewBox(winPanel, 820f, 1100f);

            winTitle = NewText(box, "Title", "Hoàn thành!", 64, GoldColor);
            Fixed(winTitle, 720f, 150f);

            winStars = NewText(box, "Stars", string.Empty, 150, Color.white);
            Fixed(winStars, 720f, 200f);

            winInfo = NewText(box, "Info", string.Empty, 40, Color.white);
            Fixed(winInfo, 720f, 130f);

            winNewBest = NewText(box, "NewBest", "Kỷ lục mới!", 44, GoldColor);
            Fixed(winNewBest, 720f, 70f);

            nextButton = NewButton(box, "NextButton", "Màn tiếp theo", OnNextClicked, PrimaryColor, 680f, 140f, 54);
            NewButton(box, "ReplayButton", "Chơi lại", OnRestartClicked, NormalColor, 680f, 120f, 48);
            NewButton(box, "LevelsButton", "Chọn màn", ShowLevels, NormalColor, 680f, 120f, 48);
        }

        // ---------- Hàm dựng phần tử ----------

        Font ResolveFont()
        {
            if (font != null) return font;

            var builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin == null) builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return builtin;
        }

        static void EnsureEventSystem()
        {
            var eventSystem = FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var go = new GameObject("EventSystem");
                eventSystem = go.AddComponent<EventSystem>();
            }

#if ENABLE_INPUT_SYSTEM
            // Dự án dùng Input System: module cũ (StandaloneInputModule) sẽ báo lỗi nên thay bằng module mới.
            var legacy = eventSystem.GetComponent<StandaloneInputModule>();
            if (legacy != null) Destroy(legacy);

            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                var module = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }
#else
            if (eventSystem.GetComponent<BaseInputModule>() == null)
                eventSystem.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        static RectTransform NewRect(string objectName, Transform parent)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        static void Stretch(RectTransform rect, Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        static void Fixed(Component component, float width, float height)
        {
            var layout = component.GetComponent<LayoutElement>();
            if (layout == null) layout = component.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = height;
        }

        static Image NewImage(string objectName, Transform parent, Color color)
        {
            var rect = NewRect(objectName, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        RectTransform NewPanel(string objectName, Color color)
        {
            var image = NewImage(objectName, canvas.transform, color);
            Stretch(image.rectTransform);
            image.gameObject.SetActive(false);
            return image.rectTransform;
        }

        Text NewText(Transform parent, string objectName, string content, int size, Color color,
                     TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var rect = NewRect(objectName, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = uiFont;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.supportRichText = true;
            text.raycastTarget = false; // chữ không chặn thao tác chạm xuống bàn chơi
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        Button NewButton(Transform parent, string objectName, string label, UnityAction onClick,
                         Color color, float width, float height, int fontSize)
        {
            var image = NewImage(objectName, parent, color);
            Fixed(image, width, height);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            var text = NewText(image.transform, "Label", label, fontSize, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        static void ConfigureRow(RectTransform rect, float spacing, RectOffset padding)
        {
            var row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = spacing;
            row.padding = padding;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
        }

        static RectTransform NewColumn(Transform parent, float spacing)
        {
            var rect = NewRect("Column", parent);
            Stretch(rect);

            var column = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childAlignment = TextAnchor.MiddleCenter;
            column.spacing = spacing;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = false;
            column.childForceExpandHeight = false;
            return rect;
        }

        RectTransform NewBox(Transform parent, float width, float height)
        {
            var image = NewImage("Box", parent, BoxColor);
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);

            var column = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childAlignment = TextAnchor.MiddleCenter;
            column.spacing = 26f;
            column.padding = new RectOffset(40, 40, 40, 40);
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = false;
            column.childForceExpandHeight = false;
            return rect;
        }

        // ---------- Vùng an toàn (tai thỏ, góc bo tròn) ----------

        void ApplySafeArea()
        {
            lastSafeArea = Screen.safeArea;
            if (hudRoot == null || Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 min = lastSafeArea.position;
            Vector2 max = lastSafeArea.position + lastSafeArea.size;
            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;

            hudRoot.anchorMin = min;
            hudRoot.anchorMax = max;
            hudRoot.offsetMin = Vector2.zero;
            hudRoot.offsetMax = Vector2.zero;
        }
    }
}