using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>What a threshold mark on the Judge's health bar stands for (DAI-42).</summary>
    internal enum ThresholdMarkKind
    {
        /// <summary>The health at which the Judge's fall offers an item: the gold mark.</summary>
        Reward,
        /// <summary>The health at which the Judge enters a later phase: the red mark.</summary>
        Phase
    }

    /// <summary>One threshold on the Judge's bar: where it sits, as a percent of his maximum health, and what it stands for.</summary>
    internal readonly struct ThresholdMark
    {
        public ThresholdMark(float percent, ThresholdMarkKind kind, bool overReward)
        {
            Percent = percent;
            Kind = kind;
            OverReward = overReward;
        }

        /// <summary>Percent of the maximum health (0 to 100) at which the threshold opens.</summary>
        public float Percent { get; }

        public ThresholdMarkKind Kind { get; }

        /// <summary>A phase that shares its percentage with a reward: its arrow goes over the reward's, so both colours are seen.</summary>
        public bool OverReward { get; }
    }

    /// <summary>
    /// The rules of the threshold marks on the Judge's health bar, with no Unity objects: which marks there are, in which
    /// order they are drawn, where each one sits along the bar and when the health on screen has crossed it. The plate
    /// (<see cref="CombatCardStatusUI"/>) only paints what this says; the thresholds themselves come from the data (the
    /// controller's reward thresholds and the phases of the boss) and are never copied here.
    /// </summary>
    internal static class ThresholdMarks
    {
        /// <summary>
        /// Rewrites <paramref name="marks"/> with one mark per threshold, in draw order (a later mark is drawn over an earlier
        /// one): the reward marks first, in the order given, then the phase marks, so where a phase and a reward share a
        /// percentage the phase mark lies on top, with its arrow raised over the reward's.
        /// </summary>
        /// <param name="rewardPercents">Reward thresholds as a percent of maximum health (80, 60...).</param>
        /// <param name="phaseFractions">Phase thresholds as a fraction of maximum health (0.5 for 50 %).</param>
        /// <param name="marks">Receives the marks; whatever it held is dropped.</param>
        internal static void Build(IReadOnlyList<int> rewardPercents, IReadOnlyList<float> phaseFractions, List<ThresholdMark> marks)
        {
            marks.Clear();
            for (int i = 0; i < rewardPercents.Count; i++)
                marks.Add(new ThresholdMark(rewardPercents[i], ThresholdMarkKind.Reward, false));

            for (int i = 0; i < phaseFractions.Count; i++)
            {
                float percent = PhasePercent(phaseFractions[i]);
                bool shared = false;
                for (int j = 0; j < rewardPercents.Count; j++) shared |= rewardPercents[j] == percent;
                marks.Add(new ThresholdMark(percent, ThresholdMarkKind.Phase, shared));
            }
        }

        /// <summary>
        /// A fraction like 0.3f is not exactly 0.3: the percent is rounded to a thousandth so a bar sitting on the threshold
        /// counts as crossed, and a reward at 30 % as sharing it, instead of missing them by the float noise.
        /// </summary>
        private static float PhasePercent(float fraction) => (float)System.Math.Round(fraction * 100.0, 3);

        /// <summary>
        /// Horizontal anchor (0 = start of the bar, 1 = its end) of a mark at <paramref name="percent"/>. The plate's
        /// container is as wide as the bar and sits to its left by the fill's right margin, so this is where the edge of the
        /// fill is when the health is that percent. A threshold outside 0 to 100 stays at the nearest end of the bar.
        /// </summary>
        internal static float AnchorX(float percent) => Mathf.Clamp01(percent / 100f);

        /// <summary>
        /// The health on screen (<paramref name="shownPercent"/>, a percent of the maximum) has reached the threshold. It is the
        /// rule of the reward tracker, so a bar that sits exactly on the threshold counts as crossed.
        /// </summary>
        internal static bool IsCrossed(float shownPercent, float thresholdPercent) => shownPercent <= thresholdPercent;
    }
}
