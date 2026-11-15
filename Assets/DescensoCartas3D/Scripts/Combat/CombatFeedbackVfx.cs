using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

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
        // Belmont's Curse palette: crimson for the Judge, gold for the sinners, teal soul fire for healing,
        // ice for shields, violet for items and slots; ink and cream are the two tones every flat shape uses.
        private static readonly Color AttackColor = new Color(0.92f, 0.16f, 0.24f);
        private static readonly Color HeroColor = new Color(1f, 0.80f, 0.36f);
        private static readonly Color HealColor = new Color(0.30f, 0.93f, 0.70f);
        private static readonly Color ShieldColor = new Color(0.56f, 0.82f, 1f);
        private static readonly Color UtilityColor = new Color(0.78f, 0.48f, 0.98f);
        private static readonly Color DeathColor = new Color(0.86f, 0.10f, 0.20f);
        private static readonly Color BlockColor = new Color(0.78f, 0.90f, 1f);
        private static readonly Color NeutralColor = new Color(0.955f, 0.905f, 0.81f);
        private static readonly Color InkColor = new Color(0.05f, 0.02f, 0.04f);
        private static readonly Color CreamColor = new Color(1f, 0.97f, 0.85f);

        // ------------------------------------------------------------------ anchors
        private sealed class Anchor
        {
            public CombatantState Combatant;
            public Transform Transform;
            public Renderer[] Renderers;
            public Vector3 World;
            public Vector2 Screen;
            public float Radius = 60f;
            public float Top;
            public bool Visible;
            public int Frame = -1;
        }

        // -------------------------------------------------------------------- beats
        private enum BeatKind { Generic, Damage, Heal, Shield, Round, Turn, Telegraph, Travel, WindUp, Cast, Slot, Item, Move, Chain, Charge, SlotSpawn }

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
            public readonly List<CombatEvent> Events = new List<CombatEvent>();
            public readonly List<Step> Steps = new List<Step>();
            public Action<Beat> Build;
            public bool Started;
            public bool Finished;
            public float StartedAt;
            public int NextStep;
            public string Label;
        }

        // ------------------------------------------------------------------- actors
        private struct Particle
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float Age;
            public float Life;
            public float Size;
            public float Gravity;
            public float Drag;
            public float Spin;
            public float Angle;
            public Color Color;
            public VfxTexture Texture;
            public bool Align;
            public bool Additive;
        }

        private abstract class Actor
        {
            public float Started;
            public float Duration;
            public float BlockUntil;
            public Anchor Anchor;
            public Color Color;
            public readonly List<Particle> Particles = new List<Particle>();

            public float Elapsed(float now) => now - Started;
            public float Progress(float now) => Mathf.Clamp01((now - Started) / Duration);
            public bool IsFinished(float now) => now - Started >= Duration && Particles.Count == 0;
            public bool IsBlocking(float now) => now - Started < BlockUntil;
            public virtual bool NeedsFullRate(float now) => true;
            public abstract void Draw(CombatFeedbackVfx fx, float now, float delta);
            public virtual void Dispose(CombatFeedbackVfx fx) { }

            protected void Emit(Vector2 position, Vector2 velocity, float life, float size, Color color,
                VfxTexture texture, float gravity = 0f, float drag = 0f, bool align = false, bool additive = true, float spin = 0f)
            {
                Particles.Add(new Particle
                {
                    Position = position, Velocity = velocity, Life = life, Size = size, Color = color, Texture = texture,
                    Gravity = gravity, Drag = drag, Align = align, Additive = additive, Spin = spin, Angle = Random.Range(0f, 360f)
                });
            }

            protected void SimulateParticles(CombatFeedbackVfx fx, float delta) => SimulateParticles(fx, delta, fx._buffer);

            protected void SimulateParticles(CombatFeedbackVfx fx, float delta, VfxQuadBuffer buffer)
            {
                for (int i = Particles.Count - 1; i >= 0; i--)
                {
                    Particle particle = Particles[i];
                    particle.Age += delta;
                    if (particle.Age >= particle.Life)
                    {
                        Particles.RemoveAt(i);
                        continue;
                    }
                    particle.Velocity += Vector2.down * (particle.Gravity * delta);
                    particle.Velocity *= Mathf.Max(0f, 1f - particle.Drag * delta);
                    particle.Position += particle.Velocity * delta;
                    particle.Angle += particle.Spin * delta;
                    Particles[i] = particle;
                    float life = 1f - particle.Age / particle.Life;
                    Color color = particle.Color;
                    color.a *= Mathf.Min(1f, life * 2.2f);
                    float rotation = particle.Align
                        ? Mathf.Atan2(particle.Velocity.y, particle.Velocity.x) * Mathf.Rad2Deg
                        : particle.Angle;
                    switch (particle.Texture)
                    {
                        case VfxTexture.Spark:
                        {
                            float length = particle.Size * (1.6f + Mathf.Min(2.5f, particle.Velocity.magnitude / 220f));
                            buffer.Sprite(VfxTexture.Spark, particle.Additive, particle.Position,
                                new Vector2(length, particle.Size * 0.45f) * (0.4f + 0.6f * life), color, rotation);
                            break;
                        }
                        case VfxTexture.Shard:
                        {
                            // Flat splinter stretched along its flight, shrinking as it dies.
                            float length = particle.Size * (1.5f + Mathf.Min(2f, particle.Velocity.magnitude / 260f));
                            buffer.Sprite(VfxTexture.Shard, particle.Additive, particle.Position,
                                new Vector2(length, particle.Size * 0.42f) * (0.35f + 0.65f * life), color, rotation);
                            break;
                        }
                        case VfxTexture.Link:
                            buffer.Sprite(VfxTexture.Link, particle.Additive, particle.Position,
                                new Vector2(particle.Size * 1.7f, particle.Size * 0.95f) * (0.6f + 0.4f * life), color, rotation);
                            break;
                        case VfxTexture.Flame:
                        {
                            // Tongue that stays upright, leans with its drift and burns down to a point.
                            float lean = Mathf.Clamp(-particle.Velocity.x * 0.12f, -25f, 25f);
                            buffer.Sprite(VfxTexture.Flame, particle.Additive, particle.Position,
                                new Vector2(particle.Size * 0.6f, particle.Size * 1.4f) * (0.45f + 0.55f * life), color, lean);
                            break;
                        }
                        case VfxTexture.Puff:
                        {
                            // Dust swells as it drifts and fades evenly.
                            Color puff = particle.Color;
                            puff.a *= life;
                            buffer.Sprite(VfxTexture.Puff, particle.Additive, particle.Position,
                                particle.Size * (0.6f + 0.7f * (1f - life)), puff, rotation);
                            break;
                        }
                        case VfxTexture.Star:
                            buffer.Sprite(VfxTexture.Star, particle.Additive, particle.Position,
                                particle.Size * (0.3f + 0.7f * life), color, rotation);
                            break;
                        default:
                            buffer.Sprite(particle.Texture, particle.Additive, particle.Position,
                                particle.Size * (0.5f + 0.5f * life), color, rotation);
                            break;
                    }
                }
            }
        }

        /// <summary>
        /// Gothic sight over a telegraphed target: a hard outer ring, a dashed inner ring that turns,
        /// two long counter-rotating strokes inked underneath, and four diamond ticks sliding in.
        /// </summary>
        private sealed class ReticleActor : Actor
        {
            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float enter = BackOut(Mathf.Clamp01(elapsed / 0.45f));
                float exit = Mathf.Clamp01((Duration - elapsed) / 0.3f);
                Color color = Alpha(Color, exit);
                Color ink = Alpha(InkColor, 0.9f * exit);
                Vector2 center = Anchor.Screen;
                float radius = Anchor.Radius * (1.5f + 1.6f * (1f - enter));
                float spin = elapsed * 35f;

                buffer.Sprite(VfxTexture.Disc, false, center, radius * 2.8f, Alpha(color, 0.09f + 0.05f * Mathf.Sin(elapsed * 12f)));
                buffer.Sprite(VfxTexture.Ring, false, center, radius * 2.95f, Alpha(ink, 0.8f));
                buffer.Sprite(VfxTexture.Ring, false, center, radius * 2.85f, Alpha(color, 0.95f));
                for (int dash = 0; dash < 12; dash++)
                    buffer.Arc(center, radius * 1.55f, 3.5f, spin + dash * 30f, spin + dash * 30f + 14f, Alpha(color, 0.9f));
                for (int arc = 0; arc < 2; arc++)
                {
                    float start = -spin * 0.7f + arc * 180f;
                    buffer.Arc(center, radius * 2.2f, 7f, start, start + 70f, ink);
                    buffer.Arc(center, radius * 2.2f, 3.5f, start, start + 70f, color);
                }
                float tick = radius * (1.25f + 0.6f * (1f - enter));
                for (int corner = 0; corner < 4; corner++)
                {
                    float angle = corner * 90f + 45f;
                    Vector2 point = center + VfxQuadBuffer.Polar(angle) * tick;
                    buffer.Sprite(VfxTexture.Shard, false, point, new Vector2(radius * 0.55f, radius * 0.22f), ink, angle + 180f);
                    buffer.Sprite(VfxTexture.Shard, false, point, new Vector2(radius * 0.46f, radius * 0.15f), color, angle + 180f);
                }
                float pulse = 1f + 0.08f * Mathf.Sin(elapsed * 9f);
                buffer.Sprite(VfxTexture.Ring, false, center, radius * 0.9f * pulse, Alpha(color, 0.85f));
                buffer.Sprite(VfxTexture.Disc, false, center, radius * 0.26f * pulse, Alpha(color, 0.95f));
            }
        }

        /// <summary>Dashed inked line with flat arrowheads flowing from attacker to victim while the target is telegraphed.</summary>
        private sealed class AimActor : Actor
        {
            public Anchor Target;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible || !Target.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.3f), Mathf.Clamp01((Duration - elapsed) / 0.3f));
                Vector2 start = Anchor.Screen;
                Vector2 end = Target.Screen;
                Vector2 delta2 = end - start;
                float length = delta2.magnitude;
                if (length < 40f) return;
                Vector2 direction = delta2 / length;
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                float margin = Mathf.Min(length * 0.35f, Anchor.Radius * 1.2f);
                float endMargin = Mathf.Min(length * 0.35f, Target.Radius * 1.7f);
                const float dash = 18f, gap = 14f, period = dash + gap;
                float offset = Mathf.Repeat(elapsed * 220f, period);
                for (float d = margin + offset; d < length - endMargin; d += period)
                {
                    Vector2 a = start + direction * d;
                    Vector2 b = start + direction * Mathf.Min(d + dash, length - endMargin);
                    float fade = Mathf.Clamp01((d - margin) / 60f) * Mathf.Clamp01((length - endMargin - d) / 60f) * alpha;
                    buffer.Line(a, b, 7f, Alpha(InkColor, 0.85f * fade));
                    buffer.Line(a, b, 3.5f, Alpha(Color, 0.95f * fade));
                }
                const float arrowSpacing = 72f;
                float arrowOffset = Mathf.Repeat(elapsed * 220f, arrowSpacing);
                for (float d = margin + arrowOffset; d < length - endMargin; d += arrowSpacing)
                {
                    Vector2 tip = start + direction * d;
                    float fade = Mathf.Clamp01((d - margin) / 60f) * Mathf.Clamp01((length - endMargin - d) / 60f) * alpha;
                    buffer.Sprite(VfxTexture.Shard, false, tip, new Vector2(30f, 16f), Alpha(InkColor, 0.9f * fade), angle);
                    buffer.Sprite(VfxTexture.Shard, false, tip, new Vector2(26f, 11f), Alpha(Color, fade), angle);
                }
            }
        }

        /// <summary>Flaming orb along an arc: flat disc with a cream core, a thin halo ring and a tail of flame tongues.</summary>
        private sealed class ProjectileActor : Actor
        {
            public Anchor Target;
            public float Travel;
            public bool Heavy;
            /// <summary>The charged strike: a much larger comet with ink shards and a chain-link trail.</summary>
            public bool Charged;
            private float _spawnAccumulator;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                if (elapsed < Travel && Anchor.Visible && Target.Visible)
                {
                    Vector2 start = Anchor.Screen;
                    Vector2 end = Target.Screen;
                    float t = Mathf.Clamp01(elapsed / Travel);
                    float head = Charged ? Mathf.Pow(t, 1.6f) : Mathf.Pow(t, 1.25f);
                    Vector2 headPosition = Arc(start, end, head);
                    Vector2 ahead = Arc(start, end, Mathf.Min(1f, head + 0.01f));
                    Vector2 travelDirection = (ahead - headPosition).sqrMagnitude > 0.01f ? (ahead - headPosition).normalized : (end - start).normalized;
                    float travelAngle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
                    Vector2 normal = new Vector2(-travelDirection.y, travelDirection.x);
                    float scale = Charged ? 2.4f : Heavy ? 1.5f : 1.15f;
                    Color core = Color.Lerp(Color, CreamColor, 0.8f);

                    float launch = Mathf.Clamp01(1f - elapsed / 0.16f);
                    if (launch > 0f)
                        buffer.Sprite(VfxTexture.Star, false, start, Anchor.Radius * 3.4f * scale * (0.6f + 0.4f * launch), Alpha(CreamColor, launch), elapsed * 90f);

                    int trail = Charged ? 14 : 9;
                    for (int i = 1; i <= trail; i++)
                    {
                        float back = head - i * 0.04f;
                        if (back <= 0f) break;
                        float fraction = 1f - i / (float)(trail + 1);
                        Vector2 point = Arc(start, end, back) + normal * (Mathf.Sin(elapsed * 28f + i * 1.1f) * 8f * (1f - fraction));
                        Vector2 size = new Vector2(34f + 30f * fraction, 70f + 80f * fraction) * scale;
                        buffer.Sprite(VfxTexture.Flame, false, point, size, Alpha(Color, 0.95f * fraction), travelAngle + 90f);
                        if ((i & 1) == 1)
                            buffer.Sprite(VfxTexture.Flame, false, point, size * 0.55f, Alpha(core, 0.9f * fraction), travelAngle + 90f);
                    }
                    if (Charged)
                    {
                        float halo = 1f + 0.12f * Mathf.Sin(elapsed * 40f);
                        buffer.Sprite(VfxTexture.Ring, false, headPosition, 250f * halo, Alpha(Color, 0.85f));
                        buffer.Sprite(VfxTexture.Ring, false, headPosition, 170f / halo, Alpha(CreamColor, 0.6f));
                        for (int i = 0; i < 6; i++)
                        {
                            float back = head - 0.02f - i * 0.035f;
                            if (back <= 0f) break;
                            Vector2 point = Arc(start, end, back) + normal * (Mathf.Sin(elapsed * 30f + i * 1.3f) * 10f);
                            Vector2 size = (i & 1) == 0 ? new Vector2(46f, 26f) : new Vector2(40f, 12f);
                            buffer.Sprite(VfxTexture.Link, true, point, size * 1.15f, Alpha(Color, 0.5f), travelAngle);
                            buffer.Sprite(VfxTexture.Link, false, point, size, new Color(0.09f, 0.045f, 0.05f, 0.96f), travelAngle);
                        }
                        for (int i = 0; i < 5; i++)
                        {
                            float orbit = elapsed * 9f + i * 72f;
                            Vector2 point = headPosition + VfxQuadBuffer.Polar(orbit) * (110f + 20f * Mathf.Sin(elapsed * 13f + i));
                            buffer.Sprite(VfxTexture.Shard, false, point, new Vector2(44f, 16f), Alpha(InkColor, 0.95f), orbit + 90f);
                        }
                    }
                    buffer.Sprite(VfxTexture.Star, false, headPosition, 118f * scale, Alpha(CreamColor, 0.55f), elapsed * 90f);
                    buffer.Sprite(VfxTexture.Ring, false, headPosition, 104f * scale, Alpha(Color, 0.9f));
                    buffer.Sprite(VfxTexture.Disc, false, headPosition, 66f * scale, Color);
                    buffer.Sprite(VfxTexture.Disc, false, headPosition, 36f * scale, core);
                    _spawnAccumulator += delta * (Charged ? 220f : 110f);
                    while (_spawnAccumulator >= 1f)
                    {
                        _spawnAccumulator -= 1f;
                        Vector2 velocity = Random.insideUnitCircle * (Charged ? 320f : 190f) - travelDirection * 120f;
                        bool ink = Charged ? Random.value < 0.4f : Random.value < 0.2f;
                        Emit(headPosition + Random.insideUnitCircle * 10f, velocity, Random.Range(0.25f, 0.55f),
                            Random.Range(14f, 24f) * scale, ink ? InkColor : Color.Lerp(Color, CreamColor, Random.value * 0.6f), VfxTexture.Shard, 460f, 1.2f, true, false);
                    }
                }
                SimulateParticles(fx, delta);
            }

            private static Vector2 Arc(Vector2 start, Vector2 end, float t)
            {
                float height = Mathf.Min(150f, (end - start).magnitude * 0.24f + 30f);
                return Vector2.Lerp(start, end, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * height);
            }
        }

        /// <summary>A chain of iron links shot from the boss along an arc to the sinner it is about to bind.</summary>
        private sealed class ChainFlightActor : Actor
        {
            public Anchor Target;
            public float Travel = 0.7f;
            private float _spawnAccumulator;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                if (Anchor.Visible && Target.Visible)
                {
                    Vector2 start = Anchor.Screen;
                    Vector2 end = Target.Screen;
                    float t = Mathf.Clamp01(elapsed / Travel);
                    float head = Mathf.Pow(t, 0.8f);
                    float fade = Mathf.Clamp01((Duration - elapsed) / 0.25f);
                    float length = Mathf.Max(1f, (end - start).magnitude);
                    float linkStep = 30f / length;
                    int links = Mathf.Max(1, Mathf.CeilToInt(head / linkStep));
                    for (int i = 0; i < links; i++)
                    {
                        float at = head - i * linkStep;
                        if (at <= 0f) break;
                        Vector2 point = Arc(start, end, at);
                        Vector2 ahead = Arc(start, end, Mathf.Min(1f, at + 0.01f));
                        float angle = Mathf.Atan2(ahead.y - point.y, ahead.x - point.x) * Mathf.Rad2Deg;
                        float wobble = Mathf.Sin(elapsed * 26f + i * 0.9f) * 3f;
                        Vector2 normal = VfxQuadBuffer.Polar(angle + 90f);
                        point += normal * wobble;
                        Vector2 size = (i & 1) == 0 ? new Vector2(34f, 19f) : new Vector2(30f, 9f);
                        buffer.Sprite(VfxTexture.Link, true, point, size * 1.2f, Alpha(Color, 0.55f * fade), angle);
                        buffer.Sprite(VfxTexture.Link, false, point, size, new Color(0.09f, 0.045f, 0.05f, 0.96f * fade), angle);
                    }
                    Vector2 headPosition = Arc(start, end, head);
                    buffer.Sprite(VfxTexture.Ring, false, headPosition, 76f, Alpha(Color, 0.85f * fade));
                    buffer.Sprite(VfxTexture.Disc, false, headPosition, 34f, Alpha(Color, fade));
                    buffer.Sprite(VfxTexture.Disc, false, headPosition, 16f, Alpha(CreamColor, fade));
                    if (t < 1f)
                    {
                        _spawnAccumulator += delta * 80f;
                        while (_spawnAccumulator >= 1f)
                        {
                            _spawnAccumulator -= 1f;
                            Emit(headPosition + Random.insideUnitCircle * 6f, Random.insideUnitCircle * 170f, Random.Range(0.2f, 0.45f),
                                Random.Range(10f, 18f), Random.value < 0.4f ? InkColor : Color, VfxTexture.Shard, 420f, 1.4f, true, false);
                        }
                    }
                }
                SimulateParticles(fx, delta);
            }

            private static Vector2 Arc(Vector2 start, Vector2 end, float t)
            {
                float height = Mathf.Min(120f, (end - start).magnitude * 0.2f + 20f);
                return Vector2.Lerp(start, end, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * height);
            }
        }

        /// <summary>
        /// Chains crossing a bound card with a padlock at its centre. Wraps in, then stays for as
        /// many beats as the hero is chained (idle sway and a pulsing glow), tightens while the boss
        /// charges its strike (<see cref="Tension"/>) and finally shatters when the strike lands.
        /// Everything stays inside the card's own screen footprint.
        /// </summary>
        private sealed class ChainLockActor : Actor
        {
            private const float Forever = 1e6f;
            private static readonly Color Iron = new Color(0.09f, 0.045f, 0.05f, 0.97f);
            public float WrapDuration = 0.9f;
            public float Tension;
            public bool Snapped { get; private set; }
            public bool Broken { get; private set; }
            private float _brokenAt;
            private float _seed;
            private bool _seeded;

            // Bound chains keep pulsing at the idle rate; only the wrap/charge/break needs 60 Hz.
            public override bool NeedsFullRate(float now) => Broken || Tension > 0f || Elapsed(now) < WrapDuration + 0.4f;

            public void Bind(float now, bool instant)
            {
                Started = now;
                Duration = Forever;
                if (instant) WrapDuration = 0.01f;
            }

            /// <summary>Shatter the chains and burst the lock; the actor ends by itself afterwards.</summary>
            public void Break(float now, bool violent)
            {
                if (Broken) return;
                Broken = true;
                _brokenAt = now;
                Duration = Elapsed(now) + (violent ? 1.3f : 0.6f);
                BlockUntil = 0f;
                if (!Anchor.Visible) return;
                Vector2 center = Anchor.Screen;
                float radius = Anchor.Radius;
                int links = violent ? 18 : 10;
                for (int i = 0; i < links; i++)
                {
                    Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                    float speed = Random.Range(260f, 640f) * (violent ? 1.25f : 0.8f);
                    Emit(center + direction * (radius * Random.Range(0.2f, 0.8f)), direction * speed, Random.Range(0.6f, 1.1f),
                        Random.Range(18f, 30f), Iron, VfxTexture.Link, 900f, 0.6f, false, false, Random.Range(-720f, 720f));
                }
                int sparks = violent ? 26 : 12;
                for (int i = 0; i < sparks; i++)
                {
                    Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                    Emit(center, direction * Random.Range(240f, 620f), Random.Range(0.35f, 0.8f), Random.Range(12f, 26f),
                        Color.Lerp(Color, CreamColor, Random.value * 0.6f), VfxTexture.Shard, 700f, 1.5f, true, false);
                }
            }

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                // Drawn on the underlay: any panel opened over the card (detail, dice, hand) covers it.
                VfxQuadBuffer buffer = fx._underBuffer;
                float elapsed = Elapsed(now);
                if (!_seeded)
                {
                    _seeded = true;
                    _seed = Random.Range(0f, 100f);
                }
                if (Anchor.Visible)
                {
                    Vector2 center = Anchor.Screen;
                    float radius = Anchor.Radius;
                    float wrap = Mathf.Clamp01(elapsed / WrapDuration);
                    float tension = Mathf.Clamp01(Tension);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * (2.6f + 9f * tension) + _seed);
                    float glow = 0.45f + 0.35f * pulse + 0.5f * tension;
                    if (Broken)
                    {
                        float gone = Mathf.Clamp01((now - _brokenAt) / 0.35f);
                        float burst = 1f - gone;
                        buffer.Sprite(VfxTexture.Star, false, center, radius * 4.2f * (1f + gone), Alpha(CreamColor, 0.9f * burst), gone * 40f);
                        buffer.Sprite(VfxTexture.Lock, false, center, radius * 1.15f * (1f + 1.6f * gone), Alpha(Color, burst));
                        buffer.Sprite(VfxTexture.Ring, false, center, radius * Mathf.Lerp(1.2f, 5f, EaseOut(gone)), Alpha(Color, burst * burst));
                    }
                    else
                    {
                        float ax = radius * 0.8f;
                        float ay = radius * 0.64f;
                        DrawChain(buffer, center + new Vector2(-ax, ay), center + new Vector2(ax, -ay), wrap, elapsed, tension, radius, 0f);
                        DrawChain(buffer, center + new Vector2(ax, ay), center + new Vector2(-ax, -ay), wrap, elapsed, tension, radius, 2.1f);

                        float snapAt = 0.85f;
                        if (wrap >= snapAt)
                        {
                            if (!Snapped) Snapped = true;
                            float snap = BackOut(Mathf.Clamp01((elapsed - WrapDuration * snapAt) / 0.3f));
                            float size = radius * 1.05f * Mathf.Lerp(2.6f, 1f, snap);
                            float jitter = tension * 5f;
                            Vector2 lockCenter = center + new Vector2(Mathf.Sin(elapsed * 47f + _seed) * jitter, Mathf.Cos(elapsed * 39f) * jitter);
                            buffer.Sprite(VfxTexture.Ring, false, lockCenter, size * 2.1f, Alpha(Color, 0.5f * glow * snap));
                            buffer.Sprite(VfxTexture.Lock, false, lockCenter, size * 1.16f, Alpha(Color, 0.9f * glow * snap));
                            buffer.Sprite(VfxTexture.Lock, false, lockCenter, size, Alpha(Iron, snap));
                            buffer.Sprite(VfxTexture.Lock, true, lockCenter, size * 0.8f, Alpha(Color, 0.3f * glow * snap));
                            float flash = Mathf.Clamp01(1f - (elapsed - WrapDuration * snapAt) / 0.35f);
                            if (flash > 0f && WrapDuration > 0.05f)
                            {
                                buffer.Sprite(VfxTexture.Star, false, lockCenter, radius * 3.6f, Alpha(CreamColor, 0.8f * flash), flash * 60f);
                                buffer.Sprite(VfxTexture.Ring, false, lockCenter, radius * Mathf.Lerp(1f, 3.4f, 1f - flash), Alpha(Color, flash));
                            }
                        }
                    }
                }
                SimulateParticles(fx, delta, buffer);
            }

            private void DrawChain(VfxQuadBuffer buffer, Vector2 from, Vector2 to, float wrap, float elapsed, float tension, float radius, float phase)
            {
                Vector2 delta = to - from;
                float length = delta.magnitude;
                if (length < 1f) return;
                Vector2 direction = delta / length;
                Vector2 normal = new Vector2(-direction.y, direction.x);
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                float linkLength = Mathf.Clamp(radius * 0.36f, 16f, 34f);
                float step = linkLength * 0.74f;
                float reach = length * Mathf.Clamp01(wrap / 0.85f);
                int count = Mathf.CeilToInt(length / step) + 1;
                for (int i = 0; i < count; i++)
                {
                    float at = i * step;
                    if (at > reach) break;
                    float sway = Mathf.Sin(elapsed * 3f + i * 0.8f + phase) * (1.5f + 0.5f * tension)
                                 + Mathf.Sin(elapsed * 41f + i * 2.3f) * (7f * tension);
                    Vector2 point = from + direction * Mathf.Min(at, length) + normal * sway;
                    bool flat = (i & 1) == 0;
                    Vector2 size = flat ? new Vector2(linkLength, linkLength * 0.56f) : new Vector2(linkLength * 0.9f, linkLength * 0.26f);
                    buffer.Sprite(VfxTexture.Link, true, point, size * 1.26f, Alpha(Color, 0.4f + 0.5f * tension), angle);
                    buffer.Sprite(VfxTexture.Link, false, point, size, Iron, angle);
                }
            }
        }

        /// <summary>
        /// The boss gathering power before its charged strike: splinters and shrinking rings sucked into
        /// its body, a swelling flat core and cracks of light, all ramping up with the beat. It also pulls
        /// the chains of its victims tight through their <see cref="ChainLockActor.Tension"/>.
        /// </summary>
        private sealed class ChargeActor : Actor
        {
            public readonly List<ChainLockActor> Locks = new List<ChainLockActor>();
            private float _spawnAccumulator;
            private float _ringClock;
            private float _seed;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float t = Progress(now);
                float ramp = t * t;
                if (_seed == 0f) _seed = Random.Range(1f, 100f);
                for (int i = 0; i < Locks.Count; i++) Locks[i].Tension = Mathf.Max(Locks[i].Tension, t);
                if (Anchor.Visible)
                {
                    Vector2 center = Anchor.Screen;
                    float radius = Anchor.Radius;
                    float exit = Mathf.Clamp01((Duration - elapsed) / 0.2f);
                    // Stop spawning once the charge is spent so the last splinters can die out and the actor can end.
                    if (elapsed < Duration)
                    {
                        _spawnAccumulator += delta * Mathf.Lerp(20f, 120f, ramp);
                        while (_spawnAccumulator >= 1f)
                        {
                            _spawnAccumulator -= 1f;
                            float distance = radius * Random.Range(4.5f, 7.5f);
                            Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                            float life = Random.Range(0.4f, 0.65f);
                            bool ink = Random.value < 0.3f;
                            Emit(center + direction * distance, -direction * (distance / life), life, Random.Range(12f, 26f),
                                ink ? InkColor : Color.Lerp(Color, CreamColor, Random.value * 0.5f), VfxTexture.Shard, 0f, 0f, true, false);
                        }
                    }
                    _ringClock += delta * Mathf.Lerp(1.2f, 3.4f, ramp);
                    for (int i = 0; i < 3; i++)
                    {
                        float local = Mathf.Repeat(_ringClock + i / 3f, 1f);
                        float size = radius * Mathf.Lerp(8f, 1.2f, EaseOut(local));
                        buffer.Sprite(VfxTexture.Ring, false, center, size, Alpha(Color, (0.3f + 0.6f * ramp) * local * exit));
                    }
                    float flicker = 0.85f + 0.15f * Mathf.Sin(elapsed * (20f + 40f * ramp) + _seed);
                    buffer.Sprite(VfxTexture.Disc, false, center, radius * (2.0f + 3.2f * ramp) * flicker, Alpha(Color, (0.35f + 0.55f * ramp) * exit));
                    buffer.Sprite(VfxTexture.Disc, false, center, radius * (0.8f + 1.5f * ramp) * flicker, Alpha(CreamColor, (0.3f + 0.6f * ramp) * exit));
                    if (t > 0.3f)
                        buffer.Sprite(VfxTexture.Star, false, center, radius * (3f + 5f * ramp) * flicker, Alpha(CreamColor, (0.2f + 0.6f * ramp) * exit * (0.5f + 0.5f * Mathf.Sin(elapsed * 17f))), elapsed * 70f);
                    if (t > 0.45f)
                    {
                        int cracks = 3 + Mathf.RoundToInt(6f * ramp);
                        for (int i = 0; i < cracks; i++)
                        {
                            float angle = _seed * 13f + i * (360f / cracks) + Mathf.Sin(elapsed * 9f + i) * 20f;
                            Vector2 a = center + VfxQuadBuffer.Polar(angle) * (radius * Random.Range(0.6f, 1.4f));
                            Vector2 b = a + VfxQuadBuffer.Polar(angle + Random.Range(-35f, 35f)) * (radius * Random.Range(0.8f, 2.2f) * ramp);
                            buffer.Line(a, b, Random.Range(7f, 11f), Alpha(InkColor, 0.9f * exit));
                            buffer.Line(a, b, Random.Range(3f, 5f), Alpha(CreamColor, Random.Range(0.5f, 1f) * exit));
                        }
                    }
                }
                SimulateParticles(fx, delta);
            }
        }

        /// <summary>Soul fire travelling from a healer or protector to each ally: small flame tongues along an arc.</summary>
        private sealed class TransferActor : Actor
        {
            public Anchor Target;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible || !Target.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float t = Progress(now);
                float elapsed = Elapsed(now);
                Vector2 start = Anchor.Screen;
                Vector2 end = Target.Screen;
                float height = Mathf.Min(170f, (end - start).magnitude * 0.32f + 36f);
                Color core = Color.Lerp(Color, CreamColor, 0.75f);
                for (int i = 0; i < 9; i++)
                {
                    float local = Mathf.Clamp01(t * 1.35f - i * 0.045f);
                    if (local <= 0f) continue;
                    float eased = local * local * (3f - 2f * local);
                    Vector2 point = Vector2.Lerp(start, end, eased) + Vector2.up * (Mathf.Sin(eased * Mathf.PI) * height)
                                    + VfxQuadBuffer.Polar(i * 51f + t * 400f) * (8f + i * 2.5f);
                    float fade = local >= 1f ? Mathf.Clamp01((1.05f - t) * 8f) : 1f;
                    float lean = Mathf.Sin(elapsed * 9f + i) * 14f;
                    Vector2 size = new Vector2(30f - i * 1.8f, 62f - i * 3.5f);
                    buffer.Sprite(VfxTexture.Flame, false, point, size, Alpha(Color, 0.92f * fade), lean);
                    buffer.Sprite(VfxTexture.Flame, false, point, size * 0.5f, Alpha(core, 0.95f * fade), lean);
                }
            }
        }

        /// <summary>Hit: ink burst shader, white slash, star flash, hard rings, flame and ink splinters, dust puffs.</summary>
        private sealed class ImpactActor : Actor
        {
            public float Magnitude;
            private VfxShaderImage _burst;
            private bool _spawned;
            private float _seed;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float radius = Anchor.Radius;
                Vector2 center = Anchor.Screen;
                if (!_spawned)
                {
                    _spawned = true;
                    _seed = Random.Range(0f, 100f);
                    _burst = CombatVfxLibrary.Acquire(VfxShader.Impact, fx._burstLayer);
                    if (_burst != null)
                    {
                        _burst.Material.SetColor("_Color", Color);
                        _burst.Material.SetColor("_CoreColor", CreamColor);
                        _burst.Material.SetFloat("_Seed", _seed);
                        _burst.Material.SetFloat("_SparkCount", 12f + Mathf.Round(8f * Magnitude));
                        _burst.Material.SetFloat("_Strength", 1f);
                        _burst.Rect.sizeDelta = Vector2.one * (radius * (4.4f + 1.8f * Magnitude));
                    }
                    int splinters = 14 + Mathf.RoundToInt(12f * Magnitude);
                    for (int i = 0; i < splinters; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        float speed = Random.Range(320f, 760f) * (0.85f + 0.6f * Magnitude);
                        bool ink = Random.value < 0.4f;
                        Emit(center + direction * (radius * 0.25f), direction * speed, Random.Range(0.4f, 0.9f),
                            Random.Range(16f, 32f), ink ? InkColor : Color.Lerp(Color, CreamColor, Random.value * 0.5f), VfxTexture.Shard, 820f, 1.6f, true, false);
                    }
                    for (int i = 0; i < 10; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Emit(center + direction * (radius * 0.3f), direction * Random.Range(90f, 240f), Random.Range(0.5f, 1f),
                            Random.Range(8f, 14f), Color, VfxTexture.Disc, 260f, 2f, false, false);
                    }
                    int puffs = 5 + Mathf.RoundToInt(3f * Magnitude);
                    for (int i = 0; i < puffs; i++)
                    {
                        float angle = i * (360f / puffs) + Random.Range(-20f, 20f);
                        Vector2 direction = VfxQuadBuffer.Polar(angle);
                        Emit(center + direction * (radius * 0.6f), direction * Random.Range(70f, 150f) + Vector2.up * 40f, Random.Range(0.7f, 1.1f),
                            radius * Random.Range(0.8f, 1.3f), new Color(0.88f, 0.80f, 0.74f, 0.85f), VfxTexture.Puff, -30f, 2.6f, false, false, Random.Range(-60f, 60f));
                    }
                }

                if (_burst != null)
                {
                    float burstProgress = Mathf.Clamp01(elapsed / 0.9f);
                    _burst.Rect.anchoredPosition = center;
                    _burst.Material.SetFloat("_Progress", burstProgress);
                    _burst.Image.color = new Color(1f, 1f, 1f, Anchor.Visible ? 1f : 0f);
                    if (burstProgress >= 1f)
                    {
                        CombatVfxLibrary.Release(_burst);
                        _burst = null;
                    }
                }

                if (Anchor.Visible)
                {
                    float slash = Mathf.Clamp01(1f - elapsed / 0.3f);
                    if (slash > 0f)
                    {
                        float size = radius * (3.4f + 1.1f * Magnitude) * (0.8f + 0.2f * (1f - slash));
                        buffer.Sprite(VfxTexture.Slash, false, center, size, Alpha(CreamColor, slash), 52f + _seed);
                        buffer.Sprite(VfxTexture.Slash, false, center, size * 0.7f, Alpha(Color, slash), 52f + _seed + 150f);
                    }
                    float star = Mathf.Clamp01(1f - elapsed / 0.22f);
                    if (star > 0f)
                        buffer.Sprite(VfxTexture.Star, false, center, radius * (3.0f + 1.3f * Magnitude) * (0.55f + 0.45f * star), Alpha(CreamColor, star), _seed * 3f);
                    float flash = Mathf.Clamp01(1f - elapsed / 0.09f);
                    if (flash > 0f) buffer.Sprite(VfxTexture.Disc, false, center, radius * 2.2f, Alpha(CreamColor, flash));
                    float ringProgress = Mathf.Clamp01(elapsed / 0.7f);
                    float ring = 1f - ringProgress;
                    buffer.Sprite(VfxTexture.Ring, false, center, radius * Mathf.Lerp(1.3f, 5.6f, EaseOut(ringProgress)), Alpha(Color, ring * ring));
                    float secondProgress = Mathf.Clamp01((elapsed - 0.12f) / 0.65f);
                    if (secondProgress > 0f)
                    {
                        float second = 1f - secondProgress;
                        buffer.Sprite(VfxTexture.Ring, false, center, radius * Mathf.Lerp(1f, 3.8f, EaseOut(secondProgress)), Alpha(InkColor, second * second * 0.8f));
                    }
                }
                SimulateParticles(fx, delta);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_burst != null) CombatVfxLibrary.Release(_burst);
                _burst = null;
            }
        }

        /// <summary>Stained-glass dome; lit up and cracked when it absorbs a hit.</summary>
        private sealed class ShieldActor : Actor
        {
            public bool Hit;
            private VfxShaderImage _dome;
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float elapsed = Elapsed(now);
                float radius = Anchor.Radius;
                Vector2 center = Anchor.Screen;
                if (!_spawned)
                {
                    _spawned = true;
                    _dome = CombatVfxLibrary.Acquire(VfxShader.Shield, fx._underLayer);
                    if (_dome != null)
                    {
                        _dome.Material.SetColor("_Color", Color);
                        _dome.Material.SetColor("_CoreColor", Color.Lerp(Color, CreamColor, 0.7f));
                        _dome.Material.SetFloat("_Scale", 7f);
                        _dome.Rect.sizeDelta = Vector2.one * (radius * 5.2f);
                    }
                    if (Hit)
                    {
                        for (int i = 0; i < 18; i++)
                        {
                            Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                            bool ink = Random.value < 0.35f;
                            Emit(center + direction * (radius * 1.2f), direction * Random.Range(180f, 440f), Random.Range(0.5f, 1f),
                                Random.Range(12f, 24f), ink ? InkColor : Color.Lerp(Color, CreamColor, Random.value * 0.5f), VfxTexture.Shard, 520f, 1.4f, true, false);
                        }
                    }
                }
                float fadeIn = Mathf.Clamp01(elapsed / 0.3f);
                float fadeOut = Mathf.Clamp01((Duration - elapsed) / 0.45f);
                float fade = Mathf.Min(BackOut(fadeIn), fadeOut);
                if (_dome != null)
                {
                    _dome.Rect.anchoredPosition = center;
                    _dome.Rect.localScale = Vector3.one * (0.7f + 0.3f * BackOut(fadeIn));
                    _dome.Material.SetFloat("_Fade", Mathf.Clamp01(fade));
                    _dome.Material.SetFloat("_Angle", elapsed * 0.4f);
                    _dome.Material.SetFloat("_Crack", Hit ? Mathf.Clamp01(1f - elapsed / 0.6f) : 0f);
                    _dome.Image.color = new Color(1f, 1f, 1f, Anchor.Visible ? 1f : 0f);
                }
                if (Anchor.Visible)
                {
                    VfxQuadBuffer buffer = fx._buffer;
                    float ringProgress = Mathf.Clamp01(elapsed / 0.55f);
                    buffer.Sprite(VfxTexture.Ring, false, center, radius * Mathf.Lerp(1f, 5.4f, EaseOut(ringProgress)), Alpha(Color, (1f - ringProgress) * 0.9f));
                    if (Hit)
                    {
                        float star = Mathf.Clamp01(1f - elapsed / 0.22f);
                        if (star > 0f) buffer.Sprite(VfxTexture.Star, false, center, radius * 4.4f * (0.6f + 0.4f * star), Alpha(CreamColor, star), elapsed * 50f);
                    }
                }
                SimulateParticles(fx, delta);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_dome != null) CombatVfxLibrary.Release(_dome);
                _dome = null;
            }
        }

        /// <summary>Teal soul fire: a wave, tongues of flame rising from the card and small sparkles.</summary>
        private sealed class HealActor : Actor
        {
            private VfxShaderImage _wave;
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float elapsed = Elapsed(now);
                float radius = Anchor.Radius;
                Vector2 center = Anchor.Screen;
                Color core = Color.Lerp(Color, CreamColor, 0.75f);
                if (!_spawned)
                {
                    _spawned = true;
                    _wave = CombatVfxLibrary.Acquire(VfxShader.Shockwave, fx._underLayer);
                    if (_wave != null)
                    {
                        _wave.Material.SetColor("_Color", Color);
                        _wave.Material.SetColor("_CoreColor", core);
                        _wave.Material.SetFloat("_WaveCount", 2f);
                        _wave.Material.SetFloat("_WaveDelay", 0.22f);
                        _wave.Rect.sizeDelta = Vector2.one * (radius * 6f);
                    }
                    for (int i = 0; i < 16; i++)
                    {
                        Vector2 position = center + new Vector2(Random.Range(-radius * 1.3f, radius * 1.3f), Random.Range(-radius * 0.9f, radius * 0.2f));
                        bool bright = (i & 2) == 0;
                        Emit(position, new Vector2(Random.Range(-18f, 18f), Random.Range(80f, 170f)), Random.Range(0.9f, 1.6f),
                            Random.Range(18f, 34f) * (bright ? 0.6f : 1f), bright ? core : Color, VfxTexture.Flame, -30f, 0.7f, false, false);
                    }
                    for (int i = 0; i < 8; i++)
                    {
                        Vector2 position = center + Random.insideUnitCircle * radius * 1.4f;
                        Emit(position, new Vector2(Random.Range(-12f, 12f), Random.Range(30f, 70f)), Random.Range(0.6f, 1.2f),
                            Random.Range(14f, 26f), core, VfxTexture.Star, 0f, 0.5f, false, false, Random.Range(-90f, 90f));
                    }
                }
                if (_wave != null)
                {
                    float waveProgress = Mathf.Clamp01(elapsed / 1.2f);
                    _wave.Rect.anchoredPosition = center;
                    _wave.Material.SetFloat("_Progress", waveProgress);
                    _wave.Material.SetFloat("_Fade", Mathf.Clamp01((1.15f - waveProgress) * 5f) * (Anchor.Visible ? 1f : 0f));
                    if (waveProgress >= 1f)
                    {
                        CombatVfxLibrary.Release(_wave);
                        _wave = null;
                    }
                }
                if (Anchor.Visible)
                {
                    VfxQuadBuffer buffer = fx._buffer;
                    float t = Progress(now);
                    float envelope = Mathf.Sin(t * Mathf.PI);
                    buffer.Sprite(VfxTexture.Disc, false, center, radius * 3.6f, Alpha(Color, 0.14f * envelope));
                    buffer.Sprite(VfxTexture.Ring, false, center, radius * (3f + 0.2f * Mathf.Sin(elapsed * 5f)), Alpha(Color, 0.8f * envelope));
                }
                SimulateParticles(fx, delta);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_wave != null) CombatVfxLibrary.Release(_wave);
                _wave = null;
            }
        }

        /// <summary>Crown of flat flames under an acting combatant, with a thin ring and an orbiting marker.</summary>
        private sealed class AuraActor : Actor
        {
            public float Strength = 1f;
            private VfxShaderImage _flames;
            private float _angle;
            private float _seed;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float elapsed = Elapsed(now);
                float radius = Anchor.Radius;
                if (_flames == null)
                {
                    _seed = Random.Range(0f, 10f);
                    _flames = CombatVfxLibrary.Acquire(VfxShader.FlameRing, fx._underLayer);
                    if (_flames != null)
                    {
                        _flames.Material.SetColor("_Color", Color);
                        _flames.Material.SetColor("_CoreColor", Color.Lerp(Color, CreamColor, 0.75f));
                        _flames.Material.SetFloat("_Tongues", 14f);
                        _flames.Material.SetFloat("_InnerRadius", 0.30f);
                        _flames.Material.SetFloat("_Height", 0.16f + 0.08f * Mathf.Clamp01(Strength));
                        _flames.Material.SetFloat("_Seed", _seed);
                    }
                }
                _angle += delta * 0.35f;
                float envelope = Mathf.Min(Mathf.Clamp01(elapsed / 0.3f), Mathf.Clamp01((Duration - elapsed) / 0.45f));
                if (_flames != null)
                {
                    _flames.Rect.anchoredPosition = Anchor.Screen;
                    _flames.Rect.sizeDelta = Vector2.one * (radius * 7.4f * (1f + 0.04f * Mathf.Sin(elapsed * 4f)));
                    _flames.Material.SetFloat("_Angle", _angle);
                    _flames.Material.SetFloat("_Fade", (Anchor.Visible ? 1f : 0f) * Mathf.Clamp01(Strength) * envelope);
                }
                if (Anchor.Visible)
                {
                    VfxQuadBuffer buffer = fx._buffer;
                    Vector2 center = Anchor.Screen;
                    float ring = radius * 3.3f;
                    buffer.Sprite(VfxTexture.Ring, false, center, ring, Alpha(Color, 0.8f * envelope));
                    Vector2 marker = center + VfxQuadBuffer.Polar(-elapsed * 120f + _seed * 36f) * (ring * 0.5f);
                    buffer.Sprite(VfxTexture.Disc, false, marker, radius * 0.3f, Alpha(InkColor, 0.9f * envelope));
                    buffer.Sprite(VfxTexture.Disc, false, marker, radius * 0.22f, Alpha(Color.Lerp(Color, CreamColor, 0.5f), envelope));
                    buffer.Sprite(VfxTexture.Disc, false, center, radius * 3f, Alpha(Color, 0.10f * envelope));
                }
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_flames != null) CombatVfxLibrary.Release(_flames);
                _flames = null;
            }
        }

        /// <summary>Two counter-rotating inked arcs with diamond ends that single out a card (bonus, movement, item).</summary>
        private sealed class FocusActor : Actor
        {
            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float envelope = Mathf.Min(BackOut(Mathf.Clamp01(elapsed / 0.3f)), Mathf.Clamp01((Duration - elapsed) / 0.35f));
                float radius = Anchor.Radius * (1.8f + 0.7f * (1f - envelope));
                Vector2 center = Anchor.Screen;
                for (int arc = 0; arc < 2; arc++)
                {
                    float start = elapsed * 90f * (arc == 0 ? 1f : -1f) + arc * 180f;
                    buffer.Arc(center, radius * 1.15f, 9f, start, start + 110f, Alpha(InkColor, 0.85f * envelope));
                    buffer.Arc(center, radius * 1.15f, 5f, start, start + 110f, Alpha(Color, 0.95f * envelope));
                    for (int end = 0; end < 2; end++)
                    {
                        Vector2 point = center + VfxQuadBuffer.Polar(start + end * 110f) * (radius * 1.15f);
                        buffer.Sprite(VfxTexture.Shard, false, point, new Vector2(radius * 0.32f, radius * 0.16f), Alpha(Color, envelope), start + end * 110f + 90f);
                    }
                }
                buffer.Sprite(VfxTexture.Disc, false, center, radius * 2.4f, Alpha(Color, 0.10f * envelope));
            }
        }

        private sealed class ShockwaveActor : Actor
        {
            public float Waves = 3f;
            public float Size = 8f;
            private VfxShaderImage _wave;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_wave == null)
                {
                    _wave = CombatVfxLibrary.Acquire(VfxShader.Shockwave, fx._underLayer);
                    if (_wave != null)
                    {
                        _wave.Material.SetColor("_Color", Color);
                        _wave.Material.SetColor("_CoreColor", Color.Lerp(Color, CreamColor, 0.7f));
                        _wave.Material.SetFloat("_WaveCount", Waves);
                        _wave.Material.SetFloat("_WaveDelay", 0.16f);
                        _wave.Rect.sizeDelta = Vector2.one * (Anchor.Radius * Size);
                    }
                }
                float t = Progress(now);
                if (_wave != null)
                {
                    _wave.Rect.anchoredPosition = Anchor.Screen;
                    _wave.Material.SetFloat("_Progress", t);
                    _wave.Material.SetFloat("_Fade", Mathf.Clamp01((1.05f - t) * 5f) * (Anchor.Visible ? 1f : 0f));
                }
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_wave != null) CombatVfxLibrary.Release(_wave);
                _wave = null;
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

        /// <summary>Flat full-screen flash frame, like the white frames of a hand-drawn hit.</summary>
        private sealed class ScreenFlashActor : Actor
        {
            public float Peak = 0.3f;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float t = Progress(now);
                float alpha = Peak * (1f - t) * (1f - t);
                Rect rect = fx._root.rect;
                fx._buffer.Sprite(VfxTexture.Solid, false, rect.center, new Vector2(rect.width * 1.1f, rect.height * 1.1f), Alpha(Color, alpha), 0f);
            }
        }

        /// <summary>Ink splash, crimson collapsing ring and a crossed-out mark over a fallen combatant.</summary>
        private sealed class DeathActor : Actor
        {
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float radius = Anchor.Radius;
                Vector2 center = Anchor.Screen;
                if (!_spawned)
                {
                    _spawned = true;
                    for (int i = 0; i < 22; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Color shard = Color.Lerp(InkColor, Color, Random.value * 0.5f);
                        Emit(center + direction * (radius * Random.Range(0.2f, 0.9f)), direction * Random.Range(120f, 340f) + Vector2.up * 110f,
                            Random.Range(0.8f, 1.5f), Random.Range(12f, 26f), shard, VfxTexture.Shard, 620f, 0.6f, true, false);
                    }
                    for (int i = 0; i < 7; i++)
                    {
                        float angle = i * (360f / 7f) + Random.Range(-20f, 20f);
                        Vector2 direction = VfxQuadBuffer.Polar(angle);
                        Emit(center + direction * (radius * 0.5f), direction * Random.Range(60f, 140f) + Vector2.up * 30f, Random.Range(0.9f, 1.5f),
                            radius * Random.Range(0.9f, 1.5f), new Color(0.07f, 0.02f, 0.04f, 0.95f), VfxTexture.Puff, -20f, 2.4f, false, false, Random.Range(-50f, 50f));
                    }
                }
                if (Anchor.Visible)
                {
                    float collapse = Mathf.Clamp01(elapsed / 0.8f);
                    buffer.Sprite(VfxTexture.Ring, false, center, radius * Mathf.Lerp(5.5f, 1.1f, EaseOut(collapse)), Alpha(Color, 0.95f * (1f - collapse * 0.5f)));
                    float star = Mathf.Clamp01(1f - elapsed / 0.35f);
                    if (star > 0f) buffer.Sprite(VfxTexture.Star, false, center, radius * 5f * (0.5f + 0.5f * star), Alpha(Color, star), 20f);
                    float cross = Mathf.Clamp01(elapsed / 0.4f);
                    float size = radius * 1f * BackOut(cross);
                    float fade = Mathf.Clamp01((Duration - elapsed) / 0.5f);
                    buffer.Line(center + new Vector2(-size, -size), center + new Vector2(size, size), 13f, Alpha(InkColor, fade));
                    buffer.Line(center + new Vector2(-size, size), center + new Vector2(size, -size), 13f, Alpha(InkColor, fade));
                    buffer.Line(center + new Vector2(-size, -size), center + new Vector2(size, size), 7f, Alpha(Color, fade));
                    buffer.Line(center + new Vector2(-size, size), center + new Vector2(size, -size), 7f, Alpha(Color, fade));
                }
                SimulateParticles(fx, delta);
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
            public RectTransform Root;
            public RawImage Backing;
            public RawImage Icon;
            public Text Text;
            public Outline Outline;
            public int Lane;
            public float Size;
            public Vector2 Bounds;
            public Vector2 Placement;
            public bool Placed;

            public Vector2 Preferred => new Vector2(Anchor.Screen.x, Anchor.Top + 10f + Bounds.y * 0.5f + Lane * (Bounds.y + 4f));

            public void Measure()
            {
                float iconSize = Icon != null ? Size * 0.95f : 0f;
                float gap = Icon != null ? Size * 0.16f : 0f;
                float textWidth = Text.preferredWidth;
                float height = Mathf.Max(Size * 1.2f, iconSize);
                float total = iconSize + gap + textWidth;
                if (Icon != null)
                {
                    Icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
                    Icon.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + iconSize * 0.5f, 0f);
                }
                Text.rectTransform.sizeDelta = new Vector2(textWidth + 8f, height);
                Text.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + iconSize + gap + textWidth * 0.5f, 0f);
                Backing.rectTransform.sizeDelta = new Vector2(total + Size * 1.5f, height + Size * 0.6f);
                Bounds = new Vector2(total + 18f, height + 6f);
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
                float scale = Mathf.Lerp(2.4f, 1f, pop);
                float exit = Mathf.Clamp01((t - 0.82f) / 0.18f);
                float rise = 4f * Smooth(Mathf.Clamp01(t / 0.82f)) + 36f * EaseOut(exit);
                float alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.06f), 1f - Smooth(exit));
                Vector2 preferred = Preferred;
                Vector2 target = Placed ? Placement : preferred;
                Root.anchoredPosition = target + new Vector2(0f, rise);
                Root.localScale = Vector3.one * scale;
                Root.localRotation = Quaternion.Euler(0f, 0f, -3f * (1f - pop));
                Color color = Color;
                color.a = alpha;
                Text.color = color;
                if (Icon != null)
                {
                    Color iconColor = Color.Lerp(Color, Color.white, 0.15f);
                    iconColor.a = alpha;
                    Icon.color = iconColor;
                }
                Backing.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.72f * alpha);
                if (Outline != null)
                {
                    Color shadow = Outline.effectColor;
                    shadow.a = 0.96f * alpha;
                    Outline.effectColor = shadow;
                }
                if (Placed && (Placement - preferred).sqrMagnitude > 36f)
                {
                    Vector2 from = new Vector2(Anchor.Screen.x, Anchor.Top);
                    fx._buffer.Line(from, new Vector2(Placement.x, Placement.y - Bounds.y * 0.5f + rise), 2f, Alpha(Color, 0.5f * alpha));
                }
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (Root != null) UnityEngine.Object.Destroy(Root.gameObject);
                Root = null;
                Text = null;
                Icon = null;
                Backing = null;
            }
        }

        // ----------------------------------------------------------------- fields
        private readonly Dictionary<Transform, Anchor> _anchors = new Dictionary<Transform, Anchor>();
        private readonly List<Actor> _actors = new List<Actor>();
        private readonly List<LabelActor> _labels = new List<LabelActor>();
        private readonly List<Rect> _labelBounds = new List<Rect>();
        private readonly Queue<Beat> _queue = new Queue<Beat>();
        private readonly List<CombatCardStatusUI> _heldStatus = new List<CombatCardStatusUI>();
        private readonly VfxQuadBuffer _buffer = new VfxQuadBuffer();
        private readonly VfxQuadBuffer _underBuffer = new VfxQuadBuffer();
        private readonly List<CombatVfxGraphic> _graphics = new List<CombatVfxGraphic>();
        private readonly Vector3[] _corners = new Vector3[4];
        private CombatController _controller;
        private RectTransform _root;
        private RectTransform _underRoot;
        private Canvas _canvas;
        private RectTransform _vignetteLayer;
        private RectTransform _underLayer;
        private RectTransform _strokeLayer;
        private RectTransform _burstLayer;
        private RectTransform _labelLayer;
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
        private readonly Dictionary<CombatantState, ChainLockActor> _locks = new Dictionary<CombatantState, ChainLockActor>();
        private int _generation;

        public bool IsBusy => isActiveAndEnabled && (_current != null || _queue.Count > 0 || HasBlockingActor()
                                                      || (_announcer != null && _announcer.IsAnnouncing));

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
            var beat = new Beat { Kind = BeatKind.Chain, Source = source, Duration = CombatPacing.Readable(CombatPacing.Telegraph), Label = "chain" };
            beat.Build = b =>
            {
                Anchor origin = Capture(source);
                int count = targets?.Count ?? 0;
                string suffix = actionBudget > 1 && actionNumber > 0 ? $" · ACCIÓN {actionNumber}/{actionBudget}" : string.Empty;
                Title(b, 0f, Name(source) + " ENCADENA " + Dative(targets) + suffix, AttackColor, VfxIcon.Chain);
                const float flight = 0.7f;
                const float launchAt = 0.15f;
                float wrapAt = launchAt + flight;
                float snapAt = wrapAt + 0.9f * 0.85f;
                At(b, 0f, () =>
                {
                    Add(new VignetteActor { Color = new Color(0.4f, 0f, 0.02f, 1f), Peak = 0.55f, Duration = b.Duration });
                    if (origin == null) return;
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = b.Duration, Strength = 1.2f });
                    Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.1f, Waves = 2f, Size = 9f });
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
                    Add(new ScreenFlashActor { Color = AttackColor, Peak = 0.18f, Duration = 0.3f });
                    for (int i = 0; i < count; i++)
                    {
                        Anchor target = Capture(targets[i]);
                        if (target == null) continue;
                        Add(new ShockwaveActor { Anchor = target, Color = AttackColor, Duration = 0.8f, Waves = 1f, Size = 5f });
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
            var beat = new Beat { Kind = BeatKind.Charge, Source = source, Duration = CombatPacing.Readable(CombatPacing.Telegraph), Label = "charge" };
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
                    Add(new VignetteActor { Color = new Color(0.5f, 0.02f, 0.02f, 1f), Peak = 0.8f, Duration = b.Duration + 0.5f });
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
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = b.Duration, Strength = 1.6f });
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
                    Add(new ScreenFlashActor { Color = Color.white, Peak = 0.5f, Duration = 0.45f });
                    _cameraShake?.Shake(0.9f, 0.7f);
                    _cameraShake?.Punch(-7f, 0.5f);
                    if (origin == null) return;
                    Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.4f, Waves = 3f, Size = 14f });
                    Visual(source)?.Hop(0.5f, 0.45f);
                    Visual(source)?.Flash(Color.white, 0.5f, 1f);
                });
            };
            Enqueue(beat);
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
        }

        /// <summary>Finish the projectile flight before the controller commits damage. No text: the impact beat carries it.</summary>
        public IEnumerator Travel(CombatantState source, IReadOnlyList<HeroCombatantState> targets, bool charged = false)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            float travel = charged ? CombatPacing.Travel * 1.4f : CombatPacing.Travel;
            var beat = new Beat { Kind = BeatKind.Travel, Source = source, Duration = travel, Label = "travel" };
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
                        Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 0.9f, Waves = 2f, Size = 10f });
                        Add(new ScreenFlashActor { Color = color, Peak = 0.2f, Duration = 0.3f });
                    }
                    for (int i = 0; i < (targets?.Count ?? 0); i++)
                    {
                        Anchor target = Capture(targets[i]);
                        if (target == null) continue;
                        if (i == 0) Visual(source)?.Lunge(target.World - origin.World, charged ? 1f : 0.7f, travel + 0.2f);
                        Add(new ProjectileActor
                        {
                            Anchor = origin, Target = target, Color = color, Travel = travel,
                            Duration = travel + 0.6f, BlockUntil = travel, Heavy = source is BossCombatantState, Charged = charged
                        });
                    }
                });
            };
            Enqueue(beat);
            _lastTravelSource = source;
            _lastTravelCharged = charged;
            _lastTravelAt = float.MaxValue;
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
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
            var beat = new Beat { Kind = BeatKind.WindUp, Source = actor, Duration = CombatPacing.WindUp, Label = "windup" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    Anchor origin = Capture(actor);
                    if (origin == null) return;
                    Add(new AuraActor { Anchor = origin, Color = HeroColor, Duration = CombatPacing.WindUp + 0.4f, Strength = 1.1f });
                    Add(new ShockwaveActor { Anchor = origin, Color = HeroColor, Duration = 0.9f, Waves = 1f, Size = 6f });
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
            var beat = new Beat { Kind = BeatKind.SlotSpawn, Duration = CombatPacing.SlotSpawn, Label = "slot-spawn" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    slot.SetSpecialEffectColor(effect.Color);
                    Anchor anchor = Capture(slotTransform);
                    if (anchor == null) return;
                    Add(new ShockwaveActor { Anchor = anchor, Color = color, Duration = 1.1f, Waves = 2f, Size = 5f });
                    Add(new AuraActor { Anchor = anchor, Color = color, Duration = CombatPacing.FloatingValue * 0.6f, Strength = 0.55f });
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
                case CombatEventType.Chain: EnqueueChain(combatEvent); break;
                case CombatEventType.Item: EnqueueItem(combatEvent); break;
                case CombatEventType.Victory:
                case CombatEventType.Defeat: EnqueueOutcome(combatEvent); break;
            }
        }

        public void ShowMessage(string message, Color color, float duration = 0f)
        {
            if (!isActiveAndEnabled || string.IsNullOrWhiteSpace(message)) return;
            EnsureView();
            _announcer.Show(Headline(message), color, VfxIcon.None, duration > 0f ? duration : CombatPacing.Caption, AnnouncementStyle.Event);
        }

        /// <summary>Persistent red vignette while the boss is acting.</summary>
        public void SetThreat(bool active)
        {
            _threatTarget = active ? 1f : 0f;
            if (active) PerformanceFrameBudget.RequestFullRate(1f);
        }

        /// <summary>Cancel presentation without undoing any resolved game events.</summary>
        public void Clear()
        {
            _generation++;
            for (int i = 0; i < _actors.Count; i++) _actors[i].Dispose(this);
            _actors.Clear();
            _labels.Clear();
            _locks.Clear();
            _queue.Clear();
            _current = null;
            _lastQueued = null;
            _hitStop = 0f;
            _lastTravelSource = null;
            _buffer.Clear();
            _underBuffer.Clear();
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
            MarkGraphicsDirty();
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            Clear();
            if (_announcer != null) Destroy(_announcer.gameObject);
            CombatVfxLibrary.ReleaseAll();
            if (_root != null) Destroy(_root.gameObject);
            if (_underRoot != null) Destroy(_underRoot.gameObject);
        }

        // --------------------------------------------------------------- playback
        private void LateUpdate()
        {
            if (_root == null) return;
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_hitStop > 0f)
            {
                _hitStop -= delta;
                delta = 0f;
            }
            _clock += delta;
            bool active = _current != null || _queue.Count > 0 || _actors.Count > 0 || _threat > 0.001f || _threatTarget > 0f;
            if (!active) return;
            bool needsFullRate = _current != null || _queue.Count > 0 || _threat > 0.001f || _threatTarget > 0f;
            for (int i = 0; i < _actors.Count && !needsFullRate; i++)
                needsFullRate = _actors[i].NeedsFullRate(_clock);
            if (needsFullRate) PerformanceFrameBudget.RequestFullRate();
            RefreshAnchors();
            AdvanceBeats();
            _buffer.Clear();
            _underBuffer.Clear();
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
            MarkGraphicsDirty();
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
            At(beat, at, () => _announcer.Show(text, color, icon, Mathf.Max(0.8f, beat.Duration - at), style));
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
                HoldStatus(combatEvent.Target);
                return;
            }
            beat = new Beat { Kind = BeatKind.Damage, Source = combatEvent.Source, Target = combatEvent.Target, Label = "damage" };
            beat.Events.Add(combatEvent);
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
                            Anchor = origin, Target = target, Color = sourceColor, Travel = CombatPacing.Travel,
                            Duration = CombatPacing.Travel + 0.6f, BlockUntil = CombatPacing.Travel, Heavy = !heroSource
                        });
                    }
                });
            }

            Title(beat, impactAt, charged ? ChargedDamageTitle(beat) : DamageTitle(beat), DamageTitleColor(beat), charged ? VfxIcon.Chain : DamageIcon(beat),
                charged ? AnnouncementStyle.Major : AnnouncementStyle.Event);
            At(beat, impactAt, () =>
            {
                int totalDamage = 0;
                float strongest = 0f;
                bool heroesHurt = false;
                for (int i = 0; i < beat.Events.Count; i++)
                {
                    CombatEvent hit = beat.Events[i];
                    PresentHit(hit, out float magnitude, charged);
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
                    Add(new ScreenFlashActor { Color = Color.white, Peak = 0.55f, Duration = 0.35f });
                    Add(new VignetteActor { Color = new Color(0.5f, 0f, 0.02f, 1f), Peak = 0.85f, Duration = 1.6f });
                    Anchor origin = Capture(beat.Source);
                    if (origin != null) Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.2f, Waves = 2f, Size = 10f });
                }
                else if (totalDamage > 0)
                {
                    _hitStop = CombatPacing.HitStop * (0.8f + 0.7f * strongest);
                    _cameraShake?.Shake(0.4f + 0.75f * strongest, 0.5f + 0.3f * strongest);
                    _cameraShake?.Punch(1.5f + 2.5f * strongest, 0.35f);
                    Add(new ScreenFlashActor { Color = heroesHurt ? AttackColor : HeroColor, Peak = 0.12f + 0.22f * strongest, Duration = 0.3f });
                    if (heroesHurt) Add(new VignetteActor { Color = new Color(0.45f, 0f, 0.02f, 1f), Peak = 0.35f + 0.3f * strongest, Duration = 0.9f });
                }
                else
                {
                    _cameraShake?.Shake(0.18f, 0.35f);
                    Add(new ScreenFlashActor { Color = BlockColor, Peak = 0.1f, Duration = 0.25f });
                }
            });
            if (charged)
            {
                At(beat, impactAt + 0.25f, () => Add(new ScreenFlashActor { Color = AttackColor, Peak = 0.35f, Duration = 0.4f }));
                At(beat, impactAt + 0.3f, () =>
                {
                    for (int i = 0; i < beat.Events.Count; i++)
                    {
                        Anchor target = Capture(beat.Events[i].Target);
                        if (target != null) Add(new ShockwaveActor { Anchor = target, Color = AttackColor, Duration = 1.1f, Waves = 3f, Size = 12f });
                    }
                });
            }
        }

        private void PresentHit(CombatEvent hit, out float magnitude, bool charged = false)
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
                Add(new ImpactActor { Anchor = target, Color = AttackColor, Duration = 1.3f, BlockUntil = 0.5f, Magnitude = magnitude });
                if (charged) Add(new ImpactActor { Anchor = target, Color = Color.Lerp(AttackColor, Color.white, 0.4f), Duration = 1.4f, BlockUntil = 0.6f, Magnitude = 1f, Started = _clock + 0.14f });
                visual?.Flash(Color.Lerp(Color.white, AttackColor, 0.35f), 0.5f, 1f);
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
            beat = new Beat { Kind = kind, Source = combatEvent.Source, Target = combatEvent.Target, Label = kind.ToString() };
            beat.Events.Add(combatEvent);
            HoldStatus(combatEvent.Target);
            bool transfer = combatEvent.Source != null && combatEvent.Source != combatEvent.Target;
            float applyAt = transfer ? 0.6f : 0.15f;
            beat.Duration = applyAt + CombatPacing.Readable(CombatPacing.ImpactHold);
            beat.Build = b => BuildValue(b, kind == BeatKind.Heal, transfer, applyAt);
            Enqueue(beat);
        }

        private void BuildValue(Beat beat, bool heal, bool transfer, float applyAt)
        {
            Color color = heal ? HealColor : ShieldColor;
            CombatantState source = beat.Source;
            Anchor origin = Capture(source);
            if (transfer && origin != null)
            {
                At(beat, 0f, () =>
                {
                    Visual(source)?.Flash(Color.Lerp(color, Color.white, 0.4f), 0.4f, 0.8f);
                    Visual(source)?.Hop(0.22f, 0.4f);
                    Add(new AuraActor { Anchor = origin, Color = color, Duration = applyAt + 0.5f, Strength = 0.8f });
                    for (int i = 0; i < beat.Events.Count; i++)
                    {
                        Anchor target = Capture(beat.Events[i].Target);
                        if (target != null && target != origin)
                            Add(new TransferActor { Anchor = origin, Target = target, Color = color, Duration = applyAt + 0.15f, BlockUntil = applyAt });
                    }
                });
            }
            Title(beat, applyAt, ValueTitle(beat, heal), color, heal ? VfxIcon.Cross : VfxIcon.Shield);
            At(beat, applyAt, () =>
            {
                for (int i = 0; i < beat.Events.Count; i++) ApplyValue(beat.Events[i], heal, color);
                _cameraShake?.Shake(0.14f, 0.3f);
                Add(new ScreenFlashActor { Color = color, Peak = 0.07f, Duration = 0.3f });
            });
        }

        /// <summary>The number, the wave or the dome on one card after a heal or a shield.</summary>
        private void ApplyValue(CombatEvent change, bool heal, Color color)
        {
            ReleaseStatus(change.Target);
            Anchor target = Capture(change.Target);
            if (target == null) return;
            CombatantVisualFx visual = Visual(change.Target);
            visual?.Flash(Color.Lerp(color, Color.white, 0.35f), 0.55f, 0.9f);
            visual?.Hop(0.2f, 0.5f);
            if (heal)
            {
                Add(new HealActor { Anchor = target, Color = color, Duration = 1.9f, BlockUntil = 0.5f });
                AddLabel(target, change.Amount > 0 ? "+" + change.Amount : "MÁXIMO", color, VfxIcon.Cross, CombatPacing.FloatingValue, change.Amount > 0 ? 46 : 32);
            }
            else
            {
                Add(new ShieldActor { Anchor = target, Color = color, Duration = 1.8f, BlockUntil = 0.5f });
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
                    Add(new VignetteActor { Color = new Color(0.45f, 0f, 0.02f, 1f), Peak = 0.85f, Duration = b.Duration });
                    Add(new ScreenFlashActor { Color = DeathColor, Peak = 0.25f, Duration = 0.4f });
                    BreakLock(combatEvent.Target, false);
                    Anchor target = Capture(combatEvent.Target);
                    if (target == null) return;
                    Add(new DeathActor { Anchor = target, Color = DeathColor, Duration = 2.2f, BlockUntil = 1.4f });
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

        private void EnqueueAbility(CombatEvent combatEvent)
        {
            CombatantState source = combatEvent.Source;
            bool bonus = combatEvent.Target != null && combatEvent.Amount > 0;
            var beat = new Beat { Kind = BeatKind.Cast, Source = source, Target = combatEvent.Target, Duration = CombatPacing.Readable(CombatPacing.Cast), Label = "ability" };
            beat.Build = b =>
            {
                if (bonus)
                {
                    BuildBonus(b, combatEvent.Target, combatEvent.Amount, "A SU PRÓXIMO ATAQUE", HeroColor, VfxIcon.Sword);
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
                    Add(new AuraActor { Anchor = origin, Color = color, Duration = b.Duration, BlockUntil = b.Duration * 0.5f, Strength = 1.3f });
                    Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 1.3f, Waves = 2f, Size = 9f });
                    CombatantVisualFx visual = Visual(source);
                    visual?.Flash(Color.Lerp(color, Color.white, 0.5f), 0.7f, 1f);
                    visual?.Hop(0.4f, 0.6f);
                    _cameraShake?.Punch(-1.8f, 0.5f);
                    Add(new ScreenFlashActor { Color = color, Peak = 0.1f, Duration = 0.35f });
                });
            };
            Enqueue(beat);
        }

        /// <summary>"+N" with its icon on the card, and a one-line title saying what the bonus applies to.</summary>
        private void BuildBonus(Beat beat, CombatantState target, int amount, string appliesTo, Color color, VfxIcon icon)
        {
            Title(beat, 0f, $"{Name(target)} · +{amount} {appliesTo}", color, icon);
            At(beat, 0f, () =>
            {
                Anchor anchor = Capture(target);
                if (anchor == null) return;
                Add(new FocusActor { Anchor = anchor, Color = color, Duration = beat.Duration });
                Add(new ShockwaveActor { Anchor = anchor, Color = color, Duration = 1f, Waves = 1f, Size = 6f });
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
                    Add(new VignetteActor { Color = new Color(0.5f, 0.02f, 0.02f, 1f), Peak = 0.8f, Duration = b.Duration });
                    Add(new ScreenFlashActor { Color = AttackColor, Peak = 0.3f, Duration = 0.45f });
                    Anchor origin = Capture(combatEvent.Source);
                    if (origin == null) return;
                    Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.6f, Waves = 3f, Size = 11f });
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = b.Duration, Strength = 1.4f });
                    if (boss != null)
                    {
                        AddLabel(origin, boss.AttackDice.Notation, AttackColor, VfxIcon.Dice, CombatPacing.FloatingValue, 46);
                        AddLabel(origin, "×" + boss.ChainTargets, AttackColor, VfxIcon.Chain, CombatPacing.FloatingValue, 46);
                        if (boss.AttackBonus > 0) AddLabel(origin, "+" + boss.AttackBonus, AttackColor, VfxIcon.Sword, CombatPacing.FloatingValue, 46);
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
                Add(new AuraActor { Anchor = origin, Color = color, Duration = beat.Duration, Strength = boss ? 1.1f : 1f });
                Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 1.2f, Waves = 2f, Size = 8f });
                CombatantVisualFx visual = Visual(actor);
                visual?.Flash(Color.Lerp(color, Color.white, 0.5f), 0.7f, 0.8f);
                visual?.Hop(boss ? 0.26f : 0.36f, 0.55f);
                Add(new ScreenFlashActor { Color = color, Peak = boss ? 0.16f : 0.08f, Duration = 0.4f });
                if (boss)
                {
                    Add(new VignetteActor { Color = new Color(0.4f, 0f, 0.02f, 1f), Peak = 0.6f, Duration = beat.Duration });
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
            var beat = new Beat { Kind = BeatKind.Move, Source = mover, Target = mover, Duration = 0.6f, Label = "move" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    Anchor target = Capture(mover);
                    if (target != null) Add(new FocusActor { Anchor = target, Color = HeroColor, Duration = 1.2f });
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
            const float applyAt = 1.3f;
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
                Add(new ShockwaveActor { Anchor = target, Color = UtilityColor, Duration = 1.4f, Waves = 3f, Size = 10f });
                Add(new AuraActor { Anchor = target, Color = color, Duration = beat.Duration, Strength = 1f });
                Add(new FocusActor { Anchor = target, Color = UtilityColor, Duration = applyAt + 0.3f });
                CombatantVisualFx visual = Visual(hero);
                visual?.Flash(Color.Lerp(UtilityColor, Color.white, 0.4f), 0.6f, 0.9f);
                visual?.Hop(0.3f, 0.5f);
                _cameraShake?.Punch(-1.5f, 0.45f);
                Add(new ScreenFlashActor { Color = UtilityColor, Peak = 0.1f, Duration = 0.35f });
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
                        AddLabel(target, "+" + effect.Amount, UtilityColor, VfxIcon.Dice, CombatPacing.FloatingValue, 44);
                        Add(new ShockwaveActor { Anchor = target, Color = UtilityColor, Duration = 1f, Waves = 1f, Size = 6f });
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
                Duration = onDice ? Mathf.Max(1.6f, CombatPacing.Cast * 0.5f) : CombatPacing.Readable(CombatPacing.Cast), Label = "item"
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
                        Add(new ShockwaveActor { Anchor = target, Color = UtilityColor, Duration = 1.1f, Waves = 1f, Size = 7f });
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
                    Add(new VignetteActor { Color = victory ? new Color(0.35f, 0.2f, 0f, 1f) : new Color(0.3f, 0f, 0.02f, 1f), Peak = 0.85f, Duration = b.Duration });
                    Add(new ScreenFlashActor { Color = color, Peak = 0.45f, Duration = 0.6f });
                    _cameraShake?.Shake(victory ? 0.5f : 0.75f, 1f);
                    _cameraShake?.Punch(victory ? -4f : 3f, 1.3f);
                    Anchor origin = Capture(combatEvent.Target ?? combatEvent.Source);
                    if (origin != null) Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 1.8f, Waves = 3f, Size = 12f });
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

        private void AddLabel(Anchor anchor, string text, Color color, VfxIcon icon, float duration, int size)
        {
            if (anchor == null || string.IsNullOrWhiteSpace(text)) return;
            int lane = 0;
            for (int i = 0; i < _labels.Count; i++)
                if (_labels[i].Anchor == anchor && _labels[i].Elapsed(_clock) < _labels[i].Duration * 0.7f) lane++;

            var rootObject = new GameObject("CombatValue", typeof(RectTransform));
            rootObject.transform.SetParent(_labelLayer, false);
            var root = (RectTransform)rootObject.transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);

            var backingObject = new GameObject("Backing", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            backingObject.transform.SetParent(root, false);
            RawImage backing = backingObject.GetComponent<RawImage>();
            // A flat ink blot (hard ellipse) behind the number, like a brush mark.
            backing.texture = CombatVfxLibrary.Disc;
            backing.material = CombatVfxLibrary.MaterialFor(VfxTexture.Disc, false);
            backing.raycastTarget = false;
            backing.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.72f);
            backing.rectTransform.anchorMin = backing.rectTransform.anchorMax = backing.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            RawImage iconImage = null;
            if (icon != VfxIcon.None)
            {
                var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                iconObject.transform.SetParent(root, false);
                iconImage = iconObject.GetComponent<RawImage>();
                iconImage.texture = CombatVfxIcons.Get(icon);
                iconImage.raycastTarget = false;
                iconImage.color = color;
                iconImage.rectTransform.anchorMin = iconImage.rectTransform.anchorMax = iconImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                Shadow shadow = iconObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.9f);
                shadow.effectDistance = new Vector2(2f, -2f);
            }

            Text label = CombatUIFactory.CreateText("Text", root, text);
            CombatUITheme.StyleText(label, TextRole.Number, color);
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = false;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Outline outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.96f);
            float outlineDistance = Mathf.Clamp(size * 0.07f, 2f, 4f);
            outline.effectDistance = new Vector2(outlineDistance, -outlineDistance);

            var actor = new LabelActor
            {
                Anchor = anchor, Root = root, Backing = backing, Icon = iconImage, Text = label, Outline = outline,
                Color = color, Duration = duration, Lane = lane, Size = size, BlockUntil = Mathf.Min(duration, 0.7f)
            };
            actor.Measure();
            Add(actor);
            _labels.Add(actor);
        }

        private void ArrangeLabels()
        {
            _labelBounds.Clear();
            if (_announcer != null && _announcer.TryGetOccupiedRect(out Rect titleCard)) _labelBounds.Add(titleCard);
            for (int i = 0; i < _labels.Count; i++)
            {
                LabelActor label = _labels[i];
                if (label.Root == null || !label.Anchor.Visible) continue;
                Vector2 size = label.Bounds;
                Vector2 preferred = label.Placed ? label.Placement : label.Preferred;
                Rect placement = new Rect(preferred - size * 0.5f, size);
                float bestDistance = float.PositiveInfinity;
                for (int row = 0; row < 6; row++)
                for (int column = -3; column <= 3; column++)
                {
                    Vector2 center = preferred + new Vector2(column * (size.x + 10f), row * (size.y + 6f));
                    center.x = Mathf.Clamp(center.x, _root.rect.xMin + size.x * 0.5f + 12f, _root.rect.xMax - size.x * 0.5f - 12f);
                    center.y = Mathf.Clamp(center.y, _root.rect.yMin + size.y * 0.5f + 12f, _root.rect.yMax - size.y * 0.5f - 12f);
                    float distance = (center - preferred).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    Rect candidate = new Rect(center - size * 0.5f, size);
                    bool overlaps = false;
                    for (int occupied = 0; occupied < _labelBounds.Count; occupied++)
                        if (candidate.Overlaps(_labelBounds[occupied])) { overlaps = true; break; }
                    if (overlaps) continue;
                    placement = candidate;
                    bestDistance = distance;
                }
                _labelBounds.Add(placement);
                if (!label.Placed)
                {
                    label.Placed = true;
                    label.Placement = placement.center;
                }
                label.Root.SetAsLastSibling();
            }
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
                anchor = new Anchor { Transform = target, Renderers = renderers, World = renderers.Length > 0 ? initial.center : target.position };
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
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
                if (_camera != null) _cameraShake = CombatCameraShake.Ensure(_camera);
            }
            if (anchor == null || _camera == null) return;
            bool live = anchor.Transform != null && anchor.Transform.gameObject.activeInHierarchy;
            Bounds bounds = default;
            bool hasBounds = live && TryCombineBounds(anchor.Renderers, out bounds);
            if (live) anchor.World = hasBounds ? bounds.center : anchor.Transform.position;
            Vector3 screen = _camera.WorldToScreenPoint(anchor.World);
            if (screen.z <= 0f) return;
            Canvas rootCanvas = _canvas.rootCanvas;
            Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, uiCamera, out anchor.Screen);
            anchor.Visible = true;
            anchor.Top = anchor.Screen.y + anchor.Radius * 0.6f;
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
            if (maximum.y > minimum.y) anchor.Top = maximum.y;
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
            for (int i = 0; i < 4; i++)
            {
                Vector3 cornerScreen = _camera.WorldToScreenPoint(_corners[i]);
                if (cornerScreen.z <= 0f) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, cornerScreen, uiCamera, out Vector2 local);
                if (local.y > anchor.Top) anchor.Top = local.y;
            }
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

        private void MarkGraphicsDirty()
        {
            for (int i = 0; i < _graphics.Count; i++)
                if (_graphics[i] != null) _graphics[i].RefreshGeometry();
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
            _underLayer = CreateLayer("Auras");
            _strokeLayer = CreateLayer("Strokes");
            _burstLayer = CreateLayer("Bursts");
            _labelLayer = CreateLayer("Labels");

            // Flat, inked shapes first (dust under everything), glows after, chain links on top.
            CreateGraphic(VfxTexture.Puff, false);
            CreateGraphic(VfxTexture.Solid, false);
            CreateGraphic(VfxTexture.Shard, false);
            CreateGraphic(VfxTexture.Flame, false);
            CreateGraphic(VfxTexture.Disc, false);
            CreateGraphic(VfxTexture.Ring, false);
            CreateGraphic(VfxTexture.Slash, false);
            CreateGraphic(VfxTexture.Star, false);
            CreateGraphic(VfxTexture.Dot, false);
            CreateGraphic(VfxTexture.Dot, true);
            CreateGraphic(VfxTexture.Ring, true);
            CreateGraphic(VfxTexture.Spark, true);
            CreateGraphic(VfxTexture.Shard, true);
            CreateGraphic(VfxTexture.Flame, true);
            CreateGraphic(VfxTexture.Disc, true);
            CreateGraphic(VfxTexture.Star, true);
            // Chain links of the flying chain and the charged comet, above everything like the rest.
            CreateGraphic(VfxTexture.Link, true);
            CreateGraphic(VfxTexture.Link, false);

            // Underlay: the bound-card chains and padlock live here, below every uGUI panel: the
            // card detail sits at 20 and the item hand at 15, so a panel opened over the card hides them.
            var underObject = new GameObject("CombatFeedbackUnderlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            underObject.transform.SetParent(parentCanvas.transform, false);
            underObject.transform.SetAsFirstSibling();
            _underRoot = (RectTransform)underObject.transform;
            Stretch(_underRoot);
            Canvas underCanvas = underObject.GetComponent<Canvas>();
            underCanvas.overrideSorting = true;
            underCanvas.sortingOrder = 10;
            CanvasGroup underGroup = underObject.GetComponent<CanvasGroup>();
            underGroup.interactable = false;
            underGroup.blocksRaycasts = false;
            CreateGraphic(VfxTexture.Dot, true, _underRoot, _underBuffer);
            CreateGraphic(VfxTexture.Ring, false, _underRoot, _underBuffer);
            CreateGraphic(VfxTexture.Ring, true, _underRoot, _underBuffer);
            CreateGraphic(VfxTexture.Star, false, _underRoot, _underBuffer);
            CreateGraphic(VfxTexture.Shard, false, _underRoot, _underBuffer);
            CreateGraphic(VfxTexture.Spark, true, _underRoot, _underBuffer);
            // The glow goes under the dark iron so every link keeps a lit rim; the lock on top.
            CreateGraphic(VfxTexture.Link, true, _underRoot, _underBuffer);
            CreateGraphic(VfxTexture.Link, false, _underRoot, _underBuffer);
            CreateGraphic(VfxTexture.Lock, true, _underRoot, _underBuffer);
            CreateGraphic(VfxTexture.Lock, false, _underRoot, _underBuffer);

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

        private void CreateGraphic(VfxTexture texture, bool additive) => CreateGraphic(texture, additive, _strokeLayer, _buffer);

        private void CreateGraphic(VfxTexture texture, bool additive, RectTransform parent, VfxQuadBuffer buffer)
        {
            var obj = new GameObject($"Layer_{texture}_{(additive ? "Add" : "Blend")}", typeof(RectTransform), typeof(CanvasRenderer), typeof(CombatVfxGraphic));
            obj.transform.SetParent(parent, false);
            Stretch((RectTransform)obj.transform);
            CombatVfxGraphic graphic = obj.GetComponent<CombatVfxGraphic>();
            graphic.Buffer = buffer;
            graphic.ConfigureLayer(texture, additive);
            _graphics.Add(graphic);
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
