using System;
using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    public enum ItemRewardSelectionRule
    {
        GrantAll,
        ChooseOne
    }

    public enum ItemRewardSource
    {
        CombatStart,
        BossHealthMilestone
    }

    public sealed class ItemRewardOffer
    {
        private readonly CombatItemDefinition[] _options;

        public ItemRewardSource Source { get; }
        public ItemRewardSelectionRule Rule { get; }
        public IReadOnlyList<CombatItemDefinition> Options => _options;
        public int ThresholdPercent { get; }
        public int SequenceStep { get; }
        public int SequenceTotal { get; }
        public string Title => Source == ItemRewardSource.CombatStart
            ? SequenceTotal > 0
                ? $"OBJETO INICIAL {SequenceStep}/{SequenceTotal}"
                : "OBJETOS INICIALES"
            : $"RECOMPENSA {ThresholdPercent}%";
        public string Prompt => Source == ItemRewardSource.CombatStart && SequenceTotal > 0
            ? SequenceStep < SequenceTotal
                ? "Elige uno. Después aparecerá otra selección de tres objetos."
                : "Elige el último objeto para completar tu mano inicial."
            : Rule == ItemRewardSelectionRule.GrantAll
                ? "Estos tres objetos formarán tu mano inicial."
                : "Elige un objeto para agregarlo a tu mano.";

        public ItemRewardOffer(
            ItemRewardSource source,
            ItemRewardSelectionRule rule,
            IReadOnlyList<CombatItemDefinition> options,
            int thresholdPercent = 0,
            int sequenceStep = 0,
            int sequenceTotal = 0)
        {
            Source = source;
            Rule = rule;
            ThresholdPercent = thresholdPercent;
            SequenceStep = Mathf.Max(0, sequenceStep);
            SequenceTotal = Mathf.Max(0, sequenceTotal);
            int count = options?.Count ?? 0;
            _options = new CombatItemDefinition[count];
            for (int i = 0; i < count; i++) _options[i] = options[i];
        }
    }

    internal sealed class ItemRewardOfferGenerator
    {
        private readonly CombatItemDefinition[] _pool;
        private readonly IRandomSource _random;

        public ItemRewardOfferGenerator(IReadOnlyList<CombatItemDefinition> pool, IRandomSource random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            var unique = new List<CombatItemDefinition>();
            var kinds = new HashSet<CombatItemKind>();
            int count = pool?.Count ?? 0;
            for (int i = 0; i < count; i++)
            {
                CombatItemDefinition definition = pool[i];
                if (definition != null && kinds.Add(definition.Kind)) unique.Add(definition);
            }

            _pool = unique.ToArray();
        }

        public ItemRewardOffer Create(
            ItemRewardSource source,
            ItemRewardSelectionRule rule,
            int thresholdPercent = 0,
            int optionCount = 3,
            ISet<CombatItemKind> excludedKinds = null)
        {
            return CreateOffer(source, rule, thresholdPercent, optionCount, excludedKinds, 0, 0);
        }

        public ItemRewardOffer CreateInitial(
            ISet<CombatItemKind> excludedKinds,
            int sequenceStep,
            int sequenceTotal,
            int optionCount = 3)
        {
            return CreateOffer(
                ItemRewardSource.CombatStart,
                ItemRewardSelectionRule.ChooseOne,
                0,
                optionCount,
                excludedKinds,
                sequenceStep,
                sequenceTotal);
        }

        private ItemRewardOffer CreateOffer(
            ItemRewardSource source,
            ItemRewardSelectionRule rule,
            int thresholdPercent,
            int optionCount,
            ISet<CombatItemKind> excludedKinds,
            int sequenceStep,
            int sequenceTotal)
        {
            int desiredCount = Math.Min(Math.Max(0, optionCount), _pool.Length);
            var candidateList = new List<CombatItemDefinition>(_pool.Length);
            for (int i = 0; i < _pool.Length; i++)
            {
                CombatItemDefinition definition = _pool[i];
                if (excludedKinds == null || !excludedKinds.Contains(definition.Kind))
                    candidateList.Add(definition);
            }

            CombatItemDefinition[] candidates = candidateList.ToArray();
            int count = Math.Min(desiredCount, candidates.Length);
            for (int i = 0; i < count; i++)
            {
                int selected = _random.NextInclusive(i, candidates.Length - 1);
                CombatItemDefinition swap = candidates[i];
                candidates[i] = candidates[selected];
                candidates[selected] = swap;
            }

            var options = new CombatItemDefinition[count];
            Array.Copy(candidates, options, count);
            return new ItemRewardOffer(
                source,
                rule,
                options,
                thresholdPercent,
                sequenceStep,
                sequenceTotal);
        }
    }

    internal sealed class BossRewardMilestoneTracker
    {
        private readonly int[] _thresholds;
        private readonly HashSet<int> _claimed = new HashSet<int>();

        /// <summary>
        /// Thresholds are percent of the Judge's maximum health, highest first, as <see cref="CombatCatalog.RewardThresholds"/>
        /// gives them; crossings are reported in that order.
        /// </summary>
        public BossRewardMilestoneTracker(IReadOnlyList<int> thresholds)
        {
            _thresholds = new int[thresholds.Count];
            for (int i = 0; i < _thresholds.Length; i++) _thresholds[i] = thresholds[i];
        }

        public IReadOnlyList<int> CaptureCrossings(int previousHealth, int currentHealth, int maximumHealth)
        {
            var crossed = new List<int>(_thresholds.Length);
            if (maximumHealth <= 0 || currentHealth <= 0) return crossed;

            float previousPercent = previousHealth * 100f / maximumHealth;
            float currentPercent = currentHealth * 100f / maximumHealth;
            for (int i = 0; i < _thresholds.Length; i++)
            {
                int threshold = _thresholds[i];
                if (_claimed.Contains(threshold)) continue;
                if (previousPercent > threshold && currentPercent <= threshold)
                {
                    _claimed.Add(threshold);
                    crossed.Add(threshold);
                }
            }

            return crossed;
        }

        public void Reset()
        {
            _claimed.Clear();
        }
    }
}
