using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatDiceVfx : MonoBehaviour
    {
        private sealed class DieInstance
        {
            public GameObject GameObject;
            public Transform Transform;
            public Rigidbody Body;
            public Collider Collider;
            public Renderer[] Renderers;
            public MaterialPropertyBlock PropertyBlock;
            public Quaternion PrefabRotation;
            public bool Active;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private CombatController controller;
        [SerializeField] private Transform vfxRoot;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private GameObject cubePrefab;
        [SerializeField] private GameObject spherePrefab;
        [SerializeField] private PhysicsMaterial physicsMaterial;
        [SerializeField, Min(0)] private int initialPoolSize = 3;
        [SerializeField, Min(1)] private int maxVisibleDice = 12;
        [FormerlySerializedAs("animationDuration")]
        [SerializeField, Min(0.1f)] private float minimumRollDuration = 1.25f;
        [SerializeField, Min(0.2f)] private float maximumRollDuration = 3.6f;
        [SerializeField, Min(0f)] private float settledHoldDuration = 0.32f;
        [SerializeField, Min(0.004f)] private float physicsStep = 0.011111f;
        [SerializeField, Range(1, 12)] private int maxSimulationStepsPerFrame = 8;
        [SerializeField, Min(0.1f)] private float diceSpacing = 1.45f;
        [SerializeField] private Vector2 arenaSize = new Vector2(6.2f, 4.6f);
        [SerializeField, Min(0.5f)] private float arenaWallHeight = 2.8f;
        [SerializeField, Min(0f)] private float launchHeight = 1.1f;
        [SerializeField, Min(0f)] private float launchForwardSpeed = 5.6f;
        [SerializeField, Min(0f)] private float launchSideSpeed = 3.2f;
        [SerializeField, Min(0f)] private float launchLift = 2.7f;
        [SerializeField, Min(0f)] private float brakingStart = 1.15f;
        [SerializeField, Min(0f)] private float initialLinearDamping = 0.12f;
        [SerializeField, Min(0f)] private float brakingLinearDamping = 3.8f;
        [SerializeField, Min(0f)] private float initialAngularDamping = 0.16f;
        [SerializeField, Min(0f)] private float brakingAngularDamping = 4.8f;
        [SerializeField, Min(0.01f)] private float settledLinearSpeed = 0.16f;
        [SerializeField, Min(0.01f)] private float settledAngularSpeed = 0.45f;
        [SerializeField] private Vector3 spawnOffset;
        [SerializeField] private float playerPresentationHeight = 0.18f;
        [SerializeField] private Color playerRollColor = new Color(0.95f, 0.78f, 0.26f, 1f);
        [SerializeField] private Color bossRollColor = new Color(0.96f, 0.035f, 0.02f, 1f);

        private readonly List<DieInstance> _cubePool = new List<DieInstance>(6);
        private readonly List<DieInstance> _activeDice = new List<DieInstance>(12);
        private readonly Queue<DiceSpec> _bossRollQueue = new Queue<DiceSpec>(4);

        private CombatController _boundController;
        private PhysicsMaterial _runtimePhysicsMaterial;
        private Scene _physicsScene;
        private PhysicsScene _localPhysicsScene;
        private Transform _arenaRoot;
        private BoxCollider _arenaFloor;
        private BoxCollider _arenaLeftWall;
        private BoxCollider _arenaRightWall;
        private BoxCollider _arenaNearWall;
        private BoxCollider _arenaFarWall;
        private float _rollStartedAt;
        private float _settledSince = -1f;
        private float _physicsAccumulator;
        private int _playSequence;
        private bool _usesAutomaticSpawnPoint;
        private bool _ownsPhysicsScene;
        private bool _currentRollIsBoss;

        public bool IsAnimating => _activeDice.Count > 0 || _bossRollQueue.Count > 0;
        public bool IsBossRollActive => _currentRollIsBoss && _activeDice.Count > 0;
        public int ActiveDiceCount => _activeDice.Count;
        public int PendingBossRollCount => _bossRollQueue.Count;
        public float MaximumAnimationDuration
            => Mathf.Max(minimumRollDuration, maximumRollDuration) + settledHoldDuration + physicsStep;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            EnsurePhysicsWorld();
            Prewarm();
            Bind();
            enabled = false;
        }

        private void OnDestroy()
        {
            Unbind();
            Stop();
            ReleasePhysicsWorld();
        }

        private void OnValidate()
        {
            initialPoolSize = Mathf.Max(0, initialPoolSize);
            maxVisibleDice = Mathf.Max(1, maxVisibleDice);
            minimumRollDuration = Mathf.Max(0.1f, minimumRollDuration);
            maximumRollDuration = Mathf.Max(minimumRollDuration, maximumRollDuration);
            settledHoldDuration = Mathf.Max(0f, settledHoldDuration);
            physicsStep = Mathf.Max(0.004f, physicsStep);
            maxSimulationStepsPerFrame = Mathf.Clamp(maxSimulationStepsPerFrame, 1, 12);
            diceSpacing = Mathf.Max(0.1f, diceSpacing);
            arenaSize.x = Mathf.Max(2f, arenaSize.x);
            arenaSize.y = Mathf.Max(2f, arenaSize.y);
            arenaWallHeight = Mathf.Max(0.5f, arenaWallHeight);
            launchHeight = Mathf.Max(0f, launchHeight);
            launchForwardSpeed = Mathf.Max(0f, launchForwardSpeed);
            launchSideSpeed = Mathf.Max(0f, launchSideSpeed);
            launchLift = Mathf.Max(0f, launchLift);
            brakingStart = Mathf.Max(0f, brakingStart);
            initialLinearDamping = Mathf.Max(0f, initialLinearDamping);
            brakingLinearDamping = Mathf.Max(0f, brakingLinearDamping);
            initialAngularDamping = Mathf.Max(0f, initialAngularDamping);
            brakingAngularDamping = Mathf.Max(0f, brakingAngularDamping);
            settledLinearSpeed = Mathf.Max(0.01f, settledLinearSpeed);
            settledAngularSpeed = Mathf.Max(0.01f, settledAngularSpeed);
        }

        public void Configure(CombatController combatController, Transform automaticSpawnPoint = null)
        {
            Unbind();
            Stop();
            controller = combatController;
            if (spawnPoint == null || _usesAutomaticSpawnPoint)
            {
                spawnPoint = automaticSpawnPoint;
                _usesAutomaticSpawnPoint = true;
            }

            EnsurePhysicsWorld();
            Prewarm();
            Bind();
        }

        public float PlayPlayerRoll(DiceSpec dice)
        {
            Stop();
            return BeginRoll(dice, playerRollColor, true, false);
        }

        public float Play(DiceSpec dice, Color color)
        {
            Stop();
            return BeginRoll(dice, color, false, false);
        }

        public float PlayBossRoll(DiceSpec dice)
        {
            if (!dice.IsConfigured) return 0f;
            _bossRollQueue.Enqueue(dice);
            if (_activeDice.Count == 0) StartNextBossRoll();
            enabled = IsAnimating;
            return MaximumAnimationDuration;
        }

        public void Stop()
        {
            _bossRollQueue.Clear();
            ReleaseActiveDice();
            SetArenaActive(false);
            _currentRollIsBoss = false;
            _physicsAccumulator = 0f;
            _settledSince = -1f;
            enabled = false;
        }

        private float BeginRoll(DiceSpec dice, Color color, bool centerOnScreen, bool bossRoll)
        {
            if (!dice.IsConfigured) return 0f;

            EnsurePhysicsWorld();
            Prewarm();
            int count = Mathf.Clamp(dice.Count, 1, Mathf.Max(1, maxVisibleDice));
            ResolvePresentationFrame(centerOnScreen, out Vector3 center, out Vector3 right, out Vector3 forward, out Vector3 up);
            int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt(count / (float)columns);
            float width = Mathf.Max(arenaSize.x, (columns - 1) * diceSpacing + 3.2f);
            float depth = Mathf.Max(arenaSize.y, (rows - 1) * diceSpacing + 3.4f);
            if (bossRoll)
            {
                width = Mathf.Max(5.2f, width * 0.86f);
                depth = Mathf.Max(4f, depth * 0.88f);
            }

            ConfigureArena(center, right, forward, up, width, depth);
            int sequence = ++_playSequence;
            Quaternion frameRotation = Quaternion.LookRotation(forward, up);
            for (int i = 0; i < count; i++)
            {
                int column = i % columns;
                int row = i / columns;
                float x = (column - (columns - 1) * 0.5f) * diceSpacing * 0.72f;
                float z = -depth * 0.34f + row * diceSpacing * 0.25f;
                float variation = Hash01(sequence * 131 + i * 17);
                float sideDirection = Hash01(sequence * 197 + i * 29) < 0.5f ? -1f : 1f;
                float angularX = SignedHash(sequence * 223 + i * 31);
                float angularY = SignedHash(sequence * 251 + i * 37);
                float angularZ = SignedHash(sequence * 277 + i * 41);
                Vector3 position = center
                                   + right * x
                                   + forward * z
                                   + up * (launchHeight + 0.7f + variation * 0.25f);
                Quaternion rotation = frameRotation
                                      * Quaternion.Euler(variation * 137f, variation * 211f, variation * 89f);
                Vector3 velocity = right * (sideDirection * launchSideSpeed * (0.82f + variation * 0.32f) - x * 0.2f)
                                   + forward * (launchForwardSpeed * (0.88f + variation * 0.24f))
                                   + up * (launchLift * (0.88f + variation * 0.24f));
                Vector3 angularVelocity = frameRotation * new Vector3(
                    AngularSpeed(angularX, variation),
                    AngularSpeed(angularY, 1f - variation),
                    AngularSpeed(angularZ, 0.5f + variation * 0.5f));

                DieInstance die = Acquire();
                ActivateDie(die, position, rotation * die.PrefabRotation, velocity, angularVelocity, color);
                _activeDice.Add(die);
            }

            _rollStartedAt = Time.realtimeSinceStartup;
            _settledSince = -1f;
            _physicsAccumulator = 0f;
            _currentRollIsBoss = bossRoll;
            Physics.SyncTransforms();
            enabled = _activeDice.Count > 0;
            PerformanceFrameBudget.RequestFullRate(MaximumAnimationDuration + 0.15f);
            return MaximumAnimationDuration;
        }

        private void Update()
        {
            if (_activeDice.Count == 0)
            {
                if (_bossRollQueue.Count > 0) StartNextBossRoll();
                else enabled = false;
                return;
            }

            float now = Time.realtimeSinceStartup;
            float elapsed = now - _rollStartedAt;
            UpdateDamping(elapsed);
            SimulatePhysics();

            if (elapsed >= maximumRollDuration)
            {
                CompleteActiveRoll();
                return;
            }

            if (elapsed < minimumRollDuration || !AllDiceSettled())
            {
                _settledSince = -1f;
                return;
            }

            if (_settledSince < 0f)
            {
                _settledSince = now;
                SleepActiveDice();
            }

            if (now - _settledSince >= settledHoldDuration) CompleteActiveRoll();
        }

        private void UpdateDamping(float elapsed)
        {
            float brakingEnd = Mathf.Max(brakingStart + 0.1f, maximumRollDuration - 0.45f);
            float progress = Mathf.InverseLerp(brakingStart, brakingEnd, elapsed);
            float linear = Mathf.Lerp(initialLinearDamping, brakingLinearDamping, progress);
            float angular = Mathf.Lerp(initialAngularDamping, brakingAngularDamping, progress);
            for (int i = 0; i < _activeDice.Count; i++)
            {
                Rigidbody body = _activeDice[i].Body;
                if (body == null) continue;
                body.linearDamping = linear;
                body.angularDamping = angular;
            }
        }

        private void SimulatePhysics()
        {
            if (!Application.isPlaying || !_localPhysicsScene.IsValid()) return;
            float maximumAccumulation = physicsStep * maxSimulationStepsPerFrame;
            _physicsAccumulator += Mathf.Min(Time.unscaledDeltaTime, maximumAccumulation);
            int steps = 0;
            while (_physicsAccumulator >= physicsStep && steps < maxSimulationStepsPerFrame)
            {
                _localPhysicsScene.Simulate(physicsStep);
                _physicsAccumulator -= physicsStep;
                steps++;
            }

            if (steps == maxSimulationStepsPerFrame)
                _physicsAccumulator = Mathf.Min(_physicsAccumulator, physicsStep);
        }

        private bool AllDiceSettled()
        {
            float linearThreshold = settledLinearSpeed * settledLinearSpeed;
            float angularThreshold = settledAngularSpeed * settledAngularSpeed;
            for (int i = 0; i < _activeDice.Count; i++)
            {
                Rigidbody body = _activeDice[i].Body;
                if (body == null) continue;
                if (body.IsSleeping()) continue;
                if (body.linearVelocity.sqrMagnitude > linearThreshold) return false;
                if (body.angularVelocity.sqrMagnitude > angularThreshold) return false;
            }

            return true;
        }

        private void SleepActiveDice()
        {
            for (int i = 0; i < _activeDice.Count; i++)
            {
                Rigidbody body = _activeDice[i].Body;
                if (body == null) continue;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.Sleep();
            }
        }

        private void CompleteActiveRoll()
        {
            ReleaseActiveDice();
            SetArenaActive(false);
            _currentRollIsBoss = false;
            _physicsAccumulator = 0f;
            _settledSince = -1f;
            if (_bossRollQueue.Count > 0) StartNextBossRoll();
            else enabled = false;
        }

        private void StartNextBossRoll()
        {
            if (_activeDice.Count > 0 || _bossRollQueue.Count == 0) return;
            DiceSpec dice = _bossRollQueue.Dequeue();
            BeginRoll(dice, bossRollColor, false, true);
        }

        private void OnEventRaised(CombatEvent combatEvent)
        {
            if (combatEvent.Type != CombatEventType.Roll || controller == null) return;
            CombatSession session = controller.Session;
            BossCombatantState boss = session != null ? session.Boss : null;
            if (boss == null || !ReferenceEquals(combatEvent.Source, boss)) return;

            DiceSpec dice = combatEvent.Dice;
            if (!dice.IsConfigured) dice = boss.Definition.BasicAttackDice;
            PlayBossRoll(dice);
        }

        private void Bind()
        {
            if (_boundController == controller) return;
            Unbind();
            _boundController = controller;
            if (_boundController != null) _boundController.EventRaised += OnEventRaised;
        }

        private void Unbind()
        {
            if (_boundController != null) _boundController.EventRaised -= OnEventRaised;
            _boundController = null;
        }

        private void EnsurePhysicsWorld()
        {
            if (vfxRoot != null)
            {
                if (!_localPhysicsScene.IsValid())
                {
                    _physicsScene = vfxRoot.gameObject.scene;
                    _localPhysicsScene = _physicsScene.GetPhysicsScene();
                }

                EnsurePhysicsMaterial();
                EnsureArena();
                return;
            }

            _cubePool.Clear();
            _activeDice.Clear();
            var rootObject = new GameObject("CombatDiceVfxRoot");
            if (Application.isPlaying)
            {
                _physicsScene = SceneManager.CreateScene(
                    $"CombatDicePhysics_{GetInstanceID()}",
                    new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                _localPhysicsScene = _physicsScene.GetPhysicsScene();
                SceneManager.MoveGameObjectToScene(rootObject, _physicsScene);
                _ownsPhysicsScene = true;
            }
            else
            {
                rootObject.transform.SetParent(transform, false);
                _physicsScene = gameObject.scene;
                _localPhysicsScene = _physicsScene.GetPhysicsScene();
            }

            vfxRoot = rootObject.transform;
            EnsurePhysicsMaterial();
            EnsureArena();
        }

        private void EnsurePhysicsMaterial()
        {
            if (physicsMaterial != null || _runtimePhysicsMaterial != null) return;
            _runtimePhysicsMaterial = new PhysicsMaterial("CombatDicePhysicsMaterial")
            {
                bounciness = 0.34f,
                dynamicFriction = 0.54f,
                staticFriction = 0.62f,
                bounceCombine = PhysicsMaterialCombine.Maximum,
                frictionCombine = PhysicsMaterialCombine.Average,
                hideFlags = HideFlags.DontSave
            };
        }

        private void EnsureArena()
        {
            if (_arenaRoot != null || vfxRoot == null) return;
            var arenaObject = new GameObject("DicePhysicsArena");
            arenaObject.layer = 2;
            _arenaRoot = arenaObject.transform;
            _arenaRoot.SetParent(vfxRoot, false);
            _arenaFloor = CreateArenaCollider();
            _arenaLeftWall = CreateArenaCollider();
            _arenaRightWall = CreateArenaCollider();
            _arenaNearWall = CreateArenaCollider();
            _arenaFarWall = CreateArenaCollider();
            arenaObject.SetActive(false);
        }

        private BoxCollider CreateArenaCollider()
        {
            BoxCollider collider = _arenaRoot.gameObject.AddComponent<BoxCollider>();
            collider.sharedMaterial = ActivePhysicsMaterial;
            return collider;
        }

        private void ConfigureArena(
            Vector3 center,
            Vector3 right,
            Vector3 forward,
            Vector3 up,
            float width,
            float depth)
        {
            EnsureArena();
            _arenaRoot.SetPositionAndRotation(center, Quaternion.LookRotation(forward, up));
            _arenaRoot.localScale = Vector3.one;
            float wallThickness = 0.24f;
            float halfWall = wallThickness * 0.5f;
            float halfHeight = arenaWallHeight * 0.5f;

            ConfigureCollider(_arenaFloor, new Vector3(0f, -0.1f, 0f), new Vector3(width, 0.2f, depth));
            ConfigureCollider(_arenaLeftWall, new Vector3(-width * 0.5f - halfWall, halfHeight, 0f), new Vector3(wallThickness, arenaWallHeight, depth + wallThickness * 2f));
            ConfigureCollider(_arenaRightWall, new Vector3(width * 0.5f + halfWall, halfHeight, 0f), new Vector3(wallThickness, arenaWallHeight, depth + wallThickness * 2f));
            ConfigureCollider(_arenaNearWall, new Vector3(0f, halfHeight, -depth * 0.5f - halfWall), new Vector3(width, arenaWallHeight, wallThickness));
            ConfigureCollider(_arenaFarWall, new Vector3(0f, halfHeight, depth * 0.5f + halfWall), new Vector3(width, arenaWallHeight, wallThickness));
            SetArenaActive(true);
        }

        private void ConfigureCollider(BoxCollider collider, Vector3 center, Vector3 size)
        {
            collider.center = center;
            collider.size = size;
            collider.sharedMaterial = ActivePhysicsMaterial;
            collider.isTrigger = false;
            collider.enabled = true;
        }

        private void SetArenaActive(bool active)
        {
            if (_arenaRoot != null) _arenaRoot.gameObject.SetActive(active);
        }

        private void Prewarm()
        {
            int target = Mathf.Max(0, initialPoolSize);
            while (_cubePool.Count < target) _cubePool.Add(CreateDie(_cubePool.Count));
        }

        private DieInstance Acquire()
        {
            for (int i = 0; i < _cubePool.Count; i++)
            {
                DieInstance pooled = _cubePool[i];
                if (pooled != null && pooled.GameObject != null && !pooled.Active) return pooled;
            }

            DieInstance die = CreateDie(_cubePool.Count);
            _cubePool.Add(die);
            return die;
        }

        private DieInstance CreateDie(int index)
        {
            GameObject prefab = cubePrefab != null ? cubePrefab : spherePrefab;
            GameObject instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, vfxRoot, false);
            }
            else
            {
                instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
                instance.transform.SetParent(vfxRoot, false);
                instance.transform.localScale = Vector3.one * 1.2f;
            }

            instance.name = $"DiceCube_{index}";
            SetLayerRecursively(instance.transform, 2);
            Collider bodyCollider = instance.GetComponent<Collider>();
            if (bodyCollider == null) bodyCollider = instance.AddComponent<BoxCollider>();
            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != bodyCollider) colliders[i].enabled = false;
            }

            Rigidbody body = instance.GetComponent<Rigidbody>();
            if (body == null) body = instance.AddComponent<Rigidbody>();
            ConfigurePooledBody(body);
            bodyCollider.sharedMaterial = ActivePhysicsMaterial;
            bodyCollider.enabled = false;

            Renderer primaryRenderer = instance.GetComponent<Renderer>();
            var die = new DieInstance
            {
                GameObject = instance,
                Transform = instance.transform,
                Body = body,
                Collider = bodyCollider,
                Renderers = primaryRenderer != null
                    ? new[] { primaryRenderer }
                    : instance.GetComponentsInChildren<Renderer>(true),
                PropertyBlock = new MaterialPropertyBlock(),
                PrefabRotation = instance.transform.localRotation
            };
            instance.SetActive(false);
            return die;
        }

        private static void ConfigurePooledBody(Rigidbody body)
        {
            body.mass = 1f;
            body.useGravity = false;
            body.isKinematic = true;
            body.detectCollisions = false;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.maxAngularVelocity = 35f;
            body.solverIterations = 8;
            body.solverVelocityIterations = 4;
        }

        private void ActivateDie(
            DieInstance die,
            Vector3 position,
            Quaternion rotation,
            Vector3 velocity,
            Vector3 angularVelocity,
            Color color)
        {
            die.Active = true;
            die.GameObject.SetActive(true);
            die.Transform.SetPositionAndRotation(position, rotation);
            die.Collider.sharedMaterial = ActivePhysicsMaterial;
            die.Collider.enabled = true;
            die.Body.isKinematic = false;
            die.Body.useGravity = true;
            die.Body.detectCollisions = true;
            die.Body.interpolation = RigidbodyInterpolation.None;
            die.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            die.Body.linearDamping = initialLinearDamping;
            die.Body.angularDamping = initialAngularDamping;
            die.Body.position = position;
            die.Body.rotation = rotation;
            die.Body.linearVelocity = velocity;
            die.Body.angularVelocity = angularVelocity;
            die.Body.WakeUp();
            ApplyColor(die, color);
        }

        private void ResolvePresentationFrame(
            bool centerOnScreen,
            out Vector3 center,
            out Vector3 right,
            out Vector3 forward,
            out Vector3 up)
        {
            if (centerOnScreen)
            {
                Camera camera = Camera.main;
                if (camera == null) camera = FindAnyObjectByType<Camera>();
                if (camera != null)
                {
                    Ray ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                    Plane plane = new Plane(Vector3.up, Vector3.up * playerPresentationHeight);
                    if (plane.Raycast(ray, out float distance))
                    {
                        center = ray.GetPoint(distance);
                        up = Vector3.up;
                        right = Vector3.ProjectOnPlane(camera.transform.right, up).normalized;
                        if (right.sqrMagnitude < 0.5f) right = Vector3.right;
                        forward = Vector3.Cross(right, up).normalized;
                        return;
                    }
                }
            }

            Transform anchor = spawnPoint != null ? spawnPoint : vfxRoot;
            center = anchor.position + anchor.rotation * spawnOffset;
            right = anchor.right.normalized;
            forward = anchor.forward.normalized;
            up = anchor.up.normalized;
        }

        private static void ApplyColor(DieInstance die, Color color)
        {
            for (int i = 0; i < die.Renderers.Length; i++)
            {
                Renderer renderer = die.Renderers[i];
                if (renderer == null) continue;
                Material shared = renderer.sharedMaterial;
                if (shared == null) continue;

                MaterialPropertyBlock properties = die.PropertyBlock;
                properties.Clear();
                renderer.GetPropertyBlock(properties);
                if (shared.HasProperty(BaseColorId)) properties.SetColor(BaseColorId, color);
                if (shared.HasProperty(ColorId)) properties.SetColor(ColorId, color);
                renderer.SetPropertyBlock(properties);
            }
        }

        private void ReleaseActiveDice()
        {
            for (int i = _activeDice.Count - 1; i >= 0; i--)
                ReleaseAt(i, _activeDice[i]);
        }

        private void ReleaseAt(int activeIndex, DieInstance die)
        {
            die.Active = false;
            if (die.Body != null)
            {
                die.Body.linearVelocity = Vector3.zero;
                die.Body.angularVelocity = Vector3.zero;
                die.Body.useGravity = false;
                die.Body.detectCollisions = false;
                die.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                die.Body.isKinematic = true;
                die.Body.Sleep();
            }

            if (die.Collider != null) die.Collider.enabled = false;
            if (die.GameObject != null) die.GameObject.SetActive(false);
            int last = _activeDice.Count - 1;
            _activeDice[activeIndex] = _activeDice[last];
            _activeDice.RemoveAt(last);
        }

        private void ReleasePhysicsWorld()
        {
            vfxRoot = null;
            _arenaRoot = null;
            _arenaFloor = null;
            _arenaLeftWall = null;
            _arenaRightWall = null;
            _arenaNearWall = null;
            _arenaFarWall = null;
            _cubePool.Clear();
            _activeDice.Clear();
            if (_ownsPhysicsScene && _physicsScene.IsValid() && _physicsScene.isLoaded)
                SceneManager.UnloadSceneAsync(_physicsScene);
            _ownsPhysicsScene = false;
            if (_runtimePhysicsMaterial != null)
            {
                if (Application.isPlaying) Destroy(_runtimePhysicsMaterial);
                else DestroyImmediate(_runtimePhysicsMaterial);
                _runtimePhysicsMaterial = null;
            }
        }

        private PhysicsMaterial ActivePhysicsMaterial
            => physicsMaterial != null ? physicsMaterial : _runtimePhysicsMaterial;

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++) SetLayerRecursively(root.GetChild(i), layer);
        }

        private static float AngularSpeed(float signedValue, float variation)
        {
            float direction = signedValue < 0f ? -1f : 1f;
            return direction * Mathf.Lerp(12f, 24f, Mathf.Clamp01(Mathf.Abs(signedValue) + variation * 0.35f));
        }

        private static float SignedHash(int value)
        {
            return Hash01(value) * 2f - 1f;
        }

        private static float Hash01(int value)
        {
            unchecked
            {
                uint hash = (uint)value;
                hash ^= hash >> 16;
                hash *= 0x7feb352du;
                hash ^= hash >> 15;
                hash *= 0x846ca68bu;
                hash ^= hash >> 16;
                return (hash & 0x00ffffffu) / 16777215f;
            }
        }
    }
}
