using DescensoCartas3D.Menus;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Cómo se limitan los FPS según Opciones y el momento (activo, reposo, segundo plano). Por defecto (27-11-2026)
    /// no hay límite ni ahorro en reposo; en segundo plano baja a 15. El presupuesto anterior (60 activo, 30 en
    /// reposo) sigue disponible eligiéndolo en Opciones (<see cref="Budget"/>).
    /// </summary>
    public class FramePacingPlanTests
    {
        private const double Monitor144 = 144.0;
        private const double Monitor120 = 120.0;

        /// <summary>Límite de 60 FPS con ahorro en reposo: el presupuesto que el jugador puede elegir en Opciones.</summary>
        private static GameSettingsData Budget()
        {
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.fpsLimit = 60;
            settings.idleSaver = true;
            return settings;
        }

        [Test]
        public void Defaults_Active_IsUnlimited()
        {
            // Act
            FramePacingPlan plan = DisplayOptions.Plan(GameSettingsData.Defaults, PacingState.Active, Monitor144, false, false);

            // Assert
            Assert.That(plan.VSyncCount, Is.EqualTo(0));
            Assert.That(plan.TargetFrameRate, Is.EqualTo(-1));
            Assert.That(plan.ExpectedFps, Is.EqualTo(0));
        }

        [Test]
        public void Defaults_Idle_StaysUnlimited()
        {
            // Act: sin ahorro en reposo, la mesa quieta no baja de ritmo.
            FramePacingPlan plan = DisplayOptions.Plan(GameSettingsData.Defaults, PacingState.Idle, Monitor144, false, false);

            // Assert
            Assert.That(plan.TargetFrameRate, Is.EqualTo(-1));
        }

        [Test]
        public void Budget_Active_Is60BySoftware()
        {
            // Act
            FramePacingPlan plan = DisplayOptions.Plan(Budget(), PacingState.Active, Monitor144, false, false);

            // Assert
            Assert.That(plan.VSyncCount, Is.EqualTo(0));
            Assert.That(plan.TargetFrameRate, Is.EqualTo(60));
            Assert.That(plan.ExpectedFps, Is.EqualTo(60));
        }

        [Test]
        public void Budget_Idle_Drops30()
        {
            // Act
            FramePacingPlan plan = DisplayOptions.Plan(Budget(), PacingState.Idle, Monitor144, false, false);

            // Assert
            Assert.That(plan.TargetFrameRate, Is.EqualTo(30));
        }

        [Test]
        public void Defaults_Background_Is15()
        {
            // Act
            FramePacingPlan plan = DisplayOptions.Plan(GameSettingsData.Defaults, PacingState.Background, Monitor144, false, false);

            // Assert
            Assert.That(plan.TargetFrameRate, Is.EqualTo(15));
        }

        [Test]
        public void IdleSaverOff_Idle_KeepsTheLimit()
        {
            // Arrange
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.idleSaver = false;
            settings.fpsLimit = 144;

            // Act
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Idle, Monitor144, false, false);

            // Assert
            Assert.That(plan.TargetFrameRate, Is.EqualTo(144));
        }

        [Test]
        public void Unlimited_Active_HasNoTarget()
        {
            // Arrange
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.fpsLimit = 0;

            // Act
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Active, Monitor144, false, false);

            // Assert
            Assert.That(plan.VSyncCount, Is.EqualTo(0));
            Assert.That(plan.TargetFrameRate, Is.EqualTo(-1));
            Assert.That(plan.ExpectedFps, Is.EqualTo(0));
        }

        [Test]
        public void Unlimited_Idle_StillSaves()
        {
            // Arrange
            GameSettingsData settings = Budget();
            settings.fpsLimit = 0;

            // Act
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Idle, Monitor144, false, false);

            // Assert
            Assert.That(plan.TargetFrameRate, Is.EqualTo(30));
        }

        [Test]
        public void LimitBelowIdle_Idle_NeverRaisesIt()
        {
            // Arrange: el límite mínimo es 15; en reposo no puede subir a 30.
            GameSettingsData settings = Budget();
            settings.fpsLimit = 15;

            // Act
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Idle, Monitor144, false, false);

            // Assert
            Assert.That(plan.TargetFrameRate, Is.EqualTo(15));
        }

        [Test]
        public void VSyncOn_Active_FollowsTheMonitor()
        {
            // Arrange
            GameSettingsData settings = Budget();
            settings.vSync = true;

            // Act
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Active, Monitor144, false, false);

            // Assert: el límite elegido (60) no manda con VSync.
            Assert.That(plan.VSyncCount, Is.EqualTo(1));
            Assert.That(plan.ExpectedFps, Is.EqualTo(144));
        }

        [Test]
        public void VSyncOn_IdleOnDivisibleMonitor_UsesADivisor()
        {
            // Arrange
            GameSettingsData settings = Budget();
            settings.vSync = true;

            // Act: 120 / 4 = 30.
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Idle, Monitor120, false, false);

            // Assert
            Assert.That(plan.VSyncCount, Is.EqualTo(4));
            Assert.That(plan.ExpectedFps, Is.EqualTo(30));
        }

        [Test]
        public void VSyncOn_IdleOnIndivisibleMonitor_FallsBackToSoftware()
        {
            // Arrange
            GameSettingsData settings = Budget();
            settings.vSync = true;

            // Act: 144 no se divide en 30.
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Idle, Monitor144, false, false);

            // Assert
            Assert.That(plan.VSyncCount, Is.EqualTo(0));
            Assert.That(plan.TargetFrameRate, Is.EqualTo(30));
        }

        [Test]
        public void VSyncOn_InEditor_IsIgnoredAndTheLimitRules()
        {
            // Arrange: en el editor el VSync de calidad no limita la vista Game.
            GameSettingsData settings = Budget();
            settings.vSync = true;

            // Act
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Active, Monitor144, true, false);

            // Assert
            Assert.That(plan.VSyncCount, Is.EqualTo(0));
            Assert.That(plan.TargetFrameRate, Is.EqualTo(60));
        }

        [Test]
        public void VSyncOn_DriverIgnoresIt_CapsBySoftwareAtTheMonitor()
        {
            // Arrange
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.vSync = true;

            // Act
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Active, Monitor144, false, true);

            // Assert
            Assert.That(plan.VSyncCount, Is.EqualTo(0));
            Assert.That(plan.TargetFrameRate, Is.EqualTo(144));
        }

        [Test]
        public void VSyncOff_NeverTurnsVSyncOn_EvenWhenTheLimitDividesTheMonitor()
        {
            // Arrange: antes de Opciones, 120 Hz con 60 FPS usaba VSync con divisor 2; con VSync apagado ya no.
            GameSettingsData settings = Budget();

            // Act
            FramePacingPlan plan = DisplayOptions.Plan(settings, PacingState.Active, Monitor120, false, false);

            // Assert
            Assert.That(plan.VSyncCount, Is.EqualTo(0));
        }
    }
}
