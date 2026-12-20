using NUnit.Framework;
using RaoCuu.Core;

namespace RaoCuu.Tests
{
    public class BoardModelTests
    {
        static Edge V(int x, int y) => new Edge(EdgeKind.Vertical, x, y);
        static Edge H(int x, int y) => new Edge(EdgeKind.Horizontal, x, y);

        [Test]
        public void NoFences_TwoSheep_NotSolved()
        {
            var b = new BoardModel(4, 1, new[] { (0, 0), (3, 0) });
            Assert.IsFalse(b.IsSolved());
            Assert.AreEqual(1, b.Analyze().RegionCount);
        }

        [Test]
        public void FenceBetweenTwoSheep_Solved()
        {
            var b = new BoardModel(4, 1, new[] { (0, 0), (3, 0) });
            Assert.IsTrue(b.ToggleFence(V(2, 0)));
            Assert.IsTrue(b.IsSolved());
        }

        [Test]
        public void RegionWithNoSheep_NotSolved()
        {
            var b = new BoardModel(4, 1, new[] { (0, 0), (1, 0) });
            b.ToggleFence(V(2, 0)); // vùng phải: 0 cừu, vùng trái: 2 cừu
            Assert.IsFalse(b.IsSolved());
        }

        [Test]
        public void OneSheepOneRegion_Solved_WithoutFences()
        {
            var b = new BoardModel(3, 3, new[] { (0, 0) });
            Assert.IsTrue(b.IsSolved());
        }

        [Test]
        public void DanglingFence_DoesNotBreakSolution()
        {
            var b = new BoardModel(3, 3, new[] { (0, 0) });
            b.ToggleFence(V(1, 1)); // rào lơ lửng, không chia tách vùng nào
            Assert.IsTrue(b.IsSolved());
        }

        [Test]
        public void BorderFences_CannotBeToggled()
        {
            var b = new BoardModel(3, 3, new[] { (0, 0) });
            Assert.IsFalse(b.CanToggle(V(0, 0)));
            Assert.IsFalse(b.CanToggle(V(3, 2)));
            Assert.IsFalse(b.CanToggle(H(0, 0)));
            Assert.IsFalse(b.CanToggle(H(2, 3)));
            Assert.IsFalse(b.ToggleFence(V(0, 0)));
            Assert.AreEqual(0, b.FenceCount);
        }

        [Test]
        public void InvalidEdges_AreRejected()
        {
            var b = new BoardModel(3, 3, new[] { (0, 0) });
            Assert.IsFalse(b.IsValidEdge(V(4, 0)));
            Assert.IsFalse(b.IsValidEdge(V(1, 3)));
            Assert.IsFalse(b.IsValidEdge(H(3, 1)));
            Assert.IsFalse(b.IsValidEdge(H(1, 4)));
        }

        [Test]
        public void Toggle_Twice_RestoresState_AndFenceCount()
        {
            var b = new BoardModel(3, 3, new[] { (0, 0) });
            b.ToggleFence(H(1, 1));
            Assert.AreEqual(1, b.FenceCount);
            Assert.IsTrue(b.HasFence(H(1, 1)));
            b.ToggleFence(H(1, 1));
            Assert.AreEqual(0, b.FenceCount);
            Assert.IsFalse(b.HasFence(H(1, 1)));
        }

        [Test]
        public void Changed_FiresOnlyOnRealChange()
        {
            var b = new BoardModel(3, 3, new[] { (0, 0) });
            int fired = 0;
            b.Changed += () => fired++;

            b.SetFence(V(1, 0), true);   // đổi thật
            b.SetFence(V(1, 0), true);   // không đổi
            b.ToggleFence(V(0, 0));      // viền, bị từ chối
            Assert.AreEqual(1, fired);
        }

        [Test]
        public void TwoByTwo_FourSheep_NeedsFullCross()
        {
            var b = new BoardModel(2, 2, new[] { (0, 0), (1, 0), (0, 1), (1, 1) });
            b.ToggleFence(V(1, 0));
            b.ToggleFence(V(1, 1));
            Assert.IsFalse(b.IsSolved()); // còn 2 vùng, mỗi vùng 2 cừu
            b.ToggleFence(H(0, 1));
            b.ToggleFence(H(1, 1));
            Assert.IsTrue(b.IsSolved());
            Assert.AreEqual(4, b.Analyze().RegionCount);
        }

        [Test]
        public void ClearFences_RemovesAllInteriorFences()
        {
            var b = new BoardModel(3, 3, new[] { (0, 0) });
            b.ToggleFence(V(1, 0));
            b.ToggleFence(H(2, 2));
            b.ClearFences();
            Assert.AreEqual(0, b.FenceCount);
            Assert.IsFalse(b.HasFence(V(1, 0)));
            Assert.IsFalse(b.HasFence(H(2, 2)));
            Assert.IsTrue(b.HasFence(V(0, 0))); // viền vẫn còn
        }

        [Test]
        public void DuplicateSheepCells_AreCountedOnce()
        {
            var b = new BoardModel(2, 1, new[] { (0, 0), (0, 0) });
            Assert.AreEqual(1, b.SheepCount);
        }
    }
}
