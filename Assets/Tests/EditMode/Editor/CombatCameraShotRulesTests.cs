using System.Collections.Generic;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// La gramática de la cámara: qué plano pide cada fase y cada beat de la presentación. Los
    /// planos de fase muestran todo el tablero; los de acción solo subrayan lo que se está viendo.
    /// </summary>
    public class CombatCameraShotRulesTests
    {
        private List<HeroCombatantState> _party;
        private BossCombatantState _boss;
        private GameObject _slot;

        [SetUp]
        public void SetUp()
        {
            _party = DefaultParty();
            _boss = new BossCombatantState(PassiveBoss());
            _slot = new GameObject("Casilla de prueba");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_slot);

        [Test]
        public void SlotSpawnBeforeReady_VisitsTheSlot()
        {
            // Arrange: sin sesión todavía, se reparten las casillas especiales.
            var context = new CameraDirectorContext
            {
                HasSession = false,
                HasBeat = true,
                Beat = new CombatBeatInfo(CombatBeatKind.SlotSpawn, null, null, 0, 0f, 1f, _slot.transform),
                Options = CameraDirectorOptions.Everything
            };

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Place));
            Assert.That(shot.Place, Is.SameAs(_slot.transform));
            Assert.That(shot.FromBeat, Is.True);
        }

        [Test]
        public void SlotSpawnWithReducedMotion_KeepsThePreparationShot()
        {
            // Arrange
            var context = new CameraDirectorContext
            {
                HasSession = false,
                HasBeat = true,
                Beat = new CombatBeatInfo(CombatBeatKind.SlotSpawn, null, null, 0, 0f, 1f, _slot.transform),
                Options = CameraDirectorOptions.Everything
            };
            context.Options.ReducedMotion = true;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Preparation));
        }

        [Test]
        public void BossAims_WithoutCloseUps_StaysOnTheTable()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.BossTurn, CombatBeatKind.Telegraph, _boss, _party[2], 1);
            context.Options.BossCloseUps = false;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Table));
        }

        [Test]
        public void HeroHitsTheBoss_WithoutCloseUps_PullsBackWithTheProjectile()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.PostAction, CombatBeatKind.Damage, _party[0], _boss, 1);
            context.ProjectileSeconds = 0.5f;
            context.Options.BossCloseUps = false;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Table));
            Assert.That(shot.BlendSeconds, Is.EqualTo(0.5f));
        }

        [Test]
        public void NoSession_UsesThePreparationShot()
        {
            // Arrange
            var context = new CameraDirectorContext { HasSession = false, Options = CameraDirectorOptions.Everything };

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Preparation));
        }

        [Test]
        public void NoSession_HoldingACard_GoesTopDownToPlaceIt()
        {
            // Arrange
            var context = new CameraDirectorContext { HasSession = false, HoldingCard = true, Options = CameraDirectorOptions.Everything };

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Tactical));
        }

        [Test]
        public void PreparationPhase_HoldingACard_GoesTopDownToPlaceIt()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.Preparation);
            context.HoldingCard = true;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Tactical));
        }

        [Test]
        public void PreparationPhase_CardReleased_GoesBackToThePreparationShot()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.Preparation);
            context.HoldingCard = false;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Preparation));
        }

        [Test]
        public void PreparationPhase_HoldingACardWithoutTacticalView_KeepsThePreparationShot()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.Preparation);
            context.HoldingCard = true;
            context.Options.TacticalOnMove = false;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Preparation));
        }

        [Test]
        public void PreparationPhase_HoldingACardWithReducedMotion_KeepsThePreparationShot()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.Preparation);
            context.HoldingCard = true;
            context.Options.ReducedMotion = true;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Preparation));
        }

        [Test]
        public void PlanningPhase_UsesTheTableLeaningToTheActiveHero()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.PlayerAction);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Table));
            Assert.That(shot.Subject, Is.SameAs(_party[0]));
        }

        [Test]
        public void MovementPhase_WithTacticalView_GoesTopDown()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.Movement);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Tactical));
        }

        [Test]
        public void MovementPhase_WithoutTacticalView_KeepsTheTable()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.Movement);
            context.Options.TacticalOnMove = false;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Table));
        }

        [Test]
        public void ChoosingAnItemsHero_PullsBackToTheTopDownBoard()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.ItemTargeting);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Tactical));
        }

        [Test]
        public void ChoosingAnItemsHero_WithoutTacticalView_KeepsTheTable()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.ItemTargeting);
            context.Options.TacticalOnMove = false;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Table));
        }

        [Test]
        public void TacticalKey_DuringPlanning_GoesTopDown()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.PostAction);
            context.ManualTactical = true;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Tactical));
        }

        [Test]
        public void TacticalKey_DuringMovement_GoesBackToTheTable()
        {
            // Arrange
            CameraDirectorContext context = Phase(CombatPhase.Movement);
            context.ManualTactical = true;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Table));
        }

        [Test]
        public void HeroTurnBeat_FocusesThatHerosCard()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.PlayerAction, CombatBeatKind.Turn, _party[1], null, 0);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Focus));
            Assert.That(shot.Subject, Is.SameAs(_party[1]));
            Assert.That(shot.FromBeat, Is.True);
        }

        [Test]
        public void BossAimsAtOneHero_FramesBossAndVictim()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.BossTurn, CombatBeatKind.Telegraph, _boss, _party[2], 1);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.TwoShot));
            Assert.That(shot.Subject, Is.SameAs(_party[2]));
            Assert.That(shot.Partner, Is.SameAs(_boss));
        }

        [Test]
        public void BossAimsAtEveryone_StaysOnTheBoss()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.BossTurn, CombatBeatKind.Charge, _boss, _party[0], 3);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Boss));
        }

        [TestCase(CombatBeatKind.Quake)]
        [TestCase(CombatBeatKind.Gavel)]
        public void BossShakesOrBreaksTheBoard_ShowsTheWholeTable(CombatBeatKind kind)
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.BossTurn, kind, _boss, null, 0);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Table));
        }

        [Test]
        public void BossProjectile_ArrivesOnTheVictimWithTheImpact()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.BossTurn, CombatBeatKind.Travel, _boss, _party[0], 1, duration: 0.75f);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Focus));
            Assert.That(shot.Subject, Is.SameAs(_party[0]));
            Assert.That(shot.BlendSeconds, Is.EqualTo(0.75f));
        }

        [Test]
        public void HeroHitsTheBoss_TravelsWithTheProjectile()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.PostAction, CombatBeatKind.Damage, _party[0], _boss, 1);
            context.ProjectileSeconds = 0.75f;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Boss));
            Assert.That(shot.BlendSeconds, Is.EqualTo(0.75f));
        }

        [Test]
        public void AreaHeal_FramesTheCaster()
        {
            // Arrange: El Ahorcado cura a dos vecinos de su sección.
            CameraDirectorContext context = Beat(CombatPhase.PostAction, CombatBeatKind.Heal, _party[2], _party[0], 2);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Focus));
            Assert.That(shot.Subject, Is.SameAs(_party[2]));
        }

        [Test]
        public void ReducedMotion_IgnoresActionBeats()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.PlayerAction, CombatBeatKind.Turn, _party[1], null, 0);
            context.Options.ReducedMotion = true;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Table));
            Assert.That(shot.FromBeat, Is.False);
        }

        [Test]
        public void BossTurnBetweenBeats_HoldsTheCurrentShot()
        {
            // Arrange: los dados del jefe, sin beat en pantalla.
            CameraDirectorContext context = Phase(CombatPhase.BossTurn);

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Hold));
        }

        [Test]
        public void Outcome_WinsEvenWithReducedMotion()
        {
            // Arrange
            CameraDirectorContext context = Beat(CombatPhase.Victory, CombatBeatKind.Outcome, null, null, 0);
            context.Options.ReducedMotion = true;

            // Act
            CameraShotRequest shot = CombatCameraShotRules.Select(context);

            // Assert
            Assert.That(shot.Kind, Is.EqualTo(CameraShotKind.Outcome));
        }

        private CameraDirectorContext Phase(CombatPhase phase) => new CameraDirectorContext
        {
            HasSession = true,
            Phase = phase,
            CurrentHero = _party[0],
            Options = CameraDirectorOptions.Everything
        };

        private CameraDirectorContext Beat(CombatPhase phase, CombatBeatKind kind, CombatantState source, CombatantState target, int targets, float duration = 4f)
        {
            CameraDirectorContext context = Phase(phase);
            context.HasBeat = true;
            context.Beat = new CombatBeatInfo(kind, source, target, targets, 0f, duration);
            return context;
        }
    }
}
