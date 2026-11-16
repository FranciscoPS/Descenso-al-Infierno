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
            /// <summary>Anchor radius capped for the big boss slab: strokes keep the size of a card hit, not of the slab.</summary>
            protected float Reach(float cap = 90f) => Mathf.Min(Anchor.Radius, cap);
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

            /// <summary>Erosion alpha for a field stamp: whole while <c>life * reserve</c> is above one, then eaten away.</summary>
            private static Color Erode(Particle particle, float life, float reserve)
            {
                Color color = particle.Color;
                color.a *= Mathf.Min(1f, life * reserve);
                return color;
            }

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
                        // Field stamps: the alpha is erosion, not a fade. Each shape stays whole for most of its
                        // life and is then eaten from the outside in, the way the reference kills fire and smoke.
                        case VfxTexture.Blob:
                            buffer.Sprite(VfxTexture.Blob, particle.Additive, particle.Position, particle.Size * (0.55f + 0.45f * life), Erode(particle, life, 1.3f), rotation);
                            break;
                        case VfxTexture.Tongue:
                        {
                            float lean = Mathf.Clamp(-particle.Velocity.x * 0.12f, -25f, 25f);
                            buffer.Sprite(VfxTexture.Tongue, particle.Additive, particle.Position,
                                new Vector2(particle.Size * 0.55f, particle.Size * 1.35f) * (0.55f + 0.45f * life), Erode(particle, life, 1.4f), lean);
                            break;
                        }
                        case VfxTexture.Cloud:
                            // Smoke swells as it drifts, then erodes over its last half.
                            buffer.Sprite(VfxTexture.Cloud, particle.Additive, particle.Position, particle.Size * (0.7f + 0.6f * (1f - life)), Erode(particle, life, 1.8f), particle.Angle);
                            break;
                        case VfxTexture.Spike:
                            buffer.Sprite(VfxTexture.Spike, particle.Additive, particle.Position, particle.Size * (0.4f + 0.6f * life), Erode(particle, life, 1.2f), particle.Angle);
                            break;
                        case VfxTexture.Chunk:
                            buffer.Sprite(VfxTexture.Chunk, particle.Additive, particle.Position, particle.Size, Erode(particle, life, 2.5f), particle.Angle);
                            break;
                        case VfxTexture.Drop:
                            buffer.Sprite(VfxTexture.Drop, particle.Additive, particle.Position, new Vector2(particle.Size * 0.5f, particle.Size), Erode(particle, life, 1.6f), rotation - 90f);
                            break;
                        case VfxTexture.Streak:
                        {
                            float length = particle.Size * (2f + Mathf.Min(3f, particle.Velocity.magnitude / 200f));
                            buffer.Sprite(VfxTexture.Streak, particle.Additive, particle.Position, new Vector2(length, particle.Size * 0.3f) * (0.5f + 0.5f * life), Erode(particle, life, 1.3f), rotation);
                            break;
                        }
                        case VfxTexture.Splat:
                            buffer.Sprite(VfxTexture.Splat, particle.Additive, particle.Position, particle.Size * (0.8f + 0.2f * life), Erode(particle, life, 2.5f), particle.Angle);
                            break;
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

        // ------------------------------------------------------------------ flavours
        /// <summary>
        /// What an attack is made of, taken from who attacks: arcane fire for the sorcerer (DPS), iron for the
        /// tank, golden light for the healer and support, blood for the Judge. Shapes and colours follow it, so a
        /// fireball burns, iron clangs and sparks, light flares, and the Judge's verdict splatters.
        /// </summary>
        private enum VfxFlavor { Fire, Iron, Light, Blood }

        /// <summary>
        /// Saturated tones of one flavour. <see cref="Body"/> goes to the cel material, which derives the near-white
        /// core and the dark saturated edge by itself; the rest name the explicit tones the layers around it use.
        /// </summary>
        private struct FlavorPalette
        {
            public Color Body;
            public Color Core;
            public Color Dark;
            public Color Smoke;
            public Color Spark;
        }

        private static FlavorPalette PaletteOf(VfxFlavor flavor)
        {
            switch (flavor)
            {
                case VfxFlavor.Iron:
                    return new FlavorPalette { Body = new Color(0.82f, 0.87f, 0.96f), Core = Color.white, Dark = new Color(0.22f, 0.24f, 0.32f), Smoke = new Color(0.92f, 0.90f, 0.86f), Spark = new Color(1f, 0.93f, 0.62f) };
                case VfxFlavor.Light:
                    return new FlavorPalette { Body = new Color(1f, 0.80f, 0.30f), Core = new Color(1f, 0.98f, 0.88f), Dark = new Color(0.62f, 0.36f, 0.06f), Smoke = new Color(1f, 0.92f, 0.70f), Spark = new Color(1f, 0.96f, 0.78f) };
                case VfxFlavor.Blood:
                    return new FlavorPalette { Body = new Color(0.88f, 0.08f, 0.16f), Core = new Color(1f, 0.52f, 0.50f), Dark = new Color(0.30f, 0.02f, 0.06f), Smoke = new Color(0.46f, 0.08f, 0.16f), Spark = new Color(1f, 0.40f, 0.42f) };
                default:
                    return new FlavorPalette { Body = new Color(0.72f, 0.40f, 1f), Core = new Color(1f, 0.90f, 1f), Dark = new Color(0.32f, 0.08f, 0.52f), Smoke = new Color(0.52f, 0.30f, 0.74f), Spark = new Color(1f, 0.84f, 1f) };
            }
        }

        private static VfxFlavor FlavorOf(CombatantState state)
        {
            if (state == null || state is BossCombatantState) return VfxFlavor.Blood;
            string role = (state as HeroCombatantState)?.Definition?.Role?.ToLowerInvariant() ?? string.Empty;
            if (role.Contains("tanque") || role.Contains("tank") || role.Contains("defens")) return VfxFlavor.Iron;
            if (role.Contains("cura") || role.Contains("sopor") || role.Contains("heal") || role.Contains("sanad")) return VfxFlavor.Light;
            return VfxFlavor.Fire;
        }

        private static readonly Color BloodColor = new Color(0.84f, 0.06f, 0.13f);
        private static readonly Color BloodLight = new Color(0.98f, 0.22f, 0.26f);
        private static readonly Color IchorColor = new Color(0.20f, 0.02f, 0.08f);
        private static readonly Color IchorLight = new Color(0.40f, 0.05f, 0.14f);
        private static readonly Color SmokeWhite = new Color(0.97f, 0.95f, 0.90f);

        /// <summary>Flipbook time: twelve drawings per second, like the hand-animated bursts of the reference.</summary>
        private static float Frame(float seconds, float fps = 12f) => Mathf.Floor(Mathf.Max(0f, seconds) * fps) / fps;

        /// <summary>
        /// The first frames of every blow, as the reference draws them: a white flash blob for two frames, an uneven
        /// spike star that pops past its size and erodes (cream over a flavour-coloured twin), a thin ring opening,
        /// and a handful of straight line sparks. Stepped at twelve frames per second so it reads as drawings.
        /// </summary>
        private static void DrawBurst(VfxQuadBuffer buffer, Vector2 center, float radius, float elapsed, Color spikeBody, Color ringColor, float seed, float power)
        {
            float t = Frame(elapsed);
            if (elapsed < 0.05f)
                buffer.Sprite(VfxTexture.Blob, false, center, radius * (1.3f + 0.6f * power) * (elapsed < 0.025f ? 1f : 0.75f), CreamColor, seed * 10f);
            float spikeLife = 1f - Mathf.Clamp01((t - 0.03f) / 0.4f);
            if (spikeLife > 0f && elapsed >= 0.02f)
            {
                float pop = BackOut(Mathf.Clamp01((t - 0.02f) / 0.15f));
                float size = radius * (2.2f + 1.0f * power) * Mathf.Lerp(0.4f, 1f, pop);
                // Coloured star behind, cream star on top: one cream burst with a thin saturated edge, as the reference draws it.
                buffer.Sprite(VfxTexture.Spike, false, center, size * 1.14f, Alpha(spikeBody, Mathf.Clamp01(spikeLife * 1.3f)), seed * 37f);
                buffer.Sprite(VfxTexture.Spike, false, center, size, Alpha(CreamColor, spikeLife), seed * 37f);
            }
            float ringProgress = Mathf.Clamp01(elapsed / 0.45f);
            if (ringProgress < 1f)
                buffer.Circle(center, radius * Mathf.Lerp(0.5f, 2.4f + 0.6f * power, EaseOut(ringProgress)), 2.5f, Alpha(ringColor, (1f - ringProgress) * (1f - ringProgress)));
            float sparks = 1f - Mathf.Clamp01(elapsed / 0.28f);
            if (sparks > 0f)
            {
                float reach = EaseOut(1f - sparks);
                for (int i = 0; i < 7; i++)
                {
                    float angle = seed * 90f + i * 51.4f + Mathf.Sin(seed + i * 2.3f) * 16f;
                    Vector2 direction = VfxQuadBuffer.Polar(angle);
                    float from = radius * (0.6f + 2.2f * reach) * (0.7f + 0.3f * Mathf.Abs(Mathf.Sin(i * 1.7f + seed)));
                    float length = radius * (0.35f + 0.5f * Mathf.Abs(Mathf.Cos(i * 2.1f))) * sparks;
                    buffer.Line(center + direction * from, center + direction * (from + length), 2f, Alpha(CreamColor, sparks));
                }
            }
        }

        // --------------------------------------------------------------------- actors
        /// <summary>Thin crimson sight over a telegraphed target: one hard circle, a slow dashed circle, four ticks that slide in, a dot.</summary>
        private sealed class ReticleActor : Actor
        {
            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float enter = EaseOut(Mathf.Clamp01(elapsed / 0.4f));
                float exit = Mathf.Clamp01((Duration - elapsed) / 0.3f);
                Color color = Alpha(Color, exit);
                Vector2 center = Anchor.Screen;
                float radius = Anchor.Radius * (1.05f + 0.6f * (1f - enter));
                buffer.Circle(center, radius * 1.25f, 2.5f, Alpha(color, 0.9f));
                buffer.Dashes(center, radius, 2f, 16f, 29f, elapsed * 28f, Alpha(color, 0.75f));
                float tick = radius * (1.35f + 0.4f * (1f - enter));
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 direction = VfxQuadBuffer.Polar(corner * 90f);
                    buffer.Line(center + direction * tick, center + direction * (tick + radius * 0.3f), 2.5f, color);
                }
                buffer.Sprite(VfxTexture.Disc, false, center, 7f, Alpha(color, 0.95f));
            }
        }

        /// <summary>Thin dashed line with small arrowheads flowing from attacker to victim while the target is telegraphed.</summary>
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
                float endMargin = Mathf.Min(length * 0.35f, Target.Radius * 1.75f);
                const float dash = 12f, gap = 10f, period = dash + gap;
                float offset = Mathf.Repeat(elapsed * 160f, period);
                for (float d = margin + offset; d < length - endMargin; d += period)
                {
                    Vector2 a = start + direction * d;
                    Vector2 b = start + direction * Mathf.Min(d + dash, length - endMargin);
                    float fade = Mathf.Clamp01((d - margin) / 60f) * Mathf.Clamp01((length - endMargin - d) / 60f) * alpha;
                    buffer.Line(a, b, 2f, Alpha(Color, 0.9f * fade));
                }
                const float arrowSpacing = 66f;
                float arrowOffset = Mathf.Repeat(elapsed * 160f, arrowSpacing);
                for (float d = margin + arrowOffset; d < length - endMargin; d += arrowSpacing)
                {
                    Vector2 tip = start + direction * d;
                    float fade = Mathf.Clamp01((d - margin) / 60f) * Mathf.Clamp01((length - endMargin - d) / 60f) * alpha;
                    buffer.Sprite(VfxTexture.Shard, false, tip, new Vector2(16f, 8f), Alpha(Color, fade), angle);
                }
            }
        }

        /// <summary>
        /// The attack in flight, shaped by its flavour and drawn in layers the way the reference paints a bolt:
        /// a smear and a spike flash at the launch, a head blob with a near-white heart, a trail of older and
        /// more eroded shapes (flame tongues, a speed line, drops), a soft additive glow and fast small sparks.
        /// </summary>
        private sealed class ProjectileActor : Actor
        {
            public Anchor Target;
            public float Travel;
            public bool Heavy;
            /// <summary>The charged strike: a larger blood comet with a halo and a chain-link trail.</summary>
            public bool Charged;
            public VfxFlavor Flavor;
            private float _spawnAccumulator;
            private float _seed = -1f;
            private readonly Vector2[] _trail = new Vector2[8];
            private int _trailCount;
            private float _trailTimer;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_seed < 0f) _seed = Random.Range(0f, 10f);
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                if (elapsed < Travel && Anchor.Visible && Target.Visible)
                {
                    FlavorPalette palette = PaletteOf(Flavor);
                    Vector2 start = Anchor.Screen;
                    Vector2 end = Target.Screen;
                    float t = Mathf.Clamp01(elapsed / Travel);
                    float head = Charged ? Mathf.Pow(t, 1.6f) : Mathf.Pow(t, 1.25f);
                    Vector2 headPosition = Arc(start, end, head);
                    Vector2 ahead = Arc(start, end, Mathf.Min(1f, head + 0.01f));
                    Vector2 travelDirection = (ahead - headPosition).sqrMagnitude > 0.01f ? (ahead - headPosition).normalized : (end - start).normalized;
                    float travelAngle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
                    Vector2 normal = new Vector2(-travelDirection.y, travelDirection.x);
                    float scale = Charged ? 1.8f : Heavy ? 1.15f : 1f;

                    // Launch: a smear stretched along the first steps of the arc and a spike flash at the hand (two frames each).
                    float launch = Mathf.Clamp01(1f - elapsed / 0.16f);
                    if (launch > 0f)
                    {
                        Vector2 smearDirection = (Arc(start, end, 0.08f) - start).normalized;
                        float smearAngle = Mathf.Atan2(smearDirection.y, smearDirection.x) * Mathf.Rad2Deg;
                        buffer.Sprite(VfxTexture.Blob, false, start + smearDirection * (46f * (1f - launch) * scale),
                            new Vector2(24f + 86f * scale * launch, 22f * scale), Alpha(palette.Body, launch), smearAngle);
                        buffer.Sprite(VfxTexture.Spike, false, start, Reach() * 1.5f * scale * (0.6f + 0.4f * launch), Alpha(CreamColor, launch), _seed * 40f);
                    }

                    // Trail sampled at 24 steps per second: the older the sample, the smaller and more eroded its shape.
                    _trailTimer += delta;
                    if (_trailTimer >= 1f / 24f || _trailCount == 0)
                    {
                        _trailTimer = 0f;
                        for (int i = _trail.Length - 1; i > 0; i--) _trail[i] = _trail[i - 1];
                        _trail[0] = headPosition;
                        _trailCount = Mathf.Min(_trail.Length, _trailCount + 1);
                    }

                    switch (Flavor)
                    {
                        case VfxFlavor.Fire:
                            for (int i = 1; i < _trailCount; i++)
                            {
                                float fraction = 1f - i / 8f;
                                Vector2 point = _trail[i] + normal * (Mathf.Sin(elapsed * 22f + i * 1.4f) * 5f * (1f - fraction));
                                Vector2 size = new Vector2(15f + 15f * fraction, 32f + 34f * fraction) * scale;
                                buffer.Sprite(VfxTexture.Tongue, false, point, size, Alpha(palette.Body, fraction), travelAngle + 90f);
                            }
                            buffer.Sprite(VfxTexture.Dot, true, headPosition, 110f * scale, Alpha(palette.Body, 0.32f));
                            buffer.Sprite(VfxTexture.Blob, false, headPosition, 36f * scale, palette.Body, 0f);
                            break;
                        case VfxFlavor.Iron:
                            buffer.Sprite(VfxTexture.Streak, false, headPosition - travelDirection * (50f * scale), new Vector2(124f * scale, 11f), Alpha(palette.Body, 0.95f), travelAngle);
                            buffer.Sprite(VfxTexture.Streak, false, headPosition - travelDirection * (32f * scale) + normal * 9f, new Vector2(72f * scale, 6f), Alpha(CreamColor, 0.85f), travelAngle);
                            buffer.Sprite(VfxTexture.Chunk, false, headPosition, 32f * scale, palette.Body, elapsed * 900f + _seed * 36f);
                            break;
                        case VfxFlavor.Light:
                            buffer.Sprite(VfxTexture.Streak, false, headPosition - travelDirection * (58f * scale), new Vector2(136f * scale, 15f), Alpha(palette.Body, 0.95f), travelAngle);
                            buffer.Sprite(VfxTexture.Dot, true, headPosition, 130f * scale, Alpha(palette.Body, 0.4f));
                            buffer.Sprite(VfxTexture.Spike, false, headPosition, 62f * scale, palette.Body, elapsed * 90f);
                            break;
                        default:
                            for (int i = 1; i < _trailCount; i++)
                            {
                                float fraction = 1f - i / 8f;
                                // Drops sag behind the comet, the way blood falls off a blade.
                                Vector2 point = _trail[i] + Vector2.down * (i * 4f) + normal * (Mathf.Sin(i * 2.1f) * 3f);
                                buffer.Sprite(VfxTexture.Drop, false, point, new Vector2(9f + 8f * fraction, 18f + 16f * fraction) * scale,
                                    Alpha((i & 1) == 1 ? palette.Dark : palette.Body, fraction), travelAngle - 90f);
                            }
                            buffer.Sprite(VfxTexture.Dot, true, headPosition, 100f * scale, Alpha(palette.Body, 0.3f));
                            buffer.Sprite(VfxTexture.Blob, false, headPosition, 34f * scale, palette.Body, 0f);
                            if (Charged)
                            {
                                buffer.Circle(headPosition, 42f * scale * (1f + 0.08f * Mathf.Sin(elapsed * 30f)), 2.5f, Alpha(palette.Body, 0.9f));
                                for (int i = 0; i < 5; i++)
                                {
                                    float back = head - 0.02f - i * 0.03f;
                                    if (back <= 0f) break;
                                    Vector2 point = Arc(start, end, back) + normal * (Mathf.Sin(elapsed * 30f + i * 1.3f) * 7f);
                                    Vector2 size = (i & 1) == 0 ? new Vector2(34f, 20f) : new Vector2(30f, 9f);
                                    buffer.Sprite(VfxTexture.Link, false, point, size, new Color(0.09f, 0.045f, 0.05f, 0.95f), travelAngle);
                                }
                            }
                            break;
                    }

                    _spawnAccumulator += delta * (Charged ? 100f : 52f);
                    while (_spawnAccumulator >= 1f)
                    {
                        _spawnAccumulator -= 1f;
                        Vector2 scatter = Random.insideUnitCircle;
                        switch (Flavor)
                        {
                            case VfxFlavor.Iron:
                                Emit(headPosition, scatter * 240f - travelDirection * 130f, Random.Range(0.15f, 0.32f), Random.Range(7f, 12f) * scale, palette.Spark, VfxTexture.Spark, 500f, 1f, true);
                                break;
                            case VfxFlavor.Light:
                                Emit(headPosition + scatter * 8f, scatter * 60f + Vector2.up * 40f, Random.Range(0.3f, 0.6f), Random.Range(6f, 10f) * scale, palette.Spark, VfxTexture.Blob, -60f, 1f, false, false);
                                break;
                            case VfxFlavor.Blood:
                                Emit(headPosition + scatter * 6f, scatter * 90f - travelDirection * 60f, Random.Range(0.3f, 0.6f), Random.Range(8f, 13f) * scale, Random.value < 0.5f ? palette.Dark : palette.Body, VfxTexture.Drop, 700f, 0.4f, true, false);
                                break;
                            default:
                                Emit(headPosition + scatter * 8f, scatter * 110f - travelDirection * 90f, Random.Range(0.25f, 0.5f), Random.Range(7f, 13f) * scale, Random.value < 0.4f ? palette.Spark : palette.Body, VfxTexture.Blob, 220f, 1.2f, false, false);
                                break;
                        }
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
                    float linkStep = 26f / length;
                    int links = Mathf.Max(1, Mathf.CeilToInt(head / linkStep));
                    for (int i = 0; i < links; i++)
                    {
                        float at = head - i * linkStep;
                        if (at <= 0f) break;
                        Vector2 point = Arc(start, end, at);
                        Vector2 ahead = Arc(start, end, Mathf.Min(1f, at + 0.01f));
                        float angle = Mathf.Atan2(ahead.y - point.y, ahead.x - point.x) * Mathf.Rad2Deg;
                        float wobble = Mathf.Sin(elapsed * 26f + i * 0.9f) * 2.5f;
                        Vector2 normal = VfxQuadBuffer.Polar(angle + 90f);
                        point += normal * wobble;
                        Vector2 size = (i & 1) == 0 ? new Vector2(28f, 16f) : new Vector2(25f, 8f);
                        buffer.Sprite(VfxTexture.Link, true, point, size * 1.15f, Alpha(Color, 0.35f * fade), angle);
                        buffer.Sprite(VfxTexture.Link, false, point, size, new Color(0.09f, 0.045f, 0.05f, 0.96f * fade), angle);
                    }
                    Vector2 headPosition = Arc(start, end, head);
                    buffer.Circle(headPosition, 22f, 2f, Alpha(Color, 0.8f * fade));
                    buffer.Sprite(VfxTexture.Blob, false, headPosition, 16f, Alpha(CreamColor, fade));
                    if (t < 1f)
                    {
                        _spawnAccumulator += delta * 50f;
                        while (_spawnAccumulator >= 1f)
                        {
                            _spawnAccumulator -= 1f;
                            Emit(headPosition + Random.insideUnitCircle * 5f, Random.insideUnitCircle * 150f, Random.Range(0.15f, 0.35f),
                                Random.Range(6f, 10f), Color.Lerp(Color, CreamColor, 0.5f), VfxTexture.Spark, 420f, 1.4f, true);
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
        /// many beats as the hero is chained (idle sway and a faint pulse), tightens while the boss
        /// charges its strike (<see cref="Tension"/>) and finally shatters when the strike lands.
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

            public override bool NeedsFullRate(float now) => Broken || Tension > 0f || Elapsed(now) < WrapDuration + 0.4f;

            public void Bind(float now, bool instant)
            {
                Started = now;
                Duration = Forever;
                if (instant) WrapDuration = 0.01f;
            }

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
                int links = violent ? 14 : 8;
                for (int i = 0; i < links; i++)
                {
                    Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                    float speed = Random.Range(240f, 560f) * (violent ? 1.2f : 0.8f);
                    Emit(center + direction * (radius * Random.Range(0.2f, 0.8f)), direction * speed, Random.Range(0.6f, 1.1f),
                        Random.Range(14f, 24f), Iron, VfxTexture.Link, 900f, 0.6f, false, false, Random.Range(-720f, 720f));
                }
                int sparks = violent ? 18 : 8;
                for (int i = 0; i < sparks; i++)
                {
                    Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                    Emit(center, direction * Random.Range(220f, 560f), Random.Range(0.3f, 0.7f), Random.Range(8f, 16f),
                        Color.Lerp(Color, CreamColor, Random.value * 0.6f), VfxTexture.Spark, 700f, 1.5f, true);
                }
            }

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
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
                    float glow = 0.3f + 0.25f * pulse + 0.5f * tension;
                    if (Broken)
                    {
                        float gone = Mathf.Clamp01((now - _brokenAt) / 0.35f);
                        float burst = 1f - gone;
                        buffer.Sprite(VfxTexture.Star, false, center, radius * 2.6f * (1f + gone), Alpha(CreamColor, 0.9f * burst), gone * 40f);
                        buffer.Sprite(VfxTexture.Lock, false, center, radius * 1.1f * (1f + 1.4f * gone), Alpha(Color, burst));
                        buffer.Circle(center, radius * Mathf.Lerp(0.6f, 2.6f, EaseOut(gone)), 2.5f, Alpha(Color, burst * burst));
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
                            float size = radius * 0.95f * Mathf.Lerp(2.4f, 1f, snap);
                            float jitter = tension * 5f;
                            Vector2 lockCenter = center + new Vector2(Mathf.Sin(elapsed * 47f + _seed) * jitter, Mathf.Cos(elapsed * 39f) * jitter);
                            buffer.Sprite(VfxTexture.Lock, false, lockCenter, size * 1.14f, Alpha(Color, 0.8f * glow * snap));
                            buffer.Sprite(VfxTexture.Lock, false, lockCenter, size, Alpha(Iron, snap));
                            float flash = Mathf.Clamp01(1f - (elapsed - WrapDuration * snapAt) / 0.35f);
                            if (flash > 0f && WrapDuration > 0.05f)
                            {
                                buffer.Sprite(VfxTexture.Star, false, lockCenter, radius * 2.4f, Alpha(CreamColor, 0.8f * flash), flash * 60f);
                                buffer.Circle(lockCenter, radius * Mathf.Lerp(0.5f, 1.9f, 1f - flash), 2.5f, Alpha(Color, flash));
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
                float linkLength = Mathf.Clamp(radius * 0.32f, 14f, 30f);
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
                    buffer.Sprite(VfxTexture.Link, true, point, size * 1.2f, Alpha(Color, 0.25f + 0.5f * tension), angle);
                    buffer.Sprite(VfxTexture.Link, false, point, size, Iron, angle);
                }
            }
        }

        /// <summary>
        /// The boss gathering power before its charged strike: blood motes drawn into its body, hard rings
        /// collapsing, a swelling three-tone core and cracks of light, all ramping up with the beat. It also pulls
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
                    float radius = Reach(80f);
                    float exit = Mathf.Clamp01((Duration - elapsed) / 0.2f);
                    if (elapsed < Duration)
                    {
                        _spawnAccumulator += delta * Mathf.Lerp(12f, 60f, ramp);
                        while (_spawnAccumulator >= 1f)
                        {
                            _spawnAccumulator -= 1f;
                            float distance = radius * Random.Range(3.5f, 6f);
                            Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                            float life = Random.Range(0.35f, 0.6f);
                            Emit(center + direction * distance, -direction * (distance / life), life, Random.Range(9f, 16f),
                                Random.value < 0.3f ? IchorLight : Color, VfxTexture.Drop, 0f, 0f, true, false);
                        }
                    }
                    _ringClock += delta * Mathf.Lerp(1.2f, 3.2f, ramp);
                    for (int i = 0; i < 3; i++)
                    {
                        float local = Mathf.Repeat(_ringClock + i / 3f, 1f);
                        buffer.Circle(center, radius * Mathf.Lerp(3.6f, 0.7f, EaseOut(local)), 2f, Alpha(Color, (0.3f + 0.6f * ramp) * local * exit));
                    }
                    float flicker = 0.85f + 0.15f * Mathf.Sin(elapsed * (20f + 40f * ramp) + _seed);
                    buffer.Sprite(VfxTexture.Dot, true, center, radius * (2f + 3f * ramp) * flicker, Alpha(Color, (0.15f + 0.35f * ramp) * exit));
                    buffer.Sprite(VfxTexture.Blob, false, center, radius * (0.8f + 1.4f * ramp) * flicker, Alpha(Color, exit));
                    if (t > 0.5f)
                    {
                        int cracks = 2 + Mathf.RoundToInt(4f * ramp);
                        for (int i = 0; i < cracks; i++)
                        {
                            float angle = _seed * 13f + i * (360f / cracks) + Mathf.Sin(elapsed * 9f + i) * 20f;
                            Vector2 a = center + VfxQuadBuffer.Polar(angle) * (radius * Random.Range(0.6f, 1.2f));
                            Vector2 b = a + VfxQuadBuffer.Polar(angle + Random.Range(-35f, 35f)) * (radius * Random.Range(0.6f, 1.6f) * ramp);
                            buffer.Line(a, b, 2f, Alpha(CreamColor, Random.Range(0.4f, 0.9f) * exit));
                        }
                    }
                }
                SimulateParticles(fx, delta);
            }
        }

        /// <summary>Soul fire travelling from a healer or protector to each ally: three-tone tongues of flame along an arc.</summary>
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
                for (int i = 0; i < 7; i++)
                {
                    float local = Mathf.Clamp01(t * 1.35f - i * 0.05f);
                    if (local <= 0f) continue;
                    float eased = local * local * (3f - 2f * local);
                    Vector2 point = Vector2.Lerp(start, end, eased) + Vector2.up * (Mathf.Sin(eased * Mathf.PI) * height)
                                    + VfxQuadBuffer.Polar(i * 51f + t * 400f) * (5f + i * 1.5f);
                    float fade = local >= 1f ? Mathf.Clamp01((1.05f - t) * 8f) : 1f;
                    float lean = Mathf.Sin(elapsed * 9f + i) * 12f;
                    Vector2 size = new Vector2(16f - i, 34f - i * 1.5f);
                    buffer.Sprite(VfxTexture.Tongue, false, point, size, Alpha(Color, fade), lean);
                }
                Vector2 headPoint = Vector2.Lerp(start, end, Smooth(Mathf.Clamp01(t * 1.35f))) + Vector2.up * (Mathf.Sin(Smooth(Mathf.Clamp01(t * 1.35f)) * Mathf.PI) * height);
                buffer.Sprite(VfxTexture.Dot, true, headPoint, 90f, Alpha(Color, 0.35f * Mathf.Clamp01((1.05f - t) * 8f)));
            }
        }

        /// <summary>
        /// A hit, in the layers of the reference. Always: the flipbook burst (white flash, uneven spike star, thin
        /// ring, line sparks) and a few clouds of smoke thrown out that rise and erode. Then what the blow is made
        /// of bursts out (flame tongues and embers, iron chunks and yellow sparks, motes of light, drops of blood),
        /// and the one who takes it bleeds: red blood for a sinner, dark ichor for the Judge.
        /// </summary>
        private sealed class ImpactActor : Actor
        {
            public float Magnitude;
            public VfxFlavor Flavor;
            /// <summary>The target is a sinner: blood instead of ichor.</summary>
            public bool Bleed;
            private bool _spawned;
            private float _seed;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float radius = Reach(75f);
                Vector2 center = Anchor.Screen;
                FlavorPalette palette = PaletteOf(Flavor);
                if (!_spawned)
                {
                    _spawned = true;
                    _seed = Random.Range(0f, 100f);
                    float power = 0.7f + 0.6f * Magnitude;

                    // Smoke: clouds thrown out of the point, then drifting up and eroding from their undersides.
                    Color smoke = Flavor == VfxFlavor.Iron ? SmokeWhite : palette.Smoke;
                    int puffs = Flavor == VfxFlavor.Blood ? 3 : 4 + Mathf.RoundToInt(3f * Magnitude);
                    for (int i = 0; i < puffs; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Emit(center + direction * (radius * 0.25f), direction * Random.Range(70f, 170f) * power + Vector2.up * 30f, Random.Range(0.55f, 0.9f),
                            Random.Range(26f, 44f) * (0.8f + 0.5f * Magnitude), smoke, VfxTexture.Cloud, -40f, 2.2f, false, false, Random.Range(-40f, 40f));
                    }

                    switch (Flavor)
                    {
                        case VfxFlavor.Fire:
                            for (int i = 0; i < 8; i++)
                            {
                                Vector2 direction = VfxQuadBuffer.Polar(Random.Range(10f, 170f));
                                Emit(center + direction * (radius * 0.3f), direction * Random.Range(100f, 230f) * power, Random.Range(0.35f, 0.6f),
                                    Random.Range(18f, 30f), palette.Body, VfxTexture.Tongue, -120f, 1.4f, false, false);
                            }
                            for (int i = 0; i < 7; i++)
                            {
                                Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                                Emit(center, direction * Random.Range(180f, 380f) * power, Random.Range(0.3f, 0.55f), Random.Range(6f, 11f), palette.Spark, VfxTexture.Blob, 260f, 1f, false, false);
                            }
                            break;
                        case VfxFlavor.Iron:
                            for (int i = 0; i < 10; i++)
                            {
                                Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                                Emit(center + direction * (radius * 0.25f), direction * Random.Range(220f, 480f) * power, Random.Range(0.45f, 0.8f),
                                    Random.Range(10f, 18f), palette.Body, VfxTexture.Chunk, 900f, 0.8f, false, false, Random.Range(-900f, 900f));
                            }
                            for (int i = 0; i < 9; i++)
                            {
                                Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                                Emit(center, direction * Random.Range(320f, 640f) * power, Random.Range(0.15f, 0.32f), Random.Range(6f, 11f), palette.Spark, VfxTexture.Spark, 450f, 1f, true);
                            }
                            for (int i = 0; i < 3; i++)
                            {
                                Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                                Emit(center + direction * (radius * 0.5f), direction * Random.Range(500f, 800f), Random.Range(0.12f, 0.2f), Random.Range(16f, 26f), palette.Spark, VfxTexture.Streak, 0f, 0f, true, false);
                            }
                            break;
                        case VfxFlavor.Light:
                            for (int i = 0; i < 12; i++)
                            {
                                Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                                Emit(center + direction * (radius * 0.2f), direction * Random.Range(110f, 260f) * power, Random.Range(0.35f, 0.7f),
                                    Random.Range(6f, 11f), (i & 1) == 0 ? palette.Spark : palette.Body, VfxTexture.Blob, -40f, 1.6f, false, false);
                            }
                            for (int i = 0; i < 3; i++)
                                Emit(center + Random.insideUnitCircle * radius * 0.7f, Random.insideUnitCircle * 40f, Random.Range(0.4f, 0.6f), Random.Range(18f, 30f), palette.Body, VfxTexture.Spike, 0f, 0.5f, false, false, Random.Range(-80f, 80f));
                            break;
                        default:
                            for (int i = 0; i < 6; i++)
                            {
                                Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                                Emit(center + direction * (radius * 0.3f), direction * Random.Range(120f, 280f) * power, Random.Range(0.35f, 0.6f),
                                    Random.Range(8f, 14f), (i & 1) == 0 ? palette.Dark : palette.Body, VfxTexture.Drop, 650f, 0.5f, true, false);
                            }
                            break;
                    }

                    // The one who is hit bleeds: splats and drops thrown out of the card, two of them staying a moment.
                    Color blood = Bleed ? BloodColor : IchorColor;
                    Color bloodLight = Bleed ? BloodLight : IchorLight;
                    int splats = Bleed ? 7 + Mathf.RoundToInt(4f * Magnitude) : 4;
                    for (int i = 0; i < splats; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Emit(center + direction * (radius * 0.35f), direction * Random.Range(140f, 340f) * power + Vector2.up * 60f, Random.Range(0.4f, 0.8f),
                            Random.Range(10f, 22f), (i & 1) == 0 ? blood : bloodLight, VfxTexture.Splat, 520f, 0.8f, false, false, Random.Range(-240f, 240f));
                    }
                    int drops = Bleed ? 8 : 4;
                    for (int i = 0; i < drops; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Emit(center + direction * (radius * 0.3f), direction * Random.Range(90f, 260f) * power + Vector2.up * 90f, Random.Range(0.45f, 0.85f),
                            Random.Range(8f, 14f), blood, VfxTexture.Drop, 820f, 0.3f, true, false);
                    }
                    if (Bleed)
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                            Emit(center + direction * (radius * Random.Range(0.3f, 0.7f)), direction * 30f, Random.Range(0.9f, 1.2f),
                                radius * Random.Range(0.5f, 0.75f), blood, VfxTexture.Splat, 0f, 2f, false, false, Random.Range(-30f, 30f));
                        }
                    }
                }

                if (Anchor.Visible)
                {
                    DrawBurst(buffer, center, radius, elapsed, palette.Body, palette.Body, _seed, Magnitude);
                    if (Flavor == VfxFlavor.Iron)
                    {
                        float slash = Mathf.Clamp01(1f - elapsed / 0.14f);
                        if (slash > 0f)
                            buffer.Sprite(VfxTexture.Streak, false, center, new Vector2(radius * 3.4f, 16f * slash + 4f), CreamColor, 40f + _seed * 3f);
                    }
                }
                SimulateParticles(fx, delta);
            }
        }

        /// <summary>Stained-glass dome drawn in thin lines; it lights up, bursts and sheds three-tone glass when it absorbs a hit.</summary>
        private sealed class ShieldActor : Actor
        {
            public bool Hit;
            private VfxShaderImage _dome;
            private bool _spawned;
            private float _seed;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float elapsed = Elapsed(now);
                float radius = Reach();
                Vector2 center = Anchor.Screen;
                if (!_spawned)
                {
                    _spawned = true;
                    _seed = Random.Range(0f, 100f);
                    _dome = CombatVfxLibrary.Acquire(VfxShader.Shield, fx._underLayer);
                    if (_dome != null)
                    {
                        _dome.Material.SetColor("_Color", Color);
                        _dome.Material.SetColor("_CoreColor", Color.Lerp(Color, CreamColor, 0.7f));
                        _dome.Material.SetFloat("_Scale", 6f);
                        _dome.Material.SetFloat("_LineWidth", 0.035f);
                        _dome.Rect.sizeDelta = Vector2.one * (radius * 4f);
                    }
                    if (Hit)
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                            Emit(center + direction * (radius * 1.1f), direction * Random.Range(160f, 380f), Random.Range(0.4f, 0.8f),
                                Random.Range(10f, 18f), Color, VfxTexture.Chunk, 520f, 1.2f, false, false, Random.Range(-600f, 600f));
                        }
                        for (int i = 0; i < 3; i++)
                        {
                            Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                            Emit(center + direction * (radius * 0.4f), direction * Random.Range(40f, 120f) + Vector2.up * 30f, Random.Range(0.5f, 0.8f),
                                Random.Range(22f, 34f), SmokeWhite, VfxTexture.Cloud, -30f, 2f, false, false, Random.Range(-30f, 30f));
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
                    _dome.Material.SetFloat("_Fade", Mathf.Clamp01(fade) * 0.85f);
                    _dome.Material.SetFloat("_Angle", elapsed * 0.4f);
                    _dome.Material.SetFloat("_Crack", Hit ? Mathf.Clamp01(1f - elapsed / 0.6f) : 0f);
                    _dome.Image.color = new Color(1f, 1f, 1f, Anchor.Visible ? 1f : 0f);
                }
                if (Anchor.Visible)
                {
                    VfxQuadBuffer buffer = fx._buffer;
                    if (Hit) DrawBurst(buffer, center, radius, elapsed, Color, Color, _seed, 0.3f);
                    else
                    {
                        float ringProgress = Mathf.Clamp01(elapsed / 0.5f);
                        buffer.Circle(center, radius * Mathf.Lerp(0.6f, 2.4f, EaseOut(ringProgress)), 2f, Alpha(Color, (1f - ringProgress) * 0.9f));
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

        /// <summary>Soul fire: three-tone tongues rising from the card, small spinning sparkles, a hard ring that opens.</summary>
        private sealed class HealActor : Actor
        {
            private VfxShaderImage _wave;
            private bool _spawned;
            private float _spawnAccumulator;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float elapsed = Elapsed(now);
                float radius = Reach();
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
                        _wave.Material.SetFloat("_RingWidth", 0.012f);
                        _wave.Material.SetFloat("_FillStrength", 0.08f);
                        _wave.Rect.sizeDelta = Vector2.one * (radius * 4.6f);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        Emit(center + Random.insideUnitCircle * radius * 1.3f, new Vector2(Random.Range(-8f, 8f), Random.Range(20f, 50f)), Random.Range(0.6f, 1.1f),
                            Random.Range(14f, 24f), core, VfxTexture.Spike, 0f, 0.5f, false, false, Random.Range(-90f, 90f));
                    }
                }
                // Tongues keep being born along the bottom of the card for the first second, so the fire breathes.
                if (elapsed < 1f)
                {
                    _spawnAccumulator += delta * 14f;
                    while (_spawnAccumulator >= 1f)
                    {
                        _spawnAccumulator -= 1f;
                        Vector2 position = center + new Vector2(Random.Range(-radius * 1.1f, radius * 1.1f), Random.Range(-radius * 0.8f, radius * 0.1f));
                        Emit(position, new Vector2(Random.Range(-10f, 10f), Random.Range(70f, 150f)), Random.Range(0.7f, 1.2f),
                            Random.Range(16f, 28f), Color, VfxTexture.Tongue, -20f, 0.6f, false, false);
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
                    buffer.Sprite(VfxTexture.Dot, true, center, radius * 3.6f, Alpha(Color, 0.22f * envelope));
                    buffer.Circle(center, radius * (1.9f + 0.1f * Mathf.Sin(elapsed * 5f)), 2f, Alpha(Color, 0.7f * envelope));
                }
                SimulateParticles(fx, delta);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_wave != null) CombatVfxLibrary.Release(_wave);
                _wave = null;
            }
        }

        /// <summary>
        /// Candle halo under an acting combatant, like the sconces of Belmont's Curse: a translucent warm disc,
        /// one thin ring, and a few three-tone tongues of flame flickering along its lower edge.
        /// </summary>
        private sealed class AuraActor : Actor
        {
            public float Strength = 1f;
            private float _seed;
            private bool _seeded;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible) return;
                if (!_seeded)
                {
                    _seeded = true;
                    _seed = Random.Range(0f, 10f);
                }
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float radius = Reach(85f);
                Vector2 center = Anchor.Screen;
                float envelope = Mathf.Min(Mathf.Clamp01(elapsed / 0.3f), Mathf.Clamp01((Duration - elapsed) / 0.45f)) * Mathf.Clamp01(Strength);
                float ring = radius * 1.9f;
                buffer.Sprite(VfxTexture.Dot, true, center, radius * 4.4f, Alpha(Color, 0.18f * envelope));
                buffer.Circle(center, ring, 2f, Alpha(Color, 0.75f * envelope));
                for (int i = 0; i < 6; i++)
                {
                    float angle = 200f + i * 28f + Mathf.Sin(elapsed * 2f + i) * 3f;
                    Vector2 point = center + VfxQuadBuffer.Polar(angle) * ring;
                    float flicker = 0.75f + 0.3f * Mathf.Sin(elapsed * (6f + i) + _seed + i * 1.7f);
                    Vector2 size = new Vector2(12f, 26f) * flicker;
                    float lean = Mathf.Sin(elapsed * 5f + i * 2f) * 8f;
                    buffer.Sprite(VfxTexture.Tongue, false, point, size, Alpha(Color, envelope), lean);
                }
            }
        }

        /// <summary>One thin pulsing circle with four ticks that singles out a card (bonus, movement, item).</summary>
        private sealed class FocusActor : Actor
        {
            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float envelope = Mathf.Min(EaseOut(Mathf.Clamp01(elapsed / 0.3f)), Mathf.Clamp01((Duration - elapsed) / 0.35f));
                float radius = Reach(100f) * (1.5f + 0.5f * (1f - envelope)) * (1f + 0.03f * Mathf.Sin(elapsed * 6f));
                Vector2 center = Anchor.Screen;
                buffer.Circle(center, radius, 2f, Alpha(Color, 0.9f * envelope));
                for (int tick = 0; tick < 4; tick++)
                {
                    Vector2 direction = VfxQuadBuffer.Polar(tick * 90f + 45f + elapsed * 20f);
                    buffer.Line(center + direction * (radius * 1.05f), center + direction * (radius * 1.25f), 2f, Alpha(Color, 0.9f * envelope));
                }
            }
        }

        /// <summary>A board slot is born special: a thin ring opens and a few three-tone motes rise from the tile in its colour.</summary>
        private sealed class SlotBirthActor : Actor
        {
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float elapsed = Elapsed(now);
                Vector2 center = Anchor.Screen;
                float radius = Anchor.Radius;
                if (!_spawned)
                {
                    _spawned = true;
                    for (int i = 0; i < 7; i++)
                    {
                        Vector2 position = center + new Vector2(Random.Range(-radius * 0.6f, radius * 0.6f), Random.Range(-radius * 0.3f, radius * 0.2f));
                        Emit(position, new Vector2(Random.Range(-8f, 8f), Random.Range(40f, 90f)), Random.Range(0.8f, 1.3f),
                            Random.Range(7f, 11f), Color, VfxTexture.Blob, -15f, 0.5f, false, false);
                    }
                }
                if (Anchor.Visible)
                {
                    VfxQuadBuffer buffer = fx._buffer;
                    float t = Progress(now);
                    buffer.Circle(center, radius * Mathf.Lerp(0.6f, 1.9f, EaseOut(Mathf.Clamp01(t * 1.6f))), 2f, Alpha(Color, (1f - t) * 0.9f));
                    buffer.Circle(center, radius * 0.9f, 1.5f, Alpha(Color, 0.6f * Mathf.Sin(t * Mathf.PI)));
                }
                SimulateParticles(fx, delta);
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
                        _wave.Material.SetFloat("_RingWidth", 0.012f);
                        _wave.Material.SetFloat("_FillStrength", 0.08f);
                        _wave.Rect.sizeDelta = Vector2.one * (Reach() * Size * 0.75f);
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

        /// <summary>Brief flat full-screen flash frame.</summary>
        private sealed class ScreenFlashActor : Actor
        {
            public float Peak = 0.3f;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float t = Progress(now);
                float alpha = Peak * 0.55f * (1f - t) * (1f - t);
                Rect rect = fx._root.rect;
                fx._buffer.Sprite(VfxTexture.Solid, false, rect.center, new Vector2(rect.width * 1.1f, rect.height * 1.1f), Alpha(Color, alpha), 0f);
            }
        }

        /// <summary>
        /// A fallen combatant: the burst, a gout of blood (ichor for the Judge) thrown up in drops and splats, dark
        /// smoke rolling off the card, a pool that spreads underneath and a thin ring that closes.
        /// </summary>
        private sealed class DeathActor : Actor
        {
            public bool Boss;
            private bool _spawned;
            private float _seed;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float radius = Reach(100f);
                Vector2 center = Anchor.Screen;
                Color blood = Boss ? IchorColor : BloodColor;
                Color bloodLight = Boss ? IchorLight : BloodLight;
                if (!_spawned)
                {
                    _spawned = true;
                    _seed = Random.Range(0f, 100f);
                    for (int i = 0; i < 14; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Emit(center + direction * (radius * Random.Range(0.2f, 0.7f)), direction * Random.Range(120f, 320f) + Vector2.up * 120f,
                            Random.Range(0.6f, 1.2f), Random.Range(12f, 26f), (i & 1) == 0 ? blood : bloodLight, VfxTexture.Splat, 480f, 0.6f, false, false, Random.Range(-300f, 300f));
                    }
                    for (int i = 0; i < 12; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(20f, 160f));
                        Emit(center + direction * (radius * 0.3f), direction * Random.Range(120f, 300f) + Vector2.up * 140f, Random.Range(0.5f, 1f),
                            Random.Range(8f, 14f), blood, VfxTexture.Drop, 800f, 0.3f, true, false);
                    }
                    Color smoke = Boss ? new Color(0.22f, 0.04f, 0.10f) : new Color(0.30f, 0.08f, 0.20f);
                    for (int i = 0; i < 5; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Emit(center + direction * (radius * 0.4f), direction * Random.Range(40f, 110f) + Vector2.up * 50f, Random.Range(0.9f, 1.5f),
                            Random.Range(34f, 56f), smoke, VfxTexture.Cloud, -35f, 1.6f, false, false, Random.Range(-30f, 30f));
                    }
                }
                if (Anchor.Visible)
                {
                    float pool = Mathf.Clamp01(elapsed / 0.9f);
                    float fade = Mathf.Clamp01((Duration - elapsed) / 0.6f);
                    buffer.Sprite(VfxTexture.Splat, false, center + Vector2.down * (radius * 0.35f), new Vector2(radius * 2.2f, radius * 1.1f) * EaseOut(pool), Alpha(blood, fade), 12f);
                    float collapse = Mathf.Clamp01(elapsed / 0.8f);
                    buffer.Circle(center, radius * Mathf.Lerp(3f, 0.8f, EaseOut(collapse)), 2.5f, Alpha(Color, 0.9f * (1f - collapse * 0.5f) * fade));
                    DrawBurst(buffer, center, radius, elapsed, Color, Color, _seed, 0.8f);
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
                Backing.rectTransform.sizeDelta = new Vector2(total + Size * 0.8f, height + Size * 0.1f);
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
                float scale = Mathf.Lerp(2.2f, 1f, pop);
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
                Backing.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.62f * alpha);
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
                            Anchor = origin, Target = target, Color = color, Travel = travel, Flavor = FlavorOf(source),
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
                    Add(new AuraActor { Anchor = origin, Color = HeroColor, Duration = CombatPacing.WindUp + 0.4f, Strength = 0.9f });
                    Add(new ShockwaveActor { Anchor = origin, Color = HeroColor, Duration = 0.9f, Waves = 1f, Size = 5f });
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
                            Anchor = origin, Target = target, Color = sourceColor, Travel = CombatPacing.Travel, Flavor = FlavorOf(source),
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
                // What hits is what the attacker is made of; who is hit bleeds (blood for a sinner, ichor for the Judge).
                Add(new ImpactActor
                {
                    Anchor = target, Color = AttackColor, Duration = 1.3f, BlockUntil = 0.5f, Magnitude = magnitude,
                    Flavor = FlavorOf(hit.Source), Bleed = hit.Target is HeroCombatantState
                });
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
                    Add(new AuraActor { Anchor = origin, Color = color, Duration = b.Duration, BlockUntil = b.Duration * 0.5f, Strength = 1.1f });
                    Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 1.1f, Waves = 1f, Size = 7f });
                    CombatantVisualFx visual = Visual(source);
                    visual?.Flash(Color.Lerp(color, Color.white, 0.5f), 0.7f, 1f);
                    visual?.Hop(0.4f, 0.6f);
                    _cameraShake?.Punch(-1.8f, 0.5f);
                    Add(new ScreenFlashActor { Color = color, Peak = 0.06f, Duration = 0.35f });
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
                    Add(new VignetteActor { Color = new Color(0.5f, 0.02f, 0.02f, 1f), Peak = 0.6f, Duration = b.Duration });
                    Add(new ScreenFlashActor { Color = AttackColor, Peak = 0.18f, Duration = 0.45f });
                    Anchor origin = Capture(combatEvent.Source);
                    if (origin == null) return;
                    Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.4f, Waves = 2f, Size = 9f });
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = b.Duration, Strength = 1.2f });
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
                Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 1.1f, Waves = 1f, Size = 7f });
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
                Add(new ShockwaveActor { Anchor = target, Color = UtilityColor, Duration = 1.1f, Waves = 1f, Size = 7f });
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
            backing.color = new Color(InkColor.r, InkColor.g, InkColor.b, 0.62f);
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

            // Flat, inked shapes first (smoke and blood under everything), the three-tone cel stamps over them,
            // the white flash shapes above those, glows after, chain links on top.
            CreateGraphic(VfxTexture.Puff, false);
            CreateGraphic(VfxTexture.Cloud, false);
            CreateGraphic(VfxTexture.Splat, false);
            CreateGraphic(VfxTexture.Solid, false);
            CreateGraphic(VfxTexture.Shard, false);
            CreateGraphic(VfxTexture.Flame, false);
            CreateGraphic(VfxTexture.Tongue, false);
            CreateGraphic(VfxTexture.Disc, false);
            CreateGraphic(VfxTexture.Blob, false);
            CreateGraphic(VfxTexture.Chunk, false);
            CreateGraphic(VfxTexture.Drop, false);
            CreateGraphic(VfxTexture.Ring, false);
            CreateGraphic(VfxTexture.Slash, false);
            CreateGraphic(VfxTexture.Crescent, false);
            CreateGraphic(VfxTexture.Streak, false);
            CreateGraphic(VfxTexture.Star, false);
            CreateGraphic(VfxTexture.Spike, false);
            CreateGraphic(VfxTexture.Dot, false);
            CreateGraphic(VfxTexture.Dot, true);
            CreateGraphic(VfxTexture.Blob, true);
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
