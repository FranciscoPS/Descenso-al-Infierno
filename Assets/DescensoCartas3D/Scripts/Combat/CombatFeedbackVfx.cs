using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using DescensoCartas3D.Vfx;
using UnityEngine;
using UnityEngine.UI;

namespace DescensoCartas3D.Combat
{
    /// <summary>
    /// Transient board presentation. Combat events are converted into sequential
    /// "beats" (anticipation → projectile → impact → number → next event) so every
    /// change of state is shown one at a time, and every beat that puts a title or a
    /// number on screen holds for at least <see cref="CombatPacing.ReadHold"/> seconds.
    ///
    /// Reading language (borrowed from digital card games):
    ///  · one centred title line per beat, no subtitle, with a pictogram and a colour that
    ///    repeat its meaning (red = the heroes are hurt, gold = the heroes act or the boss is
    ///    hurt, green = healing, blue = shield, purple = special slots and items);
    ///  · numbers "stick" to the top edge of the card they belong to (Hearthstone splats),
    ///    with an icon instead of a word: heart = PV, shield = escudo, dice = tirada, sword = ataque;
    ///  · the target of an attack is telegraphed for the whole read hold before the dice.
    /// Every number comes from a resolved event; effects never change combat state, and the
    /// only scene objects they touch are the reaction components on the visuals, which
    /// restore the exact resting pose and colours when they finish.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)] // project after camera shake and card reactions moved things
    public sealed class CombatFeedbackVfx : MonoBehaviour
    {
        /// <summary>
        /// Raised when the announcement of a new boss phase starts on screen, with the phase's index (0 = the first new
        /// phase). The scenery listens to escalate with the fight (EscaladaJuez cracks the island open).
        /// </summary>
        public static event Action<int> BossPhasePresented;

        /// <summary>
        /// Raised when a blow on the boss lands on screen (its plate shows the new health), with the fraction of health it
        /// has left (0–1). The scenery listens to escalate at health thresholds (EscaladaJuez: the island crumbles at 25 %).
        /// </summary>
        public static event Action<float> BossHealthPresented;

        /// <summary>Publishes <see cref="BossHealthPresented"/> (also used by the test bench to simulate a blow).</summary>
        internal static void NotifyBossHealth(float fraction) => BossHealthPresented?.Invoke(Mathf.Clamp01(fraction));

        // Belmont's Curse palette: crimson for the Judge, gold for the sinners, teal soul fire for healing,
        // ice for shields, violet for items and slots; ink and cream are the two tones every flat shape uses.
        // These are the defaults; the catalogue (Resources/Vfx/CatalogoVfx, "Colores de lectura") overrides them.
        private static Color AttackColor = new Color(0.92f, 0.16f, 0.24f);
        private static Color HeroColor = new Color(1f, 0.80f, 0.36f);
        private static Color HealColor = new Color(0.30f, 0.93f, 0.70f);
        private static Color ShieldColor = new Color(0.56f, 0.82f, 1f);
        private static Color UtilityColor = new Color(0.78f, 0.48f, 0.98f);
        private static Color DeathColor = new Color(0.86f, 0.10f, 0.20f);
        private static Color BlockColor = new Color(0.78f, 0.90f, 1f);
        private static Color NeutralColor = new Color(0.955f, 0.905f, 0.81f);

        // ------------------------------------------------------------------ anchors
        private sealed class Anchor
        {
            public CombatantState Combatant;
            public Transform Transform;
            public Renderer[] Renderers;
            public Vector3 World;
            /// <summary>Lo alto de la carta (centro en planta, techo de sus límites): donde nacen los efectos con volumen.</summary>
            public Vector3 Ground;
            /// <summary>Medio lado mayor de la carta en planta (una carta de héroe: ~0,36; el Juez es mayor).</summary>
            public float Footprint = HeroFootprint;
            public Vector2 Screen;
            public float Radius = 60f;
            public float Top;
            /// <summary>The card's lower edge on screen: what hangs from the card starts here.</summary>
            public float Bottom;
            public bool Visible;
            public int Frame = -1;
            /// <summary>Screen rect of the combatant's status plate (local to the root), when it has one on screen.</summary>
            public Rect Plate;
            public bool HasPlate;
        }

        // -------------------------------------------------------------------- beats
        private enum BeatKind { Generic, Damage, Heal, Shield, Round, Turn, Telegraph, Travel, WindUp, Cast, Slot, Item, Move, Chain, Charge, SlotSpawn, Quake, Gavel }

        private struct Step
        {
            public float At;
            public Action Action;
        }

        private sealed class Beat
        {
            public BeatKind Kind;
            public float Duration;
            public int Frame;
            public CombatantState Source;
            public CombatantState Target;
            /// <summary>Damage each hero was spared in a strike that a Guardia lowered.</summary>
            public Dictionary<CombatantState, int> Wards;
            /// <summary>Targets announced up front (aim, chains, flights); merged events add theirs.</summary>
            public int TargetCount;
            /// <summary>A place on the board the beat is about when it has no combatant (a slot becoming special).</summary>
            public Transform Place;
            public readonly List<CombatEvent> Events = new List<CombatEvent>();
            public readonly List<Step> Steps = new List<Step>();
            public Action<Beat> Build;
            public bool Started;
            public bool Finished;
            public float StartedAt;
            public int NextStep;
            public string Label;
            /// <summary>
            /// The ability whose effects this beat shows (a heal, shield or self-inflicted damage resolved in the same
            /// frame as its "X USA Y" event); null for plain attacks, slots and items.
            /// </summary>
            public VfxCatalogo.Habilidad Ability;
        }

        // ------------------------------------------------------------------- actors
        /// <summary>
        /// Something that lives for a while during the presentation. Every visible effect is a prefab picked from
        /// <see cref="VfxCatalogo"/>: an actor only decides when and where its prefab is born, follows the card it
        /// belongs to and stops it. The floating values and the two full-screen overlays are the only actors that
        /// still draw by themselves.
        /// </summary>
        private abstract class Actor
        {
            public float Started;
            public float Duration;
            public float BlockUntil;
            public Anchor Anchor;
            public Color Color;

            public float Elapsed(float now) => now - Started;
            public float Progress(float now) => Mathf.Clamp01((now - Started) / Duration);
            public virtual bool IsFinished(float now) => now - Started >= Duration;
            public bool IsBlocking(float now) => now - Started < BlockUntil;
            public virtual bool NeedsFullRate(float now) => true;
            public abstract void Draw(CombatFeedbackVfx fx, float now, float delta);
            public virtual void Dispose(CombatFeedbackVfx fx) { }
        }

        // ------------------------------------------------------------------ flavours
        /// <summary>
        /// What an attack is made of, taken from who attacks: arcane fire for the sorcerer (DPS), iron for the
        /// tank, golden light for the healer and support, blood for the Judge. The catalogue holds one set of
        /// prefabs (wind-up, projectile, impact) per flavour.
        /// </summary>
        private enum VfxFlavor { Fire, Iron, Light, Blood }

        private static VfxFlavor FlavorOf(CombatantState state)
        {
            if (state == null || state is BossCombatantState) return VfxFlavor.Blood;
            string role = (state as HeroCombatantState)?.Definition?.Role?.ToLowerInvariant() ?? string.Empty;
            if (role.Contains("tanque") || role.Contains("tank") || role.Contains("defens")) return VfxFlavor.Iron;
            if (role.Contains("cura") || role.Contains("sopor") || role.Contains("heal") || role.Contains("sanad")) return VfxFlavor.Light;
            return VfxFlavor.Fire;
        }

        private static VfxCatalogo.Ataque AttackOf(VfxCatalogo catalog, VfxFlavor flavor)
        {
            if (catalog == null) return null;
            switch (flavor)
            {
                case VfxFlavor.Iron: return catalog.hierro;
                case VfxFlavor.Light: return catalog.luz;
                case VfxFlavor.Blood: return catalog.sangre;
                default: return catalog.fuego;
            }
        }

        /// <summary>
        /// The hero's own effects (attack and ability) from the catalogue, by the id of its definition or, failing
        /// that, by its role. Null for the Judge or for a hero no profile covers.
        /// </summary>
        private static VfxCatalogo.PerfilHeroe ProfileOf(VfxCatalogo catalog, CombatantState state)
        {
            if (catalog == null || !(state is HeroCombatantState hero) || hero.Definition == null) return null;
            return catalog.PerfilDe(hero.Definition.Id, hero.Definition.Role);
        }

        /// <summary>What an attack of this combatant is made of: its profile's attack, else the old flavour (the Judge: blood).</summary>
        private static VfxCatalogo.Ataque AttackFor(VfxCatalogo catalog, CombatantState state)
        {
            VfxCatalogo.PerfilHeroe profile = ProfileOf(catalog, state);
            if (profile != null && profile.ataque != null && (profile.ataque.proyectil != null || profile.ataque.impacto != null)) return profile.ataque;
            return AttackOf(catalog, FlavorOf(state));
        }

        /// <summary>
        /// Where a prefab is born on an anchor: effects with volume stand on top of the card, flat ones sit at its
        /// centre (and lift towards the camera themselves).
        /// </summary>
        private static Vector3 SpawnPoint(VfxCel prefab, Anchor anchor)
            => prefab != null && prefab.orientacion == OrientacionVfx.Mundo ? anchor.Ground : anchor.World;

        private static Vector3 SpawnPoint(VfxProyectil prefab, Anchor anchor)
            => prefab != null && prefab.arcoEnMundo ? anchor.Ground : anchor.World;

        /// <summary>
        /// Launches a projectile between two anchors with the right size: flown in the world at table size, flat
        /// ones with the projectile scale and the extra weight of a heavy or charged throw.
        /// </summary>
        private static VfxProyectil Launch(VfxCatalogo catalog, VfxProyectil prefab, Anchor from, Anchor to, float travel, float flatWeight, float volumeWeight)
        {
            if (catalog == null || prefab == null || from == null || to == null) return null;
            float scale = prefab.arcoEnMundo ? catalog.escalaVolumen * volumeWeight : catalog.escalaProyectiles * flatWeight;
            return VfxProyectil.Lanzar(prefab, SpawnPoint(prefab, from), SpawnPoint(prefab, to), travel, null, scale);
        }

        /// <summary>
        /// Launches an effect on an anchor. <paramref name="flatScale"/> is the absolute size a flat prefab used to get;
        /// an effect with volume is drawn at table size, times <paramref name="volumeFactor"/>.
        /// </summary>
        private static VfxCel Spawn(VfxCatalogo catalog, VfxCel prefab, Anchor anchor, Vector3 direction, float flatScale, float volumeFactor = 1f)
        {
            if (prefab == null || anchor == null) return null;
            bool volume = prefab.orientacion == OrientacionVfx.Mundo;
            float scale = volume ? (catalog != null ? catalog.escalaVolumen : 1f) * volumeFactor : flatScale;
            return VfxCel.Lanzar(prefab, SpawnPoint(prefab, anchor), direction, scale);
        }

        /// <summary>Half the larger side of a hero card on the table: the size effects with volume are built for.</summary>
        private const float HeroFootprint = 0.36f;

        /// <summary>How much bigger an effect with volume grows on a big card (the Judge's slab), never smaller than on a hero.</summary>
        private static float BodyScale(Anchor anchor) => anchor == null ? 1f : Mathf.Clamp(anchor.Footprint / HeroFootprint, 1f, 1.7f);

        /// <summary>World direction from one anchor to another, flattened on the table.</summary>
        private static Vector3 Heading(Anchor from, Anchor to)
        {
            if (from == null || to == null) return Vector3.zero;
            Vector3 direction = to.World - from.World;
            direction.y = 0f;
            return direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.zero;
        }

        // --------------------------------------------------------------------- actors
        /// <summary>Plays one prefab on its anchor. Looping prefabs follow the card and stop when the actor ends.</summary>
        private class PrefabActor : Actor
        {
            public VfxCel Prefab;
            /// <summary>Absolute size of a flat prefab (as it always was).</summary>
            public float Scale = 1f;
            /// <summary>Size of an effect with volume relative to its prefab, which is built at table size.</summary>
            public float VolumeFactor = 1f;
            public Vector3 Direction;
            public bool Loop;
            public bool Tinted;
            protected VfxCel Instance;
            private bool _spawned;
            private bool _chosen;

            /// <summary>Pick the prefab (and its scale) from the catalogue the first time the actor draws.</summary>
            protected virtual void Choose(VfxCatalogo catalog) { }

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!_chosen)
                {
                    _chosen = true;
                    if (fx._catalog != null) Choose(fx._catalog);
                }
                if (!_spawned)
                {
                    _spawned = true;
                    if (Prefab == null || Anchor == null) return;
                    Instance = Spawn(fx._catalog, Prefab, Anchor, Direction, Scale, VolumeFactor);
                    if (Instance != null && Tinted) Instance.Tenir(Color);
                    return;
                }
                if (Loop && Instance != null) Instance.Seguir(SpawnPoint(Prefab, Anchor));
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (Instance != null && Loop) Instance.Detener();
                Instance = null;
            }
        }

        /// <summary>Crimson corner brackets that close on a telegraphed target and beat while it is aimed at.</summary>
        private sealed class ReticleActor : PrefabActor
        {
            protected override void Choose(VfxCatalogo catalog) { Prefab = catalog.marcaObjetivo; Loop = true; }
        }

        /// <summary>The dashed line from the attacker to the target it is aiming at.</summary>
        private sealed class AimActor : Actor
        {
            public Anchor Target;
            private VfxLinea _line;
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_spawned) return;
                _spawned = true;
                if (fx._catalog == null || Anchor == null || Target == null) return;
                _line = VfxLinea.Tender(fx._catalog.lineaApuntado, Anchor.World, Target.World);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_line != null) _line.Soltar(0.15f);
                _line = null;
            }
        }

        /// <summary>The launch burst on the attacker, then the projectile of its attack flying to the target along an arc.</summary>
        private sealed class ProjectileActor : Actor
        {
            public Anchor Target;
            public float Travel = 0.5f;
            public bool Heavy;
            public bool Charged;
            /// <summary>Who throws: its profile (or old flavour) decides what flies.</summary>
            public CombatantState Source;
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_spawned) return;
                _spawned = true;
                VfxCatalogo catalog = fx._catalog;
                VfxCatalogo.Ataque attack = AttackFor(catalog, Source);
                if (attack == null || Anchor == null || Target == null) return;
                float charge = Charged ? attack.escalaCargado : 1f;
                // Old flat attacks played their "anticipation" at the launch; new ones have a launch burst of their own.
                VfxCel launch = attack.disparo != null ? attack.disparo : attack.anticipacion;
                Spawn(catalog, launch, Anchor, Heading(Anchor, Target), catalog.escalaGolpes * charge, charge);
                Launch(catalog, attack.proyectil, Anchor, Target, Travel, (Heavy ? 1.15f : 1f) * (Charged ? 1.3f : 1f), Charged ? 1.3f : 1f);
            }
        }

        /// <summary>The Judge's chain flying to a sinner. The padlock that stays on the card is a <see cref="ChainLockActor"/>.</summary>
        private sealed class ChainFlightActor : Actor
        {
            public Anchor Target;
            public float Travel = 0.7f;
            private VfxLinea _line;
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_spawned) return;
                _spawned = true;
                if (fx._catalog == null || Anchor == null || Target == null) return;
                _line = VfxLinea.Tender(fx._catalog.cadena, Anchor.World, Target.World);
                if (_line != null) _line.tiempoDeTendido = Travel;
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_line != null) _line.Soltar(0.3f);
                _line = null;
            }
        }

        /// <summary>
        /// The chains of a sinner: they stay on the card, following it, until the charged strike lands or the rules free
        /// the hero. It never ends by itself. With chains that animate (<see cref="VfxCadenas"/>: two chains crossing the
        /// card, staked to the table, and a padlock) they wrap the card when bound, pull tight during the Judge's charge
        /// and fly apart when broken; the actor lives until the last link has fallen.
        /// </summary>
        private sealed class ChainLockActor : PrefabActor
        {
            public bool Broken { get; private set; }
            private float _endAt = float.PositiveInfinity;
            private bool _instant;
            private bool _bound;
            private float _tightenFor;
            private VfxCadenas _chains;

            protected override void Choose(VfxCatalogo catalog) { Prefab = catalog.candado; Loop = true; }

            private bool _lifted;

            /// <summary>The card takes off (the Judge's ground strike): chains and padlock are put away, unbroken, while it flies.</summary>
            public void Lift()
            {
                _lifted = true;
                if (_chains != null) _chains.Soltar();
            }

            /// <summary>The card landed: the stakes are driven in again around its new slot.</summary>
            public void Land()
            {
                _lifted = false;
                _bound = false;
                _instant = false;
            }

            public void Bind(float clock, bool instant)
            {
                Started = clock;
                Duration = float.MaxValue;
                _instant = instant;
            }

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                base.Draw(fx, now, delta);
                if (Instance == null) return;
                if (_chains == null)
                {
                    _chains = Instance.GetComponent<VfxCadenas>();
                    if (_chains != null && _lifted) _chains.Soltar(); // lifted before the prefab existed
                }
                if (_chains == null || _lifted) return;
                if (!_bound)
                {
                    _bound = true;
                    if (Broken) _chains.Romper(false);
                    else _chains.Atar(_instant);
                }
                if (_tightenFor > 0f)
                {
                    _chains.Tensar(_tightenFor);
                    _tightenFor = 0f;
                }
            }

            /// <summary>The Judge gathers its strike: the chains pull tight for <paramref name="seconds"/>.</summary>
            public void Tighten(float seconds) => _tightenFor = Mathf.Max(_tightenFor, seconds);

            public void Break(float clock, bool violent)
            {
                if (Broken) return;
                Broken = true;
                if (_chains != null)
                {
                    _chains.Romper(violent);
                    _endAt = clock + _chains.DuracionRomper;
                }
                else _endAt = clock + 0.05f;
            }

            public override bool IsFinished(float now) => Broken && now >= _endAt;
            /// <summary>Only while the chains move: a card that stays chained lets the table rest.</summary>
            public override bool NeedsFullRate(float now) => _chains != null && _chains.Animando;
        }

        /// <summary>
        /// A card thrown by the Judge's ground strike (DAI-27) flying along an arc to its new slot. Purely visual:
        /// the rules already put the card there. Disposing the actor (even if the presentation is cut short) leaves
        /// the card on its slot.
        /// </summary>
        private sealed class CardFlightActor : Actor
        {
            public Card3D Card;
            public HeroCombatantState Hero;
            public float Arc;
            /// <summary>Whole end-over-end turns in the air.</summary>
            public int Flips;
            /// <summary>Whole turns around the vertical, like a spinning top.</summary>
            public int Spins;
            /// <summary>+1 or −1: neighbouring cards tumble the opposite way, so they do not move in step.</summary>
            public float Direction = 1f;
            /// <summary>Horizontal offset at the top of the jump, toward the camera: keeps back-row cards on screen.</summary>
            public Vector3 TowardCamera;
            // The island floats: the take-off pose is kept in the card's parent space and the landing is read live from
            // the slot, so the card ends exactly on the slot's current place point.
            private Vector3 _fromLocal;
            private Quaternion _fromLocalRotation;
            private bool _lifted;
            private bool _snapped;
            private bool _landed;
            private float _landedAt;
            // The name-and-health plate tumbling with the card reads upside down: it fades out on take-off and back in
            // once the card is down.
            private readonly List<CanvasGroup> _plates = new List<CanvasGroup>();
            private const float PlateFadeOut = 0.12f;
            private const float PlateFadeIn = 0.25f;

            public override bool IsFinished(float now)
                => Card == null || (_landed && (_plates.Count == 0 || now - _landedAt >= PlateFadeIn));

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (Card == null) return;
                if (_landed)
                {
                    SetPlateAlpha(Mathf.Clamp01((now - _landedAt) / PlateFadeIn));
                    return;
                }
                BoardSlot slot = Card.Slot;
                if (slot == null)
                {
                    _landed = true;
                    return;
                }
                Transform pose = Card.transform;
                Transform parent = pose.parent;
                if (!_lifted)
                {
                    _lifted = true;
                    fx.Visual(Hero)?.CancelMotion(); // an active shake or hop would be undone on top of the flight
                    _fromLocal = parent != null ? parent.InverseTransformPoint(pose.position) : pose.position;
                    _fromLocalRotation = parent != null ? Quaternion.Inverse(parent.rotation) * pose.rotation : pose.rotation;
                    fx.LiftLock(Hero);
                    fx._cameraShake?.Shake(0.18f, 0.3f);
                    CollectPlates();
                }
                float t = Progress(now);
                if (t >= 1f)
                {
                    Land(fx);
                    _landedAt = now;
                    SetPlateAlpha(0f);
                    return;
                }
                SetPlateAlpha(1f - Mathf.Clamp01(t * Duration / PlateFadeOut));
                Vector3 from = parent != null ? parent.TransformPoint(_fromLocal) : _fromLocal;
                Quaternion fromRotation = parent != null ? parent.rotation * _fromLocalRotation : _fromLocalRotation;
                Vector3 to = slot.PlacePoint;
                // Height: a flattened arch, steep at both ends. The card is blasted up, hangs at the top and drops
                // like a stone. It travels sideways mostly while it is up there, so it leaves and lands almost vertically.
                float jump = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.6f);
                float travel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.85f, t));
                Vector3 position = Vector3.Lerp(from, to, travel) + (Vector3.up * Arc + TowardCamera) * jump;
                // Tumble: whole turns end over end (across the way it travels) and around the vertical. They whirl off
                // fast and slow down to land, and being whole turns the card always lands flat and face up.
                Vector3 across = to - from;
                across.y = 0f;
                Vector3 tumbleAxis = across.sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, across.normalized) : Vector3.right;
                float turn = 1f - (1f - t) * (1f - t) * (1f - t);
                Quaternion whirl = Quaternion.AngleAxis(Direction * 360f * Spins * turn, Vector3.up)
                                   * Quaternion.AngleAxis(Direction * 360f * Flips * turn, tumbleAxis);
                Card.SetTargetImmediate(position, whirl * Quaternion.Slerp(fromRotation, slot.PlaceRotation, travel));
            }

            /// <summary>Final pose on the slot's live place point and the lock tied again; no effects.</summary>
            private void Snap(CombatFeedbackVfx fx)
            {
                if (_snapped) return;
                _snapped = true;
                BoardSlot slot = Card != null ? Card.Slot : null;
                if (slot != null) Card.SetTargetImmediate(slot.PlacePoint, slot.PlaceRotation);
                fx.LandLock(Hero);
            }

            /// <summary>Normal landing: snap, dust and shakes. The shake restores its own offset, so it ends on the place point.</summary>
            private void Land(CombatFeedbackVfx fx)
            {
                if (_landed) return;
                _landed = true;
                Snap(fx);
                if (Card == null) return;
                if (fx._anchors.TryGetValue(Card.transform, out Anchor stale)) stale.Frame = -1; // the old pose would place the dust
                Anchor anchor = fx.Capture(Hero);
                if (anchor != null) fx.Add(new ShockwaveActor { Anchor = anchor, Color = AttackColor, Duration = 0.9f, Waves = 2f, Size = 6f });
                fx.Visual(Hero)?.Shake(0.2f, 0.45f);
                fx._cameraShake?.Shake(0.32f, 0.35f);
            }

            /// <summary>Cut short (Clear, disable): only the final pose and the plate shown again, no effects.</summary>
            public override void Dispose(CombatFeedbackVfx fx)
            {
                Snap(fx);
                SetPlateAlpha(1f);
            }

            /// <summary>The card's plate canvases (world space), each given a CanvasGroup the first time it flies.</summary>
            private void CollectPlates()
            {
                _plates.Clear();
                foreach (Canvas canvas in Card.GetComponentsInChildren<Canvas>())
                {
                    if (!canvas.isRootCanvas) continue;
                    CanvasGroup group = canvas.GetComponent<CanvasGroup>();
                    if (group == null) group = canvas.gameObject.AddComponent<CanvasGroup>();
                    _plates.Add(group);
                }
            }

            private void SetPlateAlpha(float alpha)
            {
                for (int i = 0; i < _plates.Count; i++)
                    if (_plates[i] != null) _plates[i].alpha = alpha;
            }
        }

        /// <summary>The Judge gathering power: a looping prefab on its slab that ends in a burst at the climax.</summary>
        private sealed class ChargeActor : PrefabActor
        {
            public readonly List<ChainLockActor> Locks = new List<ChainLockActor>();
            private bool _burst;
            private bool _tightened;

            protected override void Choose(VfxCatalogo catalog) { Prefab = catalog.carga; Loop = true; }

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                base.Draw(fx, now, delta);
                if (!_tightened)
                {
                    // The sinners' chains pull tight while the Judge gathers the strike that will break them.
                    _tightened = true;
                    foreach (ChainLockActor chainLock in Locks) chainLock?.Tighten(Mathf.Max(0.2f, Duration));
                }
                if (_burst || Elapsed(now) < Duration - 0.08f || fx._catalog == null || Anchor == null) return;
                _burst = true;
                Spawn(fx._catalog, fx._catalog.estallidoCarga, Anchor, Vector3.zero, fx._catalog.escalaGolpes);
            }
        }

        /// <summary>
        /// A heal or a shield passed from one card to another: what the ability sends (a healing wisp, a ripple of
        /// earth) or, without one, a small comet of light.
        /// </summary>
        private sealed class TransferActor : Actor
        {
            public Anchor Target;
            public VfxProyectil Projectile;
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_spawned) return;
                _spawned = true;
                if (fx._catalog == null || Anchor == null || Target == null) return;
                VfxProyectil prefab = Projectile != null ? Projectile : fx._catalog.luz.proyectil;
                Launch(fx._catalog, prefab, Anchor, Target, Mathf.Max(0.2f, Duration - 0.15f), 0.7f, 1f);
            }
        }

        /// <summary>
        /// A blow lands: the impact of the attacker's flavour, what the victim sheds (blood for a sinner, ichor for
        /// the Judge) thrown in the direction of the blow and, when it is strong, dust and a crack on the table.
        /// </summary>
        private sealed class ImpactActor : Actor
        {
            public float Magnitude;
            /// <summary>Who hits: its attack decides the impact.</summary>
            public CombatantState Source;
            public bool Bleed;
            public Anchor Origin;
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_spawned) return;
                _spawned = true;
                VfxCatalogo catalog = fx._catalog;
                VfxCatalogo.Ataque attack = AttackFor(catalog, Source);
                if (attack == null || Anchor == null) return;
                Vector3 direction = Heading(Origin, Anchor);
                float factor = 0.85f + 0.4f * Magnitude;
                float flat = catalog.escalaGolpes * factor;
                // Volume grows with the card it lands on: the Judge's slab takes a bigger blow than a sinner's card.
                float volume = factor * BodyScale(Anchor);
                Spawn(catalog, attack.impacto, Anchor, direction, flat, volume);
                Spawn(catalog, Bleed ? catalog.sangreHeroe : catalog.icorJuez, Anchor, direction, flat, volume);
                if (Magnitude < catalog.umbralGolpeFuerte) return;
                Spawn(catalog, catalog.ondaPolvo, Anchor, direction, flat, volume);
                Spawn(catalog, catalog.grieta, Anchor, direction, flat, volume);
            }
        }

        /// <summary>
        /// A shield on a card: the crest that appears when it is gained, or that stops a blow when it is hit. An ability
        /// can bring its own (<see cref="PrefabActor.Prefab"/> set beforehand: the Golem's stone wall).
        /// </summary>
        private sealed class ShieldActor : PrefabActor
        {
            public bool Hit;
            protected override void Choose(VfxCatalogo catalog)
            {
                if (Prefab == null) Prefab = Hit ? catalog.bloqueo : catalog.escudo;
                Scale = catalog.escalaGolpes;
            }
        }

        /// <summary>A heal on a card; an ability can bring its own (the Hanged Man's offering).</summary>
        private sealed class HealActor : PrefabActor
        {
            protected override void Choose(VfxCatalogo catalog)
            {
                if (Prefab == null) Prefab = catalog.curacion;
                Scale = catalog.escalaGolpes;
            }
        }

        /// <summary>Whoever acts burns: gold fire around a sinner, crimson around the Judge, for as long as the beat lasts.</summary>
        private sealed class AuraActor : PrefabActor
        {
            public float Strength = 1f;
            protected override void Choose(VfxCatalogo catalog)
            {
                Prefab = Anchor != null && Anchor.Combatant is BossCombatantState ? catalog.auraJuez : catalog.auraHeroe;
                Loop = true;
            }
        }

        /// <summary>A small tinted sparkle that points at a card (an item used on it, a bonus, a move).</summary>
        private sealed class FocusActor : PrefabActor
        {
            protected override void Choose(VfxCatalogo catalog)
            {
                if (Prefab == null) Prefab = catalog.objeto;
                Scale = catalog.escalaGolpes * 0.8f;
                VolumeFactor = 0.8f;
                Tinted = true;
            }
        }

        /// <summary>A slot becomes special: its rune rises from the tile in the colour of its effect.</summary>
        private sealed class SlotBirthActor : PrefabActor
        {
            protected override void Choose(VfxCatalogo catalog) { Prefab = catalog.casillaNace; Scale = catalog.escalaGolpes; Tinted = true; }
        }

        /// <summary>Emphasis on the table where something heavy lands: dust running along the slab from the card. No drawn rings.</summary>
        private sealed class ShockwaveActor : PrefabActor
        {
            public float Waves = 1f;
            public float Size = 6f;
            protected override void Choose(VfxCatalogo catalog)
            {
                Prefab = catalog.ondaPolvo;
                float factor = Mathf.Clamp(Size / 7f, 0.6f, 1.5f);
                Scale = catalog.escalaGolpes * factor;
                VolumeFactor = factor;
            }
        }

        private sealed class VignetteActor : Actor
        {
            public float Peak = 0.6f;
            private VfxShaderImage _image;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_image == null)
                {
                    _image = CombatVfxLibrary.Acquire(VfxShader.Vignette, fx._vignetteLayer);
                    if (_image != null)
                    {
                        _image.Material.SetFloat("_InnerRadius", 0.52f);
                        _image.Material.SetFloat("_OuterRadius", 1.5f);
                        _image.Image.color = Color;
                    }
                }
                float elapsed = Elapsed(now);
                float envelope = Mathf.Min(Mathf.Clamp01(elapsed / 0.12f), Mathf.Pow(Mathf.Clamp01((Duration - elapsed) / (Duration * 0.7f)), 1.4f));
                if (_image != null)
                {
                    fx.StretchToRoot(_image.Rect);
                    _image.Material.SetFloat("_Aspect", fx._root.rect.width / Mathf.Max(1f, fx._root.rect.height));
                    _image.Material.SetFloat("_Fade", Peak * envelope);
                }
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_image != null) CombatVfxLibrary.Release(_image);
                _image = null;
            }
        }

        /// <summary>Brief flat full-screen flash frame.</summary>
        private sealed class ScreenFlashActor : Actor
        {
            public float Peak = 0.3f;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float t = Progress(now);
                fx.Flash(Alpha(Color, Peak * 0.55f * (1f - t) * (1f - t)));
            }
        }

        /// <summary>One of the Judge's gavels on its slot, which it follows: the slot floats with the island (DAI-28).</summary>
        private sealed class GavelActor : Actor
        {
            public MartilloJuez Prefab;
            public BoardSlot Slot;
            public Quaternion Facing;
            public MartilloJuez.Ritmo Timing;
            private MartilloJuez _gavel;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (Slot == null) return;
                if (_gavel == null) _gavel = Instantiate(Prefab, Slot.transform.position, Facing);
                _gavel.Posar(Slot.transform.position, Elapsed(now), Timing);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_gavel != null) Destroy(_gavel.gameObject);
                _gavel = null;
            }
        }

        /// <summary>The round banner fades away for a while and comes back: the gavels of the back row go up right behind it (DAI-28).</summary>
        private sealed class BannerAsideActor : Actor
        {
            /// <summary>Seconds it takes to leave, and to come back.</summary>
            public const float Fade = 0.2f;
            public CanvasGroup Banner;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (Banner == null) return;
                float elapsed = Elapsed(now);
                Banner.alpha = 1f - Mathf.Clamp01(Mathf.Min(elapsed, Duration - elapsed) / Fade);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (Banner != null) Banner.alpha = 1f;
            }
        }

        /// <summary>A fallen combatant: two strokes of ink cross the card out over blood, smoke and rising ash.</summary>
        private sealed class DeathActor : PrefabActor
        {
            public bool Boss;
            protected override void Choose(VfxCatalogo catalog)
            {
                Prefab = catalog.muerte;
                Scale = catalog.escalaGolpes * (Boss ? 1.9f : 1.25f);
                VolumeFactor = Boss ? 1.8f : 1f;
            }
        }

        /// <summary>
        /// A number (or a short word) with a pictogram, stuck to the top edge of its card:
        /// pops in, holds for the read time and floats away at the end. Labels of the same
        /// card stack upwards; labels of neighbouring cards are pushed apart by
        /// <see cref="ArrangeLabels"/> and keep a leader line to their card.
        /// </summary>
        private sealed class LabelActor : Actor
        {
            /// <summary>The value as drawn in the prefab Resources/UI/ValorFlotante.</summary>
            public CombatFloatingValueView View;
            public RectTransform Root;
            public int Lane;
            /// <summary>It hangs from the card's lower edge, and the next ones below it, instead of stacking above the plate.</summary>
            public bool Hangs;
            /// <summary>Requested size over the prefab's reference size: the whole value is scaled by it.</summary>
            public float Scale = 1f;
            public Vector2 Bounds;
            /// <summary>Where the value is drawn this frame (local to the root).</summary>
            public Vector2 Placement;
            /// <summary>How far it had to step aside from its card this frame (zero when its own spot is free).</summary>
            public Vector2 Offset;
            /// <summary>The offset as drawn: it eases towards <see cref="Offset"/>, so a value slides aside or back instead of jumping.</summary>
            public Vector2 ShownOffset;
            /// <summary>This frame's rise over its lifetime (drawn on top of the placement).</summary>
            public float Rise;
            public bool Placed;

            public Vector2 Preferred => new Vector2(Anchor.Screen.x, Hangs
                ? Anchor.Bottom - Lane * (Bounds.y + 4f)
                : Anchor.Top + 10f + Bounds.y * 0.5f + Lane * (Bounds.y + 4f));

            /// <summary>Centre icon and number as a pair, at the sizes the prefab gives them, and fit the ink blot behind.</summary>
            public void Measure()
            {
                bool hasIcon = View.icon != null && View.icon.gameObject.activeSelf;
                float iconSize = hasIcon ? View.icon.rectTransform.rect.width : 0f;
                float gap = hasIcon ? View.iconGap : 0f;
                float textWidth = View.text.preferredWidth;
                RectTransform textRect = View.text.rectTransform;
                float height = Mathf.Max(textRect.rect.height, iconSize);
                float total = iconSize + gap + textWidth;
                if (hasIcon)
                    View.icon.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + iconSize * 0.5f, View.icon.rectTransform.anchoredPosition.y);
                textRect.sizeDelta = new Vector2(textWidth + 8f, textRect.sizeDelta.y);
                textRect.anchoredPosition = new Vector2(-total * 0.5f + iconSize + gap + textWidth * 0.5f, textRect.anchoredPosition.y);
                if (View.backing != null)
                    View.backing.rectTransform.sizeDelta = new Vector2(total + View.backingPadding.x * 2f, height + View.backingPadding.y * 2f);
                Bounds = new Vector2(total + 18f, height + 6f) * Scale;
            }

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (Root == null) return;
                float elapsed = Elapsed(now);
                float t = Progress(now);
                bool visible = Anchor.Visible;
                if (Root.gameObject.activeSelf != visible) Root.gameObject.SetActive(visible);
                if (!visible) return;
                float pop = BackOut(Mathf.Clamp01(elapsed / 0.3f));
                float scale = Mathf.Lerp(2.2f, 1f, pop);
                float exit = Mathf.Clamp01((t - 0.82f) / 0.18f);
                float rise = 4f * Smooth(Mathf.Clamp01(t / 0.82f)) + 36f * EaseOut(exit);
                float alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.06f), 1f - Smooth(exit));
                // Follow the card this frame; ArrangeLabels then corrects the offset against everything else on screen.
                Rise = rise;
                Root.anchoredPosition = Preferred + ShownOffset + new Vector2(0f, rise);
                Root.localScale = Vector3.one * (scale * Scale);
                Root.localRotation = Quaternion.Euler(0f, 0f, -3f * (1f - pop));
                Color color = Color;
                color.a = alpha;
                View.text.color = color;
                if (View.icon != null)
                {
                    Color iconColor = Color.Lerp(Color, Color.white, 0.15f);
                    iconColor.a = alpha;
                    View.icon.color = iconColor;
                }
                if (View.backing != null)
                {
                    Color blot = View.backing.color;
                    blot.a = View.backingAlpha * alpha;
                    View.backing.color = blot;
                }
                if (View.textOutline != null)
                {
                    Color shadow = View.textOutline.effectColor;
                    shadow.a = 0.96f * alpha;
                    View.textOutline.effectColor = shadow;
                }
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (Root != null) UnityEngine.Object.Destroy(Root.gameObject);
                Root = null;
                View = null;
            }
        }

        // ----------------------------------------------------------------- fields
        private readonly Dictionary<Transform, Anchor> _anchors = new Dictionary<Transform, Anchor>();
        private readonly List<Actor> _actors = new List<Actor>();
        private readonly List<LabelActor> _labels = new List<LabelActor>();
        private readonly List<Rect> _labelBounds = new List<Rect>();
        /// <summary>How fast a floating value slides aside or back to its card (per second, exponential).</summary>
        private const float LabelSettleRate = 10f;
        private CombatPhaseBannerView _banner;
        private readonly Queue<Beat> _queue = new Queue<Beat>();
        private readonly List<CombatCardStatusUI> _heldStatus = new List<CombatCardStatusUI>();
        private readonly Vector3[] _corners = new Vector3[4];
        private CombatController _controller;
        private VfxCatalogo _catalog;
        private RectTransform _root;
        private Canvas _canvas;
        private RectTransform _vignetteLayer;
        private RectTransform _labelLayer;
        private RawImage _flash;
        private Color _flashColor;
        private CombatAnnouncementUI _announcer;
        private CombatCameraShake _cameraShake;
        private VfxShaderImage _threatVignette;
        private Camera _camera;
        private Beat _current;
        private Beat _lastQueued;
        private float _clock;
        private float _hitStop;
        private float _threat;
        private float _threatTarget;
        private CombatantState _lastTravelSource;
        private float _lastTravelAt = -100f;
        private bool _lastTravelCharged;
        // The last "X USA <habilidad>": its heals, shields and self-damage arrive in that same frame.
        private CombatantState _abilitySource;
        private int _abilityFrame = -1;
        // Wards wait here for the damage beat of the same hero; no beat of their own.
        private readonly Dictionary<CombatantState, int> _wards = new Dictionary<CombatantState, int>();
        private readonly Dictionary<CombatantState, ChainLockActor> _locks = new Dictionary<CombatantState, ChainLockActor>();
        private int _generation;
        // Reaction hold of the Travel beat on its way (DAI-37). The braking plan is fixed when Travel is called; its times
        // are fractions of the flight's own time, so they do not depend on how long the flight is.
        private ReactionHold _hold;
        private Beat _holdBeat;
        private float _holdStart;
        private float _holdStopT;
        private float _holdBrake;
        // This component moved the presentation speed below 1, so it is the one that gives it back.
        private bool _holdSlowed;

        /// <summary>
        /// While true, item events produce no beat: no "USA objeto" title (1.5 s) gets in between a hanging projectile and its
        /// impact during the reaction pause. The controller turns it on for the pause and off after; <see cref="Clear"/>
        /// turns it off. False by default: items are presented as always.
        /// </summary>
        public bool SuppressItemBeats { get; set; }

        public bool IsBusy => isActiveAndEnabled && (_current != null || _queue.Count > 0 || HasBlockingActor()
                                                      || (_announcer != null && _announcer.IsAnnouncing));

        /// <summary>Beats waiting behind the one on screen.</summary>
        public int QueuedBeatCount => _queue.Count;

        /// <summary>
        /// The beat on screen right now, for the camera director: what kind, who acts, on whom and
        /// how far along. False between beats.
        /// </summary>
        public bool TryGetCurrentBeat(out CombatBeatInfo info)
        {
            Beat beat = _current;
            if (beat == null || !beat.Started || beat.Finished)
            {
                info = default;
                return false;
            }
            CombatantState source = beat.Source;
            CombatantState target = beat.Target;
            int count = 0;
            if (beat.Kind == BeatKind.Round)
            {
                // "RONDA N · TURNO DE …" carries the first turn as a merged event: that hero is who acts.
                for (int i = 0; i < beat.Events.Count && source == null; i++)
                    if (beat.Events[i].Type == CombatEventType.Turn) source = beat.Events[i].Source;
            }
            else count = CountTargets(beat, ref target);
            info = new CombatBeatInfo(PublicKind(beat), source, target, count, Mathf.Max(0f, _clock - beat.StartedAt), beat.Duration, beat.Place);
            return true;
        }

        private static CombatBeatKind PublicKind(Beat beat)
        {
            switch (beat.Kind)
            {
                case BeatKind.Damage: return CombatBeatKind.Damage;
                case BeatKind.Heal: return CombatBeatKind.Heal;
                case BeatKind.Shield: return CombatBeatKind.Shield;
                case BeatKind.Round: return CombatBeatKind.Round;
                case BeatKind.Turn: return CombatBeatKind.Turn;
                case BeatKind.Telegraph: return CombatBeatKind.Telegraph;
                case BeatKind.Travel: return CombatBeatKind.Travel;
                case BeatKind.WindUp: return CombatBeatKind.WindUp;
                case BeatKind.Cast: return CombatBeatKind.Cast;
                case BeatKind.Slot: return CombatBeatKind.Slot;
                case BeatKind.Item: return CombatBeatKind.Item;
                case BeatKind.Move: return CombatBeatKind.Move;
                case BeatKind.Chain: return CombatBeatKind.Chain;
                case BeatKind.Charge: return CombatBeatKind.Charge;
                case BeatKind.SlotSpawn: return CombatBeatKind.SlotSpawn;
                case BeatKind.Quake: return CombatBeatKind.Quake;
                case BeatKind.Gavel: return CombatBeatKind.Gavel;
            }
            switch (beat.Label)
            {
                case "death": return CombatBeatKind.Death;
                case "phase": return CombatBeatKind.Phase;
                case "outcome": return CombatBeatKind.Outcome;
                default: return CombatBeatKind.Other;
            }
        }

        /// <summary>Different combatants the beat lands on; <paramref name="first"/> becomes the first of them.</summary>
        private static int CountTargets(Beat beat, ref CombatantState first)
        {
            if (beat.Events.Count == 0) return beat.TargetCount > 0 ? beat.TargetCount : first != null ? 1 : 0;
            int count = 0;
            CombatantState seen = null;
            for (int i = 0; i < beat.Events.Count; i++)
            {
                CombatantState target = beat.Events[i].Target;
                if (target == null) continue;
                bool repeated = false;
                for (int j = 0; j < i && !repeated; j++) repeated = beat.Events[j].Target == target;
                if (repeated) continue;
                if (count == 0) seen = target;
                count++;
            }
            if (count > 0) first = seen;
            return count > 0 ? count : first != null ? 1 : 0;
        }

        private static void SetTargets(Beat beat, IReadOnlyList<HeroCombatantState> targets)
        {
            int count = targets?.Count ?? 0;
            beat.TargetCount = count;
            if (count > 0) beat.Target = targets[0];
        }

        public void Configure(CombatController controller)
        {
            if (_controller != controller) Clear();
            _controller = controller;
            EnsureView();
        }

        // ------------------------------------------------------------ public API
        /// <summary>
        /// Show the already selected target(s) before opening the dice stage. The title says
        /// who is aimed at ("EL JUEZ APUNTA A FILIPPO · ACCIÓN 1/2") and the crosshair stays
        /// on the victim for the whole read hold.
        /// </summary>
        public IEnumerator Telegraph(CombatantState source, IReadOnlyList<HeroCombatantState> targets, string purpose, int actionNumber = 0, int actionBudget = 0)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            var beat = new Beat { Kind = BeatKind.Telegraph, Source = source, Duration = CombatPacing.Readable(CombatPacing.Telegraph), Label = "telegraph" };
            SetTargets(beat, targets);
            beat.Build = b =>
            {
                Color color = source is BossCombatantState ? AttackColor : HeroColor;
                Anchor origin = Capture(source);
                int count = targets?.Count ?? 0;
                string title = TelegraphTitle(source, targets, purpose, actionNumber, actionBudget);
                Title(b, 0f, title, color, count > 0 ? VfxIcon.Target : VfxIcon.Flame);
                At(b, 0f, () =>
                {
                    if (origin != null)
                    {
                        Add(new AuraActor { Anchor = origin, Color = color, Duration = b.Duration, Strength = 0.9f });
                        Visual(source)?.Flash(Color.Lerp(color, Color.white, 0.3f), 0.6f, 0.8f);
                        Visual(source)?.Hop(0.18f, 0.5f);
                    }
                    _cameraShake?.Punch(-2f, 0.6f);
                    for (int i = 0; i < count; i++)
                    {
                        Anchor target = Capture(targets[i]);
                        if (target == null) continue;
                        Add(new ReticleActor { Anchor = target, Color = color, Duration = b.Duration, BlockUntil = b.Duration });
                        Visual(targets[i])?.Flash(Color.Lerp(color, Color.white, 0.5f), 0.5f, 0.45f);
                        if (origin != null) Add(new AimActor { Anchor = origin, Target = target, Color = color, Duration = b.Duration });
                    }
                });
                At(b, 0.12f, () => _cameraShake?.Shake(0.22f, 0.4f));
            };
            Enqueue(beat);
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
        }

        /// <summary>
        /// The boss binds the victims of its next charged strike: chains fly from its body, wrap the
        /// cards and a padlock snaps shut on each one. The lock stays on the card (through the heroes'
        /// turns) until the strike lands or the hero falls. One line: "EL JUEZ ENCADENA A FILIPPO".
        /// </summary>
        public IEnumerator Chain(CombatantState source, IReadOnlyList<HeroCombatantState> targets, int actionNumber = 0, int actionBudget = 0)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            // The chains fly, wrap the card (0.9 s) and the padlock snaps at 85 % of the wrap: the beat waits for it.
            const float flight = 0.45f;
            const float launchAt = 0.1f;
            const float wrapAt = launchAt + flight;
            const float snapAt = wrapAt + 0.9f * 0.85f;
            var beat = new Beat { Kind = BeatKind.Chain, Source = source, Duration = Mathf.Max(CombatPacing.Readable(CombatPacing.Telegraph), snapAt + 0.35f), Label = "chain" };
            SetTargets(beat, targets);
            beat.Build = b =>
            {
                Anchor origin = Capture(source);
                int count = targets?.Count ?? 0;
                string suffix = actionBudget > 1 && actionNumber > 0 ? $" · ACCIÓN {actionNumber}/{actionBudget}" : string.Empty;
                Title(b, 0f, Name(source) + " ENCADENA " + Dative(targets) + suffix, AttackColor, VfxIcon.Chain);
                At(b, 0f, () =>
                {
                    Add(new VignetteActor { Color = new Color(0.4f, 0f, 0.02f, 1f), Peak = 0.4f, Duration = b.Duration });
                    if (origin == null) return;
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = b.Duration, Strength = 1f });
                    Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 0.9f, Waves = 1f, Size = 6f });
                    CombatantVisualFx visual = Visual(source);
                    visual?.Flash(Color.Lerp(AttackColor, Color.white, 0.4f), 0.6f, 1f);
                    visual?.Hop(0.3f, 0.55f);
                    _cameraShake?.Punch(-2.5f, 0.6f);
                    _cameraShake?.Shake(0.3f, 0.5f);
                });
                At(b, launchAt, () =>
                {
                    if (origin == null) return;
                    for (int i = 0; i < count; i++)
                    {
                        Anchor target = Capture(targets[i]);
                        if (target == null) continue;
                        Add(new ChainFlightActor { Anchor = origin, Target = target, Color = AttackColor, Travel = flight, Duration = flight + 0.35f, BlockUntil = flight + 0.35f });
                    }
                });
                At(b, wrapAt, () =>
                {
                    for (int i = 0; i < count; i++)
                    {
                        BindLock(targets[i], false);
                        Visual(targets[i])?.Shake(0.12f, 0.9f);
                        Visual(targets[i])?.Flash(Color.Lerp(AttackColor, Color.white, 0.3f), 0.5f, 0.6f);
                    }
                    _cameraShake?.Shake(0.25f, 0.9f);
                });
                At(b, snapAt, () =>
                {
                    _hitStop = Mathf.Min(0.08f, CombatPacing.HitStop);
                    _cameraShake?.Shake(0.45f, 0.5f);
                    _cameraShake?.Punch(2.2f, 0.35f);
                    Add(new ScreenFlashActor { Color = AttackColor, Peak = 0.12f, Duration = 0.3f });
                    for (int i = 0; i < count; i++)
                    {
                        Anchor target = Capture(targets[i]);
                        if (target == null) continue;
                        Add(new ShockwaveActor { Anchor = target, Color = AttackColor, Duration = 0.8f, Waves = 1f, Size = 4.5f });
                        Visual(targets[i])?.Shake(0.22f, 0.45f);
                        Visual(targets[i])?.Flash(Color.white, 0.35f, 0.9f);
                    }
                });
            };
            Enqueue(beat);
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
        }

        /// <summary>
        /// The boss gathers power for its guaranteed strike on the chained sinners: motes and rings
        /// collapse into its body, the ground shakes harder and harder, the chains pull tight, and
        /// the beat ends on a flash and a punch. Then the dice open.
        /// </summary>
        public IEnumerator Charge(CombatantState source, IReadOnlyList<HeroCombatantState> targets, string purpose, int actionNumber = 0, int actionBudget = 0)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            var beat = new Beat { Kind = BeatKind.Charge, Source = source, Duration = CombatPacing.Readable(CombatPacing.Telegraph) + 0.6f, Label = "charge" };
            SetTargets(beat, targets);
            beat.Build = b =>
            {
                Anchor origin = Capture(source);
                int count = targets?.Count ?? 0;
                string suffix = actionBudget > 1 && actionNumber > 0 ? $" · ACCIÓN {actionNumber}/{actionBudget}" : string.Empty;
                string strike = string.IsNullOrWhiteSpace(purpose) ? "SU GOLPE" : purpose.ToUpperInvariant();
                Title(b, 0f, Name(source) + " CARGA " + strike + " CONTRA " + Names(targets) + suffix, AttackColor, VfxIcon.Warning, AnnouncementStyle.Major);
                float climax = b.Duration - 0.45f;
                At(b, 0f, () =>
                {
                    Add(new VignetteActor { Color = new Color(0.5f, 0.02f, 0.02f, 1f), Peak = 0.6f, Duration = b.Duration + 0.5f });
                    var charge = new ChargeActor { Color = AttackColor, Duration = climax, BlockUntil = climax };
                    for (int i = 0; i < count; i++)
                    {
                        BindLock(targets[i], true);
                        if (_locks.TryGetValue(targets[i], out ChainLockActor chainLock)) charge.Locks.Add(chainLock);
                        Anchor target = Capture(targets[i]);
                        if (target != null) Add(new ReticleActor { Anchor = target, Color = AttackColor, Duration = b.Duration });
                    }
                    if (origin == null) return;
                    charge.Anchor = origin;
                    Add(charge);
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = b.Duration, Strength = 1.2f });
                    Visual(source)?.Flash(Color.Lerp(AttackColor, Color.white, 0.2f), 1.2f, 0.7f);
                    _cameraShake?.Punch(-1.5f, 1f);
                });
                // Rumble that keeps building: the card and the camera tremble more at every step.
                for (int step = 1; step <= 6; step++)
                {
                    float at = climax * step / 7f;
                    float strength = step / 6f;
                    At(b, at, () =>
                    {
                        Visual(source)?.Shake(0.08f + 0.3f * strength, 0.7f);
                        Visual(source)?.Flash(Color.Lerp(AttackColor, Color.white, 0.5f), 0.4f, 0.4f + 0.5f * strength);
                        _cameraShake?.Shake(0.12f + 0.45f * strength, 0.8f);
                        for (int i = 0; i < count; i++) Visual(targets[i])?.Shake(0.04f + 0.12f * strength, 0.6f);
                    });
                }
                At(b, climax, () =>
                {
                    _hitStop = Mathf.Min(0.1f, CombatPacing.HitStop);
                    Add(new ScreenFlashActor { Color = Color.white, Peak = 0.3f, Duration = 0.45f });
                    _cameraShake?.Shake(0.9f, 0.7f);
                    _cameraShake?.Punch(-7f, 0.5f);
                    if (origin == null) return;
                    Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.4f, Waves = 2f, Size = 10f });
                    Visual(source)?.Hop(0.5f, 0.45f);
                    Visual(source)?.Flash(Color.white, 0.5f, 1f);
                });
            };
            Enqueue(beat);
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
        }

        /// <summary>
        /// The Judge gathers power and strikes the table (DAI-27): the charge, the one-line title with the strike's name
        /// and the blow on the ground. The cards fly afterwards, in <see cref="QuakeFlight"/>.
        /// </summary>
        public IEnumerator Quake(CombatantState source, IReadOnlyList<HeroCombatantState> targets, string strikeName)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            var beat = new Beat { Kind = BeatKind.Quake, Source = source, Duration = CombatPacing.Readable(CombatPacing.QuakeCharge) + 0.45f, Label = "quake" };
            SetTargets(beat, targets);
            beat.Build = b =>
            {
                Anchor origin = Capture(source);
                int count = targets?.Count ?? 0;
                string strike = string.IsNullOrWhiteSpace(strikeName) ? "SU GOLPE" : strikeName.ToUpperInvariant();
                Title(b, 0f, Name(source) + " DESCARGA " + strike, AttackColor, VfxIcon.Warning, AnnouncementStyle.Major);
                float climax = b.Duration - 0.45f;
                At(b, 0f, () =>
                {
                    Add(new VignetteActor { Color = new Color(0.5f, 0.02f, 0.02f, 1f), Peak = 0.6f, Duration = b.Duration + 0.5f });
                    if (origin == null) return;
                    Add(new ChargeActor { Anchor = origin, Color = AttackColor, Duration = climax, BlockUntil = climax });
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = b.Duration, Strength = 1.2f });
                    Visual(source)?.Flash(Color.Lerp(AttackColor, Color.white, 0.2f), 1.2f, 0.7f);
                    _cameraShake?.Punch(-1.5f, 1f);
                });
                for (int step = 1; step <= 6; step++)
                {
                    float strength = step / 6f;
                    At(b, climax * step / 7f, () =>
                    {
                        Visual(source)?.Shake(0.08f + 0.3f * strength, 0.7f);
                        _cameraShake?.Shake(0.12f + 0.45f * strength, 0.8f);
                        for (int i = 0; i < count; i++) Visual(targets[i])?.Shake(0.04f + 0.1f * strength, 0.6f);
                    });
                }
                At(b, climax, () =>
                {
                    _hitStop = Mathf.Min(0.1f, CombatPacing.HitStop);
                    Add(new ScreenFlashActor { Color = Color.white, Peak = 0.3f, Duration = 0.45f });
                    _cameraShake?.Shake(1.3f, 1f);
                    _cameraShake?.Punch(-7f, 0.5f);
                    if (origin != null)
                    {
                        Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.4f, Waves = 2f, Size = 12f });
                        Visual(source)?.Hop(0.5f, 0.45f);
                    }
                    for (int i = 0; i < count; i++) Visual(targets[i])?.Hop(0.25f, 0.4f);
                });
            };
            Enqueue(beat);
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
        }

        /// <summary>
        /// The cards of the ground strike fly along arcs from where they stood to their new slots, one after another
        /// (call it once the session has resolved the strike). Chains and padlocks of chained cards are put away at
        /// take-off and tied again around the new slot on landing. Returns when the last card has landed and the
        /// board has been read for <see cref="CombatPacing.QuakeLandHold"/>.
        /// </summary>
        public IEnumerator QuakeFlight(IReadOnlyList<HeroCombatantState> heroes)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            // Only cards that are not already on their slot fly: if the strike was not applied, nothing takes off.
            var flying = new List<Card3D>();
            var flyingHeroes = new List<HeroCombatantState>();
            for (int i = 0; heroes != null && i < heroes.Count; i++)
            {
                Card3D card = _controller != null ? _controller.GetCombatantVisual(heroes[i])?.GetComponent<Card3D>() : null;
                if (card == null || card.Slot == null) continue;
                if ((card.transform.position - card.Slot.PlacePoint).sqrMagnitude < QuakeSameSlotDistanceSqr) continue;
                flying.Add(card);
                flyingHeroes.Add(heroes[i]);
            }
            int count = flying.Count;
            if (count == 0) yield break;
            Camera view = _camera != null ? _camera : Camera.main;
            Vector3 towardCamera = view != null ? -view.transform.forward : Vector3.back;
            towardCamera.y = 0f;
            towardCamera = towardCamera.sqrMagnitude > 1e-6f
                ? towardCamera.normalized * (CombatPacing.QuakeArc * CombatPacing.QuakeTowardCamera)
                : Vector3.zero;
            float flightEnd = CombatPacing.QuakeStagger * (count - 1) + CombatPacing.QuakeFlight;
            var beat = new Beat { Kind = BeatKind.Quake, Duration = flightEnd + CombatPacing.QuakeLandHold, Label = "quake-flight" };
            SetTargets(beat, flyingHeroes);
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    for (int i = 0; i < count; i++)
                    {
                        Add(new CardFlightActor
                        {
                            Card = flying[i], Hero = flyingHeroes[i], Color = AttackColor,
                            Arc = CombatPacing.QuakeArc,
                            Flips = CombatPacing.QuakeFlips,
                            Spins = CombatPacing.QuakeSpins,
                            Direction = i % 2 == 0 ? 1f : -1f,
                            TowardCamera = towardCamera,
                            Started = _clock + CombatPacing.QuakeStagger * i,
                            Duration = CombatPacing.QuakeFlight,
                            BlockUntil = CombatPacing.QuakeFlight
                        });
                    }
                });
            };
            Enqueue(beat);
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
        }

        /// <summary>
        /// The Judge passes sentence (DAI-28): his one-line title, then a gavel for each slot he has just broken. Each one appears
        /// on the centre of its slot, tilts up, waits and drops on it at once; with every blow the tile breaks and the camera
        /// shakes, and the last blow is the hardest. The title goes first because it covers the front row of the board, where a
        /// slot may break; the round banner fades away while there are gavels, because it covers the ones raised over the back
        /// row. Call it once the session has resolved the step. Slots that already look broken are left alone.
        /// </summary>
        public IEnumerator Gavels(CombatantState source, IReadOnlyList<BoardSlot> slots, string gavelName)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            var struck = new List<BoardSlot>();
            for (int i = 0; slots != null && i < slots.Count; i++)
                if (slots[i] != null && slots[i].IsBroken && !slots[i].LooksBroken) struck.Add(slots[i]);
            if (struck.Count == 0) yield break;
            Camera view = _camera != null ? _camera : Camera.main;
            Vector3 right = view != null ? view.transform.right : Vector3.right;
            Transform card = source != null && _controller != null ? _controller.GetCombatantVisual(source) : null;
            Vector3 judge = card != null ? card.position : Vector3.zero;
            struck.Sort((a, b) => MartilloJuez.DeFueraADentro(a.transform.position, b.transform.position, judge, right));
            MartilloJuez.Ritmo timing = CombatPacing.GavelTiming;
            float lead = CombatPacing.ReadHold;
            float stagger = CombatPacing.GavelStagger;
            int last = struck.Count - 1;
            var beat = new Beat { Kind = BeatKind.Gavel, Source = source, Duration = lead + stagger * last + timing.Total + CombatPacing.GavelHold, Label = "gavel" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    string words = string.IsNullOrWhiteSpace(gavelName) ? "SENTENCIA" : gavelName.ToUpperInvariant();
                    _announcer?.Show(Name(source) + " DICTA " + words, AttackColor, VfxIcon.Warning, lead, AnnouncementStyle.Major);
                    Visual(source)?.Flash(Color.Lerp(AttackColor, Color.white, 0.2f), lead, 0.7f);
                    // The event by health made his rolls worth more than his phase alone does.
                    if (source is BossCombatantState boss && boss.MultiplierPercent > PhasePercent(boss))
                        AddLabel(Capture(source), "+" + boss.MultiplierPercent + "%", AttackColor, VfxIcon.Sword, CombatPacing.FloatingValue, 46, hangs: true);
                    MartilloJuez gavel = _catalog != null ? _catalog.martillo : null;
                    for (int i = 0; gavel != null && i < struck.Count; i++)
                    {
                        // From the beat's own start, not from this frame: the pose is then exactly down when the blow's step runs.
                        Add(new GavelActor
                        {
                            Prefab = gavel, Slot = struck[i], Facing = gavel.Giro(struck[i].transform.position, judge, right),
                            Timing = timing, Started = b.StartedAt + lead + stagger * i, Duration = timing.Total
                        });
                    }
                    CanvasGroup banner = gavel != null ? BannerGroup() : null;
                    if (banner != null)
                        Add(new BannerAsideActor
                        {
                            Banner = banner, Started = b.StartedAt + lead - BannerAsideActor.Fade,
                            Duration = BannerAsideActor.Fade * 2f + stagger * last + timing.Total
                        });
                });
                for (int i = 0; i < struck.Count; i++)
                {
                    BoardSlot slot = struck[i];
                    bool hardest = i == last;
                    At(b, lead + stagger * i + timing.Golpe, () => StrikeSlot(slot, hardest));
                }
            };
            Enqueue(beat);
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
        }

        /// <summary>A gavel lands: the tile breaks under it, chips and dust fly, the cards on the table jump and the camera shakes.</summary>
        private void StrikeSlot(BoardSlot slot, bool hardest)
        {
            if (slot == null) return;
            slot.ShowBroken();
            if (_catalog != null && _catalog.martillazo != null)
                VfxCel.Lanzar(_catalog.martillazo, slot.PlacePoint, Vector3.zero, _catalog.Escala(_catalog.martillazo, hardest ? 1.2f : 1f));
            _hitStop = Mathf.Min(hardest ? 0.09f : 0.05f, CombatPacing.HitStop);
            _cameraShake?.Shake(hardest ? 1f : 0.7f, hardest ? 0.8f : 0.4f);
            _cameraShake?.Punch(hardest ? -5f : -1.2f, hardest ? 0.5f : 0.25f);
            if (hardest) Add(new ScreenFlashActor { Color = Color.white, Peak = 0.2f, Duration = 0.35f });
            IReadOnlyList<HeroCombatantState> heroes = _controller != null && _controller.Session != null ? _controller.Session.Heroes : null;
            for (int i = 0; heroes != null && i < heroes.Count; i++)
                if (heroes[i].IsAlive) Visual(heroes[i])?.Hop(hardest ? 0.2f : 0.1f, 0.3f);
        }

        /// <summary>A card closer than this (squared, metres) to its slot's place point is already there and does not fly.</summary>
        private const float QuakeSameSlotDistanceSqr = 0.01f;

        private void LiftLock(CombatantState combatant)
        {
            if (combatant != null && _locks.TryGetValue(combatant, out ChainLockActor chainLock) && !chainLock.Broken) chainLock.Lift();
        }

        private void LandLock(CombatantState combatant)
        {
            if (combatant != null && _locks.TryGetValue(combatant, out ChainLockActor chainLock) && !chainLock.Broken) chainLock.Land();
        }

        /// <summary>
        /// Finish the projectile flight before the controller commits damage. No text: the impact beat carries it.
        /// With a <paramref name="hold"/> (DAI-37) the scene slows down in real time until the projectile hangs in the air at
        /// <see cref="CombatPacing.ReactionStopAt"/> of its path, and it stays there until <see cref="ReactionHold.Release"/>;
        /// the flight and this coroutine then finish while the speed comes back, so the impact lands before the ramp is over.
        /// While the hold is held this coroutine does not end, so whoever opens the reaction UI must watch
        /// <see cref="ReactionHold.IsHeld"/> from another routine or from Update.
        /// Without a hold (the default) it behaves exactly as it always did.
        /// </summary>
        public IEnumerator Travel(CombatantState source, IReadOnlyList<HeroCombatantState> targets, bool charged = false, ReactionHold hold = null)
        {
            if (!isActiveAndEnabled)
            {
                // Nothing will play: whoever waits on the hold must not hang.
                if (hold != null) hold.State = ReactionHoldState.Done;
                yield break;
            }
            EnsureView();
            int generation = _generation;
            float travel = charged ? CombatPacing.Travel * 1.4f : CombatPacing.Travel;
            var beat = new Beat { Kind = BeatKind.Travel, Source = source, Duration = travel, Label = "travel" };
            SetTargets(beat, targets);
            beat.Build = b =>
            {
                Color color = source is BossCombatantState ? AttackColor : HeroColor;
                Anchor origin = Capture(source);
                At(b, 0f, () =>
                {
                    if (origin == null) return;
                    Visual(source)?.Flash(Color.Lerp(color, Color.white, 0.4f), 0.35f, 0.9f);
                    if (charged)
                    {
                        _cameraShake?.Shake(0.5f, travel + 0.2f);
                        Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 0.9f, Waves = 1f, Size = 8f });
                        Add(new ScreenFlashActor { Color = color, Peak = 0.12f, Duration = 0.3f });
                    }
                    for (int i = 0; i < (targets?.Count ?? 0); i++)
                    {
                        Anchor target = Capture(targets[i]);
                        if (target == null) continue;
                        if (i == 0) Visual(source)?.Lunge(target.World - origin.World, charged ? 1f : 0.7f, travel + 0.2f);
                        Add(new ProjectileActor
                        {
                            Anchor = origin, Target = target, Color = color, Travel = travel, Source = source,
                            Duration = travel + 0.6f, BlockUntil = travel, Heavy = source is BossCombatantState, Charged = charged
                        });
                    }
                });
            };
            Enqueue(beat);
            if (hold != null) BeginHold(hold, beat, source, travel);
            _lastTravelSource = source;
            _lastTravelCharged = charged;
            _lastTravelAt = float.MaxValue;
            try
            {
                while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
            }
            finally
            {
                // A hold still resuming when the beat ends finishes its ramp in LateUpdate: the impact lands while the speed is
                // coming back. Any other end of this coroutine (the beat did not finish, the component was disabled or cleared)
                // gives the speed back now. Stopping it from outside does not run this block: whoever does it calls Clear, as
                // the controller's OnDisable does.
                if (hold != null && !(beat.Finished && hold.State == ReactionHoldState.Resuming)) EndHold(hold);
            }
            _lastTravelAt = _clock;
        }

        /// <summary>
        /// The player accepted a roll: anticipate before the events resolve it. No sentence
        /// here (the player just read the total); the card lights up and carries the number
        /// with a dice icon until the effect lands.
        /// </summary>
        public void PresentRollCommitted(PendingRoll pending)
        {
            if (!isActiveAndEnabled || pending == null || pending.Actor == null) return;
            EnsureView();
            HeroCombatantState actor = pending.Actor;
            int total = pending.Roll != null ? pending.Roll.Total : 0;
            // A basic attack winds up the way the hero fights (the orb gathering, the boulder torn from the table, the
            // light gathering); an ability gathers on the aura and casts in its own beat.
            bool basicAttack = pending.Ability == null && pending.ConsumesPrimaryAction;
            VfxCel windUp = basicAttack ? ProfileOf(_catalog, actor)?.ataque?.anticipacion : null;
            bool ownProfile = ProfileOf(_catalog, actor) != null;
            var beat = new Beat { Kind = BeatKind.WindUp, Source = actor, Duration = CombatPacing.WindUp, Label = "windup" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    Anchor origin = Capture(actor);
                    if (origin == null) return;
                    if (windUp != null) Add(new PrefabActor { Anchor = origin, Prefab = windUp, Color = HeroColor, Duration = CombatPacing.WindUp + 0.4f });
                    else Add(new AuraActor { Anchor = origin, Color = HeroColor, Duration = CombatPacing.WindUp + 0.4f, Strength = 0.9f });
                    // Dust only for heroes still on the old flat effects: nothing heavy lands here.
                    if (!ownProfile) Add(new ShockwaveActor { Anchor = origin, Color = HeroColor, Duration = 0.9f, Waves = 1f, Size = 5f });
                    AddLabel(origin, total.ToString(), HeroColor, VfxIcon.Dice, CombatPacing.WindUp + CombatPacing.Travel + 0.5f, 36);
                    CombatantVisualFx visual = Visual(actor);
                    visual?.Flash(Color.Lerp(HeroColor, Color.white, 0.4f), 0.6f, 0.9f);
                    visual?.Hop(0.36f, 0.5f);
                    _cameraShake?.Punch(-1.2f, 0.4f);
                });
            };
            Enqueue(beat);
        }

        /// <summary>
        /// A board slot just became special (initial spawn or a phase-change top-up). The tile stays
        /// plain grey until this actually plays - the colour flips in the same instant the birth VFX
        /// (a symbol born from the tile that rises and fades) appears, never before it. Independent of
        /// <see cref="Present"/> because it carries no <see cref="CombatEvent"/> - the domain layer
        /// never needs to know a <see cref="BoardSlot"/> exists.
        /// </summary>
        public void PresentSlotSpawn(BoardSlot slot, SlotEffectDefinition effect)
        {
            if (slot == null || effect == null) return;
            if (!isActiveAndEnabled || effect.Effect == null)
            {
                slot.SetSpecialEffectColor(effect.Color);
                return;
            }
            EnsureView();
            SlotEffectVisual(effect.Effect.Kind, out Color color, out VfxIcon icon);
            Transform slotTransform = slot.transform;
            string label = effect.DisplayName.ToUpperInvariant();
            var beat = new Beat { Kind = BeatKind.SlotSpawn, Duration = CombatPacing.SlotSpawn, Label = "slot-spawn", Place = slotTransform };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    slot.SetSpecialEffectColor(effect.Color);
                    Anchor anchor = Capture(slotTransform);
                    if (anchor == null) return;
                    Add(new SlotBirthActor { Anchor = anchor, Color = color, Duration = 1.3f });
                    AddLabel(anchor, label, color, icon, CombatPacing.FloatingValue, 30);
                });
            };
            Enqueue(beat);
        }

        private static void SlotEffectVisual(CombatEffectKind kind, out Color color, out VfxIcon icon)
        {
            switch (kind)
            {
                case CombatEffectKind.Heal:
                    color = HealColor; icon = VfxIcon.Cross;
                    break;
                case CombatEffectKind.Shield:
                    color = ShieldColor; icon = VfxIcon.Shield;
                    break;
                case CombatEffectKind.Damage:
                case CombatEffectKind.TrueDamage:
                    color = AttackColor; icon = VfxIcon.HeartBroken;
                    break;
                case CombatEffectKind.NextAttackBonus:
                    color = UtilityColor; icon = VfxIcon.Sword;
                    break;
                case CombatEffectKind.NextRollMultiplier:
                    color = AttackColor; icon = VfxIcon.Flame;
                    break;
                case CombatEffectKind.IncomingBossMultiplier:
                    color = ShieldColor; icon = VfxIcon.Shield;
                    break;
                default:
                    color = UtilityColor; icon = VfxIcon.Dice;
                    break;
            }
        }

        public void Present(CombatEvent combatEvent)
        {
            if (!isActiveAndEnabled) return;
            EnsureView();
            switch (combatEvent.Type)
            {
                case CombatEventType.Damage: EnqueueDamage(combatEvent); break;
                case CombatEventType.Heal: EnqueueValue(combatEvent, BeatKind.Heal); break;
                case CombatEventType.Shield: EnqueueValue(combatEvent, BeatKind.Shield); break;
                case CombatEventType.Death: EnqueueDeath(combatEvent); break;
                case CombatEventType.Ability: EnqueueAbility(combatEvent); break;
                case CombatEventType.PhaseChange: EnqueuePhase(combatEvent); break;
                case CombatEventType.Turn: EnqueueTurn(combatEvent); break;
                case CombatEventType.Round: EnqueueRound(combatEvent); break;
                case CombatEventType.Movement: EnqueueMovement(combatEvent); break;
                case CombatEventType.SlotEffect: EnqueueSlotEffect(combatEvent); break;
                case CombatEventType.Ward:
                    if (combatEvent.Target != null) _wards[combatEvent.Target] = combatEvent.Amount;
                    break;
                case CombatEventType.Chain: EnqueueChain(combatEvent); break;
                case CombatEventType.Item:
                    if (!SuppressItemBeats) EnqueueItem(combatEvent);
                    break;
                case CombatEventType.Victory:
                case CombatEventType.Defeat: EnqueueOutcome(combatEvent); break;
            }
        }

        public void ShowMessage(string message, Color color, float duration = 0f)
        {
            if (!isActiveAndEnabled || string.IsNullOrWhiteSpace(message)) return;
            EnsureView();
            _announcer?.Show(Headline(message), color, VfxIcon.None, duration > 0f ? duration : CombatPacing.Caption, AnnouncementStyle.Event);
        }

        /// <summary>Persistent red vignette while the boss is acting.</summary>
        public void SetThreat(bool active)
        {
            _threatTarget = active ? 1f : 0f;
            if (active) PerformanceFrameBudget.RequestFullRate(1f);
        }

        /// <summary>
        /// Cancel presentation without undoing any resolved game events. Also ends a reaction hold (the presentation speed goes
        /// back to 1 and the hold is Done) and turns <see cref="SuppressItemBeats"/> off.
        /// </summary>
        public void Clear()
        {
            _generation++;
            EndHold();
            SuppressItemBeats = false;
            for (int i = 0; i < _actors.Count; i++) _actors[i].Dispose(this);
            _actors.Clear();
            _labels.Clear();
            _locks.Clear();
            _wards.Clear();
            _queue.Clear();
            _current = null;
            _lastQueued = null;
            _hitStop = 0f;
            _lastTravelSource = null;
            _flashColor = Color.clear;
            if (_flash != null) _flash.enabled = false;
            for (int i = 0; i < _heldStatus.Count; i++)
                if (_heldStatus[i] != null) _heldStatus[i].ReleasePresentation();
            _heldStatus.Clear();
            if (_announcer != null) _announcer.Clear();
            if (_cameraShake != null) _cameraShake.Stop();
            if (_threatVignette != null)
            {
                CombatVfxLibrary.Release(_threatVignette);
                _threatVignette = null;
            }
            _threat = 0f;
            _threatTarget = 0f;
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            Clear();
            if (_announcer != null) Destroy(_announcer.gameObject);
            CombatVfxLibrary.ReleaseAll();
            if (_root != null) Destroy(_root.gameObject);
        }

        // --------------------------------------------------------------- playback
        private void LateUpdate()
        {
            if (_root == null)
            {
                EndHold();
                return;
            }
            // The presentation clock follows the presentation speed: today's clamp times the speed, so at speed 1 it is the
            // same number as before. The hit-stop freeze works as it always did.
            float delta = CombatPresentationSpeed.Delta(Time.unscaledDeltaTime);
            if (_hitStop > 0f)
            {
                _hitStop -= delta;
                delta = 0f;
            }
            _clock += delta;
            bool active = _current != null || _queue.Count > 0 || _actors.Count > 0 || _threat > 0.001f || _threatTarget > 0f;
            if (!active)
            {
                StepHold(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
                return;
            }
            bool needsFullRate = _current != null || _queue.Count > 0 || _threat > 0.001f || _threatTarget > 0f;
            for (int i = 0; i < _actors.Count && !needsFullRate; i++)
                needsFullRate = _actors[i].NeedsFullRate(_clock);
            if (needsFullRate) PerformanceFrameBudget.RequestFullRate();
            RefreshAnchors();
            AdvanceBeats();
            _flashColor = Color.clear;
            for (int i = _actors.Count - 1; i >= 0; i--)
            {
                Actor actor = _actors[i];
                if (actor.IsFinished(_clock))
                {
                    actor.Dispose(this);
                    _actors.RemoveAt(i);
                    if (actor is LabelActor label) _labels.Remove(label);
                    if (actor is ChainLockActor chainLock && chainLock.Anchor?.Combatant != null
                        && _locks.TryGetValue(chainLock.Anchor.Combatant, out ChainLockActor tracked) && tracked == chainLock)
                        _locks.Remove(chainLock.Anchor.Combatant);
                    continue;
                }
                if (actor.Started > _clock) continue;
                actor.Draw(this, _clock, delta);
            }
            ArrangeLabels();
            UpdateThreat(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            if (_flash != null)
            {
                _flash.enabled = _flashColor.a > 0.003f;
                _flash.color = _flashColor;
            }
            // Last: the speed it sets is for the NEXT frame. This frame's _clock (above) and the projectile's Time.deltaTime were
            // both advanced with the speed of the frame that just ended, so the beat and the flight stay in lockstep.
            StepHold(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        /// <summary>
        /// Binds <paramref name="hold"/> to the flight of <paramref name="beat"/> and fixes its braking plan (DAI-37). The stop is
        /// asked for as a fraction of the PATH, and the projectile flies along the <c>avance</c> curve of its prefab (slow start,
        /// fast end), so the plan first finds the fraction of the flight TIME where that curve reaches it; the math is in
        /// <see cref="ReactionSlowMotion"/>. A hold released before the flight started never slows anything.
        /// </summary>
        private void BeginHold(ReactionHold hold, Beat beat, CombatantState source, float travel)
        {
            if (hold.State != ReactionHoldState.Waiting) return;
            if (_hold != null) EndHold();
            VfxProyectil prefab = _catalog != null ? AttackFor(_catalog, source)?.proyectil : null;
            AnimationCurve path = prefab != null ? prefab.avance : null;
            _holdStopT = ReactionSlowMotion.TimeAtProgress(path, CombatPacing.ReactionStopAt);
            _holdBrake = ReactionSlowMotion.BrakeSeconds(travel, _holdStopT, CombatPacing.ReactionSlowSeconds);
            _holdStart = ReactionSlowMotion.BrakeStart(travel, _holdStopT, _holdBrake);
            hold.Speed = 1f;
            _hold = hold;
            _holdBeat = beat;
        }

        /// <summary>
        /// One frame of the reaction hold. The ramps are measured in REAL time (<paramref name="realDelta"/>, clamped like every
        /// clock); the flight is counted with the projectile's own delta (<c>Time.deltaTime</c>), see below. Waiting until its
        /// beat is on screen and the flight reaches the start of the braking; Slowing along
        /// <see cref="ReactionSlowMotion.BrakingSpeed"/> until the braking time is over (or the flight reaches the stop point,
        /// whichever comes first, so a long frame cannot carry the projectile past it by more than that one frame); Held at speed
        /// 0 until <see cref="ReactionHold.Release"/>; Resuming along <see cref="ReactionSlowMotion.ResumingSpeed"/> (it may
        /// outlast the beat: the impact lands while the speed is coming back); Done. Each ramp is sampled at the middle of the
        /// frame about to start (elapsed + half a frame), which keeps the area under the ramp, and so the stop point, exact.
        /// </summary>
        private void StepHold(float realDelta)
        {
            ReactionHold hold = _hold;
            if (hold == null) return;
            Beat beat = _holdBeat;
            ReactionHoldState state = hold.State;
            // Over: released before slowing anything, or its beat ended or was cleared without the hold getting to resume.
            if (state == ReactionHoldState.Done || beat == null || (beat.Finished && state != ReactionHoldState.Resuming))
            {
                EndHold();
                return;
            }
            // Behind other beats in the queue: nothing changes until its flight is on screen.
            if (!beat.Started) return;

            // The flight is counted with the very delta the projectile moves with (Time.deltaTime, already scaled by the speed),
            // not with the beat's clock: a long frame makes that clock lag behind the projectile (it clamps its delta to 0.1 s),
            // and the hold has to stop the projectile, not the beat. The frame the beat starts in is not flight yet: the
            // projectile is born at the end of it and first moves in the next one.
            if (hold.Flight < 0f) hold.Flight = 0f;
            else hold.Flight += Time.deltaTime;
            float flight = hold.Flight;
            if (state == ReactionHoldState.Waiting)
            {
                float start = _holdStart * beat.Duration;
                if (flight < start) return;
                // Frames are discrete: the flight passes the start point by a hair, and that hair is braking already due.
                hold.State = state = ReactionHoldState.Slowing;
                hold.Elapsed = flight - start;
            }
            else if (state != ReactionHoldState.Held) hold.Elapsed += realDelta;

            PerformanceFrameBudget.RequestFullRate();
            float speed;
            if (state == ReactionHoldState.Slowing)
            {
                if (hold.Elapsed >= _holdBrake || flight >= _holdStopT * beat.Duration)
                {
                    hold.State = ReactionHoldState.Held;
                    speed = 0f;
                }
                else speed = ReactionSlowMotion.BrakingSpeed(hold.Elapsed + 0.5f * realDelta, _holdBrake);
            }
            else if (state == ReactionHoldState.Held) speed = 0f;
            else
            {
                float resume = CombatPacing.ReactionResumeSeconds;
                if (hold.Elapsed >= ReactionSlowMotion.ResumingSeconds(resume, hold.From))
                {
                    EndHold();
                    return;
                }
                speed = ReactionSlowMotion.ResumingSpeed(hold.Elapsed + 0.5f * realDelta, resume, hold.From);
            }
            hold.Speed = speed;
            if (speed < 1f) _holdSlowed = true;
            CombatPresentationSpeed.Set(speed);
        }

        /// <summary>Ends the hold now being driven (see <see cref="EndHold(ReactionHold)"/>).</summary>
        private void EndHold() => EndHold(_hold);

        /// <summary>
        /// Marks <paramref name="hold"/> Done, so nobody waiting on it hangs. If it is the one being driven it is released from
        /// this component and, when this component had slowed the presentation, the speed goes back to 1. Safe to call twice.
        /// </summary>
        private void EndHold(ReactionHold hold)
        {
            if (hold == null) return;
            hold.State = ReactionHoldState.Done;
            hold.Speed = 1f;
            if (hold != _hold) return;
            _hold = null;
            _holdBeat = null;
            if (!_holdSlowed) return;
            _holdSlowed = false;
            CombatPresentationSpeed.Restore();
        }

        /// <summary>Full-screen flash of this frame: the strongest request wins.</summary>
        private void Flash(Color color)
        {
            if (color.a > _flashColor.a) _flashColor = color;
        }

        private void AdvanceBeats()
        {
            if (_current == null && _queue.Count > 0) StartBeat(_queue.Dequeue());
            int guard = 0;
            while (_current != null && guard++ < 8)
            {
                Beat beat = _current;
                float elapsed = _clock - beat.StartedAt;
                while (beat.NextStep < beat.Steps.Count && beat.Steps[beat.NextStep].At <= elapsed)
                {
                    Step step = beat.Steps[beat.NextStep++];
                    step.Action?.Invoke();
                    if (_current != beat) return;
                }
                if (elapsed < beat.Duration) return;
                beat.Finished = true;
                _current = null;
                if (_lastQueued == beat) _lastQueued = null;
                if (_queue.Count > 0) StartBeat(_queue.Dequeue());
            }
        }

        private void StartBeat(Beat beat)
        {
            _current = beat;
            beat.Started = true;
            beat.StartedAt = _clock;
            beat.NextStep = 0;
            beat.Build?.Invoke(beat);
            // Builders add steps in chronological order; no sort so equal times keep their order.
            PerformanceFrameBudget.RequestFullRate();
        }

        private void Enqueue(Beat beat)
        {
            beat.Frame = Time.frameCount;
            _queue.Enqueue(beat);
            _lastQueued = beat;
            PerformanceFrameBudget.RequestFullRate();
        }

        private static void At(Beat beat, float time, Action action)
        {
            beat.Steps.Add(new Step { At = time, Action = action });
        }

        /// <summary>Show the beat's single title line from <paramref name="at"/> until the beat ends.</summary>
        private void Title(Beat beat, float at, string text, Color color, VfxIcon icon, AnnouncementStyle style = AnnouncementStyle.Event)
        {
            At(beat, at, () => _announcer?.Show(text, color, icon, Mathf.Max(0.8f, beat.Duration - at), style));
        }

        private Beat FindMergeable(BeatKind kind, CombatantState source)
        {
            Beat candidate = _lastQueued;
            if (candidate == null || candidate.Started || candidate.Kind != kind) return null;
            if (candidate.Frame != Time.frameCount || candidate.Source != source) return null;
            return candidate;
        }

        /// <summary>The special-slot beat queued this frame for the same hero, so its effect joins it.</summary>
        private Beat FindSlotBeat(CombatantState target)
        {
            Beat candidate = _lastQueued;
            if (candidate == null || candidate.Started || candidate.Kind != BeatKind.Slot) return null;
            if (candidate.Frame != Time.frameCount || candidate.Target != target) return null;
            return candidate;
        }

        private bool HasBlockingActor()
        {
            for (int i = 0; i < _actors.Count; i++)
                if (_actors[i].IsBlocking(_clock)) return true;
            return false;
        }

        // --------------------------------------------------------- beat builders
        private void EnqueueDamage(CombatEvent combatEvent)
        {
            Beat beat = FindMergeable(BeatKind.Damage, combatEvent.Source);
            if (beat != null)
            {
                beat.Events.Add(combatEvent);
                TakeWard(beat, combatEvent.Target);
                HoldStatus(combatEvent.Target);
                return;
            }
            beat = new Beat { Kind = BeatKind.Damage, Source = combatEvent.Source, Target = combatEvent.Target, Label = "damage", Ability = AbilityContext(combatEvent.Source) };
            beat.Events.Add(combatEvent);
            TakeWard(beat, combatEvent.Target);
            HoldStatus(combatEvent.Target);
            bool fromTravel = combatEvent.Source is BossCombatantState && _lastTravelSource == combatEvent.Source
                              && (_lastTravelAt == float.MaxValue || _clock - _lastTravelAt < 2.5f);
            bool charged = fromTravel && _lastTravelCharged;
            bool selfHit = combatEvent.Source == null || combatEvent.Source == combatEvent.Target;
            bool projectile = !fromTravel && !selfHit;
            float impactAt = projectile ? CombatPacing.Travel : fromTravel ? 0.02f : 0.2f;
            beat.Duration = impactAt + CombatPacing.Readable(CombatPacing.ImpactHold) + (charged ? 0.6f : 0f);
            beat.Build = b => BuildDamage(b, projectile, impactAt, charged);
            Enqueue(beat);
        }

        private void TakeWard(Beat beat, CombatantState target)
        {
            if (target == null || !_wards.Remove(target, out int multiplier)) return;
            if (beat.Wards == null) beat.Wards = new Dictionary<CombatantState, int>();
            beat.Wards[target] = multiplier;
        }

        /// <summary>A sum on the multiplier as the share of the base the player reads: +5 on a base of ×10 is 50.</summary>
        private int MultiplierPercent(int amount)
            => CombatCatalog.MultiplierPercent(amount, _controller != null ? _controller.BaseMultiplier : CombatCatalog.DefaultBaseMultiplier);

        /// <summary>" · GUARDIA EVITA 25" when the beat's single target had a Guardia; empty otherwise.</summary>
        private static string WardSuffix(Beat beat)
            => beat.Events.Count == 1 && beat.Wards != null && beat.Wards.TryGetValue(beat.Events[0].Target, out int spared)
                ? " · GUARDIA EVITA " + spared
                : string.Empty;

        private void BuildDamage(Beat beat, bool projectile, float impactAt, bool charged = false)
        {
            CombatantState source = beat.Source;
            bool heroSource = source is HeroCombatantState;
            Color sourceColor = heroSource ? HeroColor : AttackColor;
            Anchor origin = Capture(source);
            if (projectile && origin != null)
            {
                At(beat, 0f, () =>
                {
                    Visual(source)?.Flash(Color.Lerp(sourceColor, Color.white, 0.4f), 0.4f, 0.9f);
                    for (int i = 0; i < beat.Events.Count; i++)
                    {
                        Anchor target = Capture(beat.Events[i].Target);
                        if (target == null) continue;
                        if (i == 0) Visual(source)?.Lunge(target.World - origin.World, 0.7f, CombatPacing.Travel + 0.25f);
                        Add(new ProjectileActor
                        {
                            Anchor = origin, Target = target, Color = sourceColor, Travel = CombatPacing.Travel, Source = source,
                            Duration = CombatPacing.Travel + 0.6f, BlockUntil = CombatPacing.Travel, Heavy = !heroSource
                        });
                    }
                });
            }

            Title(beat, impactAt, (charged ? ChargedDamageTitle(beat) : DamageTitle(beat)) + WardSuffix(beat), DamageTitleColor(beat), charged ? VfxIcon.Chain : DamageIcon(beat),
                charged ? AnnouncementStyle.Major : AnnouncementStyle.Event);
            At(beat, impactAt, () =>
            {
                int totalDamage = 0;
                float strongest = 0f;
                bool heroesHurt = false;
                for (int i = 0; i < beat.Events.Count; i++)
                {
                    CombatEvent hit = beat.Events[i];
                    PresentHit(hit, out float magnitude, charged, beat.Ability);
                    if (beat.Wards != null && hit.Target != null && beat.Wards.TryGetValue(hit.Target, out int spared))
                    {
                        Anchor wardAnchor = Capture(hit.Target);
                        if (wardAnchor != null) AddLabel(wardAnchor, "GUARDIA EVITA " + spared, ShieldColor, VfxIcon.Shield, CombatPacing.FloatingValue, 30);
                    }
                    totalDamage += hit.Amount;
                    strongest = Mathf.Max(strongest, magnitude);
                    if (hit.Amount > 0 && hit.Target is HeroCombatantState) heroesHurt = true;
                }
                if (charged)
                {
                    // The guaranteed strike lands like a meteor: long freeze, double flash, deep rumble.
                    _hitStop = CombatPacing.HitStop * 2.4f;
                    _cameraShake?.Shake(1f, 1.1f);
                    _cameraShake?.Punch(7f, 0.5f);
                    Add(new ScreenFlashActor { Color = Color.white, Peak = 0.35f, Duration = 0.35f });
                    Add(new VignetteActor { Color = new Color(0.5f, 0f, 0.02f, 1f), Peak = 0.65f, Duration = 1.6f });
                    Anchor origin = Capture(beat.Source);
                    if (origin != null) Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.2f, Waves = 1f, Size = 8f });
                }
                else if (totalDamage > 0)
                {
                    _hitStop = CombatPacing.HitStop * (0.8f + 0.7f * strongest);
                    _cameraShake?.Shake(0.4f + 0.75f * strongest, 0.5f + 0.3f * strongest);
                    _cameraShake?.Punch(1.5f + 2.5f * strongest, 0.35f);
                    Add(new ScreenFlashActor { Color = heroesHurt ? AttackColor : HeroColor, Peak = 0.08f + 0.14f * strongest, Duration = 0.3f });
                    if (heroesHurt) Add(new VignetteActor { Color = new Color(0.45f, 0f, 0.02f, 1f), Peak = 0.3f + 0.25f * strongest, Duration = 0.9f });
                }
                else
                {
                    _cameraShake?.Shake(0.18f, 0.35f);
                    Add(new ScreenFlashActor { Color = BlockColor, Peak = 0.1f, Duration = 0.25f });
                }
            });
            if (charged)
            {
                At(beat, impactAt + 0.25f, () => Add(new ScreenFlashActor { Color = AttackColor, Peak = 0.2f, Duration = 0.4f }));
                At(beat, impactAt + 0.3f, () =>
                {
                    for (int i = 0; i < beat.Events.Count; i++)
                    {
                        Anchor target = Capture(beat.Events[i].Target);
                        if (target != null) Add(new ShockwaveActor { Anchor = target, Color = AttackColor, Duration = 1.1f, Waves = 2f, Size = 9f });
                    }
                });
            }
        }

        private void PresentHit(CombatEvent hit, out float magnitude, bool charged = false, VfxCatalogo.Habilidad ability = null)
        {
            magnitude = 0f;
            Anchor target = Capture(hit.Target);
            bool defended = hit.PreventedByImmunity || (hit.Amount <= 0 && hit.AbsorbedAmount > 0);
            int reference = hit.Target != null ? Mathf.Max(1, hit.Target.MaxHealth) : 20;
            magnitude = Mathf.Clamp01(hit.Amount / (reference * 0.45f));
            if (charged) magnitude = Mathf.Clamp01(magnitude + 0.5f);
            ReleaseStatus(hit.Target);
            // Only the charged strike (or death) frees a bound sinner; other hits leave the lock in place.
            if (charged) BreakLock(hit.Target, true);
            if (target == null) return;
            CombatantVisualFx visual = Visual(hit.Target);
            if (hit.Amount > 0)
            {
                if (ability != null && ability.precio != null && hit.Source == hit.Target)
                {
                    // The price of a pact: the caster's own blood drawn into the spell, not a blow.
                    Add(new PrefabActor { Anchor = target, Prefab = ability.precio, Color = AttackColor, Duration = 1.6f, BlockUntil = 0.5f });
                }
                else
                {
                    // What hits is what the attacker is made of; who is hit bleeds (blood for a sinner, ichor for the Judge).
                    Add(new ImpactActor
                    {
                        Anchor = target, Color = AttackColor, Duration = 1.3f, BlockUntil = 0.5f, Magnitude = magnitude,
                        Source = hit.Source, Bleed = hit.Target is HeroCombatantState,
                        Origin = hit.Source != null && hit.Source != hit.Target ? Capture(hit.Source) : null
                    });
                }
                // The blow freezes every effect for an instant, like the held drawing of an impact frame.
                VfxCel.Congelar(Mathf.Min(0.09f, CombatPacing.HitStop));
                if (charged) Add(new ShockwaveActor { Anchor = target, Color = AttackColor, Duration = 0.9f, Waves = 1f, Size = 6f, Started = _clock + 0.1f });
                // The Judge's slab is huge: a full white flash on it floods the frame, so it only blinks at half strength.
                visual?.Flash(Color.Lerp(Color.white, AttackColor, 0.35f), 0.5f, hit.Target is BossCombatantState ? 0.45f : 1f);
                visual?.Shake(0.12f + 0.24f * magnitude + (charged ? 0.2f : 0f), charged ? 0.8f : 0.5f);
                AddLabel(target, "−" + hit.Amount, AttackColor, VfxIcon.HeartBroken, CombatPacing.FloatingValue, charged ? 60 : 50);
                if (hit.AbsorbedAmount > 0)
                {
                    Add(new ShieldActor { Anchor = target, Color = ShieldColor, Duration = 1.1f, Hit = true });
                    AddLabel(target, "−" + hit.AbsorbedAmount, ShieldColor, VfxIcon.ShieldCracked, CombatPacing.FloatingValue, 38);
                }
            }
            else if (hit.PreventedByImmunity)
            {
                Add(new ShieldActor { Anchor = target, Color = BlockColor, Duration = 1.5f, BlockUntil = 0.4f, Hit = true });
                visual?.Flash(BlockColor, 0.45f, 0.7f);
                AddLabel(target, "INMUNE", BlockColor, VfxIcon.Shield, CombatPacing.FloatingValue, 36);
            }
            else if (defended)
            {
                Add(new ShieldActor { Anchor = target, Color = ShieldColor, Duration = 1.5f, BlockUntil = 0.4f, Hit = true });
                visual?.Flash(ShieldColor, 0.45f, 0.8f);
                visual?.Shake(0.07f, 0.35f);
                AddLabel(target, "−" + hit.AbsorbedAmount, ShieldColor, VfxIcon.ShieldCracked, CombatPacing.FloatingValue, 46);
            }
            else
            {
                Add(new FocusActor { Anchor = target, Color = NeutralColor, Duration = 1f });
                AddLabel(target, "SIN DAÑO", NeutralColor, VfxIcon.None, CombatPacing.FloatingValue, 34);
            }
        }

        private void EnqueueValue(CombatEvent combatEvent, BeatKind kind)
        {
            Beat slot = FindSlotBeat(combatEvent.Target);
            if (slot != null)
            {
                slot.Events.Add(combatEvent);
                HoldStatus(combatEvent.Target);
                return;
            }
            Beat beat = FindMergeable(kind, combatEvent.Source);
            if (beat != null)
            {
                beat.Events.Add(combatEvent);
                HoldStatus(combatEvent.Target);
                return;
            }
            beat = new Beat { Kind = kind, Source = combatEvent.Source, Target = combatEvent.Target, Label = kind.ToString(), Ability = AbilityContext(combatEvent.Source) };
            beat.Events.Add(combatEvent);
            HoldStatus(combatEvent.Target);
            beat.Duration = ValueApplyAt(beat) + CombatPacing.Readable(CombatPacing.ImpactHold);
            beat.Build = b =>
            {
                // Decided when the beat starts, with every event of the frame merged: an ability that heals or shields its
                // caster first (Ofrenda, Muralla de Piedra) still sends its transfer to the allies after it.
                float applyAt = ValueApplyAt(b);
                b.Duration = applyAt + CombatPacing.Readable(CombatPacing.ImpactHold);
                BuildValue(b, kind == BeatKind.Heal, HasTransfer(b), applyAt);
            };
            Enqueue(beat);
        }

        /// <summary>Whether a heal or shield beat passes something from its source to another card.</summary>
        private static bool HasTransfer(Beat beat)
        {
            for (int i = 0; i < beat.Events.Count; i++)
            {
                CombatEvent change = beat.Events[i];
                if (change.Source != null && change.Target != null && change.Source != change.Target) return true;
            }
            return false;
        }

        /// <summary>When a heal or shield lands: after its flight if it travels to another card, almost at once if not.</summary>
        private static float ValueApplyAt(Beat beat) => HasTransfer(beat) ? 0.6f : 0.15f;

        private void BuildValue(Beat beat, bool heal, bool transfer, float applyAt)
        {
            Color color = heal ? HealColor : ShieldColor;
            CombatantState source = beat.Source;
            Anchor origin = Capture(source);
            VfxCatalogo.Habilidad ability = beat.Ability;
            if (transfer && origin != null)
            {
                At(beat, 0f, () =>
                {
                    Visual(source)?.Flash(Color.Lerp(color, Color.white, 0.4f), 0.4f, 0.8f);
                    Visual(source)?.Hop(0.22f, 0.4f);
                    // An ability already showed its cast on the caster: only the old transfer keeps the aura.
                    if (ability == null) Add(new AuraActor { Anchor = origin, Color = color, Duration = applyAt + 0.5f, Strength = 0.8f });
                    for (int i = 0; i < beat.Events.Count; i++)
                    {
                        Anchor target = Capture(beat.Events[i].Target);
                        if (target != null && target != origin)
                            Add(new TransferActor { Anchor = origin, Target = target, Color = color, Duration = applyAt + 0.15f, BlockUntil = applyAt, Projectile = ability?.transferencia });
                    }
                });
            }
            Title(beat, applyAt, ValueTitle(beat, heal), color, heal ? VfxIcon.Cross : VfxIcon.Shield);
            At(beat, applyAt, () =>
            {
                for (int i = 0; i < beat.Events.Count; i++) ApplyValue(beat.Events[i], heal, color, ability?.enObjetivo);
                _cameraShake?.Shake(0.14f, 0.3f);
                Add(new ScreenFlashActor { Color = color, Peak = 0.07f, Duration = 0.3f });
            });
        }

        /// <summary>
        /// The number and the effect on one card after a heal or a shield. <paramref name="prefab"/> is the ability's own
        /// effect on its targets (the offering's light, the stone wall); null = the general heal or shield.
        /// </summary>
        private void ApplyValue(CombatEvent change, bool heal, Color color, VfxCel prefab = null)
        {
            ReleaseStatus(change.Target);
            Anchor target = Capture(change.Target);
            if (target == null) return;
            CombatantVisualFx visual = Visual(change.Target);
            visual?.Flash(Color.Lerp(color, Color.white, 0.35f), 0.55f, 0.9f);
            visual?.Hop(0.2f, 0.5f);
            if (heal)
            {
                Add(new HealActor { Anchor = target, Color = color, Duration = 1.9f, BlockUntil = 0.5f, Prefab = prefab });
                AddLabel(target, change.Amount > 0 ? "+" + change.Amount : "MÁXIMO", color, VfxIcon.Cross, CombatPacing.FloatingValue, change.Amount > 0 ? 46 : 32);
            }
            else
            {
                Add(new ShieldActor { Anchor = target, Color = color, Duration = 1.8f, BlockUntil = 0.5f, Prefab = prefab });
                AddLabel(target, "+" + change.Amount, color, VfxIcon.Shield, CombatPacing.FloatingValue, 46);
            }
        }

        private void EnqueueDeath(CombatEvent combatEvent)
        {
            var beat = new Beat { Kind = BeatKind.Generic, Source = combatEvent.Target, Target = combatEvent.Target, Duration = CombatPacing.Readable(CombatPacing.Announcement), Label = "death" };
            HoldStatus(combatEvent.Target);
            beat.Build = b =>
            {
                Title(b, 0f, Name(combatEvent.Target) + " HA CAÍDO", DeathColor, VfxIcon.Skull, AnnouncementStyle.Major);
                At(b, 0f, () =>
                {
                    ReleaseStatus(combatEvent.Target);
                    Add(new VignetteActor { Color = new Color(0.45f, 0f, 0.02f, 1f), Peak = 0.7f, Duration = b.Duration });
                    Add(new ScreenFlashActor { Color = DeathColor, Peak = 0.15f, Duration = 0.4f });
                    BreakLock(combatEvent.Target, false);
                    Anchor target = Capture(combatEvent.Target);
                    if (target == null) return;
                    Add(new DeathActor { Anchor = target, Color = DeathColor, Duration = 2.2f, BlockUntil = 1.4f, Boss = combatEvent.Target is BossCombatantState });
                    AddLabel(target, "CAÍDO", DeathColor, VfxIcon.Skull, CombatPacing.FloatingValue, 40);
                    CombatantVisualFx visual = Visual(combatEvent.Target);
                    visual?.Flash(DeathColor, 0.6f, 1f);
                    visual?.Shake(0.3f, 0.7f);
                    visual?.SetTint(new Color(0.05f, 0.02f, 0.03f), 0.85f, 1.4f);
                    _cameraShake?.Shake(0.75f, 0.7f);
                    _cameraShake?.Punch(2.5f, 0.6f);
                });
            };
            Enqueue(beat);
        }

        /// <summary>
        /// The ability of <paramref name="source"/> whose effects are resolving right now: the rules publish "X USA Y" and
        /// then its heals, shields and damage in the same frame. Null otherwise (attacks, slots, items).
        /// </summary>
        private VfxCatalogo.Habilidad AbilityContext(CombatantState source)
        {
            if (source == null || source != _abilitySource || Time.frameCount != _abilityFrame) return null;
            return ProfileOf(_catalog, source)?.habilidad;
        }

        private void EnqueueAbility(CombatEvent combatEvent)
        {
            CombatantState source = combatEvent.Source;
            bool bonus = combatEvent.Target != null && combatEvent.Amount > 0;
            if (!bonus)
            {
                _abilitySource = source;
                _abilityFrame = Time.frameCount;
            }
            VfxCatalogo.Habilidad own = ProfileOf(_catalog, source)?.habilidad;
            var beat = new Beat { Kind = BeatKind.Cast, Source = source, Target = combatEvent.Target, Duration = CombatPacing.Readable(CombatPacing.Cast), Label = "ability", Ability = own };
            beat.Build = b =>
            {
                if (bonus)
                {
                    BuildBonus(b, combatEvent.Target, combatEvent.Amount, "A SU PRÓXIMO ATAQUE", HeroColor, VfxIcon.Sword, own?.potenciado);
                    return;
                }
                bool boss = source is BossCombatantState;
                Color color = boss ? AttackColor : HeroColor;
                string ability = AbilityName(source).ToUpperInvariant();
                Title(b, 0f, Name(source) + " USA " + ability, color, boss ? VfxIcon.Flame : VfxIcon.Star);
                At(b, 0f, () =>
                {
                    Anchor origin = Capture(source);
                    if (origin == null) return;
                    if (own != null && own.lanzamiento != null)
                    {
                        // The hero's own spell: the pact seal, the column of light, the stomp that raises stone.
                        Add(new PrefabActor { Anchor = origin, Prefab = own.lanzamiento, Color = color, Duration = b.Duration, BlockUntil = b.Duration * 0.5f });
                    }
                    else
                    {
                        Add(new AuraActor { Anchor = origin, Color = color, Duration = b.Duration, BlockUntil = b.Duration * 0.5f, Strength = 1.1f });
                        Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 1.1f, Waves = 1f, Size = 7f });
                    }
                    CombatantVisualFx visual = Visual(source);
                    visual?.Flash(Color.Lerp(color, Color.white, 0.5f), 0.7f, 1f);
                    visual?.Hop(0.4f, 0.6f);
                    _cameraShake?.Punch(-1.8f, 0.5f);
                    Add(new ScreenFlashActor { Color = color, Peak = 0.06f, Duration = 0.35f });
                });
            };
            Enqueue(beat);
        }

        /// <summary>
        /// "+N" with its icon on the card, and a one-line title saying what the bonus applies to. <paramref name="prefab"/>
        /// is the ability's own empowering effect (the pact's power returning to the Mage); null = the small sparkle.
        /// </summary>
        private void BuildBonus(Beat beat, CombatantState target, int amount, string appliesTo, Color color, VfxIcon icon, VfxCel prefab = null)
        {
            Title(beat, 0f, $"{Name(target)} · +{amount} {appliesTo}", color, icon);
            At(beat, 0f, () =>
            {
                Anchor anchor = Capture(target);
                if (anchor == null) return;
                if (prefab != null) Add(new PrefabActor { Anchor = anchor, Prefab = prefab, Color = color, Duration = beat.Duration });
                else Add(new FocusActor { Anchor = anchor, Color = color, Duration = beat.Duration });
                AddLabel(anchor, "+" + amount, color, icon, CombatPacing.FloatingValue, 44);
                CombatantVisualFx visual = Visual(target);
                visual?.Flash(Color.Lerp(color, Color.white, 0.4f), 0.5f, 0.8f);
                visual?.Hop(0.24f, 0.45f);
            });
        }

        private void EnqueuePhase(CombatEvent combatEvent)
        {
            var beat = new Beat { Kind = BeatKind.Generic, Source = combatEvent.Source, Duration = CombatPacing.Readable(CombatPacing.Announcement), Label = "phase" };
            beat.Build = b =>
            {
                string phase = PhaseName(combatEvent);
                BossCombatantState boss = combatEvent.Source as BossCombatantState;
                string dice = boss != null ? $" · {boss.AttackDice.Count} DADOS" : string.Empty;
                string chains = boss != null ? $" · {boss.ChainTargets} {(boss.ChainTargets == 1 ? "CADENA" : "CADENAS")}" : string.Empty;
                Title(b, 0f, Name(combatEvent.Source) + " ENTRA EN " + phase + dice + chains, AttackColor, VfxIcon.Warning, AnnouncementStyle.Major);
                At(b, 0f, () =>
                {
                    // The arena answers the new phase (the island cracks open): whoever listens changes the scenery now.
                    BossPhasePresented?.Invoke(boss != null ? Mathf.Max(0, boss.PhaseIndex) : 0);
                    Add(new VignetteActor { Color = new Color(0.5f, 0.02f, 0.02f, 1f), Peak = 0.6f, Duration = b.Duration });
                    Add(new ScreenFlashActor { Color = AttackColor, Peak = 0.18f, Duration = 0.45f });
                    Anchor origin = Capture(combatEvent.Source);
                    if (origin == null) return;
                    Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.4f, Waves = 2f, Size = 9f });
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = b.Duration, Strength = 1.2f });
                    if (boss != null)
                    {
                        AddLabel(origin, boss.AttackDice.Notation, AttackColor, VfxIcon.Dice, CombatPacing.FloatingValue, 46, hangs: true);
                        AddLabel(origin, "×" + boss.ChainTargets, AttackColor, VfxIcon.Chain, CombatPacing.FloatingValue, 46, hangs: true);
                        if (boss.AttackBonus > 0) AddLabel(origin, "+" + boss.AttackBonus, AttackColor, VfxIcon.Sword, CombatPacing.FloatingValue, 46, hangs: true);
                        int percent = PhasePercent(boss);
                        if (percent > 0) AddLabel(origin, "+" + percent + "%", AttackColor, VfxIcon.Sword, CombatPacing.FloatingValue, 46, hangs: true);
                    }
                    CombatantVisualFx visual = Visual(combatEvent.Source);
                    visual?.Flash(Color.Lerp(AttackColor, Color.white, 0.4f), 0.9f, 1f);
                    visual?.Shake(0.35f, 0.9f);
                    visual?.Hop(0.3f, 0.6f);
                    _cameraShake?.Shake(0.9f, 0.9f);
                    _cameraShake?.Punch(-3.5f, 0.8f);
                });
            };
            Enqueue(beat);
        }

        private void EnqueueTurn(CombatEvent combatEvent)
        {
            CombatantState actor = combatEvent.Source;
            bool boss = actor is BossCombatantState;
            Beat round = FindMergeable(BeatKind.Round, null);
            if (round != null && !boss)
            {
                round.Events.Add(combatEvent);
                return;
            }
            var beat = new Beat { Kind = BeatKind.Turn, Source = actor, Duration = CombatPacing.Turn, Label = "turn" };
            beat.Build = b => BuildTurn(b, actor, boss, null);
            Enqueue(beat);
        }

        private void BuildTurn(Beat beat, CombatantState actor, bool boss, string titleOverride)
        {
            Color color = boss ? AttackColor : HeroColor;
            Title(beat, 0f, titleOverride ?? TurnTitle(actor, boss), color, boss ? VfxIcon.Flame : VfxIcon.Dice, AnnouncementStyle.Major);
            At(beat, 0f, () =>
            {
                SyncLocks(); // every earlier beat (impacts included) has played: locks now mirror the rules
                Anchor origin = Capture(actor);
                if (origin == null) return;
                // The turn is a frame of light on the table; no dust: nothing lands at a turn start.
                Add(new AuraActor { Anchor = origin, Color = color, Duration = beat.Duration, Strength = boss ? 1.1f : 1f });
                CombatantVisualFx visual = Visual(actor);
                visual?.Flash(Color.Lerp(color, Color.white, 0.5f), 0.7f, 0.8f);
                visual?.Hop(boss ? 0.26f : 0.36f, 0.55f);
                Add(new ScreenFlashActor { Color = color, Peak = boss ? 0.1f : 0.05f, Duration = 0.4f });
                if (boss)
                {
                    Add(new VignetteActor { Color = new Color(0.4f, 0f, 0.02f, 1f), Peak = 0.45f, Duration = beat.Duration });
                    _cameraShake?.Shake(0.45f, 0.6f);
                    _cameraShake?.Punch(-2f, 0.6f);
                }
            });
        }

        private void EnqueueRound(CombatEvent combatEvent)
        {
            var beat = new Beat { Kind = BeatKind.Round, Source = null, Duration = CombatPacing.Turn, Label = "round" };
            int round = combatEvent.Round;
            beat.Build = b =>
            {
                CombatEvent turn = default;
                bool hasTurn = false;
                for (int i = 0; i < b.Events.Count; i++)
                    if (b.Events[i].Type == CombatEventType.Turn) { turn = b.Events[i]; hasTurn = true; }
                if (hasTurn && turn.Source != null)
                {
                    BuildTurn(b, turn.Source, turn.Source is BossCombatantState, $"RONDA {round} · " + TurnTitle(turn.Source, false));
                    return;
                }
                Title(b, 0f, $"RONDA {round}", NeutralColor, VfxIcon.Star, AnnouncementStyle.Major);
                At(b, 0f, SyncLocks);
            };
            Enqueue(beat);
        }

        /// <summary>The player moved their own card: a short focus ring, no sentence.</summary>
        private void EnqueueMovement(CombatEvent combatEvent)
        {
            CombatantState mover = combatEvent.Target ?? combatEvent.Source;
            var beat = new Beat { Kind = BeatKind.Move, Source = mover, Target = mover, Duration = 0.3f, Label = "move" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    Anchor target = Capture(mover);
                    if (target != null) Add(new FocusActor { Anchor = target, Color = HeroColor, Duration = 0.8f });
                });
            };
            Enqueue(beat);
        }

        /// <summary>
        /// A special slot fires: the activation and the effect that follows it in the same
        /// frame (heal, shield or roll bonus) form one beat with one title, e.g.
        /// "CASILLA RESTAURACIÓN · CLEOPATRA +4 PV".
        /// </summary>
        private void EnqueueSlotEffect(CombatEvent combatEvent)
        {
            if (combatEvent.Target == null) return; // round spawns: the board already colours the slot
            if (combatEvent.Amount > 0)
            {
                Beat slot = FindSlotBeat(combatEvent.Target);
                if (slot != null)
                {
                    slot.Events.Add(combatEvent);
                    return;
                }
            }
            var beat = new Beat { Kind = BeatKind.Slot, Source = combatEvent.Target, Target = combatEvent.Target, Label = "slot" };
            beat.Events.Add(combatEvent);
            float applyAt = Mathf.Min(1.3f, CombatPacing.Caption * 0.4f);
            beat.Duration = applyAt + CombatPacing.Readable(CombatPacing.ImpactHold);
            beat.Build = b => BuildSlot(b, applyAt);
            Enqueue(beat);
        }

        private void BuildSlot(Beat beat, float applyAt)
        {
            CombatEvent activation = beat.Events[0];
            CombatantState hero = activation.Target;
            string slotName = activation.Amount > 0 ? "ESPECIAL" : SlotName(activation.Message);
            CombatEvent effect = default;
            bool hasEffect = false;
            for (int i = 0; i < beat.Events.Count; i++)
            {
                CombatEvent candidate = beat.Events[i];
                if (i == 0 && candidate.Amount <= 0 && candidate.Type == CombatEventType.SlotEffect) continue;
                effect = candidate;
                hasEffect = true;
                break;
            }

            Color color = UtilityColor;
            VfxIcon icon = VfxIcon.Star;
            string outcome = string.Empty;
            // Furia and Guardia report through the same event type as Potencia; their EffectKind tells them apart.
            bool isWard = hasEffect && effect.Type == CombatEventType.SlotEffect && effect.EffectKind == CombatEffectKind.IncomingBossMultiplier;
            bool isFury = hasEffect && effect.Type == CombatEventType.SlotEffect && effect.EffectKind == CombatEffectKind.NextRollMultiplier;
            if (hasEffect)
            {
                switch (effect.Type)
                {
                    case CombatEventType.Heal:
                        color = HealColor; icon = VfxIcon.Cross;
                        outcome = effect.Amount > 0 ? $" · {Name(hero)} +{effect.Amount} PV" : $" · {Name(hero)} YA AL MÁXIMO";
                        break;
                    case CombatEventType.Shield:
                        color = ShieldColor; icon = VfxIcon.Shield;
                        outcome = $" · {Name(hero)} +{effect.Amount} ESCUDO";
                        break;
                    default:
                        if (isFury)
                        {
                            color = AttackColor; icon = VfxIcon.Flame;
                            outcome = $" · +{MultiplierPercent(effect.Amount)}% AL MULTIPLICADOR DE LA PRÓXIMA TIRADA";
                            break;
                        }
                        if (isWard)
                        {
                            color = ShieldColor; icon = VfxIcon.Shield;
                            outcome = $" · −{MultiplierPercent(effect.Amount)}% AL MULTIPLICADOR DEL PRÓXIMO GOLPE ENEMIGO";
                            break;
                        }
                        color = UtilityColor; icon = VfxIcon.Dice;
                        outcome = $" · +{effect.Amount} A LA PRÓXIMA TIRADA";
                        break;
                }
            }
            else
            {
                outcome = " · " + Name(hero);
            }

            Title(beat, 0f, "CASILLA " + slotName + outcome, color, icon);
            At(beat, 0f, () =>
            {
                Anchor target = Capture(hero);
                if (target == null) return;
                Add(new AuraActor { Anchor = target, Color = color, Duration = beat.Duration, Strength = 1f });
                Add(new FocusActor { Anchor = target, Color = UtilityColor, Duration = applyAt + 0.3f });
                CombatantVisualFx visual = Visual(hero);
                visual?.Flash(Color.Lerp(UtilityColor, Color.white, 0.4f), 0.6f, 0.9f);
                visual?.Hop(0.3f, 0.5f);
                _cameraShake?.Punch(-1.5f, 0.45f);
                Add(new ScreenFlashActor { Color = UtilityColor, Peak = 0.06f, Duration = 0.35f });
            });
            if (!hasEffect) return;
            At(beat, applyAt, () =>
            {
                switch (effect.Type)
                {
                    case CombatEventType.Heal:
                        ApplyValue(effect, true, HealColor);
                        break;
                    case CombatEventType.Shield:
                        ApplyValue(effect, false, ShieldColor);
                        break;
                    default:
                        Anchor target = Capture(hero);
                        if (target == null) return;
                        // Furia and Guardia read as a share of the base multiplier, like their tooltip; Potencia is a plain bonus.
                        string value = isWard ? $"−{MultiplierPercent(effect.Amount)}%"
                            : isFury ? $"+{MultiplierPercent(effect.Amount)}%"
                            : "+" + effect.Amount;
                        AddLabel(target, value, color, icon, CombatPacing.FloatingValue, 44);
                        Add(new FocusActor { Anchor = target, Color = UtilityColor, Duration = 1f });
                        Visual(hero)?.Flash(Color.Lerp(UtilityColor, Color.white, 0.5f), 0.5f, 0.8f);
                        Visual(hero)?.Hop(0.22f, 0.45f);
                        break;
                }
                _cameraShake?.Shake(0.14f, 0.3f);
            });
        }

        /// <summary>
        /// An item: the usage line is the title ("FILIPPO USA DADO TRUCADO"); effects published in
        /// the same frame become numbers on their targets. A bonus move that comes with a
        /// movement stays silent, and items used on the dice window read faster.
        /// </summary>
        private void EnqueueItem(CombatEvent combatEvent)
        {
            if (_lastQueued != null && !_lastQueued.Started && _lastQueued.Kind == BeatKind.Move
                && _lastQueued.Frame == Time.frameCount && _lastQueued.Target == combatEvent.Target)
                return;
            Beat usage = FindMergeable(BeatKind.Item, combatEvent.Source);
            if (usage != null)
            {
                usage.Events.Add(combatEvent);
                return;
            }
            CombatantState focus = combatEvent.Target ?? combatEvent.Source;
            bool onDice = _controller != null && _controller.Session != null && _controller.Session.Phase == CombatPhase.RollDecision;
            var beat = new Beat
            {
                Kind = BeatKind.Item, Source = combatEvent.Source, Target = combatEvent.Target,
                Duration = onDice ? Mathf.Max(0.9f, CombatPacing.Cast * 0.6f) : CombatPacing.Readable(CombatPacing.Cast), Label = "item"
            };
            beat.Events.Add(combatEvent);
            beat.Build = b =>
            {
                Title(b, 0f, Headline(b.Events[0].Message), UtilityColor, VfxIcon.Flask);
                At(b, 0f, () =>
                {
                    Anchor target = Capture(focus);
                    if (target != null)
                    {
                        Add(new FocusActor { Anchor = target, Color = UtilityColor, Duration = b.Duration });
                        Visual(focus)?.Flash(Color.Lerp(UtilityColor, Color.white, 0.4f), 0.5f, 0.8f);
                        Visual(focus)?.Hop(0.2f, 0.45f);
                    }
                    for (int i = 1; i < b.Events.Count; i++)
                    {
                        CombatEvent effect = b.Events[i];
                        if (effect.Amount == 0) continue;
                        Anchor anchor = Capture(effect.Target ?? effect.Source);
                        if (anchor == null) continue;
                        string value = (effect.Amount > 0 ? "+" : "−") + Mathf.Abs(effect.Amount);
                        AddLabel(anchor, value, UtilityColor, effect.Target is BossCombatantState ? VfxIcon.Dice : VfxIcon.Flask, CombatPacing.FloatingValue, 42);
                        Add(new FocusActor { Anchor = anchor, Color = UtilityColor, Duration = 1.2f });
                    }
                });
            };
            Enqueue(beat);
        }

        /// <summary>
        /// The session confirmed a chain. The controller's chain beat normally showed it already, so
        /// this only guarantees the lock exists; without that beat it plays a short wrap of its own.
        /// </summary>
        private void EnqueueChain(CombatEvent combatEvent)
        {
            CombatantState target = combatEvent.Target;
            if (target == null || (_locks.TryGetValue(target, out ChainLockActor existing) && !existing.Broken)) return;
            var beat = new Beat { Kind = BeatKind.Chain, Source = combatEvent.Source, Target = target, Duration = CombatPacing.Readable(CombatPacing.Caption), Label = "chained" };
            beat.Build = b =>
            {
                Title(b, 0f, Name(target) + " ENCADENADO · NO PUEDE MOVERSE", AttackColor, VfxIcon.Lock);
                At(b, 0f, () =>
                {
                    BindLock(target, false);
                    Visual(target)?.Shake(0.15f, 0.8f);
                    _cameraShake?.Shake(0.3f, 0.5f);
                });
            };
            Enqueue(beat);
        }

        /// <summary>Chains and padlock on a card; <paramref name="instant"/> skips the wrap (state restored quietly).</summary>
        private void BindLock(CombatantState combatant, bool instant)
        {
            if (combatant == null) return;
            if (_locks.TryGetValue(combatant, out ChainLockActor existing) && !existing.Broken) return;
            Anchor anchor = Capture(combatant);
            if (anchor == null) return;
            var chainLock = new ChainLockActor { Anchor = anchor, Color = AttackColor, BlockUntil = instant ? 0f : 1.2f };
            Add(chainLock);
            chainLock.Bind(_clock, instant);
            _locks[combatant] = chainLock;
        }

        private void BreakLock(CombatantState combatant, bool violent)
        {
            if (combatant == null || !_locks.TryGetValue(combatant, out ChainLockActor chainLock)) return;
            chainLock.Break(_clock, violent);
            _locks.Remove(combatant);
        }

        /// <summary>Locks follow the rules: every chained living hero shows one, nobody else does.</summary>
        private void SyncLocks()
        {
            IReadOnlyList<HeroCombatantState> heroes = _controller != null && _controller.Session != null ? _controller.Session.Heroes : null;
            if (heroes == null) return;
            for (int i = 0; i < heroes.Count; i++)
            {
                HeroCombatantState hero = heroes[i];
                bool bound = _locks.TryGetValue(hero, out ChainLockActor chainLock) && !chainLock.Broken;
                if (hero.IsAlive && hero.IsChained && !bound) BindLock(hero, true);
                else if ((!hero.IsAlive || !hero.IsChained) && bound) BreakLock(hero, false);
            }
        }

        private void EnqueueOutcome(CombatEvent combatEvent)
        {
            bool victory = combatEvent.Type == CombatEventType.Victory;
            var beat = new Beat { Kind = BeatKind.Generic, Duration = CombatPacing.Outcome, Label = "outcome" };
            beat.Build = b =>
            {
                Color color = victory ? HeroColor : DeathColor;
                Title(b, 0f, victory ? "VICTORIA" : "DERROTA", color, victory ? VfxIcon.Star : VfxIcon.Skull, AnnouncementStyle.Outcome);
                At(b, 0f, () =>
                {
                    SyncLocks();
                    Add(new VignetteActor { Color = victory ? new Color(0.35f, 0.2f, 0f, 1f) : new Color(0.3f, 0f, 0.02f, 1f), Peak = 0.7f, Duration = b.Duration });
                    Add(new ScreenFlashActor { Color = color, Peak = 0.3f, Duration = 0.6f });
                    _cameraShake?.Shake(victory ? 0.5f : 0.75f, 1f);
                    _cameraShake?.Punch(victory ? -4f : 3f, 1.3f);
                    Anchor origin = Capture(combatEvent.Target ?? combatEvent.Source);
                    if (origin != null) Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 1.8f, Waves = 2f, Size = 10f });
                });
            };
            Enqueue(beat);
        }

        // ------------------------------------------------------------ text helpers
        private static string TelegraphTitle(CombatantState source, IReadOnlyList<HeroCombatantState> targets, string purpose, int actionNumber, int actionBudget)
        {
            int count = targets?.Count ?? 0;
            string suffix = actionBudget > 1 && actionNumber > 0 ? $" · ACCIÓN {actionNumber}/{actionBudget}" : string.Empty;
            if (count == 0)
            {
                string prepared = purpose != null && purpose.StartsWith("Prepara ", StringComparison.OrdinalIgnoreCase)
                    ? purpose.Substring(8).Trim().ToUpperInvariant()
                    : "SU HABILIDAD";
                return Name(source) + " PREPARA " + prepared + suffix;
            }
            if (count == 1) return Name(source) + " APUNTA " + Dative(targets[0]) + suffix;
            return Name(source) + " APUNTA " + Dative(targets) + suffix;
        }

        /// <summary>"JUICIO ENCADENADO · FILIPPO −14 PV"; a blocked or immune target keeps the standard wording.</summary>
        private static string ChargedDamageTitle(Beat beat)
        {
            string strike = beat.Source is BossCombatantState boss && boss.Definition != null
                ? boss.Definition.ChargedStrikeName.ToUpperInvariant()
                : "GOLPE CARGADO";
            int amount = -1;
            bool uniform = true;
            for (int i = 0; i < beat.Events.Count; i++)
            {
                CombatEvent hit = beat.Events[i];
                if (hit.Amount <= 0) { uniform = false; break; }
                if (amount < 0) amount = hit.Amount;
                else if (amount != hit.Amount) uniform = false;
            }
            if (!uniform && beat.Events.Count == 1) return DamageTitle(beat);
            var names = new List<CombatantState>(beat.Events.Count);
            for (int i = 0; i < beat.Events.Count; i++) names.Add(beat.Events[i].Target);
            return uniform
                ? strike + " · " + Names(names) + " −" + amount + " PV"
                : strike + " GOLPEA " + Dative(names);
        }

        private static string DamageTitle(Beat beat)
        {
            CombatEvent first = beat.Events[0];
            bool heroSource = beat.Source is HeroCombatantState;
            if (beat.Events.Count > 1)
            {
                if (heroSource) return "RETROCESO · TODOS LOS PECADORES −" + first.Amount + " PV";
                var names = new List<CombatantState>(beat.Events.Count);
                bool uniform = true;
                for (int i = 0; i < beat.Events.Count; i++)
                {
                    names.Add(beat.Events[i].Target);
                    if (beat.Events[i].Amount <= 0 || beat.Events[i].Amount != first.Amount) uniform = false;
                }
                return Name(beat.Source) + " GOLPEA " + Dative(names) + (uniform ? " · −" + first.Amount + " PV" : string.Empty);
            }
            if (beat.Source == null || beat.Source == first.Target)
            {
                if (first.Amount > 0) return Name(first.Target) + " SE HIERE · −" + first.Amount + " PV";
                return Name(first.Target) + " · SIN DAÑO";
            }
            if (first.PreventedByImmunity) return Name(first.Target) + " ES INMUNE · SIN DAÑO";
            if (first.Amount <= 0 && first.AbsorbedAmount > 0) return Name(first.Target) + " BLOQUEA EL GOLPE · ESCUDO −" + first.AbsorbedAmount;
            if (first.Amount <= 0) return Name(beat.Source) + " FALLA · SIN DAÑO";
            return Name(beat.Source) + " GOLPEA " + Dative(first.Target) + " · −" + first.Amount + " PV";
        }

        private static Color DamageTitleColor(Beat beat)
        {
            bool anyHurt = false;
            bool anyBlocked = false;
            bool anyImmune = false;
            bool bossHurt = false;
            for (int i = 0; i < beat.Events.Count; i++)
            {
                CombatEvent hit = beat.Events[i];
                if (hit.Amount > 0 && hit.Target is HeroCombatantState) anyHurt = true;
                if (hit.Amount > 0 && hit.Target is BossCombatantState) bossHurt = true;
                if (hit.PreventedByImmunity) anyImmune = true;
                else if (hit.Amount <= 0 && hit.AbsorbedAmount > 0) anyBlocked = true;
            }
            if (anyHurt) return AttackColor;
            if (bossHurt) return HeroColor;
            if (anyBlocked) return ShieldColor;
            if (anyImmune) return BlockColor;
            return NeutralColor;
        }

        private static VfxIcon DamageIcon(Beat beat)
        {
            CombatEvent first = beat.Events[0];
            if (beat.Events.Count == 1)
            {
                if (first.PreventedByImmunity) return VfxIcon.Shield;
                if (first.Amount <= 0 && first.AbsorbedAmount > 0) return VfxIcon.ShieldCracked;
                if (first.Amount <= 0) return VfxIcon.None;
            }
            return VfxIcon.Sword;
        }

        private static string ValueTitle(Beat beat, bool heal)
        {
            CombatEvent first = beat.Events[0];
            bool self = beat.Source == null || beat.Source == first.Target;
            string verb = heal ? "CURA" : "PROTEGE";
            if (beat.Events.Count > 1) return Name(beat.Source) + " " + verb + " A SUS ALIADOS";
            string amount = heal
                ? first.Amount > 0 ? $" · +{first.Amount} PV" : " · YA AL MÁXIMO"
                : $" · +{first.Amount} ESCUDO";
            if (self) return Name(first.Target) + (heal ? " SE CURA" : " SE PROTEGE") + amount;
            return Name(beat.Source) + " " + verb + " " + Dative(first.Target) + amount;
        }

        private string TurnTitle(CombatantState actor, bool boss)
        {
            if (!boss) return "TURNO " + Genitive(actor);
            int budget = _controller != null && _controller.Session != null ? _controller.Session.BossActionBudget : 0;
            string actions = budget > 0 ? $" · {budget} {(budget == 1 ? "ACCIÓN" : "ACCIONES")}" : string.Empty;
            return "TURNO " + Genitive(actor) + actions;
        }

        /// <summary>How much more the boss's phase makes his rolls worth, in percent, whatever an event by health has added since.</summary>
        private static int PhasePercent(BossCombatantState boss)
        {
            IReadOnlyList<BossPhaseDefinition> phases = boss.Definition.Phases;
            return phases != null && boss.PhaseIndex >= 0 && boss.PhaseIndex < phases.Count && phases[boss.PhaseIndex] != null
                ? phases[boss.PhaseIndex].MultiplierPercent
                : 0;
        }

        private static string PhaseName(CombatEvent combatEvent)
        {
            if (combatEvent.Source is BossCombatantState boss && boss.Definition != null)
            {
                IReadOnlyList<BossPhaseDefinition> phases = boss.Definition.Phases;
                if (phases != null && boss.PhaseIndex >= 0 && boss.PhaseIndex < phases.Count && phases[boss.PhaseIndex] != null
                    && !string.IsNullOrWhiteSpace(phases[boss.PhaseIndex].DisplayName))
                    return phases[boss.PhaseIndex].DisplayName.ToUpperInvariant();
            }
            // "{boss} entra en fase N: {name}. Bonus…"
            string message = combatEvent.Message ?? string.Empty;
            int colon = message.IndexOf(": ", StringComparison.Ordinal);
            if (colon >= 0)
            {
                int end = message.IndexOf('.', colon);
                if (end < 0) end = message.Length;
                string name = message.Substring(colon + 2, end - colon - 2).Trim();
                if (!string.IsNullOrEmpty(name)) return name.ToUpperInvariant();
            }
            return "UNA NUEVA FASE";
        }

        private static string SlotName(string message)
        {
            // "{hero} activa {name}. {description}"
            if (string.IsNullOrEmpty(message)) return "ESPECIAL";
            int start = message.IndexOf(" activa ", StringComparison.OrdinalIgnoreCase);
            if (start < 0) return "ESPECIAL";
            start += 8;
            int end = message.IndexOf('.', start);
            if (end < 0) end = message.Length;
            string name = message.Substring(start, end - start).Trim();
            return string.IsNullOrEmpty(name) ? "ESPECIAL" : name.ToUpperInvariant();
        }

        /// <summary>Upper-case a log sentence into a title: no trailing period, single spaces, typographic minus.</summary>
        private static string Headline(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return string.Empty;
            string text = message.Trim();
            while (text.EndsWith(".")) text = text.Substring(0, text.Length - 1).TrimEnd();
            var builder = new StringBuilder(text.Length);
            bool space = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c))
                {
                    if (!space) builder.Append(' ');
                    space = true;
                    continue;
                }
                space = false;
                if (c == '-' && i + 1 < text.Length && char.IsDigit(text[i + 1])) builder.Append('−');
                else builder.Append(c);
            }
            return builder.ToString().ToUpperInvariant();
        }

        private static string AbilityName(CombatantState source)
        {
            if (source is HeroCombatantState hero && hero.Definition != null && hero.Definition.Ability != null)
                return hero.Definition.Ability.DisplayName;
            if (source is BossCombatantState boss && boss.Definition != null)
                return boss.Definition.ChargedStrikeName;
            return "SU HABILIDAD";
        }

        private static string Name(CombatantState state) => state?.DisplayName?.ToUpperInvariant() ?? "EFECTO";

        /// <summary>"FILIPPO", "FILIPPO Y CLEOPATRA", or "TODOS LOS PECADORES" for three or more.</summary>
        private static string Names<T>(IReadOnlyList<T> states) where T : CombatantState
        {
            int count = states?.Count ?? 0;
            if (count == 0) return "NADIE";
            if (count == 1) return Name(states[0]);
            if (count >= 3) return "TODOS LOS PECADORES";
            return Name(states[0]) + " Y " + Name(states[1]);
        }

        /// <summary>"A FILIPPO", "A FILIPPO Y CLEOPATRA", "A TODOS LOS PECADORES".</summary>
        private static string Dative<T>(IReadOnlyList<T> states) where T : CombatantState
        {
            int count = states?.Count ?? 0;
            if (count == 1) return Dative(states[0]);
            return "A " + Names(states);
        }

        /// <summary>"A FILIPPO", "AL JUEZ".</summary>
        private static string Dative(CombatantState state)
        {
            string name = Name(state);
            if (name.StartsWith("EL ", StringComparison.Ordinal)) return "AL " + name.Substring(3);
            return "A " + name;
        }

        /// <summary>"DE FILIPPO", "DEL JUEZ".</summary>
        private static string Genitive(CombatantState state)
        {
            string name = Name(state);
            if (name.StartsWith("EL ", StringComparison.Ordinal)) return "DEL " + name.Substring(3);
            return "DE " + name;
        }

        // -------------------------------------------------------- actor helpers
        private void Add(Actor actor)
        {
            // An actor may be created with a start in the near future (delayed second impact).
            if (actor.Started <= _clock) actor.Started = _clock;
            if (actor.Duration <= 0f) actor.Duration = 1f;
            _actors.Add(actor);
            PerformanceFrameBudget.RequestFullRate();
        }

        /// <summary>
        /// A floating value over a card. Its look is the prefab Resources/UI/ValorFlotante; <paramref name="size"/>
        /// only says how important it is: the whole value is scaled against the prefab's reference size. With
        /// <paramref name="hangs"/> it hangs from the card's lower edge: the Judge's plate is right under the round banner, so
        /// what he announces about himself has no room above it.
        /// </summary>
        private void AddLabel(Anchor anchor, string text, Color color, VfxIcon icon, float duration, int size, bool hangs = false)
        {
            if (anchor == null || string.IsNullOrWhiteSpace(text)) return;
            int lane = 0;
            for (int i = 0; i < _labels.Count; i++)
                if (_labels[i].Anchor == anchor && _labels[i].Hangs == hangs && _labels[i].Elapsed(_clock) < _labels[i].Duration * 0.7f) lane++;

            CombatFloatingValueView view = CombatUIViews.Spawn<CombatFloatingValueView>(_labelLayer, "ValorFlotante");
            if (view == null || view.text == null) return;
            var root = (RectTransform)view.transform;
            bool hasIcon = icon != VfxIcon.None && view.icon != null;
            if (view.icon != null)
            {
                view.icon.gameObject.SetActive(hasIcon);
                if (hasIcon) view.icon.texture = CombatVfxIcons.Get(icon);
            }
            view.text.text = text;

            var actor = new LabelActor
            {
                Anchor = anchor, View = view, Root = root, Color = color, Duration = duration, Lane = lane, Hangs = hangs,
                Scale = size / Mathf.Max(1f, view.referenceSize), BlockUntil = Mathf.Min(duration, 0.7f)
            };
            actor.Measure();
            Add(actor);
            _labels.Add(actor);
        }

        /// <summary>
        /// Keeps every floating value readable: next to its card when that spot is free, otherwise at the nearest free
        /// spot (the banner, the status plates, the HUD marked with <see cref="CombatLabelObstacle"/> and the other
        /// values are in the way). It is decided again every frame against where the card is now, so a value born while
        /// the camera was still on its way, or pushed aside by something that has since gone, returns to its card. It
        /// slides there rather than jumping.
        /// </summary>
        private void ArrangeLabels()
        {
            _labelBounds.Clear();
            AddLabelObstacles();
            float settle = 1f - Mathf.Exp(-LabelSettleRate * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            for (int i = 0; i < _labels.Count; i++)
            {
                LabelActor label = _labels[i];
                if (label.Root == null || !label.Anchor.Visible) continue;
                Vector2 size = label.Bounds;
                Vector2 natural = label.Preferred;
                // Its own spot first, then the spot it held last frame (so it does not hop between two equal places), then a search.
                if (!TryFreeLabelSpot(natural, size, out Rect placement)
                    && !(label.Placed && TryFreeLabelSpot(natural + label.Offset, size, out placement)))
                    placement = NearestFreeLabelSpot(natural, size);
                _labelBounds.Add(placement);
                label.Offset = placement.center - natural;
                label.ShownOffset = label.Placed ? Vector2.Lerp(label.ShownOffset, label.Offset, settle) : label.Offset;
                label.Placed = true;
                label.Placement = natural + label.ShownOffset;
                label.Root.anchoredPosition = label.Placement + new Vector2(0f, label.Rise);
                label.Root.SetAsLastSibling();
            }
        }

        private Vector2 ClampLabel(Vector2 center, Vector2 size)
        {
            center.x = Mathf.Clamp(center.x, _root.rect.xMin + size.x * 0.5f + 12f, _root.rect.xMax - size.x * 0.5f - 12f);
            center.y = Mathf.Clamp(center.y, _root.rect.yMin + size.y * 0.5f + 12f, _root.rect.yMax - size.y * 0.5f - 12f);
            return center;
        }

        private bool TryFreeLabelSpot(Vector2 center, Vector2 size, out Rect spot)
        {
            spot = new Rect(ClampLabel(center, size) - size * 0.5f, size);
            for (int occupied = 0; occupied < _labelBounds.Count; occupied++)
                if (spot.Overlaps(_labelBounds[occupied])) return false;
            return true;
        }

        private Rect NearestFreeLabelSpot(Vector2 preferred, Vector2 size)
        {
            Rect best = new Rect(ClampLabel(preferred, size) - size * 0.5f, size);
            float bestDistance = float.PositiveInfinity;
            // Above the plate first; beside it (rows below) only when the banner or another number is in the way.
            for (int row = -2; row < 6; row++)
            for (int column = -3; column <= 3; column++)
            {
                Vector2 center = ClampLabel(preferred + new Vector2(column * (size.x + 10f), row * (size.y + 6f)), size);
                float distance = (center - preferred).sqrMagnitude;
                if (distance >= bestDistance || !TryFreeLabelSpot(center, size, out Rect candidate)) continue;
                best = candidate;
                bestDistance = distance;
            }
            return best;
        }

        private CombatantVisualFx Visual(CombatantState combatant)
        {
            Transform visual = combatant != null && _controller != null ? _controller.GetCombatantVisual(combatant) : null;
            return visual != null && visual.gameObject.activeInHierarchy ? CombatantVisualFx.Ensure(visual) : null;
        }

        private void HoldStatus(CombatantState combatant)
        {
            CombatCardStatusUI status = _controller != null ? _controller.GetStatusView(combatant) : null;
            if (status == null) return;
            status.HoldPresentation();
            if (!_heldStatus.Contains(status)) _heldStatus.Add(status);
        }

        private void ReleaseStatus(CombatantState combatant)
        {
            // The Judge's plate shows its new health now: the scenery may answer how hurt it looks.
            if (combatant is BossCombatantState boss && boss.MaxHealth > 0) NotifyBossHealth(boss.Health / (float)boss.MaxHealth);
            CombatCardStatusUI status = _controller != null ? _controller.GetStatusView(combatant) : null;
            if (status == null) return;
            status.ReleasePresentation();
            _heldStatus.Remove(status);
        }

        private Anchor Capture(CombatantState combatant)
        {
            Transform target = combatant != null && _controller != null ? _controller.GetCombatantVisual(combatant) : null;
            Anchor anchor = Capture(target);
            if (anchor != null) anchor.Combatant = combatant;
            return anchor;
        }

        /// <summary>Same anchoring/projection as the combatant overload, for a scene <see cref="Transform"/>
        /// with no combatant behind it (a board slot's birth VFX, for instance).</summary>
        private Anchor Capture(Transform target)
        {
            if (target == null) return null;
            if (!_anchors.TryGetValue(target, out Anchor anchor))
            {
                // Models can be split into several sub-meshes (card body, inlay, border...); a
                // single GetComponentInChildren pick could land on a small decorative piece and
                // throw the anchor off, so every renderer under the target is combined instead.
                Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
                TryCombineBounds(renderers, out Bounds initial);
                Vector3 world = renderers.Length > 0 ? initial.center : target.position;
                anchor = new Anchor
                {
                    Transform = target, Renderers = renderers, World = world,
                    Ground = renderers.Length > 0 ? new Vector3(initial.center.x, initial.max.y, initial.center.z) : world,
                    Footprint = renderers.Length > 0 ? Mathf.Max(initial.extents.x, initial.extents.z) : HeroFootprint
                };
                _anchors[target] = anchor;
            }
            Project(anchor);
            return anchor;
        }

        private void RefreshAnchors()
        {
            foreach (KeyValuePair<Transform, Anchor> pair in _anchors) Project(pair.Value);
        }

        private static bool TryCombineBounds(Renderer[] renderers, out Bounds bounds)
        {
            bounds = default;
            if (renderers == null) return false;
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled) continue;
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return any;
        }

        private void Project(Anchor anchor)
        {
            if (anchor.Frame == Time.frameCount) return;
            anchor.Frame = Time.frameCount;
            anchor.Visible = false;
            anchor.HasPlate = false;
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
                if (_camera != null) _cameraShake = CombatCameraShake.Ensure(_camera);
            }
            if (anchor == null || _camera == null) return;
            bool live = anchor.Transform != null && anchor.Transform.gameObject.activeInHierarchy;
            Bounds bounds = default;
            bool hasBounds = live && TryCombineBounds(anchor.Renderers, out bounds);
            if (live)
            {
                anchor.World = hasBounds ? bounds.center : anchor.Transform.position;
                anchor.Ground = hasBounds ? new Vector3(bounds.center.x, bounds.max.y, bounds.center.z) : anchor.World;
                if (hasBounds) anchor.Footprint = Mathf.Max(bounds.extents.x, bounds.extents.z);
            }
            Vector3 screen = _camera.WorldToScreenPoint(anchor.World);
            if (screen.z <= 0f) return;
            Canvas rootCanvas = _canvas.rootCanvas;
            Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, uiCamera, out anchor.Screen);
            anchor.Visible = true;
            anchor.Top = anchor.Screen.y + anchor.Radius * 0.6f;
            anchor.Bottom = anchor.Screen.y - anchor.Radius * 0.6f;
            if (!hasBounds) return;
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                Vector3 cornerScreen = _camera.WorldToScreenPoint(world);
                if (cornerScreen.z <= 0f) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, cornerScreen, uiCamera, out Vector2 local);
                minimum = Vector2.Min(minimum, local);
                maximum = Vector2.Max(maximum, local);
            }
            if (maximum.y > minimum.y)
            {
                anchor.Top = maximum.y;
                anchor.Bottom = minimum.y;
            }
            anchor.Radius = Mathf.Clamp(Mathf.Max(maximum.x - minimum.x, maximum.y - minimum.y) * 0.6f, 44f, 130f);
            RaiseTopAbovePlate(anchor, uiCamera);
        }

        /// <summary>Floating values stack above the name/health plate of the card, never on it.</summary>
        private void RaiseTopAbovePlate(Anchor anchor, Camera uiCamera)
        {
            CombatCardStatusUI status = _controller != null ? _controller.GetStatusView(anchor.Combatant) : null;
            RectTransform plate = status != null ? status.ViewRoot : null;
            if (plate == null || !plate.gameObject.activeInHierarchy) return;
            plate.GetWorldCorners(_corners);
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 4; i++)
            {
                Vector3 cornerScreen = _camera.WorldToScreenPoint(_corners[i]);
                if (cornerScreen.z <= 0f) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, cornerScreen, uiCamera, out Vector2 local);
                if (local.y > anchor.Top) anchor.Top = local.y;
                minimum = Vector2.Min(minimum, local);
                maximum = Vector2.Max(maximum, local);
            }
            if (maximum.x <= minimum.x) return;
            anchor.Plate = Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
            anchor.HasPlate = true;
        }

        /// <summary>
        /// Screen areas a floating number must not cover besides other numbers: the title card, the phase
        /// banner at the top and every status plate on screen. When the space above a plate runs into the
        /// banner (a close camera shot), the number settles beside the plate instead.
        /// </summary>
        private void AddLabelObstacles()
        {
            if (_announcer != null && _announcer.TryGetOccupiedRect(out Rect titleCard)) _labelBounds.Add(titleCard);
            if (_banner == null) _banner = FindAnyObjectByType<CombatPhaseBannerView>();
            RectTransform banner = _banner != null && _banner.background != null ? _banner.background.rectTransform : null;
            if (banner != null && banner.gameObject.activeInHierarchy && TryLocalRect(banner, out Rect bannerRect))
                _labelBounds.Add(bannerRect);
            foreach (KeyValuePair<Transform, Anchor> pair in _anchors)
                if (pair.Value.Visible && pair.Value.HasPlate) _labelBounds.Add(pair.Value.Plate);
            IReadOnlyList<RectTransform> hud = CombatLabelObstacle.Active;
            for (int i = 0; i < hud.Count; i++)
                if (hud[i] != null && TryLocalRect(hud[i], out Rect hudRect)) _labelBounds.Add(hudRect);
        }

        /// <summary>The round banner as one piece to fade. It gets its CanvasGroup the first time.</summary>
        private CanvasGroup BannerGroup()
        {
            if (_banner == null) _banner = FindAnyObjectByType<CombatPhaseBannerView>();
            if (_banner == null) return null;
            return _banner.TryGetComponent(out CanvasGroup group) ? group : _banner.gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>A UI element's rect in the root's local space, whatever canvas it lives in (world-space plates included).</summary>
        private bool TryLocalRect(RectTransform element, out Rect rect)
        {
            rect = default;
            Canvas canvas = element.GetComponentInParent<Canvas>();
            bool world = canvas != null && canvas.renderMode == RenderMode.WorldSpace;
            Camera elementCamera = world ? _camera
                : canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (world && elementCamera == null) return false;
            Canvas rootCanvas = _canvas != null ? _canvas.rootCanvas : null;
            Camera rootCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            element.GetWorldCorners(_corners);
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 4; i++)
            {
                Vector2 screen;
                if (world)
                {
                    Vector3 projected = elementCamera.WorldToScreenPoint(_corners[i]);
                    if (projected.z <= 0f) return false;
                    screen = projected;
                }
                else screen = RectTransformUtility.WorldToScreenPoint(elementCamera, _corners[i]);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, rootCamera, out Vector2 local)) return false;
                minimum = Vector2.Min(minimum, local);
                maximum = Vector2.Max(maximum, local);
            }
            rect = Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
            return rect.width > 1f && rect.height > 1f;
        }

        private void UpdateThreat(float delta)
        {
            _threat = Mathf.MoveTowards(_threat, _threatTarget, delta * 1.6f);
            if (_threat <= 0.001f)
            {
                if (_threatVignette != null)
                {
                    CombatVfxLibrary.Release(_threatVignette);
                    _threatVignette = null;
                }
                return;
            }
            if (_threatVignette == null)
            {
                _threatVignette = CombatVfxLibrary.Acquire(VfxShader.Vignette, _vignetteLayer);
                if (_threatVignette == null) return;
                _threatVignette.Rect.SetAsFirstSibling();
                _threatVignette.Material.SetFloat("_InnerRadius", 0.7f);
                _threatVignette.Material.SetFloat("_OuterRadius", 1.75f);
                _threatVignette.Image.color = new Color(0.32f, 0f, 0.02f, 1f);
            }
            StretchToRoot(_threatVignette.Rect);
            _threatVignette.Material.SetFloat("_Aspect", _root.rect.width / Mathf.Max(1f, _root.rect.height));
            _threatVignette.Material.SetFloat("_Fade", (0.55f + 0.07f * Mathf.Sin(Time.unscaledTime * 2.2f)) * _threat);
        }

        private void StretchToRoot(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = _root.rect.size;
        }


        // -------------------------------------------------------------- view setup
        private void EnsureView()
        {
            if (_root != null) return;
            Canvas parentCanvas = CombatUIFactory.FindOrCreateCanvas();
            var rootObject = new GameObject("CombatFeedbackOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            rootObject.transform.SetParent(parentCanvas.transform, false);
            _root = (RectTransform)rootObject.transform;
            Stretch(_root);
            _canvas = rootObject.GetComponent<Canvas>();
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = 110;
            CanvasGroup group = rootObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            _vignetteLayer = CreateLayer("Vignette");
            _labelLayer = CreateLayer("Labels");

            // Full-screen flash of the blows: one flat image over the table, under the labels.
            var flashObject = new GameObject("Flash", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            flashObject.transform.SetParent(_vignetteLayer, false);
            Stretch((RectTransform)flashObject.transform);
            _flash = flashObject.GetComponent<RawImage>();
            _flash.texture = Texture2D.whiteTexture;
            _flash.raycastTarget = false;
            _flash.enabled = false;

            // Every effect on the board is a prefab of this catalogue (Resources/Vfx/CatalogoVfx).
            _catalog = VfxCatalogo.Cargar();
            if (_catalog == null) Debug.LogWarning("[CombatFeedbackVfx] Falta Resources/Vfx/CatalogoVfx: crea los efectos desde Tools > Descenso al Infierno > VFX.");
            else
            {
                AttackColor = _catalog.colorAtaque;
                HeroColor = _catalog.colorHeroe;
                HealColor = _catalog.colorCuracion;
                ShieldColor = _catalog.colorEscudo;
                UtilityColor = _catalog.colorUtilidad;
                DeathColor = _catalog.colorMuerte;
                BlockColor = _catalog.colorBloqueo;
                NeutralColor = _catalog.colorNeutro;
            }

            _announcer = CombatAnnouncementUI.Create(parentCanvas);
            _camera = Camera.main;
            if (_camera != null) _cameraShake = CombatCameraShake.Ensure(_camera);
        }

        private RectTransform CreateLayer(string name)
        {
            var layer = new GameObject(name, typeof(RectTransform));
            layer.transform.SetParent(_root, false);
            var rect = (RectTransform)layer.transform;
            Stretch(rect);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------- math utils
        private static Color Alpha(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }

        private static float EaseOut(float value) => 1f - (1f - value) * (1f - value) * (1f - value);
        private static float Smooth(float value) => value * value * (3f - 2f * value);

        private static float BackOut(float value)
        {
            const float overshoot = 1.6f;
            float t = value - 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }
    }
}
