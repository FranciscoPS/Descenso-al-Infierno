using System.Collections.Generic;
using DescensoCartas3D.Combat;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// The threshold marks on the Judge's health bar (DAI-42, AC-1, AC-2 and AC-4): which marks the thresholds give, where
    /// each one sits along the bar, which one is drawn on top where two coincide, and when the health on screen has crossed one.
    /// </summary>
    public class ThresholdMarkTests
    {
        private const float AnchorTolerance = 0.0001f;

        private static List<ThresholdMark> Build(int[] rewardPercents, float[] phaseFractions)
        {
            var marks = new List<ThresholdMark>();
            ThresholdMarks.Build(rewardPercents, phaseFractions, marks);
            return marks;
        }

        [Test]
        public void RewardsAt80_60_40_20AndPhaseAt50_PlaceFiveMarksAtTheirPercent()
        {
            // Arrange
            int[] rewards = { 80, 60, 40, 20 };
            float[] phases = { 0.5f };
            float[] expectedAnchors = { 0.8f, 0.6f, 0.4f, 0.2f, 0.5f };

            // Act
            List<ThresholdMark> marks = Build(rewards, phases);

            // Assert
            Assert.That(marks.Count, Is.EqualTo(expectedAnchors.Length));
            for (int i = 0; i < expectedAnchors.Length; i++)
                Assert.That(ThresholdMarks.AnchorX(marks[i].Percent), Is.EqualTo(expectedAnchors[i]).Within(AnchorTolerance), $"mark {i}");
            for (int i = 0; i < rewards.Length; i++)
                Assert.That(marks[i].Kind, Is.EqualTo(ThresholdMarkKind.Reward), $"mark {i}");
            Assert.That(marks[rewards.Length].Kind, Is.EqualTo(ThresholdMarkKind.Phase));
            Assert.That(marks.TrueForAll(mark => !mark.OverReward), Is.True, "Nothing coincides: every arrow stays on its line.");
        }

        [Test]
        public void PhaseAtTheSamePercentAsAReward_IsDrawnOverTheRewardMark()
        {
            // Arrange: the phase threshold (50 %) lands on a reward threshold
            int[] rewards = { 80, 50, 20 };
            float[] phases = { 0.5f };

            // Act
            List<ThresholdMark> marks = Build(rewards, phases);

            // Assert: both marks sit at the same x and the phase one comes later, so it is drawn on top
            int rewardIndex = marks.FindIndex(mark => mark.Kind == ThresholdMarkKind.Reward && mark.Percent == 50f);
            int phaseIndex = marks.FindIndex(mark => mark.Kind == ThresholdMarkKind.Phase);
            Assert.That(rewardIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(phaseIndex, Is.GreaterThan(rewardIndex));
            Assert.That(ThresholdMarks.AnchorX(marks[phaseIndex].Percent), Is.EqualTo(ThresholdMarks.AnchorX(marks[rewardIndex].Percent)));
        }

        [Test]
        public void PhasesSharingAPercentWithAReward_RaiseTheirArrowOverTheRewardOne()
        {
            // Arrange: 50 % is shared, and so is 30 %, although 0.3f * 100 is 30.000001 before it is rounded
            int[] rewards = { 80, 50, 30 };
            float[] phases = { 0.5f, 0.3f };

            // Act
            List<ThresholdMark> marks = Build(rewards, phases);

            // Assert: the three rewards keep their arrow on the bar; both phases raise theirs
            Assert.That(marks.ConvertAll(mark => mark.OverReward), Is.EqualTo(new[] { false, false, false, true, true }));
        }

        [Test]
        public void ChangedRewardThresholds75_50_25_GiveThreeRewardMarksAtThoseAnchors()
        {
            // Arrange
            int[] rewards = { 75, 50, 25 };
            float[] expectedAnchors = { 0.75f, 0.5f, 0.25f };

            // Act
            List<ThresholdMark> marks = Build(rewards, System.Array.Empty<float>());

            // Assert
            Assert.That(marks.Count, Is.EqualTo(3));
            for (int i = 0; i < expectedAnchors.Length; i++)
            {
                Assert.That(marks[i].Kind, Is.EqualTo(ThresholdMarkKind.Reward), $"mark {i}");
                Assert.That(ThresholdMarks.AnchorX(marks[i].Percent), Is.EqualTo(expectedAnchors[i]).Within(AnchorTolerance), $"mark {i}");
            }
        }

        [Test]
        public void HealthExactlyAtTheThreshold_CountsAsCrossed()
        {
            // Arrange
            const float threshold = 80f;

            // Act
            bool crossed = ThresholdMarks.IsCrossed(shownPercent: 80f, thresholdPercent: threshold);

            // Assert
            Assert.That(crossed, Is.True);
        }

        [Test]
        public void HealthJustAboveTheThreshold_IsNotCrossed()
        {
            // Arrange
            const float threshold = 80f;

            // Act
            bool crossed = ThresholdMarks.IsCrossed(shownPercent: 80.01f, thresholdPercent: threshold);

            // Assert
            Assert.That(crossed, Is.False);
        }

        [Test]
        public void EmptyLists_GiveNoMarks()
        {
            // Arrange
            int[] noRewards = System.Array.Empty<int>();
            float[] noPhases = System.Array.Empty<float>();

            // Act
            List<ThresholdMark> marks = Build(noRewards, noPhases);

            // Assert
            Assert.That(marks, Is.Empty);
        }
    }
}
