using System;
using System.Collections.Generic;

namespace RaoCuu.Core
{
    /// <summary>Một thao tác có thể hoàn tác / làm lại.</summary>
    public interface ICommand
    {
        /// <summary>Thực hiện (hoặc làm lại). Trả về true nếu có gì đó thực sự thay đổi.</summary>
        bool Do();

        void Undo();
    }

    /// <summary>Ngăn xếp undo/redo. Không phụ thuộc UnityEngine.</summary>
    public sealed class CommandStack
    {
        readonly Stack<ICommand> undoStack = new Stack<ICommand>();
        readonly Stack<ICommand> redoStack = new Stack<ICommand>();

        /// <summary>Bắn ra khi ngăn xếp thay đổi (có thêm lệnh, undo, redo hoặc xóa).</summary>
        public event Action Changed;

        public bool CanUndo => undoStack.Count > 0;
        public bool CanRedo => redoStack.Count > 0;
        public int UndoCount => undoStack.Count;

        /// <summary>Chạy lệnh rồi ghi vào lịch sử. Lệnh không thay đổi gì thì bị bỏ qua.</summary>
        public bool Execute(ICommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (!command.Do()) return false;
            Push(command);
            return true;
        }

        /// <summary>
        /// Ghi vào lịch sử một lệnh đã được áp dụng sẵn (ví dụ nét kéo rào đã hiện ra
        /// trong lúc kéo ngón tay).
        /// </summary>
        public void Record(ICommand alreadyApplied)
        {
            if (alreadyApplied == null) throw new ArgumentNullException(nameof(alreadyApplied));
            Push(alreadyApplied);
        }

        public bool Undo()
        {
            if (!CanUndo) return false;
            var command = undoStack.Pop();
            command.Undo();
            redoStack.Push(command);
            Changed?.Invoke();
            return true;
        }

        public bool Redo()
        {
            if (!CanRedo) return false;
            var command = redoStack.Pop();
            command.Do();
            undoStack.Push(command);
            Changed?.Invoke();
            return true;
        }

        public void Clear()
        {
            if (undoStack.Count == 0 && redoStack.Count == 0) return;
            undoStack.Clear();
            redoStack.Clear();
            Changed?.Invoke();
        }

        void Push(ICommand command)
        {
            undoStack.Push(command);
            redoStack.Clear();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Đặt hoặc gỡ một nhóm rào cùng lúc (một nét kéo = một lệnh).
    /// Danh sách cạnh chỉ gồm những cạnh thực sự đã đổi trạng thái, nên undo khôi phục chính xác.
    /// </summary>
    public sealed class ToggleFencesCommand : ICommand
    {
        readonly BoardModel board;
        readonly bool value;
        readonly List<Edge> edges;

        public IReadOnlyList<Edge> Edges => edges;

        /// <param name="board">Màn chơi.</param>
        /// <param name="value">true = đã đặt rào, false = đã gỡ rào.</param>
        /// <param name="edgesAlreadyChanged">Các cạnh đã đổi trạng thái.</param>
        public ToggleFencesCommand(BoardModel board, bool value, IEnumerable<Edge> edgesAlreadyChanged)
        {
            this.board = board ?? throw new ArgumentNullException(nameof(board));
            this.value = value;
            edges = new List<Edge>(edgesAlreadyChanged ?? throw new ArgumentNullException(nameof(edgesAlreadyChanged)));
        }

        public bool Do()
        {
            bool any = false;
            for (int i = 0; i < edges.Count; i++)
                any |= board.SetFence(edges[i], value);
            return any;
        }

        public void Undo()
        {
            for (int i = edges.Count - 1; i >= 0; i--)
                board.SetFence(edges[i], !value);
        }
    }
}
