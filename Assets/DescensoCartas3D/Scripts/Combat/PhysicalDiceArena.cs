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
        private readonly List<MeshCollider> _colliders = new List<MeshCollider>();
        private readonly List<BoxCollider> _tray = new List<BoxCollider>();
        private readonly PhysicsMaterial _contact;
        private readonly PhysicsMaterial _feltContact;
        private readonly PhysicsMaterial _slideContact;
        private readonly float[] _stillTime;
        private readonly float[] _blockedTime;
        private readonly bool[] _sliding;
        private readonly bool[] _settled;
        private readonly int[] _values;
        private readonly Quaternion[] _labelRotations;
        private int _settledCount;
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
        /// <summary>How the labels of each die are turned: a symmetry of the solid, identity in free physics.</summary>
        public IReadOnlyList<Quaternion> LabelRotations => _labelRotations;
        /// <summary>The faces the deck dealt for this throw, or null in free physics.</summary>
        public IReadOnlyList<int> PlannedFaces { get; private set; }

        /// <summary>
        /// A tray whose dice come to rest showing <paramref name="targetFaces"/> (DAI-39, AC-5). A scout tray plays
        /// the same seed first; then only the labels of each die are turned, by the symmetry that puts the dealt number
        /// on the face that ends on top. Bodies and launch are the ones of the seed, so the throw is the scouted one.
        /// If the scout does not settle the tray comes back with free physics: nothing is relaunched or corrected.
        /// </summary>
        public static PhysicalDiceArena CreateForFaces(DiceSpec spec, int seed, IReadOnlyList<int> targetFaces)
        {
            Quaternion[] rotations = null;
            using (var scout = new PhysicalDiceArena(spec, seed))
            {
                while (!scout.IsComplete && !scout.HasFailed) scout.Step();
                if (scout.IsComplete)
                {
                    rotations = new Quaternion[spec.Count];
                    for (int i = 0; i < rotations.Length; i++)
                        rotations[i] = scout.Geometry.SymmetryMapping(targetFaces[i], scout.Values[i]);
                }
            }
            if (rotations == null) return new PhysicalDiceArena(spec, seed);
            return new PhysicalDiceArena(spec, seed, rotations) { PlannedFaces = targetFaces };
        }

        /// <summary>
        /// Launches the dice of <paramref name="spec"/> from <paramref name="seed"/> in a physics scene of their own.
        /// <paramref name="labelRotations"/> turns the numbers of each die (not the die); null leaves them as built.
        /// </summary>
        public PhysicalDiceArena(DiceSpec spec, int seed, IReadOnlyList<Quaternion> labelRotations = null)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("La bandeja física requiere Play Mode.");
            if (spec.Count > 20) throw new ArgumentOutOfRangeException(nameof(spec), "Máximo 20 dados por bandeja.");
            Geometry = DiceGeometry.Create(spec.Sides);
            Mesh = Geometry.CreateMesh();
            _random = new System.Random(seed);
            _stillTime = new float[spec.Count];
            _blockedTime = new float[spec.Count];
            _sliding = new bool[spec.Count];
            _settled = new bool[spec.Count];
            _values = new int[spec.Count];
            _labelRotations = new Quaternion[spec.Count];
            for (int i = 0; i < spec.Count; i++)
                _labelRotations[i] = labelRotations != null ? labelRotations[i] : Quaternion.identity;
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
                // Smooth dice/rail contacts let a tilted die slide off instead of staying wedged.
                dynamicFriction = 0f, staticFriction = 0f, bounciness = 0.24f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            _feltContact = new PhysicsMaterial("DiceFeltContact")
            {
                // With Average combining, the felt still gives the dice 0.4 friction on the floor.
                dynamicFriction = 0.8f, staticFriction = 0.8f, bounciness = 0.24f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            _slideContact = new PhysicsMaterial("DiceSlideContact")
            {
                dynamicFriction = 0f, staticFriction = 0f, bounciness = 0.24f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            AddBox("Felt", new Vector3(0f, -0.15f, 0f), new Vector3(Size.x, 0.3f, Size.y), _feltContact);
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
                _colliders.Add(collider);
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

        private void AddBox(string name, Vector3 position, Vector3 size, PhysicsMaterial material = null)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = 2;
            box.transform.SetParent(Root.transform, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            var collider = box.GetComponent<BoxCollider>();
            collider.sharedMaterial = material != null ? material : _contact;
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
        }

        public void Step()
        {
            if (_disposed || IsComplete || HasFailed) return;
            _elapsed += StepSeconds;
            foreach (Rigidbody body in _bodies)
                if (!body.isKinematic && !body.IsSleeping()) body.AddForce(Vector3.down * 9.81f, ForceMode.Acceleration);
            _physics.Simulate(StepSeconds);
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_settled[i]) continue;
                Rigidbody body = _bodies[i];
                Vector3 localPosition = body.position - Origin;
                bool quiet = body.IsSleeping() || (body.linearVelocity.sqrMagnitude < 0.0064f
                    && body.angularVelocity.sqrMagnitude < 0.0225f);
                bool flat = Geometry.TryReadTopFace(body.rotation, out int value);
                float lowest = Geometry.LowestPoint(localPosition, body.rotation);
                bool onFloor = lowest > -0.05f && lowest < 0.065f;
                bool inside = Mathf.Abs(localPosition.x) < Size.x * 0.5f
                    && Mathf.Abs(localPosition.z) < Size.y * 0.5f;
                bool validRest = flat && onFloor && inside;
                _blockedTime[i] = quiet && !validRest ? _blockedTime[i] + StepSeconds : 0f;
                if (_blockedTime[i] >= 0.75f && !_sliding[i])
                {
                    // Release a friction wedge under gravity, without a new impulse or orientation.
                    _sliding[i] = true;
                    _colliders[i].sharedMaterial = _slideContact;
                    body.WakeUp();
                }
                else if (validRest && _sliding[i])
                {
                    _sliding[i] = false;
                    _colliders[i].sharedMaterial = _contact;
                }
                _stillTime[i] = quiet && validRest ? _stillTime[i] + StepSeconds : 0f;
                if (_stillTime[i] < 0.35f) continue;

                // Latch each physical result as soon as it is valid. Sleep alone is not enough:
                // another rolling die can wake it and change its face while the tray is waiting.
                // Rest is judged on the bare solid above; the result is the number its labels show on that face.
                _values[i] = Geometry.LabelOn(value, _labelRotations[i]);
                _settled[i] = true;
                _settledCount++;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            // Never launch again behind the player's back, even on an edge or after a long roll.
            // A genuinely unresolved tray uses the existing explicit retry UI without applying damage.
            if (_settledCount == _bodies.Count) IsComplete = true;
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
                Object.DestroyImmediate(_feltContact);
                Object.DestroyImmediate(_slideContact);
                return;
            }
#endif
            if (_scene.IsValid() && _scene.isLoaded) SceneManager.UnloadSceneAsync(_scene);
            Object.Destroy(Mesh);
            Object.Destroy(_contact);
            Object.Destroy(_feltContact);
            Object.Destroy(_slideContact);
        }
    }
}
