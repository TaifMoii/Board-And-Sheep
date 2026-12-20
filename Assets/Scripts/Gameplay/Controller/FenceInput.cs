using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using RaoCuu.Core;

namespace RaoCuu.Gameplay
{
    /// <summary>
    /// Đọc chuột, cảm ứng hoặc bút (qua Input System), tìm cạnh gần điểm chạm nhất và đặt/gỡ rào.
    /// Chạm một lần: bật/tắt rào ở cạnh đó. Kéo: đặt (hoặc gỡ) hàng loạt dọc đường kéo.
    /// Trạng thái của rào đầu tiên quyết định cả nét kéo là đặt hay gỡ.
    /// Cần Project Settings > Player > Active Input Handling = Input System Package (hoặc Both).
    /// </summary>
    public sealed class FenceInput : MonoBehaviour
    {
        [SerializeField] GameController game;
        [SerializeField] BoardView view;
        [SerializeField] Camera cam;

        [Tooltip("Khoảng cách tối đa từ điểm chạm tới cạnh để nhận input, tính theo ô. Tăng lên cho dễ bấm trên mobile.")]
        [SerializeField, Range(0.1f, 0.5f)] float pickThreshold = 0.3f;

        [Tooltip("Bước lấy mẫu dọc đường kéo, tính theo ô. Nhỏ hơn thì không bỏ sót cạnh khi kéo nhanh.")]
        [SerializeField, Range(0.05f, 0.3f)] float sampleStep = 0.1f;

        bool dragging;
        bool paintValue;
        bool limitNotified;
        Vector2 lastGrid;
        BoardModel strokeBoard;
        readonly List<Edge> stroke = new List<Edge>();

        static readonly Edge[] Candidates = new Edge[4];
        static readonly float[] Distances = new float[4];

        void Awake()
        {
            if (cam == null) cam = Camera.main;
        }

        void OnDisable()
        {
            if (dragging) EndStroke();
            if (view != null) view.SetHoverEdge(null);
        }

        void Update()
        {
            if (game == null || view == null || cam == null) return;

            var board = game.Board;
            var pointer = Pointer.current;
            if (board == null || pointer == null) return;

            // Màn chơi bị thay (restart, qua level) hoặc game không cho chơi nữa thì kết thúc nét kéo.
            if (dragging && (strokeBoard != board || !game.InputEnabled))
            {
                EndStroke();
            }

            Vector2 screen = pointer.position.ReadValue();
            Vector2 grid = view.WorldToGrid(cam.ScreenToWorldPoint(screen));

            if (!dragging)
            {
                UpdateHover(pointer, board, grid);

                if (game.InputEnabled && pointer.press.wasPressedThisFrame && !IsPointerOverUI())
                    BeginStroke(board, grid);
            }
            else
            {
                view.SetHoverEdge(null);
                ContinueStroke(board, grid);
                if (!pointer.press.isPressed) EndStroke();
            }
        }

        void UpdateHover(Pointer pointer, BoardModel board, Vector2 grid)
        {
            // Chỉ hiện bóng mờ với chuột. Trên cảm ứng không có "di chuột".
            if (!(pointer is Mouse) || !game.InputEnabled || IsPointerOverUI())
            {
                view.SetHoverEdge(null);
                return;
            }

            if (TryPickEdge(board, grid, pickThreshold, out var edge))
                view.SetHoverEdge(edge);
            else
                view.SetHoverEdge(null);
        }

        void BeginStroke(BoardModel board, Vector2 grid)
        {
            if (!TryPickEdge(board, grid, pickThreshold, out var first)) return;

            dragging = true;
            strokeBoard = board;
            stroke.Clear();
            limitNotified = false;
            lastGrid = grid;
            paintValue = !board.HasFence(first);

            TryApply(board, first);
        }

        void ContinueStroke(BoardModel board, Vector2 grid)
        {
            // Lấy mẫu dọc đoạn từ vị trí trước tới vị trí hiện tại để kéo nhanh vẫn không sót cạnh.
            float distance = Vector2.Distance(lastGrid, grid);
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / sampleStep));

            for (int i = 1; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(lastGrid, grid, (float)i / steps);
                if (TryPickEdge(board, p, pickThreshold, out var edge))
                    TryApply(board, edge);
            }

            lastGrid = grid;
        }

        bool TryApply(BoardModel board, Edge edge)
        {
            if (!board.CanToggle(edge) || board.HasFence(edge) == paintValue) return false;

            if (paintValue && !game.CanPlaceFence)
            {
                if (!limitNotified)
                {
                    limitNotified = true;
                    game.NotifyFenceLimitHit();
                }
                return false;
            }

            board.SetFence(edge, paintValue);
            stroke.Add(edge);
            return true;
        }

        void EndStroke()
        {
            dragging = false;

            // Mỗi nét kéo là một lệnh undo. Rào đã hiện ra trong lúc kéo nên chỉ cần ghi lại.
            if (stroke.Count > 0 && strokeBoard != null && strokeBoard == game.Board)
                game.Commands.Record(new ToggleFencesCommand(strokeBoard, paintValue, stroke));

            stroke.Clear();
            strokeBoard = null;
        }

        static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        /// <summary>
        /// Tìm cạnh có thể bật/tắt gần điểm lưới <paramref name="grid"/> nhất, trong ngưỡng cho phép.
        /// Cạnh viền bị bỏ qua nên chạm sát mép sẽ chọn cạnh bên trong gần nhất (nếu đủ gần).
        /// </summary>
        public static bool TryPickEdge(BoardModel board, Vector2 grid, float threshold, out Edge edge)
        {
            edge = default;
            if (board == null) return false;
            if (grid.x < 0f || grid.y < 0f || grid.x >= board.Width || grid.y >= board.Height) return false;

            int cx = Mathf.FloorToInt(grid.x);
            int cy = Mathf.FloorToInt(grid.y);
            float fx = grid.x - cx;
            float fy = grid.y - cy;

            Candidates[0] = new Edge(EdgeKind.Vertical, cx, cy);       // cạnh trái
            Candidates[1] = new Edge(EdgeKind.Vertical, cx + 1, cy);   // cạnh phải
            Candidates[2] = new Edge(EdgeKind.Horizontal, cx, cy);     // cạnh dưới
            Candidates[3] = new Edge(EdgeKind.Horizontal, cx, cy + 1); // cạnh trên

            Distances[0] = fx;
            Distances[1] = 1f - fx;
            Distances[2] = fy;
            Distances[3] = 1f - fy;

            float best = threshold;
            int bestIndex = -1;

            for (int i = 0; i < 4; i++)
            {
                if (!board.CanToggle(Candidates[i])) continue;
                if (Distances[i] <= best)
                {
                    best = Distances[i];
                    bestIndex = i;
                }
            }

            if (bestIndex < 0) return false;
            edge = Candidates[bestIndex];
            return true;
        }
    }
}
