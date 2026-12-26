using System;
using System.Collections.Generic;

namespace RaoCuu.Core
{
    public enum EdgeKind { Vertical, Horizontal }

    /// <summary>
    /// Một cạnh trên lưới.
    /// Vertical (X, Y): rào dọc nằm ở cạnh TRÁI của ô (X, Y). X từ 0..Width, Y từ 0..Height-1.
    /// Horizontal (X, Y): rào ngang nằm ở cạnh DƯỚI của ô (X, Y). X từ 0..Width-1, Y từ 0..Height.
    /// </summary>
    public readonly struct Edge : IEquatable<Edge>
    {
        public readonly EdgeKind Kind;
        public readonly int X;
        public readonly int Y;

        public Edge(EdgeKind kind, int x, int y) { Kind = kind; X = x; Y = y; }

        public bool Equals(Edge o) => Kind == o.Kind && X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is Edge e && Equals(e);
        public override int GetHashCode() => HashCode.Combine((int)Kind, X, Y);
        public override string ToString() => $"{Kind}({X},{Y})";
    }

    /// <summary>Kết quả phân tích: mỗi ô thuộc vùng nào, mỗi vùng có bao nhiêu cừu.</summary>
    public sealed class RegionResult
    {
        /// <summary>RegionOf[x, y] = id của vùng chứa ô (x, y).</summary>
        public int[,] RegionOf { get; }

        /// <summary>SheepPerRegion[id] = số cừu trong vùng đó.</summary>
        public IReadOnlyList<int> SheepPerRegion { get; }

        public int RegionCount => SheepPerRegion.Count;

        /// <summary>Thắng khi mọi vùng có đúng 1 cừu.</summary>
        public bool IsSolved { get; }

        public RegionResult(int[,] regionOf, List<int> sheepPerRegion)
        {
            RegionOf = regionOf;
            SheepPerRegion = sheepPerRegion;

            bool ok = sheepPerRegion.Count > 0;
            for (int i = 0; i < sheepPerRegion.Count; i++)
            {
                if (sheepPerRegion[i] != 1) { ok = false; break; }
            }
            IsSolved = ok;
        }
    }

    /// <summary>
    /// Dữ liệu và luật của màn chơi. Không phụ thuộc UnityEngine nên test và dùng lại
    /// cho trình sinh level rất dễ.
    /// </summary>
    public sealed class BoardModel
    {
        public int Width { get; }
        public int Height { get; }

        /// <summary>Số rào đang đặt (không tính rào viền).</summary>
        public int FenceCount { get; private set; }

        public int SheepCount { get; }

        /// <summary>Bắn ra mỗi khi một rào thực sự thay đổi.</summary>
        public event Action Changed;

        /// <summary>Bắn ra khi một con cừu bước sang ô khác (ô cũ, ô mới).</summary>
        public event Action<(int x, int y), (int x, int y)> SheepMoved;

        readonly HashSet<(int x, int y)> wolves = new HashSet<(int x, int y)>();

        // Đánh dấu mọi con vật (cả cừu lẫn sói): luật thắng là mỗi vùng đúng 1 con
        readonly bool[,] sheep;
        readonly bool[,] vFence; // [Width + 1, Height]
        readonly bool[,] hFence; // [Width, Height + 1]

        public BoardModel(int width, int height, IEnumerable<(int x, int y)> sheepCells)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            if (sheepCells == null) throw new ArgumentNullException(nameof(sheepCells));

            Width = width;
            Height = height;

            sheep = new bool[width, height];
            foreach (var (x, y) in sheepCells)
            {
                if (!InBounds(x, y)) throw new ArgumentOutOfRangeException(nameof(sheepCells));
                if (!sheep[x, y]) SheepCount++;
                sheep[x, y] = true;
            }

            vFence = new bool[width + 1, height];
            hFence = new bool[width, height + 1];

            // Viền ngoài của cánh đồng luôn có rào và không thể gỡ.
            for (int y = 0; y < height; y++)
            {
                vFence[0, y] = true;
                vFence[width, y] = true;
            }
            for (int x = 0; x < width; x++)
            {
                hFence[x, 0] = true;
                hFence[x, height] = true;
            }
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public bool HasSheep(int x, int y) => InBounds(x, y) && sheep[x, y];

        public bool IsValidEdge(Edge e) => e.Kind == EdgeKind.Vertical
            ? e.X >= 0 && e.X <= Width && e.Y >= 0 && e.Y < Height
            : e.X >= 0 && e.X < Width && e.Y >= 0 && e.Y <= Height;

        public bool IsBorder(Edge e) => e.Kind == EdgeKind.Vertical
            ? e.X == 0 || e.X == Width
            : e.Y == 0 || e.Y == Height;

        /// <summary>Cạnh hợp lệ và không phải viền thì mới bật/tắt được.</summary>
        public bool CanToggle(Edge e) => IsValidEdge(e) && !IsBorder(e);

        public bool HasFence(Edge e)
        {
            if (!IsValidEdge(e)) return false;
            return e.Kind == EdgeKind.Vertical ? vFence[e.X, e.Y] : hFence[e.X, e.Y];
        }

        /// <summary>Đặt hoặc gỡ rào. Trả về true nếu trạng thái thực sự thay đổi.</summary>
        public bool SetFence(Edge e, bool value)
        {
            if (!CanToggle(e) || HasFence(e) == value) return false;

            if (e.Kind == EdgeKind.Vertical) vFence[e.X, e.Y] = value;
            else hFence[e.X, e.Y] = value;

            FenceCount += value ? 1 : -1;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Đảo trạng thái rào. Trả về true nếu có thay đổi.</summary>
        public bool ToggleFence(Edge e) => CanToggle(e) && SetFence(e, !HasFence(e));

        public void ClearFences()
        {
            if (FenceCount == 0) return;

            for (int x = 1; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    vFence[x, y] = false;

            for (int x = 0; x < Width; x++)
                for (int y = 1; y < Height; y++)
                    hFence[x, y] = false;

            FenceCount = 0;
            Changed?.Invoke();
        }

        /// <summary>
        /// Cho cừu bước sang ô kề bên. Không đi được nếu có rào chắn hoặc ô đích đã có cừu,
        /// nên số cừu trong mỗi vùng không bao giờ đổi khi cừu di chuyển.
        /// </summary>
        public bool CanMoveSheep(int x, int y, int dx, int dy)
        {
            if (Math.Abs(dx) + Math.Abs(dy) != 1) return false;
            int nx = x + dx, ny = y + dy;
            if (!HasSheep(x, y) || !InBounds(nx, ny) || sheep[nx, ny]) return false;

            bool blocked = dx != 0
                ? vFence[dx > 0 ? x + 1 : x, y]
                : hFence[x, dy > 0 ? y + 1 : y];
            return !blocked;
        }

        public bool IsWolf(int x, int y) => wolves.Contains((x, y));

        public void MarkWolf(int x, int y)
        {
            if (HasSheep(x, y)) wolves.Add((x, y));
        }

        public bool TryMoveSheep(int x, int y, int dx, int dy)
        {
            if (!CanMoveSheep(x, y, dx, dy)) return false;
            int nx = x + dx, ny = y + dy;
            if (wolves.Remove((x, y))) wolves.Add((nx, ny));

            sheep[x, y] = false;
            sheep[nx, ny] = true;
            SheepMoved?.Invoke((x, y), (nx, ny));
            return true;
        }

        /// <summary>
        /// Chia lưới thành các vùng bằng flood-fill (hai ô kề nhau cùng vùng nếu giữa chúng
        /// không có rào), đồng thời đếm cừu trong mỗi vùng. Độ phức tạp O(Width * Height).
        /// </summary>
        public RegionResult Analyze()
        {
            var regionOf = new int[Width, Height];
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    regionOf[x, y] = -1;

            var sheepPerRegion = new List<int>();
            var stack = new Stack<(int x, int y)>();

            for (int sx = 0; sx < Width; sx++)
            {
                for (int sy = 0; sy < Height; sy++)
                {
                    if (regionOf[sx, sy] != -1) continue;

                    int id = sheepPerRegion.Count;
                    int sheepCount = 0;
                    regionOf[sx, sy] = id;
                    stack.Push((sx, sy));

                    while (stack.Count > 0)
                    {
                        var (x, y) = stack.Pop();
                        if (sheep[x, y]) sheepCount++;

                        // Rào viền luôn bật nên các chỉ số dưới đây không bao giờ vượt biên.
                        if (!vFence[x + 1, y] && regionOf[x + 1, y] == -1)
                        {
                            regionOf[x + 1, y] = id;
                            stack.Push((x + 1, y));
                        }
                        if (!vFence[x, y] && regionOf[x - 1, y] == -1)
                        {
                            regionOf[x - 1, y] = id;
                            stack.Push((x - 1, y));
                        }
                        if (!hFence[x, y + 1] && regionOf[x, y + 1] == -1)
                        {
                            regionOf[x, y + 1] = id;
                            stack.Push((x, y + 1));
                        }
                        if (!hFence[x, y] && regionOf[x, y - 1] == -1)
                        {
                            regionOf[x, y - 1] = id;
                            stack.Push((x, y - 1));
                        }
                    }

                    sheepPerRegion.Add(sheepCount);
                }
            }

            return new RegionResult(regionOf, sheepPerRegion);
        }

        public bool IsSolved() => Analyze().IsSolved;
    }
}
