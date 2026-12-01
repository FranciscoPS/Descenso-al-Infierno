using DescensoCartas3D.Combat;
using NUnit.Framework;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Daño, escudo, Fragmento de luz y curación sobre un combatiente aislado: el daño normal
    /// consume primero el escudo, el verdadero lo ignora, la protección deja los PV del objeto (10) e inmunidad por
    /// el resto del turno, y toda curación permite sobrecuración sin revivir.
    /// </summary>
    public class DamageResolverTests
    {
        private const int Health = 20;

        private static HeroCombatantState NewHero() => new HeroCombatantState(Hero("h", 1, Health), 0);

        [Test]
        public void Apply_NormalDamageConsumesShieldBeforeHealth()
        {
            // Arrange
            HeroCombatantState hero = NewHero();
            hero.AddShield(5);

            // Act
            DamageResult result = DamageResolver.Apply(hero, 8, DamageType.Normal);

            // Assert
            Assert.That(result.Absorbed, Is.EqualTo(5));
            Assert.That(result.HealthLost, Is.EqualTo(3));
            Assert.That(result.Died, Is.False);
            Assert.That(hero.Shield, Is.EqualTo(0));
            Assert.That(hero.Health, Is.EqualTo(Health - 3));
        }

        [Test]
        public void Apply_TrueDamageIgnoresShield()
        {
            // Arrange
            HeroCombatantState hero = NewHero();
            hero.AddShield(5);

            // Act
            DamageResult result = DamageResolver.Apply(hero, 8, DamageType.True);

            // Assert
            Assert.That(result.Absorbed, Is.EqualTo(0));
            Assert.That(result.HealthLost, Is.EqualTo(8));
            Assert.That(hero.Shield, Is.EqualTo(5));
            Assert.That(hero.Health, Is.EqualTo(Health - 8));
        }

        [Test]
        public void Apply_DeathWardLeavesItsHealthAndImmunityUntilTheTurnEnds()
        {
            // Arrange
            HeroCombatantState hero = NewHero();
            int savedHealth = new CombatItemDefinition(CombatItemKind.LightFragment).SavedHealth;
            Assert.That(savedHealth, Is.EqualTo(10), "Fragmento de luz deja 10 PV, no 1.");
            hero.GrantDeathWard(savedHealth);

            // Act: el golpe letal
            DamageResult lethal = DamageResolver.Apply(hero, 50, DamageType.Normal);

            // Assert
            Assert.That(lethal.DeathPrevented, Is.True);
            Assert.That(lethal.Died, Is.False);
            Assert.That(hero.Health, Is.EqualTo(savedHealth));
            Assert.That(hero.HasDeathWard, Is.False, "La protección se consume con el golpe.");
            Assert.That(hero.IsDamageImmune, Is.True);

            // Act: otro impacto en el mismo turno
            DamageResult blocked = DamageResolver.Apply(hero, 50, DamageType.True);
            Assert.That(blocked.PreventedByImmunity, Is.True);
            Assert.That(hero.Health, Is.EqualTo(savedHealth));

            // Act: al terminar el turno solo expira la inmunidad
            hero.ClearTurnImmunity();
            DamageResult fatal = DamageResolver.Apply(hero, savedHealth, DamageType.Normal);
            Assert.That(fatal.Died, Is.True);
            Assert.That(hero.IsAlive, Is.False);
        }

        [Test]
        public void Heal_AllowsOverhealAboveMaxHealth()
        {
            // Arrange
            HeroCombatantState hero = NewHero();

            // Act
            int healed = DamageResolver.Heal(hero, 18);

            // Assert
            Assert.That(healed, Is.EqualTo(18));
            Assert.That(hero.Health, Is.EqualTo(Health + 18));
            Assert.That(hero.MaxHealth, Is.EqualTo(Health), "La sobrecuración no cambia el máximo.");
        }

        [Test]
        public void Heal_DoesNotReviveTheDead()
        {
            // Arrange
            HeroCombatantState hero = NewHero();
            DamageResolver.Apply(hero, Health, DamageType.True);
            Assert.That(hero.IsAlive, Is.False);

            // Act
            int healed = DamageResolver.Heal(hero, 10);

            // Assert
            Assert.That(healed, Is.EqualTo(0));
            Assert.That(hero.Health, Is.EqualTo(0));
        }

        [Test]
        public void Apply_IgnoresNonPositiveAmounts()
        {
            // Arrange
            HeroCombatantState hero = NewHero();

            // Act
            DamageResult zero = DamageResolver.Apply(hero, 0, DamageType.Normal);
            DamageResult negative = DamageResolver.Apply(hero, -5, DamageType.Normal);

            // Assert
            Assert.That(zero.HealthLost, Is.EqualTo(0));
            Assert.That(negative.HealthLost, Is.EqualTo(0));
            Assert.That(hero.Health, Is.EqualTo(Health));
        }
    }
}
