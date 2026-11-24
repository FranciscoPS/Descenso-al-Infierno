using System;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// A camera pose described as an orbit around the point of the table it looks at: that point
    /// (<see cref="Pivot"/>), the distance to it, yaw, pitch, roll and the vertical field of view.
    /// Blending in this space keeps the board centred while the camera travels: the look point
    /// slides over the table and the camera swings around it, so a transition between two shots
    /// that both frame the board never drifts off it halfway. Pure math, no scene access.
    /// </summary>
    [Serializable]
    public struct CameraOrbitPose
    {
        /// <summary>Scalar channels a blend interpolates: pivot x, y, z, distance, yaw, pitch, roll, field of view.</summary>
        public const int Channels = 8;

        /// <summary>Above this pitch the heading is read from the camera's up vector (top-down shots).</summary>
        private const float TopDownPitch = 80f;

        /// <summary>Point of the table the camera looks at.</summary>
        public Vector3 Pivot;
        /// <summary>Distance from the camera to <see cref="Pivot"/>.</summary>
        public float Distance;
        /// <summary>Heading in degrees around the world up axis; 0 looks along +Z.</summary>
        public float Yaw;
        /// <summary>Degrees below the horizon; 90 looks straight down.</summary>
        public float Pitch;
        /// <summary>Degrees around the view axis.</summary>
        public float Roll;
        /// <summary>Vertical field of view in degrees.</summary>
        public float FieldOfView;

        public Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, Roll);
        public Vector3 Position => Pivot - Rotation * Vector3.forward * Distance;

        /// <summary>
        /// Reads a camera pose. The pivot is where the view axis meets the horizontal plane at
        /// <paramref name="tableHeight"/>; a camera that does not look down at that plane keeps
        /// its pivot <paramref name="fallbackDistance"/> ahead.
        /// </summary>
        public static CameraOrbitPose FromTransform(Vector3 position, Quaternion rotation, float fieldOfView, float tableHeight, float fallbackDistance)
        {
            Vector3 forward = rotation * Vector3.forward;
            Vector3 up = rotation * Vector3.up;
            // Atan2 rather than Asin: stays exact near straight down, where Asin loses precision.
            float pitch = Mathf.Atan2(-forward.y, new Vector2(forward.x, forward.z).magnitude) * Mathf.Rad2Deg;

            // Near top-down the forward heading degenerates; the up vector then says where "up the screen" points.
            Vector3 heading = pitch < TopDownPitch ? forward : up;
            heading.y = 0f;
            float yaw = heading.sqrMagnitude > 1e-8f ? Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg : 0f;
            Quaternion upright = Quaternion.Euler(pitch, yaw, 0f);
            float roll = Vector3.SignedAngle(upright * Vector3.up, up, forward);

            float distance = Mathf.Max(0.01f, fallbackDistance);
            if (forward.y < -1e-4f)
            {
                float along = (tableHeight - position.y) / forward.y;
                if (along > 0.01f) distance = along;
            }

            return new CameraOrbitPose
            {
                Pivot = position + forward * distance,
                Distance = distance,
                Yaw = Mathf.Repeat(yaw, 360f),
                Pitch = pitch,
                Roll = roll,
                FieldOfView = fieldOfView
            };
        }

        /// <summary>Interpolates every channel; yaw and roll take the shortest way round.</summary>
        public static CameraOrbitPose Lerp(CameraOrbitPose from, CameraOrbitPose to, float t)
        {
            t = Mathf.Clamp01(t);
            return new CameraOrbitPose
            {
                Pivot = Vector3.LerpUnclamped(from.Pivot, to.Pivot, t),
                Distance = Mathf.LerpUnclamped(from.Distance, to.Distance, t),
                Yaw = from.Yaw + Mathf.DeltaAngle(from.Yaw, to.Yaw) * t,
                Pitch = Mathf.LerpUnclamped(from.Pitch, to.Pitch, t),
                Roll = from.Roll + Mathf.DeltaAngle(from.Roll, to.Roll) * t,
                FieldOfView = Mathf.LerpUnclamped(from.FieldOfView, to.FieldOfView, t)
            };
        }

        /// <summary>True when the channel is an angle that wraps at 360 degrees.</summary>
        public static bool IsAngleChannel(int channel) => channel == 4 || channel == 6;

        public float this[int channel]
        {
            get
            {
                switch (channel)
                {
                    case 0: return Pivot.x;
                    case 1: return Pivot.y;
                    case 2: return Pivot.z;
                    case 3: return Distance;
                    case 4: return Yaw;
                    case 5: return Pitch;
                    case 6: return Roll;
                    case 7: return FieldOfView;
                    default: throw new ArgumentOutOfRangeException(nameof(channel));
                }
            }
            set
            {
                switch (channel)
                {
                    case 0: Pivot.x = value; break;
                    case 1: Pivot.y = value; break;
                    case 2: Pivot.z = value; break;
                    case 3: Distance = value; break;
                    case 4: Yaw = value; break;
                    case 5: Pitch = value; break;
                    case 6: Roll = value; break;
                    case 7: FieldOfView = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(channel));
                }
            }
        }
    }

    /// <summary>
    /// Moves a camera from where it is to a target <see cref="CameraOrbitPose"/> in a fixed time,
    /// with a cubic Hermite curve per channel that starts at the camera's current speed and lands
    /// at rest. From rest it is a plain ease-in-out (smoothstep); when a new shot interrupts a
    /// transition halfway the camera keeps its momentum instead of stopping dead and starting
    /// again. The target may move while the blend runs (a card that is still sliding): the curve
    /// always ends on its latest value. Pure math, unit tested.
    /// </summary>
    public sealed class CameraBlend
    {
        /// <summary>Largest inherited tangent, as a multiple of the distance left: 3 is the most a Hermite takes without overshooting.</summary>
        private const float MaxTangentRatio = 3f;

        private readonly float[] _start = new float[CameraOrbitPose.Channels];
        private readonly float[] _startTangent = new float[CameraOrbitPose.Channels];
        private readonly float[] _velocity = new float[CameraOrbitPose.Channels];
        private CameraOrbitPose _current;
        private bool _hasPose;
        private bool _pendingBegin;
        private float _pendingDuration;
        private float _duration;
        private float _elapsed;

        public CameraOrbitPose Current => _current;
        public bool HasPose => _hasPose;
        public bool IsBlending => _hasPose && (_pendingBegin || _elapsed < _duration);

        /// <summary>Channel velocity in units (or degrees) per second, measured over the last step.</summary>
        public float Velocity(int channel) => _velocity[channel];

        /// <summary>Jump to <paramref name="pose"/> at rest.</summary>
        public void Snap(CameraOrbitPose pose)
        {
            _current = pose;
            _hasPose = true;
            _pendingBegin = false;
            _duration = 0f;
            _elapsed = 0f;
            Array.Clear(_velocity, 0, _velocity.Length);
        }

        /// <summary>Start travelling from the current pose and speed; the next <see cref="Step"/> sets the destination.</summary>
        public void Begin(float duration)
        {
            _pendingBegin = true;
            _pendingDuration = Mathf.Max(0f, duration);
        }

        /// <summary>Advance by <paramref name="deltaTime"/> seconds towards <paramref name="target"/>.</summary>
        public CameraOrbitPose Step(CameraOrbitPose target, float deltaTime)
        {
            if (!_hasPose)
            {
                Snap(target);
                return _current;
            }

            bool cut = false;
            if (_pendingBegin)
            {
                StartFromCurrent(target);
                cut = _duration <= 0f;
            }
            CameraOrbitPose previous = _current;
            _elapsed += Mathf.Max(0f, deltaTime);

            if (cut)
            {
                // A cut has no speed to carry into the next transition.
                _current = Unwrapped(target, previous);
                Array.Clear(_velocity, 0, _velocity.Length);
                return _current;
            }

            if (_duration <= 0f || _elapsed >= _duration)
            {
                _current = Unwrapped(target, previous);
            }
            else
            {
                float s = _elapsed / _duration;
                float s2 = s * s;
                float s3 = s2 * s;
                float h00 = 2f * s3 - 3f * s2 + 1f;
                float h10 = s3 - 2f * s2 + s;
                float h01 = -2f * s3 + 3f * s2;
                CameraOrbitPose end = Unwrapped(target, _start);
                CameraOrbitPose next = default;
                for (int i = 0; i < CameraOrbitPose.Channels; i++)
                    next[i] = h00 * _start[i] + h10 * _startTangent[i] + h01 * end[i];
                _current = next;
            }

            if (deltaTime > 1e-5f)
            {
                for (int i = 0; i < CameraOrbitPose.Channels; i++)
                {
                    float change = CameraOrbitPose.IsAngleChannel(i)
                        ? Mathf.DeltaAngle(previous[i], _current[i])
                        : _current[i] - previous[i];
                    _velocity[i] = change / deltaTime;
                }
            }
            return _current;
        }

        private void StartFromCurrent(CameraOrbitPose target)
        {
            _pendingBegin = false;
            _duration = _pendingDuration;
            _elapsed = 0f;
            CameraOrbitPose end = Unwrapped(target, _current);
            for (int i = 0; i < CameraOrbitPose.Channels; i++)
            {
                _start[i] = _current[i];
                float remaining = Mathf.Abs(end[i] - _current[i]);
                float limit = remaining * MaxTangentRatio;
                _startTangent[i] = Mathf.Clamp(_velocity[i] * _duration, -limit, limit);
            }
        }

        /// <summary>Puts the angle channels of <paramref name="pose"/> on the same turn as <paramref name="reference"/>.</summary>
        private static CameraOrbitPose Unwrapped(CameraOrbitPose pose, CameraOrbitPose reference)
        {
            pose.Yaw = reference.Yaw + Mathf.DeltaAngle(reference.Yaw, pose.Yaw);
            pose.Roll = reference.Roll + Mathf.DeltaAngle(reference.Roll, pose.Roll);
            return pose;
        }

        private static CameraOrbitPose Unwrapped(CameraOrbitPose pose, float[] reference)
        {
            pose.Yaw = reference[4] + Mathf.DeltaAngle(reference[4], pose.Yaw);
            pose.Roll = reference[6] + Mathf.DeltaAngle(reference[6], pose.Roll);
            return pose;
        }
    }
}
