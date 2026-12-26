using System;
using System.Collections.Generic;
using UnityEngine;
using RaoCuu.Core;

namespace RaoCuu.Data
{
    /// <summary>Phiên bản serialize được của <see cref="Edge"/> (Edge là struct readonly nên Unity không lưu được).</summary>
    [Serializable]
    public struct EdgeData
    {
        public bool horizontal;
        public int x;
        public int y;

        public EdgeData(bool horizontal, int x, int y)
        {
            this.horizontal = horizontal;
            this.x = x;
            this.y = y;
        }

        public Edge ToEdge() => new Edge(horizontal ? EdgeKind.Horizontal : EdgeKind.Vertical, x, y);

        public static EdgeData From(Edge e) => new EdgeData(e.Kind == EdgeKind.Horizontal, e.X, e.Y);
    }

    /// <summary>Dữ liệu một màn chơi. Tạo asset: Create > Rao Cuu > Level.</summary>
    [CreateAssetMenu(menuName = "Rao Cuu/Level", fileName = "Level_001")]
    public sealed class LevelData : ScriptableObject
    {
        [Tooltip("Mã cố định dùng để lưu tiến độ. Tự điền theo tên asset lần đầu; đừng đổi sau khi phát hành.")]
        public string levelId;

        [Min(1)] public int width = 5;
        [Min(1)] public int height = 5;

        [Tooltip("Tọa độ ô có cừu, (0,0) là góc dưới trái.")]
        public List<Vector2Int> sheepCells = new List<Vector2Int>();

        [Tooltip("Số rào tối đa được dùng. 0 = không giới hạn.")]
        [Min(0)] public int maxFences = 0;

        [Tooltip("Số rào để đạt 3 sao. 0 = luôn 3 sao.")]
        [Min(0)] public int parFences = 0;

        [Tooltip("Bật: cừu tự đi lại trong bàn, rào sẽ chặn đường. Level này không có gợi ý.")]
        public bool sheepMove;

        [Tooltip("Số con đầu tiên trong Sheep Cells biến thành sói. Sói cũng phải ở ô đất riêng.")]
        [Min(0)] public int wolfCount;

        /// <summary>Level có sói luôn là level di chuyển.</summary>
        public bool AnimalsMove => sheepMove || wolfCount > 0;

        [Tooltip("Một lời giải mẫu, dùng cho gợi ý (hint) và để kiểm tra level.")]
        public List<EdgeData> solutionFences = new List<EdgeData>();

        /// <summary>Tạo model mới cho lần chơi. Gọi Validate trước nếu dữ liệu chưa chắc đúng.</summary>
        public BoardModel CreateBoard()
        {
            var cells = new List<(int x, int y)>(sheepCells.Count);
            for (int i = 0; i < sheepCells.Count; i++)
                cells.Add((sheepCells[i].x, sheepCells[i].y));
            var board = new BoardModel(width, height, cells);
            for (int i = 0; i < Mathf.Min(wolfCount, cells.Count); i++)
                board.MarkWolf(cells[i].x, cells[i].y);
            return board;
        }

        /// <summary>3 sao nếu dùng ít hơn hoặc bằng par, 2 sao nếu hơn tối đa 2 rào, còn lại 1 sao.</summary>
        public int GetStars(int fencesUsed)
        {
            if (parFences <= 0) return 3;
            if (fencesUsed <= parFences) return 3;
            if (fencesUsed <= parFences + 2) return 2;
            return 1;
        }

        public bool Validate(out string error)
        {
            if (width < 1 || height < 1)
            {
                error = "Kích thước lưới phải từ 1 trở lên.";
                return false;
            }

            if (sheepCells == null || sheepCells.Count == 0)
            {
                error = "Level chưa có con cừu nào.";
                return false;
            }

            var seen = new HashSet<Vector2Int>();
            foreach (var c in sheepCells)
            {
                if (c.x < 0 || c.y < 0 || c.x >= width || c.y >= height)
                {
                    error = $"Cừu ở ({c.x},{c.y}) nằm ngoài lưới {width}x{height}.";
                    return false;
                }
                if (!seen.Add(c))
                {
                    error = $"Có hai con cừu cùng ô ({c.x},{c.y}).";
                    return false;
                }
            }

            if (solutionFences != null && solutionFences.Count > 0)
            {
                var board = CreateBoard();
                foreach (var data in solutionFences)
                {
                    var edge = data.ToEdge();
                    if (!board.CanToggle(edge))
                    {
                        error = $"Rào lời giải không hợp lệ hoặc nằm trên viền: {edge}.";
                        return false;
                    }
                    board.SetFence(edge, true);
                }

                if (!board.IsSolved())
                {
                    error = "Lời giải mẫu không giải được level (có vùng không đúng 1 cừu).";
                    return false;
                }

                if (maxFences > 0 && board.FenceCount > maxFences)
                {
                    error = $"Lời giải dùng {board.FenceCount} rào, nhiều hơn giới hạn {maxFences}.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        [ContextMenu("Validate level")]
        void ValidateAndLog()
        {
            if (Validate(out var error)) Debug.Log($"{name}: level hợp lệ.", this);
            else Debug.LogError($"{name}: {error}", this);
        }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(levelId)) levelId = name;
            if (width < 1) width = 1;
            if (height < 1) height = 1;
            if (maxFences < 0) maxFences = 0;
            if (parFences < 0) parFences = 0;
        }
    }
}
