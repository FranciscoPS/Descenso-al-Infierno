using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.Combat
{
    // The board deliberately disables automatic physics. This tray owns and steps
    // a separate PhysX scene, so dice never change the board's simulation settings.
    public sealed class PhysicalDiceArena : IDisposable
    {
        public const float StepSeconds = 1f / 60f;
        public static readonly Vector3 Origin = new Vector3(1000f, 0f, 1000f);
        private readonly Scene _scene;
        private readonly PhysicsScene _physics;
        private readonly System.Random _random;
        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<BoxCollider> _tray = new List<BoxCollider>();
        private readonly PhysicsMaterial _contact;
        private readonly float[] _stillTime;
        private readonly float[] _attemptTime;
        private readonly float[] _unsettledTime;
        private readonly int[] _values;
        private float _elapsed;
        private bool _disposed;

        public GameObject Root { get; }
        public DiceGeometry Geometry { get; }
        public Mesh Mesh { get; }
        public IReadOnlyList<Rigidbody> Bodies => _bodies;
        public IReadOnlyList<BoxCollider> Tray => _tray;
        public IReadOnlyList<int> Values => _values;
        public Vector2 Size { get; }
        public bool IsComplete { get; private set; }
        public bool HasFailed { get; private set; }
        public int RecoveryCount { get; private set; }

        public PhysicalDiceArena(DiceSpec spec, int seed)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("La bandeja física requiere Play Mode.");
            if (spec.Count > 20) throw new ArgumentOutOfRangeException(nameof(spec), "Máximo 20 dados por bandeja.");
            Geometry = DiceGeometry.Create(spec.Sides);
            Mesh = Geometry.CreateMesh();
            _random = new System.Random(seed);
            _stillTime = new float[spec.Count];
            _attemptTime = new float[spec.Count];
            _unsettledTime = new float[spec.Count];
            _values = new int[spec.Count];
            Size = new Vector2(Mathf.Max(6.6f, Mathf.Min(5, spec.Count) * 1.9f + 0.8f),
                Mathf.Max(4.4f, Mathf.Ceil(spec.Count / 5f) * 1.8f + 1.8f));
            _scene = SceneManager.CreateScene($"DicePhysics_{Guid.NewGuid():N}",
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            _physics = _scene.GetPhysicsScene();
            Root = new GameObject("PhysicalDiceTray") { hideFlags = HideFlags.DontSave };
            SceneManager.MoveGameObjectToScene(Root, _scene);
            Root.transform.position = Origin;
            _contact = new PhysicsMaterial("DiceContact")
            {
                dynamicFriction = 0.58f, staticFriction = 0.62f, bounciness = 0.24f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            AddBox("Felt", new Vector3(0f, -0.15f, 0f), new Vector3(Size.x, 0.3f, Size.y));
            AddBox("LeftRail", new Vector3(-Size.x / 2f - 0.15f, 0.7f, 0f), new Vector3(0.3f, 1.7f, Size.y + 0.6f));
            AddBox("RightRail", new Vector3(Size.x / 2f + 0.15f, 0.7f, 0f), new Vector3(0.3f, 1.7f, Size.y + 0.6f));
            AddBox("BackRail", new Vector3(0f, 0.7f, Size.y / 2f + 0.15f), new Vector3(Size.x, 1.7f, 0.3f));
            AddBox("FrontRail", new Vector3(0f, 0.7f, -Size.y / 2f - 0.15f), new Vector3(Size.x, 1.7f, 0.3f));

            for (int i = 0; i < spec.Count; i++)
            {
                var die = new GameObject($"D{spec.Sides}_{i + 1}");
                die.layer = 2;
                die.transform.SetParent(Root.transform, false);
                var collider = die.AddComponent<MeshCollider>();
                collider.sharedMesh = Mesh;
                collider.convex = true;
                collider.sharedMaterial = _contact;
                collider.contactOffset = 0.005f;
                var body = die.AddComponent<Rigidbody>();
                body.mass = 1f;
                body.useGravity = false;
                body.linearDamping = 0.18f;
                body.angularDamping = 0.28f;
                body.maxAngularVelocity = 28f;
                body.solverIterations = 12;
                body.solverVelocityIterations = 4;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                _bodies.Add(body);
                Launch(i);
            }
        }

        private void AddBox(string name, Vector3 position, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = 2;
            box.transform.SetParent(Root.transform, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            var collider = box.GetComponent<BoxCollider>();
            collider.sharedMaterial = _contact;
            _tray.Add(collider);
        }

        private void Launch(int index)
        {
            Rigidbody body = _bodies[index];
            int columns = Mathf.Min(5, _stillTime.Length);
            int row = index / columns;
            int rows = Mathf.CeilToInt(_stillTime.Length / (float)columns);
            body.position = Origin + new Vector3((index % columns - (columns - 1) * 0.5f) * 1.75f + Range(-0.12f, 0.12f),
                2.1f + Range(0f, 0.5f), (row - (rows - 1) * 0.5f) * 1.65f + Range(-0.12f, 0.12f));
            // Uniform orientation, rather than Euler angles or a chosen result face.
            float u = Range(0f, 1f), v = Range(0f, 2f * Mathf.PI), w = Range(0f, 2f * Mathf.PI);
            body.rotation = new Quaternion(Mathf.Sqrt(1f - u) * Mathf.Sin(v), Mathf.Sqrt(1f - u) * Mathf.Cos(v),
                Mathf.Sqrt(u) * Mathf.Sin(w), Mathf.Sqrt(u) * Mathf.Cos(w));
            body.linearVelocity = new Vector3(Range(-1.4f, 1.4f), Range(-1.4f, -0.3f), Range(-1.4f, 1.4f));
            body.angularVelocity = new Vector3(Range(-17f, 17f), Range(-17f, 17f), Range(-17f, 17f));
            body.WakeUp();
            _stillTime[index] = 0f;
            _attemptTime[index] = 0f;
            _unsettledTime[index] = 0f;
        }

        public void Step()
        {
            if (_disposed || IsComplete || HasFailed) return;
            _elapsed += StepSeconds;
            foreach (Rigidbody body in _bodies)
                if (!body.IsSleeping()) body.AddForce(Vector3.down * 9.81f, ForceMode.Acceleration);
            _physics.Simulate(StepSeconds);
            bool allReady = true;
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody body = _bodies[i];
                _attemptTime[i] += StepSeconds;
                Vector3 localPosition = body.position - Origin;
                bool quiet = body.IsSleeping() || (body.linearVelocity.sqrMagnitude < 0.0064f
                    && body.angularVelocity.sqrMagnitude < 0.0225f);
                bool flat = Geometry.TryReadTopFace(body.rotation, out _values[i]);
                float lowest = Geometry.LowestPoint(localPosition, body.rotation);
                bool onFloor = lowest > -0.05f && lowest < 0.065f;
                bool inside = Mathf.Abs(localPosition.x) < Size.x * 0.5f
                    && Mathf.Abs(localPosition.z) < Size.y * 0.5f;
                _stillTime[i] = quiet && flat && onFloor && inside ? _stillTime[i] + StepSeconds : 0f;
                if (_stillTime[i] >= 0.35f) continue;
                allReady = false;
                // A die genuinely mid-roll can dip under the velocity threshold for a single frame
                // (a bounce apex, a near-stop before its last tumble) without being stuck at all, so
                // relaunching on one such frame fired on dice that were about to settle on their own.
                // Only a die that stays quiet without ever reaching a valid resting face — balanced on
                // an edge or a corner — should count as stuck, and that has to hold for a stretch of
                // time, not a single physics step.
                bool balancedButQuiet = quiet && (!flat || !onFloor) && inside && localPosition.y >= -1f;
                _unsettledTime[i] = balancedButQuiet ? _unsettledTime[i] + StepSeconds : 0f;
                if (localPosition.y < -1f || !inside || _attemptTime[i] > 5f || _unsettledTime[i] > 1.5f)
                {
                    RecoveryCount++;
                    Launch(i);
                }
            }
            if (allReady)
            {
                IsComplete = true;
                foreach (Rigidbody body in _bodies)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.isKinematic = true;
                }
            }
            else if (_elapsed >= 20f) HasFailed = true;
        }

        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (Root != null) Root.SetActive(false);
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(_scene, true);
                Object.DestroyImmediate(Mesh);
                Object.DestroyImmediate(_contact);
                return;
            }
#endif
            if (_scene.IsValid() && _scene.isLoaded) SceneManager.UnloadSceneAsync(_scene);
            Object.Destroy(Mesh);
            Object.Destroy(_contact);
        }
    }
}
