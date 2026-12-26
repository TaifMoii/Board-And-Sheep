using System.Collections.Generic;
using NUnit.Framework;
using RaoCuu.Core;

namespace RaoCuu.Tests
{
    public class LevelSolverTests
    {
        static List<(int x, int y)> Sheep(params (int x, int y)[] cells) => new List<(int x, int y)>(cells);

        [Test]
        public void Count_OneSheep_HasExactlyOneSolution()
        {
            var r = LevelSolver.Count(3, 3, Sheep((1, 1)), 10);
            Assert.AreEqual(1, r.SolutionCount);
            Assert.IsFalse(r.Aborted);
        }

        [Test]
        public void Count_FourSheepOnFourCells_HasOneSolution()
        {
            var r = LevelSolver.Count(2, 2, Sheep((0, 0), (1, 0), (0, 1), (1, 1)), 10);
            Assert.AreEqual(1, r.SolutionCount);
        }

        [Test]
        public void Count_RowOfFour_SheepAtEnds_HasThreeSolutions()
        {
            // A={0}, A={0,1}, A={0,1,2}: ba cách đặt một đường cắt.
            var r = LevelSolver.Count(4, 1, Sheep((0, 0), (3, 0)), 10);
            Assert.AreEqual(3, r.SolutionCount);
        }

        [Test]
        public void Count_DiagonalSheepInTwoByTwo_HasFourSolutions()
        {
            var r = LevelSolver.Count(2, 2, Sheep((0, 0), (1, 1)), 10);
            Assert.AreEqual(4, r.SolutionCount);
        }

        [Test]
        public void Count_StopsAtLimit()
        {
            var r = LevelSolver.Count(4, 1, Sheep((0, 0), (3, 0)), 2);
            Assert.AreEqual(2, r.SolutionCount);
        }

        [Test]
        public void Count_AbortsWhenNodeBudgetIsTooSmall()
        {
            var r = LevelSolver.Count(5, 5, Sheep((0, 0), (4, 4), (0, 4), (4, 0)), 1000000, 5);
            Assert.IsTrue(r.Aborted);
        }

        [Test]
        public void Constructor_RejectsDuplicateOrOutOfRangeSheep()
        {
            Assert.Throws<System.ArgumentException>(() => LevelSolver.Count(3, 3, Sheep((0, 0), (0, 0))));
            Assert.Throws<System.ArgumentException>(() => LevelSolver.Count(3, 3, Sheep((3, 0))));
        }

        [Test]
        public void MinimizeFences_RowOfFour_NeedsOneFence()
        {
            var r = LevelSolver.MinimizeFences(4, 1, Sheep((0, 0), (3, 0)), 100);
            Assert.AreEqual(1, r.MinFences);
            Assert.IsTrue(r.Proven);
            Assert.IsNotNull(r.Labels);
        }

        [Test]
        public void MinimizeFences_DiagonalSheepInTwoByTwo_NeedsTwoFences()
        {
            var r = LevelSolver.MinimizeFences(2, 2, Sheep((0, 0), (1, 1)), 100);
            Assert.AreEqual(2, r.MinFences);
            Assert.IsTrue(r.Proven);
        }

        [Test]
        public void MinimizeFences_OneSheep_NeedsNoFence()
        {
            var r = LevelSolver.MinimizeFences(3, 3, Sheep((1, 1)), 100);
            Assert.AreEqual(0, r.MinFences);
        }

        [Test]
        public void MinimizeFences_NoImprovement_ReturnsUpperBoundAndNullLabels()
        {
            // Tối ưu là 1 rào, nên không có cách nào dưới 1.
            var r = LevelSolver.MinimizeFences(4, 1, Sheep((0, 0), (3, 0)), 1);
            Assert.AreEqual(1, r.MinFences);
            Assert.IsNull(r.Labels);
            Assert.IsTrue(r.Proven);
        }

        [Test]
        public void MinimizeFences_Solution_ActuallySolvesTheBoard()
        {
            var sheep = Sheep((0, 0), (2, 0), (1, 2), (3, 3));
            var r = LevelSolver.MinimizeFences(4, 4, sheep, 100);
            Assert.IsNotNull(r.Labels);

            var board = new BoardModel(4, 4, sheep);
            foreach (var e in LevelGenerator.BoundaryEdges(4, 4, r.Labels)) board.SetFence(e, true);
            Assert.IsTrue(board.IsSolved());
            Assert.AreEqual(r.MinFences, board.FenceCount);
        }
    }

    public class LevelGeneratorTests
    {
        static GeneratorSettings Settings(int w, int h, int sheep) => new GeneratorSettings
        {
            Width = w,
            Height = h,
            SheepCount = sheep
        };

        [Test]
        public void Generate_ManySeeds_AlwaysProducesSolvableLevels()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                Assert.IsTrue(LevelGenerator.TryGenerate(Settings(5, 5, 5), seed, out var level), $"seed {seed}");

                var board = new BoardModel(level.Width, level.Height, level.Sheep);
                foreach (var e in level.SolutionFences) board.SetFence(e, true);

                Assert.IsTrue(board.IsSolved(), $"seed {seed}");
                Assert.AreEqual(level.ParFences, board.FenceCount, $"seed {seed}");
                Assert.AreEqual(5, level.Sheep.Count);
            }
        }

        [Test]
        public void Generate_ParIsNeverWorseThanInitialPartition()
        {
            for (int seed = 1; seed <= 15; seed++)
            {
                Assert.IsTrue(LevelGenerator.TryGenerate(Settings(5, 5, 6), seed, out var level));
                Assert.LessOrEqual(level.ParFences, level.InitialFences);
            }
        }

        [Test]
        public void Generate_SameSeed_GivesSameLevel()
        {
            Assert.IsTrue(LevelGenerator.TryGenerate(Settings(6, 6, 7), 42, out var a));
            Assert.IsTrue(LevelGenerator.TryGenerate(Settings(6, 6, 7), 42, out var b));
            CollectionAssert.AreEqual(a.Sheep, b.Sheep);
            Assert.AreEqual(a.ParFences, b.ParFences);
        }

        [Test]
        public void Generate_SheepAreDistinctAndInRange()
        {
            Assert.IsTrue(LevelGenerator.TryGenerate(Settings(6, 6, 8), 7, out var level));
            var seen = new HashSet<(int, int)>();
            foreach (var (x, y) in level.Sheep)
            {
                Assert.IsTrue(x >= 0 && y >= 0 && x < 6 && y < 6);
                Assert.IsTrue(seen.Add((x, y)));
            }
        }

        [Test]
        public void Generate_MinParFilter_IsRespected()
        {
            var s = Settings(6, 6, 7);
            s.MinParFences = 10;
            Assert.IsTrue(LevelGenerator.TryGenerate(s, 3, out var level));
            Assert.GreaterOrEqual(level.ParFences, 10);
        }

        [Test]
        public void Generate_Cancel_ReturnsFalse()
        {
            Assert.IsFalse(LevelGenerator.TryGenerate(Settings(5, 5, 5), 1, out var level, () => true));
            Assert.IsNull(level);
        }

        [Test]
        public void Settings_Validate_RejectsImpossibleCombinations()
        {
            Assert.Throws<System.ArgumentException>(() => Settings(2, 2, 5).Validate());
            Assert.Throws<System.ArgumentException>(() => Settings(5, 5, 0).Validate());
            var s = Settings(5, 5, 5);
            s.MinRegionSize = 4; // 5 vùng x 4 ô = 20 ô, vẫn vừa lưới 25 ô
            Assert.DoesNotThrow(() => s.Validate());
            s.MinRegionSize = 6; // 30 ô, vượt lưới
            Assert.Throws<System.ArgumentException>(() => s.Validate());
        }
    }
}
