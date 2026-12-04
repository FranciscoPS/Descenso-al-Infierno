using DescensoCartas3D.Combat;
using DescensoCartas3D.Menus;
using NUnit.Framework;
using UnityEngine;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// El menú principal encima de la mesa (03-12-2026): la cámara gira alrededor de la isla, al pulsar Jugar baja hasta
    /// la pose de preparación (y termina exactamente en ella, para que el director la reciba sin salto), el HUD aparece
    /// en el último tramo y Reiniciar entra directo una sola vez. Escape no pausa con el menú abierto.
    /// </summary>
    public class MainMenuIntroTests
    {
        private const float Tolerance = 1e-3f;

        /// <summary>La pose de preparación horneada en MesaAuto: (0; 10,596; −9,37), 55° hacia abajo, FOV 36.</summary>
        private static CameraOrbitPose TablePose()
            => CameraOrbitPose.FromTransform(new Vector3(0f, 10.596f, -9.37f), Quaternion.Euler(55f, 0f, 0f), 36f, 0f, 12f);

        [TearDown]
        public void TearDown()
        {
            // El aviso de entrar directo es estático: ningún test lo deja puesto.
            MainMenuIntro.ConsumeDirectStart();
        }

        [Test]
        public void OrbitPose_LooksAtThePivotFromItsDistance()
        {
            // Arrange
            var pivot = new Vector3(0f, -0.5f, -1.5f);

            // Act
            CameraOrbitPose pose = MainMenuIntro.OrbitPose(pivot, 19f, 16f, 45f, 35f);

            // Assert
            Assert.That(Vector3.Distance(pose.Position, pivot), Is.EqualTo(19f).Within(Tolerance));
            Vector3 towardPivot = (pivot - pose.Position).normalized;
            Assert.That(Vector3.Angle(pose.Rotation * Vector3.forward, towardPivot), Is.LessThan(0.01f));
            Assert.That(pose.Position.y, Is.GreaterThan(pivot.y), "Con inclinación positiva la cámara mira desde arriba");
            Assert.That(pose.FieldOfView, Is.EqualTo(45f));
        }

        [Test]
        public void OrbitYaw_AfterAFullTurn_WrapsBetweenZeroAndThreeSixty()
        {
            // Act
            float yaw = MainMenuIntro.OrbitYaw(350f, 4f, 5f);

            // Assert: 350 + 20 = 370 → 10.
            Assert.That(yaw, Is.EqualTo(10f).Within(Tolerance));
        }

        [Test]
        public void OrbitYaw_BeforeTheMenuOpens_StaysAtTheStart()
        {
            // Act
            float yaw = MainMenuIntro.OrbitYaw(35f, 4f, -2f);

            // Assert
            Assert.That(yaw, Is.EqualTo(35f).Within(Tolerance));
        }

        [TestCase(0f, 0f)]
        [TestCase(1.1f, 0.5f)]
        [TestCase(2.2f, 1f)]
        [TestCase(5f, 1f)]
        [TestCase(-1f, 0f)]
        public void GlideProgress_StartsAndEndsSoftly(float elapsed, float expected)
        {
            // Act
            float progress = MainMenuIntro.GlideProgress(elapsed, 2.2f);

            // Assert
            Assert.That(progress, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void GlidePose_AtTheEnd_IsExactlyThePreparationPose()
        {
            // Arrange
            CameraOrbitPose table = TablePose();
            CameraOrbitPose orbit = MainMenuIntro.OrbitPose(new Vector3(0f, -0.5f, -1.5f), 19f, 16f, 45f, 200f);

            // Act
            CameraOrbitPose arrived = MainMenuIntro.GlidePose(orbit, table, 2.2f, 2.2f);

            // Assert: el director recibe la cámara donde la tenía.
            Assert.That(Vector3.Distance(arrived.Position, new Vector3(0f, 10.596f, -9.37f)), Is.LessThan(Tolerance));
            Assert.That(Quaternion.Angle(arrived.Rotation, Quaternion.Euler(55f, 0f, 0f)), Is.LessThan(0.01f));
            Assert.That(arrived.FieldOfView, Is.EqualTo(36f).Within(Tolerance));
        }

        [Test]
        public void GlidePose_AtTheStart_IsTheOrbitPose()
        {
            // Arrange
            CameraOrbitPose orbit = MainMenuIntro.OrbitPose(new Vector3(0f, -0.5f, -1.5f), 19f, 16f, 45f, 200f);

            // Act
            CameraOrbitPose start = MainMenuIntro.GlidePose(orbit, TablePose(), 0f, 2.2f);

            // Assert: Jugar no hace saltar la cámara.
            Assert.That(Vector3.Distance(start.Position, orbit.Position), Is.LessThan(Tolerance));
            Assert.That(Quaternion.Angle(start.Rotation, orbit.Rotation), Is.LessThan(0.01f));
        }

        [Test]
        public void GlidePose_FromBehindTheJudge_TurnsTheShortWay()
        {
            // Arrange: la órbita va por 300°; la mesa se mira con rumbo 0°.
            CameraOrbitPose orbit = MainMenuIntro.OrbitPose(new Vector3(0f, -0.5f, -1.5f), 19f, 16f, 45f, 300f);

            // Act
            CameraOrbitPose half = MainMenuIntro.GlidePose(orbit, TablePose(), 1.1f, 2.2f);

            // Assert: a mitad de camino va por 330°, no por 150°.
            Assert.That(Mathf.DeltaAngle(half.Yaw, 330f), Is.EqualTo(0f).Within(0.01f));
        }

        [TestCase(0f, 0f)]
        [TestCase(1.3f, 0f)]
        [TestCase(1.7f, 0.5f)]
        [TestCase(2.1f, 1f)]
        [TestCase(4f, 1f)]
        public void HudAlpha_AppearsInTheLastStretchOfTheGlide(float elapsed, float expected)
        {
            // Act
            float alpha = MainMenuIntro.HudAlpha(elapsed, 1.3f, 0.8f);

            // Assert
            Assert.That(alpha, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void DirectStart_RequestedByRestart_IsConsumedOnce()
        {
            // Arrange
            MainMenuIntro.RequestDirectStart();

            // Act
            bool first = MainMenuIntro.ConsumeDirectStart();
            bool second = MainMenuIntro.ConsumeDirectStart();

            // Assert: Reiniciar salta el menú en esa carga; Menú principal, después, lo vuelve a mostrar.
            Assert.IsTrue(first);
            Assert.IsFalse(second);
        }

        [Test]
        public void DirectStart_NotRequested_ShowsTheMenu()
        {
            // Act
            bool direct = MainMenuIntro.ConsumeDirectStart();

            // Assert
            Assert.IsFalse(direct);
        }

        [Test]
        public void Escape_WithTheMainMenuOverTheTable_DoesNothing()
        {
            // Act: MesaAuto tiene pausa, y el menú principal cuenta como pantalla que bloquea Escape.
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: false, hasPause: true, pauseOpen: false, blocked: true, combatUsesEscape: false);

            // Assert
            Assert.AreEqual(EscapeAction.None, action);
        }

        [Test]
        public void Escape_WithOptionsOverTheMainMenu_ClosesOptions()
        {
            // Act
            EscapeAction action = MenuEscapeKey.Decide(optionsOpen: true, hasPause: true, pauseOpen: false, blocked: true, combatUsesEscape: false);

            // Assert
            Assert.AreEqual(EscapeAction.CloseOptions, action);
        }
    }
}
