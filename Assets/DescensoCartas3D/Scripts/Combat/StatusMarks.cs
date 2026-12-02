using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// What a mark or chip of a status plate stands for: the key of its text in the mark tooltip (DAI-44). The numbers
    /// are saved in Resources/UI/TooltipMarca, so a new kind goes at the end.
    /// </summary>
    public enum StatusMarkKind
    {
        [InspectorName("Protección (estrella)")] DeathWard = 0,
        [InspectorName("Acción extra (rayo)")] ExtraAction = 1,
        [InspectorName("Próximo ataque básico (espada)")] AttackBonus = 2,
        [InspectorName("Próxima tirada (dado)")] RollBonus = 3,
        [InspectorName("Furia (llama)")] Fury = 4,
        [InspectorName("Guardia (escudo de la fila)")] Guard = 5,
        [InspectorName("Veneno (dado del Juez)")] Poison = 6,
        [InspectorName("Escudo (chip azul)")] Shield = 7,
        [InspectorName("Recarga (chip púrpura)")] Cooldown = 8
    }

    /// <summary>One mark or chip with what its plate writes on it.</summary>
    public readonly struct StatusMark
    {
        public StatusMark(StatusMarkKind kind, string value, string amount = null)
        {
            Kind = kind;
            Value = value ?? string.Empty;
            Amount = amount ?? Value;
        }

        public StatusMarkKind Kind { get; }
        /// <summary>The text on the plate: "+6", "−50%", "30". Empty when the icon says it all (the protection).</summary>
        public string Value { get; }
        /// <summary>
        /// The number the tooltip's sentence uses: <see cref="Value"/>, except for the protection, whose mark shows no
        /// number; there it is the health it leaves the hero with.
        /// </summary>
        public string Amount { get; }

        public bool Matches(StatusMark other) => Kind == other.Kind && Value == other.Value && Amount == other.Amount;
    }

    /// <summary>A mark on the table: what it says, where it is and which plate shows it.</summary>
    internal readonly struct ShownStatusMark
    {
        public ShownStatusMark(CombatCardStatusUI plate, StatusMark mark, RectTransform rect)
        {
            Plate = plate;
            Mark = mark;
            Rect = rect;
        }

        public CombatCardStatusUI Plate { get; }
        public StatusMark Mark { get; }
        public RectTransform Rect { get; }
    }

    /// <summary>
    /// Which marks wait for a combatant, read from the domain alone: the plate paints this list
    /// (<see cref="CombatCardStatusUI"/>) and the tooltip explains it, so both always speak of the same thing.
    /// </summary>
    internal static class StatusMarks
    {
        /// <summary>
        /// Rewrites <paramref name="marks"/> with what waits for <paramref name="combatant"/>, in the order of the row: the
        /// light that will save it from a lethal blow, an extra action still to play, the bonuses to its next attack or roll
        /// and to the next blow against it, or the poison on the Judge's next roll. The fallen have none.
        /// </summary>
        /// <param name="bossRollModifier">Pending sum on the Judge's next roll; only read for the Judge.</param>
        /// <param name="baseMultiplier">Furia and Guardia read as a share of it, like the tooltips of their slots ("+50%").</param>
        internal static void Collect(CombatantState combatant, int bossRollModifier, int baseMultiplier, List<StatusMark> marks)
        {
            marks.Clear();
            if (combatant == null || !combatant.IsAlive) return;
            if (combatant is HeroCombatantState hero)
            {
                if (hero.HasDeathWard) marks.Add(new StatusMark(StatusMarkKind.DeathWard, string.Empty, hero.DeathWardHealth.ToString()));
                if (hero.ExtraActions > 0) marks.Add(new StatusMark(StatusMarkKind.ExtraAction, Signed(hero.ExtraActions)));
                if (hero.NextAttackBonus > 0) marks.Add(new StatusMark(StatusMarkKind.AttackBonus, Signed(hero.NextAttackBonus)));
                if (hero.NextRollBonus != 0) marks.Add(new StatusMark(StatusMarkKind.RollBonus, Signed(hero.NextRollBonus)));
                if (hero.NextRollMultiplier != 0)
                    marks.Add(new StatusMark(StatusMarkKind.Fury, Signed(CombatCatalog.MultiplierPercent(hero.NextRollMultiplier, baseMultiplier)) + "%"));
                if (hero.IncomingBossReduction != 0)
                {
                    // At −100% the whole multiplier is gone and only the dice hit: more Guardias add nothing, so the mark stops there.
                    int guard = Mathf.Min(100, CombatCatalog.MultiplierPercent(hero.IncomingBossReduction, baseMultiplier));
                    marks.Add(new StatusMark(StatusMarkKind.Guard, "−" + guard + "%"));
                }
            }
            else if (combatant is BossCombatantState && bossRollModifier != 0)
            {
                marks.Add(new StatusMark(StatusMarkKind.Poison, Signed(bossRollModifier)));
            }
        }

        /// <summary>The pictogram the row paints for a mark. The shield and recharge chips keep the one of the plate prefab.</summary>
        internal static VfxIcon Icon(StatusMarkKind kind)
        {
            switch (kind)
            {
                case StatusMarkKind.DeathWard: return VfxIcon.Star;
                case StatusMarkKind.ExtraAction: return VfxIcon.Bolt;
                case StatusMarkKind.AttackBonus: return VfxIcon.Sword;
                case StatusMarkKind.RollBonus: return VfxIcon.Dice;
                case StatusMarkKind.Fury: return VfxIcon.Flame;
                case StatusMarkKind.Guard: return VfxIcon.Shield;
                case StatusMarkKind.Poison: return VfxIcon.Dice;
                default: return VfxIcon.None;
            }
        }

        private static string Signed(int value) => value > 0 ? "+" + value : value.ToString();
    }
}
