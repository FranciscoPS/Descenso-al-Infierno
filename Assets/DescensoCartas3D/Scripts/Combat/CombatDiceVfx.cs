using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatDiceVfx : MonoBehaviour
    {
        private sealed class DieInstance
        {
            public GameObject GameObject;
            public Transform Transform;
            public Renderer[] Renderers;
            public MaterialPropertyBlock PropertyBlock;
            public Quaternion PrefabRotation;
            public Vector3 BasePosition;
            public Quaternion BaseRotation;
            public Vector3 Up;
            public Vector3 AngularVelocity;
            public float StartTime;
            public float Duration;
            public float BounceHeight;
            public float BounceCycles;
            public bool Active;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private CombatController controller;
        [SerializeField] private Transform vfxRoot;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private GameObject cubePrefab;
        [SerializeField] private GameObject spherePrefab;
        [SerializeField, Min(0)] private int initialPoolSize = 3;
        [SerializeField, Min(1)] private int maxVisibleDice = 12;
        [SerializeField, Min(0.05f)] private float animationDuration = 0.8f;
        [SerializeField, Min(0f)] private float diceSpacing = 0.55f;
        [SerializeField, Min(0f)] private float bounceHeight = 0.55f;
        [SerializeField, Min(0.5f)] private float bounceCycles = 2.5f;
        [SerializeField, Min(0f)] private float rotationSpeed = 540f;
        [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0.2f, 0f);
        [SerializeField] private Color playerRollColor = new Color(0.95f, 0.78f, 0.26f, 1f);
        [SerializeField] private Color bossRollColor = new Color(0.88f, 0.18f, 0.13f, 1f);

        private readonly List<DieInstance> _cubePool = new List<DieInstance>(6);
        private readonly List<DieInstance> _spherePool = new List<DieInstance>(6);
        private readonly List<DieInstance> _activeDice = new List<DieInstance>(12);

        private CombatController _boundController;
        private PendingRoll _lastPendingRoll;
        private int _lastPendingRollRevision = -1;
        private int _playSequence;
        private bool _usesAutomaticSpawnPoint;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CombatController>();
            EnsureRoot();
            Prewarm();
            Bind();
            enabled = false;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Configure(CombatController combatController, Transform automaticSpawnPoint = null)
        {
            Unbind();
            controller = combatController;
            if (spawnPoint == null || _usesAutomaticSpawnPoint)
            {
                spawnPoint = automaticSpawnPoint;
                _usesAutomaticSpawnPoint = true;
            }
            _lastPendingRoll = null;
            _lastPendingRollRevision = -1;
            EnsureRoot();
            Prewarm();
            Bind();
            OnViewStateChanged();
        }

        public void Play(DiceSpec dice, Color color)
        {
            if (!dice.IsConfigured) return;

            EnsureRoot();
            int count = Mathf.Clamp(dice.Count, 1, Mathf.Max(1, maxVisibleDice));
            bool useSphere = dice.Sides != 6;
            Transform anchor = spawnPoint != null ? spawnPoint : vfxRoot;
            Vector3 center = anchor.TransformPoint(spawnOffset);
            Vector3 right = anchor.right;
            Vector3 forward = anchor.forward;
            Vector3 up = anchor.up;
            int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt(count / (float)columns);
            float now = Time.unscaledTime;
            int sequence = ++_playSequence;

            for (int i = 0; i < count; i++)
            {
                DieInstance die = Acquire(useSphere);
                int column = i % columns;
                int row = i / columns;
                float x = (column - (columns - 1) * 0.5f) * diceSpacing;
                float z = (row - (rows - 1) * 0.5f) * diceSpacing;
                float variation = Hash01(sequence * 131 + i * 17);
                float directionX = Hash01(sequence * 197 + i * 29) < 0.5f ? -1f : 1f;
                float directionY = Hash01(sequence * 223 + i * 31) < 0.5f ? -1f : 1f;
                float directionZ = Hash01(sequence * 251 + i * 37) < 0.5f ? -1f : 1f;

                die.BasePosition = center + right * x + forward * z;
                die.BaseRotation = anchor.rotation * die.PrefabRotation
                                   * Quaternion.Euler(variation * 90f, variation * 180f, variation * 135f);
                die.Up = up;
                die.AngularVelocity = new Vector3(
                    directionX * rotationSpeed * (0.75f + variation * 0.5f),
                    directionY * rotationSpeed * (0.85f + variation * 0.4f),
                    directionZ * rotationSpeed * (0.7f + variation * 0.6f));
                die.StartTime = now;
                die.Duration = animationDuration * (0.9f + variation * 0.2f);
                die.BounceHeight = bounceHeight * (0.85f + variation * 0.3f);
                die.BounceCycles = bounceCycles * (0.9f + variation * 0.2f);
                die.Transform.SetPositionAndRotation(die.BasePosition, die.BaseRotation);
                ApplyColor(die, color);
                die.Active = true;
                die.GameObject.SetActive(true);
                _activeDice.Add(die);
            }

            enabled = _activeDice.Count > 0;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = _activeDice.Count - 1; i >= 0; i--)
            {
                DieInstance die = _activeDice[i];
                float elapsed = now - die.StartTime;
                float progress = die.Duration > 0f ? elapsed / die.Duration : 1f;
                if (progress >= 1f)
                {
                    ReleaseAt(i, die);
                    continue;
                }

                float normalized = Mathf.Clamp01(progress);
                float bounce = Mathf.Abs(Mathf.Sin(normalized * Mathf.PI * die.BounceCycles));
                float height = bounce * (1f - normalized) * die.BounceHeight;
                die.Transform.SetPositionAndRotation(
                    die.BasePosition + die.Up * height,
                    die.BaseRotation * Quaternion.Euler(die.AngularVelocity * elapsed));
            }

            if (_activeDice.Count == 0) enabled = false;
        }

        private void OnViewStateChanged()
        {
            CombatSession session = controller != null ? controller.Session : null;
            PendingRoll pending = session != null ? session.PendingRoll : null;
            if (pending == null)
            {
                _lastPendingRoll = null;
                _lastPendingRollRevision = -1;
                return;
            }

            if (session.Phase != CombatPhase.RollDecision) return;
            if (ReferenceEquals(pending, _lastPendingRoll) && pending.Revision == _lastPendingRollRevision) return;
            _lastPendingRoll = pending;
            _lastPendingRollRevision = pending.Revision;
            Play(pending.Roll.Spec, playerRollColor);
        }

        private void OnEventRaised(CombatEvent combatEvent)
        {
            if (combatEvent.Type != CombatEventType.Roll || controller == null) return;
            CombatSession session = controller.Session;
            BossCombatantState boss = session != null ? session.Boss : null;
            if (boss == null || !ReferenceEquals(combatEvent.Source, boss)) return;

            DiceSpec dice = session.BossIntent.Dice;
            if (!dice.IsConfigured) dice = boss.Definition.BasicAttackDice;
            Play(dice, bossRollColor);
        }

        private void Bind()
        {
            if (_boundController == controller) return;
            Unbind();
            _boundController = controller;
            if (_boundController == null) return;
            _boundController.ViewStateChanged += OnViewStateChanged;
            _boundController.EventRaised += OnEventRaised;
        }

        private void Unbind()
        {
            if (_boundController != null)
            {
                _boundController.ViewStateChanged -= OnViewStateChanged;
                _boundController.EventRaised -= OnEventRaised;
            }

            _boundController = null;
        }

        private void EnsureRoot()
        {
            if (vfxRoot != null) return;
            var rootObject = new GameObject("CombatDiceVfxRoot");
            vfxRoot = rootObject.transform;
            vfxRoot.SetParent(transform, false);
        }

        private void Prewarm()
        {
            int target = Mathf.Max(0, initialPoolSize);
            while (_cubePool.Count < target) _cubePool.Add(CreateDie(false, _cubePool.Count));
            while (_spherePool.Count < target) _spherePool.Add(CreateDie(true, _spherePool.Count));
        }

        private DieInstance Acquire(bool sphere)
        {
            List<DieInstance> pool = sphere ? _spherePool : _cubePool;
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].Active) return pool[i];
            }

            DieInstance die = CreateDie(sphere, pool.Count);
            pool.Add(die);
            return die;
        }

        private DieInstance CreateDie(bool sphere, int index)
        {
            GameObject prefab = sphere ? spherePrefab : cubePrefab;
            GameObject instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, vfxRoot, false);
            }
            else
            {
                instance = GameObject.CreatePrimitive(sphere ? PrimitiveType.Sphere : PrimitiveType.Cube);
                instance.transform.SetParent(vfxRoot, false);
                instance.transform.localScale = Vector3.one * 0.35f;
            }

            instance.name = sphere ? $"DiceSphere_{index}" : $"DiceCube_{index}";
            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            Rigidbody[] rigidbodies = instance.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rigidbodies.Length; i++)
            {
                rigidbodies[i].isKinematic = true;
                rigidbodies[i].detectCollisions = false;
            }

            var die = new DieInstance
            {
                GameObject = instance,
                Transform = instance.transform,
                Renderers = instance.GetComponentsInChildren<Renderer>(true),
                PropertyBlock = new MaterialPropertyBlock(),
                PrefabRotation = instance.transform.localRotation
            };
            instance.SetActive(false);
            return die;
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

        private void ReleaseAt(int activeIndex, DieInstance die)
        {
            die.Active = false;
            die.GameObject.SetActive(false);
            int last = _activeDice.Count - 1;
            _activeDice[activeIndex] = _activeDice[last];
            _activeDice.RemoveAt(last);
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
