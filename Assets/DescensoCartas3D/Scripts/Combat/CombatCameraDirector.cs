using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Directs the game camera during combat. It reads the phase of the session and the beat the
    /// presentation is playing, picks a shot with <see cref="CombatCameraShotRules"/> (planning view
    /// of the table, top-down view to move, close shot of the card whose turn starts, the boss and
    /// its victim while it aims, the target of an impact) and blends the camera there.
    ///
    /// Every shot is a <see cref="CombatCameraShot"/> placed by hand: Plano_Mesa, Plano_Tactico,
    /// Plano_Jefe and Plano_Final in the scene, PlanoFoco inside Carta.prefab. This component never
    /// computes a framing; it only travels between the shots you authored (and, if asked, part of
    /// the way between two of them). Before READY the camera keeps the pose the Main Camera has in
    /// the scene, so entering Play shows exactly what the Scene view shows.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-60)] // before CombatCameraShake (-50) and before anything projects onto the camera
    public sealed class CombatCameraDirector : MonoBehaviour
    {
        private const float FallbackDistance = 12f;

        [Header("Referencias")]
        [Tooltip("Cámara de juego. Vacío = Main Camera.")]
        [SerializeField] private Camera targetCamera;
        [Tooltip("Controlador del combate. Vacío = el de la escena.")]
        [SerializeField] private CombatController controller;
        [Tooltip("Interacción de la mesa (saber si el jugador sostiene una carta). Vacío = la de la escena.")]
        [SerializeField] private TableInteractionController interaction;

        [Header("Planos de la escena")]
        [Tooltip("Vista de planificación durante el combate: todo el tablero, un poco más cerca que la de preparación.")]
        [SerializeField] private CombatCameraShot tableShot;
        [Tooltip("Vista cenital de todo el tablero para elegir a dónde moverse.")]
        [SerializeField] private CombatCameraShot tacticalShot;
        [Tooltip("El jefe y las filas que lo rodean: su turno, su fase y su golpe.")]
        [SerializeField] private CombatCameraShot bossShot;
        [Tooltip("Victoria o derrota.")]
        [SerializeField] private CombatCameraShot outcomeShot;
        [Tooltip("Altura de la mesa: los planos giran alrededor del punto de la mesa al que miran.")]
        [SerializeField] private float tableHeight;

        [Header("Comportamiento")]
        [Tooltip("Desactivado = cámara fija en la pose de la Main Camera, como antes (tecla de cámara).")]
        [SerializeField] private bool directed = true;
        [Tooltip("Acercarse a la carta mientras se anuncia su turno.")]
        [SerializeField] private bool focusTurnCard = true;
        [Tooltip("Pasar a la vista cenital mientras el héroe elige a dónde moverse y mientras colocas una carta antes de READY.")]
        [SerializeField] private bool tacticalOnMove = true;
        [Tooltip("Seguir la anticipación, los impactos, curas, escudos y casillas de los héroes.")]
        [SerializeField] private bool followHeroActions = true;
        [Tooltip("Seguir el turno del jefe: su anuncio, su puntería, su proyectil y sus impactos.")]
        [SerializeField] private bool followBoss = true;
        [Tooltip("Visitar cada casilla mientras se vuelve especial (al empezar y en la nueva fase del jefe).")]
        [SerializeField] private bool focusSlotSpawns = true;
        [Tooltip("Planos cercanos del jefe (su turno, su puntería, los golpes que recibe). Desactivado, el jefe actúa sobre la mesa completa: " +
                 "un plano centrado en él deja la fila de atrás de la sección de abajo bajo el título.")]
        [SerializeField] private bool bossCloseUps;
        [Tooltip("Accesibilidad: solo cambia de plano con la fase (sin planos de acción) y apaga la sacudida.")]
        [SerializeField] private bool reducedMotion;

        [Header("Mezclas entre planos")]
        [Tooltip("Cuánto se inclina el plano de mesa hacia la carta activa (0 = plano de mesa tal cual, 1 = su PlanoFoco). " +
                 "Plano_Mesa está encuadrado justo entre las bandas del HUD: inclinarlo puede meter un borde del tablero bajo el HUD.")]
        [SerializeField, Range(0f, 1f)] private float activeCardLean;
        [Tooltip("Plano a dos mientras el jefe apunta: 0 = plano del jefe, 1 = foco de la víctima.")]
        [SerializeField, Range(0f, 1f)] private float twoShotBalance = 0.4f;
        [Tooltip("Cuánto se acerca a cada casilla especial al asignarse: 0 = no se mueve, 1 = el foco de una carta en esa casilla.")]
        [SerializeField, Range(0f, 1f)] private float slotFocusBalance = 0.75f;
        [Tooltip("Segundos de la vuelta a la pose de preparación.")]
        [SerializeField, Range(0f, 4f)] private float preparationBlend = 0.6f;
        [Tooltip("Espera antes de volver al plano de la fase cuando no hay ningún beat (evita idas y vueltas entre beats seguidos).")]
        [SerializeField, Range(0f, 1f)] private float phaseSettle = 0.1f;
        [Tooltip("Adelantar la vuelta al plano de la fase para que la cámara esté quieta cuando el jugador recupera el control.")]
        [SerializeField] private bool settleBeforeControl = true;
        [Tooltip("Sacudida de los impactos (1 = la de siempre).")]
        [SerializeField, Range(0f, 1.5f)] private float shakeIntensity = 1f;

        [Header("Teclas (Input Manager)")]
        [Tooltip("Alterna la vista cenital mientras planeas tu turno.")]
        [SerializeField] private KeyCode tacticalKey = KeyCode.Tab;
        [Tooltip("Alterna cámara dirigida / fija para comparar.")]
        [SerializeField] private KeyCode directedKey = KeyCode.C;
        [Tooltip("Muestra el plano activo en una esquina (solo editor y builds de desarrollo).")]
        [SerializeField] private bool showShotLabel = true;

        private readonly CameraBlend _blend = new CameraBlend();
        private readonly Dictionary<Card3D, CombatCameraShot> _cardShots = new Dictionary<Card3D, CombatCameraShot>();
        private CombatFeedbackVfx _feedback;
        private Card3D _referenceCard;
        private CombatCameraShot _referenceCardShot;
        private CombatCameraShake _shake;
        private CameraOrbitPose _preparationPose;
        private bool _hasPreparationPose;
        private CameraShotRequest _committed;
        private bool _hasCommitted;
        private CameraShotRequest _pending;
        private float _pendingSince;
        private bool _manualTactical;
        private CombatantState _lastHero;
        private CombatPhase _lastPhase;
        private float _nextControllerSearch;
        private bool _searchedInteraction;
        private GUIStyle _labelStyle;
        private string _label;
        private string _labelShadow;
        private CameraShotRequest _labelShot;
        private bool _labelDirected;

        /// <summary>The shot the camera is on or travelling to.</summary>
        public CameraShotRequest CurrentShot => _committed;
        public bool IsBlending => _blend.IsBlending;

        public bool Directed
        {
            get => directed;
            set => directed = value;
        }

        public bool ReducedMotion
        {
            get => reducedMotion;
            set => reducedMotion = value;
        }

        private void Awake()
        {
            ResolveReferences();
            CapturePreparationPose();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (_shake != null) _shake.Driven = true;
        }

        private void OnDisable()
        {
            if (_shake != null) _shake.Driven = false;
            // Leave the camera where it is; the next director (or none) starts from here.
        }

        private void ResolveReferences()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (controller == null && Time.unscaledTime >= _nextControllerSearch)
            {
                // The controller may be created after this object wakes up; look again now and then, not every frame.
                _nextControllerSearch = Time.unscaledTime + 1f;
                controller = FindAnyObjectByType<CombatController>();
            }
            if (_feedback == null && controller != null) _feedback = controller.GetComponent<CombatFeedbackVfx>();
            if (interaction == null && !_searchedInteraction)
            {
                _searchedInteraction = true;
                interaction = FindAnyObjectByType<TableInteractionController>();
            }
            if (_shake == null && targetCamera != null) _shake = CombatCameraShake.Ensure(targetCamera);
        }

        private void CapturePreparationPose()
        {
            if (_hasPreparationPose || targetCamera == null) return;
            Transform pose = targetCamera.transform;
            _preparationPose = CameraOrbitPose.FromTransform(pose.position, pose.rotation, targetCamera.fieldOfView, tableHeight, FallbackDistance);
            _hasPreparationPose = true;
            _blend.Snap(_preparationPose);
        }

        private void Update()
        {
            if (Input.GetKeyDown(directedKey)) directed = !directed;
            if (Input.GetKeyDown(tacticalKey) && CanToggleTactical()) _manualTactical = !_manualTactical;
        }

        private bool CanToggleTactical()
        {
            CombatSession session = controller != null ? controller.Session : null;
            return directed && session != null
                   && (session.Phase == CombatPhase.PlayerAction || session.Phase == CombatPhase.PostAction
                       || session.Phase == CombatPhase.Movement);
        }

        private void LateUpdate()
        {
            ResolveReferences();
            if (targetCamera == null) return;
            CapturePreparationPose();
            if (_shake != null)
            {
                _shake.Driven = true;
                _shake.Intensity = reducedMotion ? 0f : shakeIntensity;
            }

            // The blend and the shake follow the presentation speed (1 = as before); the decision timers (phase settle) stay real.
            float delta = CombatPresentationSpeed.Delta(Time.unscaledDeltaTime);
            CameraShotRequest desired = Choose();
            Commit(desired);

            if (!TryResolve(_committed, out CameraOrbitPose target, out _)) target = _blend.Current;
            CameraOrbitPose pose = _blend.Step(target, delta);
            Apply(pose, delta);
            if (_blend.IsBlending) PerformanceFrameBudget.RequestFullRate(0.2f);
        }

        private CameraShotRequest Choose()
        {
            if (!directed) return new CameraShotRequest(CameraShotKind.Preparation, fromBeat: true);

            CombatSession session = controller != null ? controller.Session : null;
            var context = new CameraDirectorContext
            {
                HasSession = session != null,
                Phase = session != null ? session.Phase : CombatPhase.Preparation,
                CurrentHero = session != null ? session.CurrentHero : null,
                Options = new CameraDirectorOptions
                {
                    FocusTurnCard = focusTurnCard,
                    TacticalOnMove = tacticalOnMove,
                    FollowHeroActions = followHeroActions,
                    FollowBoss = followBoss,
                    ReducedMotion = reducedMotion,
                    FocusSlotSpawns = focusSlotSpawns,
                    BossCloseUps = bossCloseUps
                },
                ProjectileSeconds = CombatPacing.Travel
            };

            if (context.CurrentHero != _lastHero || context.Phase != _lastPhase)
            {
                // The tactical key is a choice for this phase only: every phase starts on its own view.
                _lastHero = context.CurrentHero;
                _lastPhase = context.Phase;
                _manualTactical = false;
            }
            context.ManualTactical = _manualTactical;
            context.HoldingCard = interaction != null && interaction.IsHoldingCard;
            context.HasBeat = _feedback != null && _feedback.TryGetCurrentBeat(out context.Beat);

            CameraShotRequest request = CombatCameraShotRules.Select(context);
            if (!request.FromBeat || !settleBeforeControl || !context.HasBeat || _feedback.QueuedBeatCount > 0)
                return request;

            // Last beat in the queue: leave early so the camera is still when the player gets control back.
            CameraShotRequest rest = CombatCameraShotRules.PhaseShot(context);
            if (rest.Kind == CameraShotKind.Hold || rest.SameShot(request)) return request;
            return TryResolve(rest, out _, out float blend) && context.Beat.Remaining <= blend
                ? new CameraShotRequest(rest.Kind, rest.Subject, rest.Partner, rest.BlendSeconds, true, rest.Place)
                : request;
        }

        private void Commit(CameraShotRequest desired)
        {
            if (desired.Kind == CameraShotKind.Hold)
            {
                if (!_hasCommitted) desired = new CameraShotRequest(CameraShotKind.Boss);
                else return;
            }
            if (_hasCommitted && desired.SameShot(_committed))
            {
                _pending = desired;
                return;
            }

            float now = Time.unscaledTime;
            if (!desired.FromBeat && _hasCommitted)
            {
                if (!desired.SameShot(_pending))
                {
                    _pending = desired;
                    _pendingSince = now;
                    return;
                }
                if (now - _pendingSince < phaseSettle) return;
            }

            _committed = desired;
            _hasCommitted = true;
            _pending = desired;
            _pendingSince = now;
            float blend = TryResolve(desired, out _, out float shotBlend) ? shotBlend : preparationBlend;
            if (desired.HasBlendOverride) blend = desired.BlendSeconds;
            _blend.Begin(blend);
        }

        /// <summary>The pose and transition time of a request, from the shots in the scene.</summary>
        private bool TryResolve(in CameraShotRequest request, out CameraOrbitPose pose, out float blend)
        {
            switch (request.Kind)
            {
                case CameraShotKind.Preparation:
                    pose = _preparationPose;
                    blend = preparationBlend;
                    return _hasPreparationPose;

                case CameraShotKind.Table:
                    if (!TryShot(tableShot, out pose, out blend)) return TryPreparation(out pose, out blend);
                    if (request.Subject != null && activeCardLean > 0f && TryFocus(request.Subject, out CameraOrbitPose lean, out _))
                        pose = CameraOrbitPose.Lerp(pose, lean, activeCardLean);
                    return true;

                case CameraShotKind.Tactical:
                    return TryShot(tacticalShot, out pose, out blend) || TryShot(tableShot, out pose, out blend)
                           || TryPreparation(out pose, out blend);

                case CameraShotKind.Boss:
                    return TryShot(bossShot, out pose, out blend) || TryShot(tableShot, out pose, out blend)
                           || TryPreparation(out pose, out blend);

                case CameraShotKind.Outcome:
                    return TryShot(outcomeShot, out pose, out blend) || TryShot(tableShot, out pose, out blend)
                           || TryPreparation(out pose, out blend);

                case CameraShotKind.Focus:
                    return TryFocus(request.Subject, out pose, out blend) || TryShot(tableShot, out pose, out blend)
                           || TryPreparation(out pose, out blend);

                case CameraShotKind.Place:
                    if (TryFocusPlace(request.Place, out CameraOrbitPose close, out blend))
                    {
                        CombatSession session = controller != null ? controller.Session : null;
                        bool preparing = session == null || session.Phase == CombatPhase.Preparation;
                        CameraOrbitPose rest;
                        if (preparing || !TryShot(tableShot, out rest, out _)) TryPreparation(out rest, out _);
                        pose = CameraOrbitPose.Lerp(rest, close, slotFocusBalance);
                        return true;
                    }
                    return TryShot(tableShot, out pose, out blend) || TryPreparation(out pose, out blend);

                case CameraShotKind.TwoShot:
                    if (TryFocus(request.Subject, out CameraOrbitPose victim, out float victimBlend)
                        && TryFocus(request.Partner, out CameraOrbitPose aggressor, out _))
                    {
                        pose = CameraOrbitPose.Lerp(aggressor, victim, twoShotBalance);
                        blend = victimBlend;
                        return true;
                    }
                    return TryShot(bossShot, out pose, out blend) || TryPreparation(out pose, out blend);

                default:
                    pose = _blend.Current;
                    blend = 0f;
                    return _blend.HasPose;
            }
        }

        private bool TryPreparation(out CameraOrbitPose pose, out float blend)
        {
            pose = _preparationPose;
            blend = preparationBlend;
            return _hasPreparationPose;
        }

        private bool TryShot(CombatCameraShot shot, out CameraOrbitPose pose, out float blend)
        {
            if (shot == null || !shot.isActiveAndEnabled)
            {
                pose = default;
                blend = 0f;
                return false;
            }
            pose = shot.ToOrbit(tableHeight, FallbackDistance);
            blend = shot.BlendIn;
            return true;
        }

        /// <summary>The close shot of a combatant: PlanoFoco of its card at the card's resting place, or the boss shot.</summary>
        private bool TryFocus(CombatantState combatant, out CameraOrbitPose pose, out float blend)
        {
            pose = default;
            blend = 0f;
            if (combatant == null || controller == null) return false;
            if (combatant is BossCombatantState) return TryShot(bossShot, out pose, out blend);

            Transform visual = controller.GetCombatantVisual(combatant);
            Card3D card = visual != null ? visual.GetComponent<Card3D>() : null;
            if (card == null) return false;
            if (!_cardShots.TryGetValue(card, out CombatCameraShot shot) || shot == null)
            {
                shot = card.GetComponentInChildren<CombatCameraShot>(true);
                _cardShots[card] = shot;
            }
            if (shot == null) return false;

            BoardSlot slot = card.Slot;
            Vector3 restPosition = slot != null ? slot.PlacePoint : card.transform.position;
            Quaternion restRotation = slot != null ? slot.PlaceRotation : card.transform.rotation;
            pose = shot.ToOrbitFrom(card.transform, restPosition, restRotation, tableHeight, FallbackDistance);
            blend = shot.BlendIn;
            return true;
        }

        /// <summary>
        /// Close shot of a slot: the PlanoFoco of a card (every card carries the same one from Carta.prefab)
        /// as if that card stood on the slot.
        /// </summary>
        private bool TryFocusPlace(Transform place, out CameraOrbitPose pose, out float blend)
        {
            pose = default;
            blend = 0f;
            if (place == null) return false;
            if (_referenceCard == null || _referenceCardShot == null)
            {
                foreach (Card3D card in FindObjectsByType<Card3D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    CombatCameraShot shot = card.GetComponentInChildren<CombatCameraShot>(true);
                    if (shot == null) continue;
                    _referenceCard = card;
                    _referenceCardShot = shot;
                    break;
                }
                if (_referenceCardShot == null) return false;
            }
            BoardSlot slot = place.GetComponent<BoardSlot>();
            Vector3 restPosition = slot != null ? slot.PlacePoint : place.position;
            Quaternion restRotation = slot != null ? slot.PlaceRotation : place.rotation;
            pose = _referenceCardShot.ToOrbitFrom(_referenceCard.transform, restPosition, restRotation, tableHeight, FallbackDistance);
            blend = _referenceCardShot.BlendIn;
            return true;
        }

        private void Apply(CameraOrbitPose pose, float delta)
        {
            Vector3 position = pose.Position;
            Quaternion rotation = pose.Rotation;
            float fieldOfView = pose.FieldOfView;
            if (_shake != null)
            {
                _shake.Sample(delta, out Vector3 offset, out Quaternion shake, out float punch);
                position += rotation * offset;
                rotation *= shake;
                fieldOfView += punch;
            }
            targetCamera.transform.SetPositionAndRotation(position, rotation);
            targetCamera.fieldOfView = Mathf.Clamp(fieldOfView, 5f, 120f);
        }

        private void OnGUI()
        {
            if (!showShotLabel || !(Application.isEditor || Debug.isDebugBuild)) return;
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
                _labelStyle.normal.textColor = new Color(1f, 0.93f, 0.78f, 0.9f);
            }
            if (_label == null || _labelDirected != directed || !_labelShot.SameShot(_committed))
            {
                // Rebuilt only when the shot changes, not on every GUI event.
                _labelDirected = directed;
                _labelShot = _committed;
                _label = directed
                    ? $"<b>Cámara dirigida</b> · {ShotName(_committed)}   [{tacticalKey}] cenital   [{directedKey}] fija"
                    : $"<b>Cámara fija</b>   [{directedKey}] dirigida";
                _labelShadow = _label.Replace("<b>", string.Empty).Replace("</b>", string.Empty);
            }
            var rect = new Rect(10f, Screen.height - 26f, Screen.width - 20f, 22f);
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), _labelShadow, _labelStyle);
            GUI.color = Color.white;
            GUI.Label(rect, _label, _labelStyle);
        }

        private static string ShotName(CameraShotRequest request)
        {
            string who = request.Subject != null ? " · " + request.Subject.DisplayName : string.Empty;
            switch (request.Kind)
            {
                case CameraShotKind.Preparation: return "preparación";
                case CameraShotKind.Table: return "mesa" + who;
                case CameraShotKind.Tactical: return "cenital";
                case CameraShotKind.Boss: return "jefe";
                case CameraShotKind.Focus: return "foco" + who;
                case CameraShotKind.TwoShot: return "jefe y víctima" + who;
                case CameraShotKind.Outcome: return "final";
                case CameraShotKind.Place: return "casilla especial";
                default: return request.Kind.ToString();
            }
        }
    }
}
