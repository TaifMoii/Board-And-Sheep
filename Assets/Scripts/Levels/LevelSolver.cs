using System;
using System.Collections.Generic;

namespace RaoCuu.Core
{
    /// <summary>Kết quả đếm số cách chia đất hợp lệ.</summary>
    public readonly struct CountResult
    {
        /// <summary>Số cách chia tìm được, dừng đếm khi chạm giới hạn (limit).</summary>
        public readonly int SolutionCount;

        /// <summary>true nếu hết ngân sách node trước khi tìm xong, nghĩa là SolutionCount có thể thiếu.</summary>
        public readonly bool Aborted;

        public readonly int Nodes;

        public CountResult(int solutionCount, bool aborted, int nodes)
        {
            SolutionCount = solutionCount;
            Aborted = aborted;
            Nodes = nodes;
        }
    }

    /// <summary>Kết quả tìm số rào tối thiểu.</summary>
    public readonly struct MinFenceResult
    {
        /// <summary>Số rào ít nhất tìm được. Bằng upperBound nếu không tìm được cách nào tốt hơn.</summary>
        public readonly int MinFences;

        /// <summary>Cách chia (nhãn cừu của từng ô, index = x + y * width) đạt MinFences, hoặc null nếu không tốt hơn upperBound.</summary>
        public readonly int[] Labels;

        /// <summary>true nếu tìm kiếm chạy hết, tức MinFences chắc chắn là tối ưu. false nếu hết ngân sách node.</summary>
        public readonly bool Proven;

        public readonly int Nodes;

        public MinFenceResult(int minFences, int[] labels, bool proven, int nodes)
        {
            MinFences = minFences;
            Labels = labels;
            Proven = proven;
            Nodes = nodes;
        }
    }

    /// <summary>
    /// Solver cho bài toán: chia lưới thành các vùng liên thông, mỗi vùng chứa đúng 1 cừu.
    ///
    /// Mỗi ô có một "miền" (bitmask các con cừu có thể sở hữu ô đó). Một ô chỉ có thể thuộc cừu s
    /// nếu có đường đi từ cừu s tới ô đó qua các ô cũng có thể thuộc s. Solver lan truyền ràng buộc này
    /// rồi rẽ nhánh trên ô có ít lựa chọn nhất.
    ///
    /// Lưu ý: với luật chỉ có "mỗi vùng 1 cừu", số cách chia hợp lệ thường rất lớn, nên "lời giải duy nhất"
    /// hiếm khi tồn tại. Thứ có ý nghĩa hơn là số rào tối thiểu (<see cref="MinimizeFences"/>).
    /// </summary>
    public sealed class LevelSolver
    {
        public const int MaxSheep = 30;

        readonly int width;
        readonly int height;
        readonly int cellCount;
        readonly int sheepCount;
        readonly int[] sheepCell;
        readonly int[][] neighbors;
        readonly int[] edgeA;
        readonly int[] edgeB;

        // Bộ đệm dùng chung cho BFS
        readonly int[] mark;
        readonly int[] stack;
        int stamp;

        // Trạng thái tìm kiếm
        int nodes;
        int maxNodes;
        bool aborted;

        // Chế độ đếm
        int limit;
        int count;

        // Chế độ tối ưu
        int bestFences;
        int[] bestLabels;

        LevelSolver(int width, int height, IReadOnlyList<(int x, int y)> sheep)
        {
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException(nameof(width), "Kích thước lưới không hợp lệ.");
            if (sheep == null) throw new ArgumentNullException(nameof(sheep));
            if (sheep.Count < 1 || sheep.Count > MaxSheep)
                throw new ArgumentException($"Số cừu phải từ 1 đến {MaxSheep}.", nameof(sheep));

            this.width = width;
            this.height = height;
            cellCount = width * height;
            sheepCount = sheep.Count;

            sheepCell = new int[sheepCount];
            var used = new HashSet<int>();
            for (int i = 0; i < sheepCount; i++)
            {
                var (x, y) = sheep[i];
                if (x < 0 || y < 0 || x >= width || y >= height)
                    throw new ArgumentException($"Cừu ({x},{y}) nằm ngoài lưới.", nameof(sheep));
                int cell = x + y * width;
                if (!used.Add(cell))
                    throw new ArgumentException($"Hai con cừu cùng ô ({x},{y}).", nameof(sheep));
                sheepCell[i] = cell;
            }

            neighbors = new int[cellCount][];
            var pairsA = new List<int>();
            var pairsB = new List<int>();
            var list = new List<int>(4);
            for (int c = 0; c < cellCount; c++)
            {
                int x = c % width;
                int y = c / width;
                list.Clear();
                if (x > 0) list.Add(c - 1);
                if (x < width - 1) { list.Add(c + 1); pairsA.Add(c); pairsB.Add(c + 1); }
                if (y > 0) list.Add(c - width);
                if (y < height - 1) { list.Add(c + width); pairsA.Add(c); pairsB.Add(c + width); }
                neighbors[c] = list.ToArray();
            }
            edgeA = pairsA.ToArray();
            edgeB = pairsB.ToArray();

            mark = new int[cellCount];
            stack = new int[cellCount];
        }

        // ---------- API ----------

        /// <summary>
        /// Đếm số cách chia đất hợp lệ, dừng khi đạt <paramref name="limit"/> hoặc hết <paramref name="maxNodes"/>.
        /// </summary>
        public static CountResult Count(int width, int height, IReadOnlyList<(int x, int y)> sheep,
                                        int limit = 2, int maxNodes = 200000)
        {
            if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit));

            var solver = new LevelSolver(width, height, sheep)
            {
                limit = limit,
                maxNodes = maxNodes
            };
            solver.SearchCount(solver.InitialDomains());
            return new CountResult(solver.count, solver.aborted, solver.nodes);
        }

        /// <summary>
        /// Tìm cách chia dùng ÍT rào nhất (rào = cạnh giữa hai ô thuộc hai vùng khác nhau).
        /// Chỉ tìm các cách chia dùng ít hơn <paramref name="upperBound"/> rào. Truyền số rào của một
        /// lời giải đã biết để cắt tỉa mạnh.
        /// </summary>
        public static MinFenceResult MinimizeFences(int width, int height, IReadOnlyList<(int x, int y)> sheep,
                                                    int upperBound, int maxNodes = 200000)
        {
            var solver = new LevelSolver(width, height, sheep)
            {
                maxNodes = maxNodes,
                bestFences = upperBound
            };
            solver.SearchMin(solver.InitialDomains());
            return new MinFenceResult(solver.bestFences, solver.bestLabels, !solver.aborted, solver.nodes);
        }

        // ---------- Tìm kiếm ----------

        int[] InitialDomains()
        {
            var dom = new int[cellCount];
            int all = (1 << sheepCount) - 1;
            for (int c = 0; c < cellCount; c++) dom[c] = all;
            for (int i = 0; i < sheepCount; i++) dom[sheepCell[i]] = 1 << i;
            return dom;
        }

        void SearchCount(int[] dom)
        {
            if (count >= limit || aborted) return;
            if (++nodes > maxNodes) { aborted = true; return; }
            if (!Propagate(dom)) return;

            int cell = PickBranchCell(dom);
            if (cell < 0)
            {
                count++;
                return;
            }

            int mask = dom[cell];
            for (int i = 0; i < sheepCount; i++)
            {
                if ((mask & (1 << i)) == 0) continue;

                var next = (int[])dom.Clone();
                next[cell] = 1 << i;
                SearchCount(next);
                if (count >= limit || aborted) return;
            }
        }

        void SearchMin(int[] dom)
        {
            if (aborted) return;
            if (++nodes > maxNodes) { aborted = true; return; }
            if (!Propagate(dom)) return;

            // Cận dưới: số cặp ô kề nhau chắc chắn khác vùng (miền không giao nhau).
            int lower = ForcedBoundary(dom);
            if (lower >= bestFences) return;

            int cell = PickBranchCell(dom);
            if (cell < 0)
            {
                // Mọi ô đã xác định nên cận dưới chính là số rào thật.
                bestFences = lower;
                bestLabels = ExtractLabels(dom);
                return;
            }

            int mask = dom[cell];
            var candidates = new int[sheepCount];
            var votes = new int[sheepCount];
            int n = 0;
            for (int i = 0; i < sheepCount; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                candidates[n] = i;
                votes[n] = NeighbourVotes(dom, cell, i);
                n++;
            }

            // Thử trước nhãn đã có nhiều ô kề mang nhãn đó (thường cho ít rào hơn).
            for (int a = 1; a < n; a++)
            {
                int cand = candidates[a];
                int vote = votes[a];
                int b = a - 1;
                while (b >= 0 && votes[b] < vote)
                {
                    candidates[b + 1] = candidates[b];
                    votes[b + 1] = votes[b];
                    b--;
                }
                candidates[b + 1] = cand;
                votes[b + 1] = vote;
            }

            for (int j = 0; j < n; j++)
            {
                var next = (int[])dom.Clone();
                next[cell] = 1 << candidates[j];
                SearchMin(next);
                if (aborted) return;
            }
        }

        /// <summary>
        /// Lan truyền: ô c chỉ có thể thuộc cừu s nếu nối được tới cừu s qua các ô cũng có thể thuộc s.
        /// Trả về false nếu có ô hết lựa chọn (vô nghiệm).
        /// </summary>
        bool Propagate(int[] dom)
        {
            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < sheepCount; i++)
                {
                    int bit = 1 << i;

                    stamp++;
                    int top = 0;
                    int start = sheepCell[i];
                    stack[top++] = start;
                    mark[start] = stamp;

                    while (top > 0)
                    {
                        int c = stack[--top];
                        var nb = neighbors[c];
                        for (int k = 0; k < nb.Length; k++)
                        {
                            int d = nb[k];
                            if (mark[d] != stamp && (dom[d] & bit) != 0)
                            {
                                mark[d] = stamp;
                                stack[top++] = d;
                            }
                        }
                    }

                    for (int c = 0; c < cellCount; c++)
                    {
                        if ((dom[c] & bit) != 0 && mark[c] != stamp)
                        {
                            dom[c] &= ~bit;
                            if (dom[c] == 0) return false;
                            changed = true;
                        }
                    }
                }
            } while (changed);

            return true;
        }

        /// <summary>Chọn ô chưa xác định có ít lựa chọn nhất. Trả về -1 nếu mọi ô đã xác định.</summary>
        int PickBranchCell(int[] dom)
        {
            int best = -1;
            int bestSize = int.MaxValue;
            for (int c = 0; c < cellCount; c++)
            {
                int size = PopCount(dom[c]);
                if (size > 1 && size < bestSize)
                {
                    best = c;
                    bestSize = size;
                    if (size == 2) break;
                }
            }
            return best;
        }

        int ForcedBoundary(int[] dom)
        {
            int total = 0;
            for (int i = 0; i < edgeA.Length; i++)
                if ((dom[edgeA[i]] & dom[edgeB[i]]) == 0) total++;
            return total;
        }

        int NeighbourVotes(int[] dom, int cell, int sheepIndex)
        {
            int bit = 1 << sheepIndex;
            int votes = 0;
            var nb = neighbors[cell];
            for (int k = 0; k < nb.Length; k++)
                if (dom[nb[k]] == bit) votes++;
            return votes;
        }

        int[] ExtractLabels(int[] dom)
        {
            var labels = new int[cellCount];
            for (int c = 0; c < cellCount; c++)
            {
                int v = dom[c];
                int index = 0;
                while ((v & 1) == 0) { v >>= 1; index++; }
                labels[c] = index;
            }
            return labels;
        }

        static int PopCount(int v)
        {
            int c = 0;
            while (v != 0) { v &= v - 1; c++; }
            return c;
        }
    }
}
