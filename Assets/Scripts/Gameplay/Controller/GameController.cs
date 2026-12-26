using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using RaoCuu.Core;
using RaoCuu.Data;

namespace RaoCuu.Gameplay
{
    public enum GameState { Loading, Menu, Playing, Won }

    /// <summary>Kết quả một lần qua màn, gửi cho UI màn thắng.</summary>
    public readonly struct LevelResult
    {
        public readonly LevelData Level;
        public readonly int LevelIndex;
        public readonly int FencesUsed;
        public readonly int Stars;
        public readonly bool IsNewBest;
        public readonly bool HasNextLevel;

        public LevelResult(LevelData level, int levelIndex, int fencesUsed, int stars, bool isNewBest, bool hasNextLevel)
        {
            Level = level;
            LevelIndex = levelIndex;
            FencesUsed = fencesUsed;
            Stars = stars;
            IsNewBest = isNewBest;
            HasNextLevel = hasNextLevel;
        }
    }

    /// <summary>
    /// Điều phối vòng đời màn chơi: nạp level, kiểm tra thắng, undo/redo, gợi ý, lưu tiến độ.
    /// UI chỉ cần gọi các hàm public và lắng nghe các event ở đây.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        [SerializeField] BoardView view;
        [SerializeField] List<LevelData> levels = new List<LevelData>();
        [Tooltip("Bật: vào thẳng level chưa qua đầu tiên. Tắt: dùng Start Level Index.")]
        [SerializeField] bool continueFromSave = true;
        [SerializeField] int startLevelIndex;
        [Tooltip("Thời gian chờ (giây) từ lúc giải xong tới khi bắn event LevelCompleted, để kịp chạy hiệu ứng.")]
        [SerializeField] float winDelay = 0.8f;

        // ---------- Trạng thái ----------

        public BoardModel Board { get; private set; }
        public CommandStack Commands { get; } = new CommandStack();
        public SaveService Save { get; private set; }
        public GameState State { get; private set; } = GameState.Loading;
        public LevelData CurrentLevel { get; private set; }
        public int CurrentLevelIndex { get; private set; } = -1;
        public int HintsUsed { get; private set; }
        public bool IsPaused { get; private set; }

        /// <summary>false = vào menu thay vì tự chơi ngay. GameUI tự đặt false trong Awake.</summary>
        public bool AutoStart { get; set; } = true;

        /// <summary>Level chưa qua đầu tiên (hoặc level cuối nếu đã qua hết), dùng cho nút Chơi/Tiếp tục.</summary>
        public int ContinueLevelIndex => FindFirstUnfinished();

        public IReadOnlyList<LevelData> Levels => levels;
        public bool InputEnabled => State == GameState.Playing && !IsPaused;
        public int FencesUsed => Board != null ? Board.FenceCount : 0;
        public int MaxFences => CurrentLevel != null ? CurrentLevel.maxFences : 0;
        public bool CanPlaceFence => MaxFences <= 0 || FencesUsed < MaxFences;
        public bool HasNextLevel => CurrentLevelIndex >= 0 && CurrentLevelIndex + 1 < levels.Count;

        // ---------- Event cho UI và hiệu ứng ----------

        /// <summary>Một level vừa được nạp xong.</summary>
        public event Action<LevelData> LevelStarted;

        /// <summary>Số rào đã dùng đổi (đã dùng, tối đa; tối đa = 0 là không giới hạn).</summary>
        public event Action<int, int> FenceCountChanged;

        /// <summary>Undo/redo có thể dùng hay không đã đổi, để bật/tắt nút.</summary>
        public event Action UndoStateChanged;

        /// <summary>Giải xong ngay lập tức. Dùng cho hiệu ứng (pháo giấy, cừu nhảy).</summary>
        public event Action Solved;

        /// <summary>Bắn sau winDelay giây, kèm kết quả. Dùng để mở màn thắng.</summary>
        public event Action<LevelResult> LevelCompleted;

        /// <summary>Người chơi chạm giới hạn số rào.</summary>
        public event Action FenceLimitHit;

        /// <summary>Một rào gợi ý vừa được đặt.</summary>
        public event Action<Edge> HintUsed;

        // ---------- Vòng đời ----------

        void Awake()
        {
            Save = new SaveService(SaveService.DefaultPath);
            Save.Load();
            Commands.Changed += OnCommandsChanged;
        }

        void Start()
        {
            if (view == null) view = FindFirstObjectByType<BoardView>();

            if (view == null)
            {
                Debug.LogError("GameController cần một BoardView trong scene.", this);
                return;
            }

            if (levels.Count == 0)
            {
                Debug.LogError("GameController chưa có level nào. Tạo asset Level và kéo vào danh sách.", this);
                return;
            }

            if (!AutoStart)
            {
                EnterMenu();
                return;
            }

            int index = continueFromSave
                ? FindFirstUnfinished()
                : Mathf.Clamp(startLevelIndex, 0, levels.Count - 1);

            StartLevel(index);
        }

        void OnDestroy()
        {
            Commands.Changed -= OnCommandsChanged;
            if (Board != null) Board.Changed -= OnBoardChanged;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Save?.Save();
        }

        void OnApplicationQuit()
        {
            Save?.Save();
        }

        // ---------- Điều khiển level ----------

        public void StartLevel(int index)
        {
            if (index < 0 || index >= levels.Count)
            {
                Debug.LogError($"Level index {index} không tồn tại.", this);
                return;
            }

            var level = levels[index];
            if (level == null)
            {
                Debug.LogError($"Level {index} đang để trống trong danh sách Levels của GameController.", this);
                return;
            }

            if (!level.Validate(out string error))
            {
                Debug.LogError($"Level {index} ({level.name}) không hợp lệ: {error}", level);
                return;
            }

            StopAllCoroutines();
            State = GameState.Loading;
            IsPaused = false;

            if (Board != null) Board.Changed -= OnBoardChanged;
            Commands.Clear(); // State đang là Loading nên không kích hoạt kiểm tra thắng

            CurrentLevel = level;
            CurrentLevelIndex = index;
            HintsUsed = 0;

            Board = level.CreateBoard();
            Board.Changed += OnBoardChanged;
            view.Build(Board);

            State = GameState.Playing;

            LevelStarted?.Invoke(level);
            FenceCountChanged?.Invoke(0, MaxFences);
            UndoStateChanged?.Invoke();
        }

        /// <summary>Thoát về menu: dọn bàn chơi, tắt input.</summary>
        public void EnterMenu()
        {
            StopAllCoroutines();
            if (Board != null) Board.Changed -= OnBoardChanged;

            State = GameState.Menu;
            IsPaused = false;
            Commands.Clear(); // State là Menu nên không kích hoạt kiểm tra thắng

            Board = null;
            CurrentLevel = null;
            CurrentLevelIndex = -1;
            HintsUsed = 0;

            if (view != null) view.Clear();
        }

        public void RestartLevel()
        {
            if (CurrentLevelIndex >= 0) StartLevel(CurrentLevelIndex);
        }

        public void NextLevel()
        {
            if (HasNextLevel) StartLevel(CurrentLevelIndex + 1);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
        }

        public bool Undo()
        {
            return InputEnabled && Commands.Undo();
        }

        public bool Redo()
        {
            return InputEnabled && Commands.Redo();
        }

        /// <summary>
        /// Đặt một rào thuộc lời giải mẫu mà người chơi chưa đặt. Trả về false nếu không có gợi ý
        /// (level không có lời giải mẫu, đã đủ rào, hoặc chạm giới hạn rào).
        /// Dùng gợi ý thì level chỉ đạt tối đa 2 sao.
        /// </summary>
        public bool UseHint()
        {
            if (!InputEnabled || Board == null || CurrentLevel.solutionFences == null) return false;

            foreach (var data in CurrentLevel.solutionFences)
            {
                var edge = data.ToEdge();
                if (!Board.CanToggle(edge) || Board.HasFence(edge)) continue;

                if (!CanPlaceFence)
                {
                    FenceLimitHit?.Invoke();
                    return false;
                }

                Board.SetFence(edge, true);
                HintsUsed++;
                HintUsed?.Invoke(edge);
                Commands.Record(new ToggleFencesCommand(Board, true, new[] { edge }));
                return true;
            }

            return false;
        }

        /// <summary>FenceInput gọi khi người chơi cố đặt rào vượt giới hạn.</summary>
        public void NotifyFenceLimitHit()
        {
            FenceLimitHit?.Invoke();
        }

        // ---------- Tiến độ (cho màn chọn level) ----------

        public bool IsUnlocked(int index)
        {
            if (index < 0 || index >= levels.Count) return false;
            if (index == 0) return true;
            return Save.IsCompleted(levels[index - 1].levelId);
        }

        public int GetStars(int index)
        {
            if (index < 0 || index >= levels.Count) return 0;
            return Save.GetStars(levels[index].levelId);
        }

        int FindFirstUnfinished()
        {
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] != null && !Save.IsCompleted(levels[i].levelId)) return i;
            }
            return levels.Count - 1; // đã qua hết thì vào level cuối
        }

        // ---------- Kiểm tra thắng ----------

        void OnBoardChanged()
        {
            FenceCountChanged?.Invoke(Board.FenceCount, MaxFences);
        }

        void OnCommandsChanged()
        {
            UndoStateChanged?.Invoke();
            CheckWin();
        }

        void CheckWin()
        {
            // Chỉ kiểm tra khi một nét kéo kết thúc hoặc khi undo/redo, không kiểm tra giữa lúc đang kéo,
            // nên một trạng thái "vô tình đúng" giữa chừng sẽ không kết thúc màn.
            if (State != GameState.Playing || Board == null) return;
            if (!Board.IsSolved()) return;

            Complete();
        }

        void Complete()
        {
            State = GameState.Won;

            int fences = Board.FenceCount;
            int stars = CurrentLevel.GetStars(fences);
            if (HintsUsed > 0) stars = Mathf.Min(stars, 2);

            bool isNewBest = Save.RecordResult(CurrentLevel.levelId, stars, fences);
            Save.Save();

            var result = new LevelResult(CurrentLevel, CurrentLevelIndex, fences, stars, isNewBest, HasNextLevel);

            if (view != null) view.Cheer();
            Solved?.Invoke();
            StartCoroutine(RaiseCompletedAfterDelay(result));
        }

        IEnumerator RaiseCompletedAfterDelay(LevelResult result)
        {
            if (winDelay > 0f) yield return new WaitForSeconds(winDelay);
            LevelCompleted?.Invoke(result);
        }
    }
}