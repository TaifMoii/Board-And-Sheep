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
        [Tooltip("Level bật Sheep Move: cứ sau từng này giây thì một con cừu bước đi.")]
        [SerializeField, Min(0.2f)] float sheepStepInterval = 1.2f;

        [Tooltip("Từ level này trở đi (đếm từ 1) luôn có một con sói. 0 = tắt.")]
        [SerializeField, Min(0)] int wolfFromLevel = 15;

        /// <summary>Level đầu tiên có sói (đếm từ 1), 0 = tắt.</summary>
        public int WolfFromLevel => wolfFromLevel;

        float sheepTimer;
        bool hasWolf;

        bool AnimalsMove => hasWolf || CurrentLevel.AnimalsMove;
        int stepCount;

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

        void Update()
        {
            if (!InputEnabled || Board == null || !AnimalsMove) return;

            sheepTimer += Time.deltaTime;
            if (sheepTimer < sheepStepInterval) return;
            sheepTimer = 0f;
            MoveRandomSheep();
        }

        /// <summary>
        /// Mỗi nhịp một con đi. Sói (nhịp chẵn) tiến về cừu gần nhất trong cùng vùng;
        /// cừu ở gần sói thì bỏ chạy, còn không thì đi lung tung.
        /// </summary>
        void MoveRandomSheep()
        {
            var regions = Board.Analyze().RegionOf;
            var sheep = new List<(int x, int y)>();
            var wolves = new List<(int x, int y)>();
            for (int x = 0; x < Board.Width; x++)
                for (int y = 0; y < Board.Height; y++)
                    if (Board.HasSheep(x, y)) (Board.IsWolf(x, y) ? wolves : sheep).Add((x, y));

            // Khoảng cách tới con gần nhất trong cùng vùng
            int Nearest(List<(int x, int y)> others, int x, int y)
            {
                int best = 99;
                foreach (var o in others)
                    if (regions[o.x, o.y] == regions[x, y])
                        best = Mathf.Min(best, Mathf.Abs(o.x - x) + Mathf.Abs(o.y - y));
                return best;
            }

            bool wolfTurn = wolves.Count > 0 && ++stepCount % 2 == 0;
            var movers = wolfTurn ? wolves : sheep;
            var threatened = wolfTurn ? null : sheep.FindAll(p => Nearest(wolves, p.x, p.y) <= 2);
            if (threatened != null && threatened.Count > 0) movers = threatened;

            var best = new List<(int x, int y, int dx, int dy)>();
            int bestScore = int.MinValue;
            var steps = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };

            foreach (var p in movers)
                foreach (var (dx, dy) in steps)
                {
                    if (!Board.CanMoveSheep(p.x, p.y, dx, dy)) continue;

                    int score = 0; // đi ngẫu nhiên
                    if (wolfTurn) score = -Nearest(sheep, p.x + dx, p.y + dy);
                    else if (threatened.Count > 0) score = Nearest(wolves, p.x + dx, p.y + dy);

                    if (score < bestScore) continue;
                    if (score > bestScore) best.Clear();
                    bestScore = score;
                    best.Add((p.x, p.y, dx, dy));
                }

            if (best.Count == 0) return;
            var m = best[UnityEngine.Random.Range(0, best.Count)];
            Board.TryMoveSheep(m.x, m.y, m.dx, m.dy);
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
            sheepTimer = 0f;

            Board = level.CreateBoard();

            // Con đầu tiên trong danh sách thành sói (phải đánh dấu trước khi dựng hình)
            bool wolfByNumber = wolfFromLevel > 0 && index + 1 >= wolfFromLevel && level.sheepCells.Count > 1;
            if (wolfByNumber) Board.MarkWolf(level.sheepCells[0].x, level.sheepCells[0].y);
            hasWolf = wolfByNumber || level.wolfCount > 0;
            Board.Changed += OnBoardChanged;
            view.Build(Board);
            UpdateGuide();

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
            // Lời giải mẫu tính theo vị trí cừu ban đầu nên không dùng cho level cừu di chuyển
            if (!InputEnabled || Board == null || AnimalsMove || CurrentLevel.solutionFences == null) return false;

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
            UpdateGuide();
        }

        /// <summary>Màn 1 là màn hướng dẫn: chỉ ra rào tiếp theo trong lời giải mẫu.</summary>
        void UpdateGuide()
        {
            Edge? next = null;
            if (CurrentLevelIndex == 0 && CurrentLevel.solutionFences != null)
            {
                foreach (var data in CurrentLevel.solutionFences)
                {
                    var edge = data.ToEdge();
                    if (Board.HasFence(edge)) continue;
                    next = edge;
                    break;
                }
            }
            view.SetGuideEdge(next);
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