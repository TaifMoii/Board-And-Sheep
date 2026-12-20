using System;
using System.Collections.Generic;

namespace RaoCuu.Core
{
    public sealed class GeneratorSettings
    {
        public int Width = 5;
        public int Height = 5;

        /// <summary>Số cừu (cũng là số vùng đất của lời giải gốc).</summary>
        public int SheepCount = 5;

        /// <summary>Vùng nhỏ nhất của lời giải gốc, tính theo ô. Đặt 2 để tránh cừu bị bao kín một mình.</summary>
        public int MinRegionSize = 2;

        /// <summary>Vùng lớn nhất. 0 = không giới hạn.</summary>
        public int MaxRegionSize = 0;

        /// <summary>
        /// 0 = các vùng lớn với tốc độ như nhau (kích thước chênh lệch nhiều).
        /// Càng cao, vùng nhỏ càng được ưu tiên lớn lên, các vùng đều nhau hơn.
        /// </summary>
        public float Balance = 0.5f;

        /// <summary>Số lần thử tạo (chia đất, đặt cừu) cho mỗi level.</summary>
        public int MaxAttempts = 40;

        /// <summary>Ngân sách node cho bước tìm số rào tối thiểu của mỗi lần thử.</summary>
        public int MaxSolveNodes = 150000;

        /// <summary>Bỏ level có số rào tối thiểu thấp hơn mức này (level quá dễ). 0 = không lọc.</summary>
        public int MinParFences = 0;

        /// <summary>Chỉ nhận level mà số rào tối thiểu đã được chứng minh là tối ưu.</summary>
        public bool RequireProvenPar = false;

        public void Validate()
        {
            if (Width < 2 || Height < 2) throw new ArgumentException("Lưới phải từ 2x2 trở lên.");
            if (SheepCount < 1 || SheepCount > LevelSolver.MaxSheep)
                throw new ArgumentException($"Số cừu phải từ 1 đến {LevelSolver.MaxSheep}.");
            if (MinRegionSize < 1) throw new ArgumentException("Vùng nhỏ nhất phải từ 1 ô.");
            if (SheepCount * MinRegionSize > Width * Height)
                throw new ArgumentException("Lưới quá nhỏ cho số cừu và kích thước vùng nhỏ nhất đã chọn.");
            if (MaxRegionSize != 0 && MaxRegionSize < MinRegionSize)
                throw new ArgumentException("Vùng lớn nhất không được nhỏ hơn vùng nhỏ nhất.");
            if (MaxAttempts < 1) throw new ArgumentException("Số lần thử phải từ 1 trở lên.");
        }
    }

    public sealed class GeneratedLevel
    {
        public int Width;
        public int Height;
        public List<(int x, int y)> Sheep;

        /// <summary>Một lời giải dùng ít rào nhất tìm được (mọi cạnh giữa hai vùng khác nhau).</summary>
        public List<Edge> SolutionFences;

        /// <summary>Nhãn cừu của từng ô trong lời giải (index = x + y * Width), dùng để vẽ preview.</summary>
        public int[] Labels;

        /// <summary>Số rào ít nhất tìm được. Dùng làm par (3 sao).</summary>
        public int ParFences;

        /// <summary>true nếu ParFences chắc chắn là tối ưu. false nếu solver hết ngân sách, par có thể còn cao hơn mức tối ưu thật.</summary>
        public bool ParProven;

        /// <summary>Số rào của cách chia ban đầu lúc sinh. Chênh lệch với ParFences cho biết cách làm "hiển nhiên" tệ tới đâu.</summary>
        public int InitialFences;

        public int SearchNodes;
        public int Seed;
        public int Attempts;
    }

    /// <summary>
    /// Sinh level đảm bảo giải được:
    /// 1. Chia lưới thành N vùng liên thông bằng cách mọc dần từ N hạt giống (region growing).
    /// 2. Đặt đúng 1 cừu ngẫu nhiên trong mỗi vùng, nên cách chia này luôn là một lời giải hợp lệ.
    /// 3. Dùng solver tìm số rào ít nhất, đó là par của level.
    /// </summary>
    public static class LevelGenerator
    {
        public static bool TryGenerate(GeneratorSettings settings, int seed, out GeneratedLevel level,
                                       Func<bool> isCancelled = null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            settings.Validate();

            level = null;
            var rng = new Random(seed);
            int w = settings.Width;
            int h = settings.Height;
            int k = settings.SheepCount;

            for (int attempt = 1; attempt <= settings.MaxAttempts; attempt++)
            {
                if (isCancelled != null && isCancelled()) return false;

                int[] labels = GrowPartition(w, h, k, settings, rng);
                if (labels == null) continue;

                var sheep = PlaceSheep(w, k, labels, rng);
                int initialFences = CountBoundary(w, h, labels);

                var solved = LevelSolver.MinimizeFences(w, h, sheep, initialFences, settings.MaxSolveNodes);
                int[] finalLabels = solved.Labels ?? labels;

                var fences = BoundaryEdges(w, h, finalLabels);
                int par = fences.Count;

                if (settings.MinParFences > 0 && par < settings.MinParFences) continue;
                if (settings.RequireProvenPar && !solved.Proven) continue;
                if (!Verify(w, h, sheep, fences)) continue;

                level = new GeneratedLevel
                {
                    Width = w,
                    Height = h,
                    Sheep = sheep,
                    SolutionFences = fences,
                    Labels = finalLabels,
                    ParFences = par,
                    ParProven = solved.Proven,
                    InitialFences = initialFences,
                    SearchNodes = solved.Nodes,
                    Seed = seed,
                    Attempts = attempt
                };
                return true;
            }

            return false;
        }

        // ---------- Chia đất ----------

        /// <summary>Trả về nhãn vùng của từng ô, hoặc null nếu lần thử này không đạt yêu cầu kích thước vùng.</summary>
        static int[] GrowPartition(int w, int h, int regions, GeneratorSettings s, Random rng)
        {
            int n = w * h;
            var label = new int[n];
            for (int i = 0; i < n; i++) label[i] = -1;

            // Chọn hạt giống: xáo trộn rồi lấy các ô đầu.
            var cells = new int[n];
            for (int i = 0; i < n; i++) cells[i] = i;
            for (int i = 0; i < regions; i++)
            {
                int j = i + rng.Next(n - i);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }

            var sizes = new int[regions];
            for (int r = 0; r < regions; r++)
            {
                label[cells[r]] = r;
                sizes[r] = 1;
            }

            var frontier = new List<int>[regions];
            for (int r = 0; r < regions; r++) frontier[r] = new List<int>();
            var candidates = new List<int>(regions);
            var weights = new List<double>(regions);

            int assigned = regions;
            while (assigned < n)
            {
                for (int r = 0; r < regions; r++) frontier[r].Clear();

                for (int c = 0; c < n; c++)
                {
                    int r = label[c];
                    if (r < 0) continue;
                    int x = c % w;
                    int y = c / w;
                    if (x > 0 && label[c - 1] < 0) frontier[r].Add(c - 1);
                    if (x < w - 1 && label[c + 1] < 0) frontier[r].Add(c + 1);
                    if (y > 0 && label[c - w] < 0) frontier[r].Add(c - w);
                    if (y < h - 1 && label[c + w] < 0) frontier[r].Add(c + w);
                }

                candidates.Clear();
                weights.Clear();
                double total = 0;
                for (int r = 0; r < regions; r++)
                {
                    if (frontier[r].Count == 0) continue;
                    if (s.MaxRegionSize > 0 && sizes[r] >= s.MaxRegionSize) continue;
                    double weight = Math.Pow(sizes[r], -s.Balance);
                    candidates.Add(r);
                    weights.Add(weight);
                    total += weight;
                }

                if (candidates.Count == 0) return null; // mọi vùng đã chạm giới hạn mà vẫn còn ô trống

                double roll = rng.NextDouble() * total;
                int pick = candidates.Count - 1;
                for (int i = 0; i < candidates.Count; i++)
                {
                    roll -= weights[i];
                    if (roll <= 0) { pick = i; break; }
                }

                int region = candidates[pick];
                var list = frontier[region];
                int cell = list[rng.Next(list.Count)];

                label[cell] = region;
                sizes[region]++;
                assigned++;
            }

            for (int r = 0; r < regions; r++)
                if (sizes[r] < s.MinRegionSize) return null;

            return label;
        }

        static List<(int x, int y)> PlaceSheep(int w, int regions, int[] labels, Random rng)
        {
            var cellsOfRegion = new List<int>[regions];
            for (int r = 0; r < regions; r++) cellsOfRegion[r] = new List<int>();
            for (int c = 0; c < labels.Length; c++) cellsOfRegion[labels[c]].Add(c);

            var sheep = new List<(int x, int y)>(regions);
            for (int r = 0; r < regions; r++)
            {
                var list = cellsOfRegion[r];
                int cell = list[rng.Next(list.Count)];
                sheep.Add((cell % w, cell / w));
            }
            return sheep;
        }

        // ---------- Rào ----------

        static int CountBoundary(int w, int h, int[] labels)
        {
            int total = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int c = x + y * w;
                    if (x + 1 < w && labels[c] != labels[c + 1]) total++;
                    if (y + 1 < h && labels[c] != labels[c + w]) total++;
                }
            }
            return total;
        }

        /// <summary>Mọi cạnh giữa hai ô khác vùng. Dùng đúng quy ước Edge của BoardModel.</summary>
        public static List<Edge> BoundaryEdges(int w, int h, int[] labels)
        {
            var edges = new List<Edge>();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int c = x + y * w;
                    if (x + 1 < w && labels[c] != labels[c + 1])
                        edges.Add(new Edge(EdgeKind.Vertical, x + 1, y));
                    if (y + 1 < h && labels[c] != labels[c + w])
                        edges.Add(new Edge(EdgeKind.Horizontal, x, y + 1));
                }
            }
            return edges;
        }

        /// <summary>Kiểm tra lại bằng chính luật game: đặt các rào lên BoardModel và xem có thắng không.</summary>
        static bool Verify(int w, int h, List<(int x, int y)> sheep, List<Edge> fences)
        {
            var board = new BoardModel(w, h, sheep);
            foreach (var edge in fences) board.SetFence(edge, true);
            return board.IsSolved();
        }
    }
}
