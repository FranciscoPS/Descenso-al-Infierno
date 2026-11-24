using TMPro;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// A hero card outside combat (the character selection) that shows what the combat will do with that hero: its
    /// health, attack die, ability die and ability name, read from the combat catalog by card. One source of truth:
    /// change a hero in the catalog and the selection says the same. Labels left empty here are not touched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroCardData : MonoBehaviour
    {
        [Tooltip("Carta del héroe en el catálogo de combate (Carta_1, Carta_2...).")]
        [SerializeField] private string cardKey;
        [Tooltip("Vida máxima.")]
        [SerializeField] private TMP_Text health;
        [Tooltip("Caras del dado de ataque (1d10 → 10).")]
        [SerializeField] private TMP_Text attackDie;
        [Tooltip("Caras del dado de la habilidad.")]
        [SerializeField] private TMP_Text abilityDie;
        [Tooltip("Nombre de la habilidad.")]
        [SerializeField] private TMP_Text abilityName;

        public string CardKey => cardKey;

        private void Awake() => Apply(CombatCatalog.LoadDefault());

        /// <summary>Write the hero's numbers from <paramref name="catalog"/> into the card's labels.</summary>
        public void Apply(CombatCatalog catalog)
        {
            HeroDefinition hero = catalog != null ? catalog.ResolveHero(cardKey) : null;
            if (hero == null) return;
            if (health != null) health.text = hero.MaxHealth.ToString();
            if (attackDie != null) attackDie.text = hero.BasicAttackDice.Sides.ToString();
            if (hero.Ability == null) return;
            if (abilityDie != null) abilityDie.text = hero.Ability.Dice.Sides.ToString();
            if (abilityName != null) abilityName.text = hero.Ability.DisplayName;
        }
    }
}
