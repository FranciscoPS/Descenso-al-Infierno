using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// DAI-37, stage 3: the braking plan and the speed ramps of the reaction hold (pure math), the single owner of the
    /// presentation speed, the pacing clamps and the lifecycle of <see cref="ReactionHold"/>. The scene side
    /// (<c>CombatFeedbackVfx.StepHold</c>) needs a scene and is watched in the editor.
    /// </summary>
    public sealed class ReactionSlowMotionTests
    {
        private const float Tolerance = 1e-4f;
        private const float IntegrationTolerance = 1e-3f;

        /// <summary>Mirrors the multiplier <c>CombatFeedbackVfx.Travel</c> gives a charged flight.</summary>
        private const float ChargedFlightFactor = 1.4f;

        /// <summary>The shortest flight the profile allows (<c>CombatPacing.Travel</c> never goes under it).</summary>
        private const float ShortestFlight = 0.2f;

        private static readonly CombatPacingProfile Defaults = new CombatPacingProfile();

        private float _timeScaleBefore;
        private Object _timeManager;
        private bool _timeManagerDirtyBefore;

        [SetUp]
        public void SetUp()
        {
            _timeScaleBefore = Time.timeScale;
            _timeManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0];
            _timeManagerDirtyBefore = EditorUtility.IsDirty(_timeManager);
        }

        [TearDown]
        public void TearDown()
        {
            CombatPresentationSpeed.Restore();
            Time.timeScale = _timeScaleBefore;
            // Outside Play, writing Time.timeScale marks the project's TimeManager as changed and Unity would rewrite its file.
            if (!_timeManagerDirtyBefore) EditorUtility.ClearDirty(_timeManager);
        }

        /// <summary>The default curve of <c>VfxProyectil.avance</c>: a slow start and a fast end. Progress = 0.6 t³ + 0.4 t.</summary>
        private static AnimationCurve ProjectileCurve()
            => new AnimationCurve(new Keyframe(0f, 0f, 0f, 0.4f), new Keyframe(1f, 1f, 2.2f, 0f));

        /// <summary>
        /// Fraction of the flight time the projectile advances during a braking: the area under the speed curve over
        /// <paramref name="brake"/> real seconds (midpoint rule, small steps) divided by the seconds of the flight.
        /// </summary>
        private static float FlightFractionWhileBraking(float travel, float brake)
        {
            const int steps = 20000;
            double step = brake / steps;
            double area = 0.0;
            for (int i = 0; i < steps; i++)
                area += ReactionSlowMotion.BrakingSpeed((float)((i + 0.5) * step), brake) * step;
            return (float)(area / travel);
        }

        // ------------------------------------------------------------------ plan
        [Test]
        public void StraightPath_WithDefaults_BrakingStartsWithTheFlightAndEndsAtTheStopPoint()
        {
            // Arrange: a straight path, so a fraction of the path is the same fraction of the time.
            AnimationCurve straight = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            float travel = Defaults.travel;

            // Act
            float stopT = ReactionSlowMotion.TimeAtProgress(straight, Defaults.reactionStopAt);
            float brake = ReactionSlowMotion.BrakeSeconds(travel, stopT, Defaults.reactionSlowSeconds);
            float start = ReactionSlowMotion.BrakeStart(travel, stopT, brake);

            // Assert
            Assert.AreEqual(Defaults.reactionStopAt, stopT, Tolerance);
            Assert.AreEqual(Defaults.reactionSlowSeconds, brake, Tolerance);
            Assert.AreEqual(0f, start, Tolerance);
            Assert.AreEqual(stopT, start + FlightFractionWhileBraking(travel, brake), IntegrationTolerance);
        }

        [Test]
        public void ProjectileCurve_WithDefaults_BrakingStartsNearTenPercentAndEndsAtTheStopTime()
        {
            // Arrange
            AnimationCurve curve = ProjectileCurve();
            float travel = Defaults.travel;

            // Act
            float stopT = ReactionSlowMotion.TimeAtProgress(curve, Defaults.reactionStopAt);
            float brake = ReactionSlowMotion.BrakeSeconds(travel, stopT, Defaults.reactionSlowSeconds);
            float start = ReactionSlowMotion.BrakeStart(travel, stopT, brake);

            // Assert: 80 % of the path is reached late in the flight, and the braking is not shortened.
            Assert.AreEqual(0.90f, stopT, 0.01f);
            Assert.AreEqual(Defaults.reactionStopAt, curve.Evaluate(stopT), 0.002f);
            Assert.AreEqual(Defaults.reactionSlowSeconds, brake, Tolerance);
            Assert.AreEqual(0.10f, start, 0.01f);
            Assert.AreEqual(stopT, start + FlightFractionWhileBraking(travel, brake), IntegrationTolerance);
        }

        [Test]
        public void ChargedFlight_StartsBrakingLaterAndEndsAtTheSameStopTime()
        {
            // Arrange
            AnimationCurve curve = ProjectileCurve();
            float normal = Defaults.travel;
            float charged = Defaults.travel * ChargedFlightFactor;
            float stopT = ReactionSlowMotion.TimeAtProgress(curve, Defaults.reactionStopAt);

            // Act
            float brakeNormal = ReactionSlowMotion.BrakeSeconds(normal, stopT, Defaults.reactionSlowSeconds);
            float brakeCharged = ReactionSlowMotion.BrakeSeconds(charged, stopT, Defaults.reactionSlowSeconds);
            float startNormal = ReactionSlowMotion.BrakeStart(normal, stopT, brakeNormal);
            float startCharged = ReactionSlowMotion.BrakeStart(charged, stopT, brakeCharged);

            // Assert: the longer flight leaves more room, so the braking starts later; both stop at stopT.
            Assert.Greater(startCharged, startNormal);
            Assert.AreEqual(Defaults.reactionSlowSeconds, brakeCharged, Tolerance);
            Assert.AreEqual(stopT, startCharged + FlightFractionWhileBraking(charged, brakeCharged), IntegrationTolerance);
        }

        [Test]
        public void TooShortFlight_ShortensTheBrakingAndStartsAtTheVeryStart()
        {
            // Arrange: 0.8 s of braking cannot fit in a 0.2 s flight that must stop at about 90 % of its time.
            float stopT = ReactionSlowMotion.TimeAtProgress(ProjectileCurve(), Defaults.reactionStopAt);

            // Act
            float brake = ReactionSlowMotion.BrakeSeconds(ShortestFlight, stopT, Defaults.reactionSlowSeconds);
            float start = ReactionSlowMotion.BrakeStart(ShortestFlight, stopT, brake);

            // Assert
            Assert.Less(brake, Defaults.reactionSlowSeconds);
            Assert.AreEqual(2f * ShortestFlight * stopT, brake, Tolerance);
            Assert.AreEqual(0f, start, Tolerance);
            Assert.AreEqual(stopT, start + FlightFractionWhileBraking(ShortestFlight, brake), IntegrationTolerance);
        }

        [Test]
        public void TimeAtProgress_WithoutCurve_IsTheProgress()
        {
            Assert.AreEqual(Defaults.reactionStopAt, ReactionSlowMotion.TimeAtProgress(null, Defaults.reactionStopAt), Tolerance);
        }

        [Test]
        public void TimeAtProgress_CurveThatNeverArrives_IsCappedBeforeTheEnd()
        {
            // Arrange: a curve that stops at half the way never reaches 90 %.
            var halfway = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0.5f));

            // Act
            float stopT = ReactionSlowMotion.TimeAtProgress(halfway, 0.9f);

            // Assert
            Assert.AreEqual(ReactionSlowMotion.MaxStopTime, stopT, Tolerance);
            Assert.Less(stopT, 1f);
        }

        // ----------------------------------------------------------------- ramps
        [Test]
        public void BrakingSpeed_IsOneAtTheStartAndZeroFromTheEnd()
        {
            float brake = Defaults.reactionSlowSeconds;

            Assert.AreEqual(1f, ReactionSlowMotion.BrakingSpeed(0f, brake));
            Assert.AreEqual(0f, ReactionSlowMotion.BrakingSpeed(brake, brake));
            Assert.AreEqual(0f, ReactionSlowMotion.BrakingSpeed(brake * 2f, brake));
        }

        [Test]
        public void BrakingSpeed_NeverIncreasesWhileBraking()
        {
            float brake = Defaults.reactionSlowSeconds;
            float previous = ReactionSlowMotion.BrakingSpeed(0f, brake);

            for (int i = 1; i <= 200; i++)
            {
                float speed = ReactionSlowMotion.BrakingSpeed(brake * i / 200f, brake);
                Assert.LessOrEqual(speed, previous);
                previous = speed;
            }
        }

        [Test]
        public void BrakingSpeed_WithoutBrakingTime_IsStopped()
        {
            Assert.AreEqual(0f, ReactionSlowMotion.BrakingSpeed(0f, 0f));
        }

        [Test]
        public void ResumingSpeed_FromStandstill_RisesFromZeroToOneAndNeverDrops()
        {
            float resume = Defaults.reactionResumeSeconds;
            float previous = ReactionSlowMotion.ResumingSpeed(0f, resume, 0f);
            Assert.AreEqual(0f, previous);

            for (int i = 1; i <= 200; i++)
            {
                float speed = ReactionSlowMotion.ResumingSpeed(resume * i / 200f, resume, 0f);
                Assert.GreaterOrEqual(speed, previous);
                previous = speed;
            }

            Assert.AreEqual(1f, ReactionSlowMotion.ResumingSpeed(resume, resume, 0f));
            Assert.AreEqual(1f, ReactionSlowMotion.ResumingSpeed(resume * 3f, resume, 0f));
        }

        [Test]
        public void ResumingSpeed_FromASlowedSpeed_StartsThereAndTakesProportionallyLess()
        {
            float resume = Defaults.reactionResumeSeconds;
            const float from = 0.5f;

            Assert.AreEqual(resume * 0.5f, ReactionSlowMotion.ResumingSeconds(resume, from), Tolerance);
            Assert.AreEqual(from, ReactionSlowMotion.ResumingSpeed(0f, resume, from), Tolerance);
            Assert.AreEqual(1f, ReactionSlowMotion.ResumingSpeed(resume * 0.5f, resume, from));
        }

        [Test]
        public void ResumingSpeed_FromFullSpeed_IsAlreadyNormal()
        {
            Assert.AreEqual(0f, ReactionSlowMotion.ResumingSeconds(Defaults.reactionResumeSeconds, 1f), Tolerance);
            Assert.AreEqual(1f, ReactionSlowMotion.ResumingSpeed(0f, Defaults.reactionResumeSeconds, 1f));
        }

        // ------------------------------------------------------------ the speed
        [TestCase(-0.5f, 0f)]
        [TestCase(0f, 0f)]
        [TestCase(0.25f, 0.25f)]
        [TestCase(1f, 1f)]
        [TestCase(1.5f, 1f)]
        public void Set_AnyValue_IsClampedAndWrittenToTimeScale(float requested, float expected)
        {
            CombatPresentationSpeed.Set(requested);

            Assert.AreEqual(expected, CombatPresentationSpeed.Current, Tolerance);
            Assert.AreEqual(expected, Time.timeScale, Tolerance);
        }

        [Test]
        public void Set_NotANumber_FallsBackToNormalSpeed()
        {
            CombatPresentationSpeed.Set(0.3f);

            CombatPresentationSpeed.Set(float.NaN);

            Assert.AreEqual(1f, CombatPresentationSpeed.Current, Tolerance);
            Assert.AreEqual(1f, Time.timeScale, Tolerance);
        }

        [Test]
        public void Restore_AfterAFullStop_BringsBackNormalSpeed()
        {
            CombatPresentationSpeed.Set(0f);

            CombatPresentationSpeed.Restore();

            Assert.AreEqual(1f, CombatPresentationSpeed.Current, Tolerance);
            Assert.AreEqual(1f, Time.timeScale, Tolerance);
        }

        [Test]
        public void Delta_AtNormalSpeed_IsTodaysClampedDelta()
        {
            CombatPresentationSpeed.Set(1f);

            Assert.AreEqual(0.016f, CombatPresentationSpeed.Delta(0.016f), 1e-6f);
            Assert.AreEqual(0.1f, CombatPresentationSpeed.Delta(0.5f), 1e-6f);
        }

        [Test]
        public void Delta_WhileSlowed_ScalesTheClampedDelta()
        {
            CombatPresentationSpeed.Set(0.5f);

            Assert.AreEqual(0.008f, CombatPresentationSpeed.Delta(0.016f), 1e-6f);
            Assert.AreEqual(0.05f, CombatPresentationSpeed.Delta(0.5f), 1e-6f);
        }

        [Test]
        public void Delta_WhenStopped_IsZero()
        {
            CombatPresentationSpeed.Set(0f);

            Assert.AreEqual(0f, CombatPresentationSpeed.Delta(0.05f));
        }

        // ------------------------------------------------------------- pacing
        [Test]
        public void Apply_OutOfRangeReactionValues_AreClamped()
        {
            // Arrange
            var wild = new CombatPacingProfile { reactionSlowSeconds = -3f, reactionResumeSeconds = 0f, reactionStopAt = 5f };

            try
            {
                // Act
                CombatPacing.Apply(wild);

                // Assert: the lower and upper bounds of the Inspector ranges.
                Assert.AreEqual(0.1f, CombatPacing.ReactionSlowSeconds, Tolerance);
                Assert.AreEqual(0.05f, CombatPacing.ReactionResumeSeconds, Tolerance);
                Assert.AreEqual(0.95f, CombatPacing.ReactionStopAt, Tolerance);
            }
            finally
            {
                CombatPacing.Apply(new CombatPacingProfile());
            }
        }

        [Test]
        public void Apply_DefaultProfile_KeepsTheStoryValues()
        {
            CombatPacing.Apply(new CombatPacingProfile());

            Assert.AreEqual(0.8f, CombatPacing.ReactionSlowSeconds, Tolerance);
            Assert.AreEqual(0.35f, CombatPacing.ReactionResumeSeconds, Tolerance);
            Assert.AreEqual(0.8f, CombatPacing.ReactionStopAt, Tolerance);
        }

        // --------------------------------------------------------------- hold
        [Test]
        public void NewHold_IsWaitingAtFullSpeed()
        {
            var hold = new ReactionHold();

            Assert.AreEqual(ReactionHoldState.Waiting, hold.State);
            Assert.IsFalse(hold.IsHeld);
            Assert.IsFalse(hold.IsDone);
            Assert.AreEqual(1f, hold.Speed);
            Assert.Less(hold.Flight, 0f);
        }

        [Test]
        public void Release_WhileWaiting_EndsTheHoldWithoutSlowingAnything()
        {
            var hold = new ReactionHold();

            hold.Release();

            Assert.AreEqual(ReactionHoldState.Done, hold.State);
            Assert.IsTrue(hold.IsDone);
            Assert.AreEqual(1f, hold.Speed);
        }

        [Test]
        public void Release_WhileHeld_StartsResumingFromStandstill()
        {
            var hold = new ReactionHold { State = ReactionHoldState.Held, Speed = 0f, Elapsed = 0.8f };

            hold.Release();

            Assert.AreEqual(ReactionHoldState.Resuming, hold.State);
            Assert.AreEqual(0f, hold.From, Tolerance);
            Assert.AreEqual(0f, hold.Elapsed, Tolerance);
        }

        [Test]
        public void Release_WhileSlowing_ResumesFromTheCurrentSpeed()
        {
            var hold = new ReactionHold { State = ReactionHoldState.Slowing, Speed = 0.4f, Elapsed = 0.3f };

            hold.Release();

            Assert.AreEqual(ReactionHoldState.Resuming, hold.State);
            Assert.AreEqual(0.4f, hold.From, Tolerance);
            Assert.AreEqual(0f, hold.Elapsed, Tolerance);
        }

        [Test]
        public void Release_WhileResumingOrDone_ChangesNothing()
        {
            var resuming = new ReactionHold { State = ReactionHoldState.Resuming, From = 0.2f, Elapsed = 0.1f };
            var done = new ReactionHold { State = ReactionHoldState.Done };

            resuming.Release();
            done.Release();

            Assert.AreEqual(ReactionHoldState.Resuming, resuming.State);
            Assert.AreEqual(0.2f, resuming.From, Tolerance);
            Assert.AreEqual(0.1f, resuming.Elapsed, Tolerance);
            Assert.AreEqual(ReactionHoldState.Done, done.State);
        }

        [Test]
        public void IsHeld_OnlyWhileHeld()
        {
            var hold = new ReactionHold();

            foreach (ReactionHoldState state in System.Enum.GetValues(typeof(ReactionHoldState)))
            {
                hold.State = state;
                Assert.AreEqual(state == ReactionHoldState.Held, hold.IsHeld, state.ToString());
            }
        }
    }
}
