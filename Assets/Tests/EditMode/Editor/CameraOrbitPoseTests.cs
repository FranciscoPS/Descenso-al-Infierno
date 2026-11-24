using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// La pose de cámara como órbita alrededor del punto de la mesa al que mira, y la mezcla entre
    /// planos: ida y vuelta exacta, vista cenital, giro por el camino corto y continuidad de velocidad
    /// cuando un plano interrumpe a otro.
    /// </summary>
    public class CameraOrbitPoseTests
    {
        private const float TableHeight = 0f;
        private const float Fallback = 12f;
        private const float Tolerance = 1e-3f;

        [Test]
        public void FromTransform_ThenBack_RebuildsPositionAndRotation()
        {
            // Arrange: la pose de la cámara de MesaAuto, girada un poco.
            var position = new Vector3(0.4f, 10.6f, -9.37f);
            Quaternion rotation = Quaternion.Euler(55f, 12f, 0f);

            // Act
            CameraOrbitPose orbit = CameraOrbitPose.FromTransform(position, rotation, 36f, TableHeight, Fallback);

            // Assert
            Assert.That(Vector3.Distance(orbit.Position, position), Is.LessThan(Tolerance));
            Assert.That(Quaternion.Angle(orbit.Rotation, rotation), Is.LessThan(0.05f));
            Assert.That(orbit.Pivot.y, Is.EqualTo(TableHeight).Within(Tolerance));
            Assert.That(orbit.Pitch, Is.EqualTo(55f).Within(0.01f));
            Assert.That(orbit.Yaw, Is.EqualTo(12f).Within(0.01f));
        }

        [Test]
        public void FromTransform_TopDownShot_KeepsHeadingFromTheUpVector()
        {
            // Arrange: cenital, con "arriba de la pantalla" hacia +Z (el jefe arriba).
            var position = new Vector3(0f, 15f, -1.6f);
            Quaternion rotation = Quaternion.Euler(90f, 0f, 0f);

            // Act
            CameraOrbitPose orbit = CameraOrbitPose.FromTransform(position, rotation, 36f, TableHeight, Fallback);

            // Assert
            Assert.That(orbit.Pitch, Is.EqualTo(90f).Within(0.01f));
            Assert.That(Mathf.DeltaAngle(orbit.Yaw, 0f), Is.EqualTo(0f).Within(0.01f));
            Assert.That(orbit.Roll, Is.EqualTo(0f).Within(0.01f));
            Assert.That(orbit.Distance, Is.EqualTo(15f).Within(Tolerance));
            Assert.That(Quaternion.Angle(orbit.Rotation, rotation), Is.LessThan(0.05f));
        }

        [Test]
        public void FromTransform_CameraAboveTheHorizon_UsesFallbackDistance()
        {
            // Arrange: mirando hacia arriba, el rayo nunca toca la mesa.
            Quaternion rotation = Quaternion.Euler(-10f, 0f, 0f);

            // Act
            CameraOrbitPose orbit = CameraOrbitPose.FromTransform(Vector3.up * 2f, rotation, 36f, TableHeight, Fallback);

            // Assert
            Assert.That(orbit.Distance, Is.EqualTo(Fallback).Within(Tolerance));
        }

        [Test]
        public void Lerp_AcrossZeroDegrees_TurnsTheShortWay()
        {
            // Arrange
            var from = new CameraOrbitPose { Yaw = 350f, Pitch = 50f, Distance = 10f, FieldOfView = 36f };
            var to = new CameraOrbitPose { Yaw = 10f, Pitch = 50f, Distance = 10f, FieldOfView = 36f };

            // Act
            CameraOrbitPose half = CameraOrbitPose.Lerp(from, to, 0.5f);

            // Assert: pasa por 0°, no por 180°.
            Assert.That(Mathf.DeltaAngle(half.Yaw, 0f), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void Blend_FromRest_StartsAndEndsOnTheShots()
        {
            // Arrange
            var blend = new CameraBlend();
            CameraOrbitPose start = Pose(pivotX: 0f, distance: 12f, pitch: 55f);
            CameraOrbitPose end = Pose(pivotX: 2f, distance: 6f, pitch: 50f);
            blend.Snap(start);

            // Act
            blend.Begin(1f);
            CameraOrbitPose early = blend.Step(end, 0.01f);
            for (int i = 0; i < 99; i++) blend.Step(end, 0.01f);
            CameraOrbitPose last = blend.Step(end, 0.01f);

            // Assert: arranca casi parada (ease-in) y termina exactamente en el plano.
            Assert.That(early.Pivot.x, Is.LessThan(0.01f));
            Assert.That(last.Pivot.x, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(last.Distance, Is.EqualTo(6f).Within(Tolerance));
            Assert.That(blend.IsBlending, Is.False);
        }

        [Test]
        public void Blend_InterruptedHalfway_KeepsItsSpeed()
        {
            // Arrange: a mitad de camino hacia la derecha, un plano nuevo pide ir más lejos.
            var blend = new CameraBlend();
            blend.Snap(Pose(pivotX: 0f));
            blend.Begin(1f);
            CameraOrbitPose right = Pose(pivotX: 4f);
            for (int i = 0; i < 50; i++) blend.Step(right, 0.01f);
            float speedBefore = blend.Velocity(0);

            // Act
            blend.Begin(1f);
            blend.Step(Pose(pivotX: 8f), 0.01f);
            float speedAfter = blend.Velocity(0);

            // Assert: sin frenazo ni salto de velocidad entre un plano y otro.
            Assert.That(speedBefore, Is.GreaterThan(1f));
            Assert.That(speedAfter, Is.EqualTo(speedBefore).Within(speedBefore * 0.05f));
        }

        [Test]
        public void Blend_InterruptedTowardsACloseShot_DoesNotOvershoot()
        {
            // Arrange: va rápido y el plano nuevo está muy cerca.
            var blend = new CameraBlend();
            blend.Snap(Pose(pivotX: 0f));
            blend.Begin(0.5f);
            for (int i = 0; i < 25; i++) blend.Step(Pose(pivotX: 6f), 0.01f);
            float here = blend.Current.Pivot.x;
            float near = here + 0.2f;

            // Act
            blend.Begin(0.5f);
            float furthest = here;
            for (int i = 0; i < 60; i++) furthest = Mathf.Max(furthest, blend.Step(Pose(pivotX: near), 0.01f).Pivot.x);

            // Assert
            Assert.That(furthest, Is.LessThanOrEqualTo(near + Tolerance));
            Assert.That(blend.Current.Pivot.x, Is.EqualTo(near).Within(Tolerance));
        }

        [Test]
        public void Blend_ZeroDuration_CutsWithoutCarryingSpeed()
        {
            // Arrange
            var blend = new CameraBlend();
            blend.Snap(Pose(pivotX: 0f));

            // Act
            blend.Begin(0f);
            CameraOrbitPose cut = blend.Step(Pose(pivotX: 5f), 0.016f);

            // Assert
            Assert.That(cut.Pivot.x, Is.EqualTo(5f).Within(Tolerance));
            Assert.That(blend.Velocity(0), Is.EqualTo(0f));
        }

        private static CameraOrbitPose Pose(float pivotX = 0f, float distance = 10f, float pitch = 50f)
            => new CameraOrbitPose { Pivot = new Vector3(pivotX, 0f, 0f), Distance = distance, Pitch = pitch, Yaw = 0f, FieldOfView = 36f };
    }
}
