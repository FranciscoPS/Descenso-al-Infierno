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
    /// change of state is shown one at a time, long enough to be read. Every number
    /// comes from a resolved event; effects never change combat state, and the only
    /// scene objects they touch are the reaction components on the visuals, which
    /// restore the exact resting pose and colours when they finish.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)] // project after camera shake and card reactions moved things
    public sealed class CombatFeedbackVfx : MonoBehaviour
    {
        private static readonly Color AttackColor = new Color(1f, 0.32f, 0.17f);
        private static readonly Color HeroColor = new Color(1f, 0.80f, 0.38f);
        private static readonly Color HealColor = new Color(0.38f, 1f, 0.62f);
        private static readonly Color ShieldColor = new Color(0.42f, 0.78f, 1f);
        private static readonly Color UtilityColor = new Color(0.80f, 0.55f, 1f);
        private static readonly Color DeathColor = new Color(0.90f, 0.14f, 0.18f);
        private static readonly Color BlockColor = new Color(0.66f, 0.88f, 1f);
        private static readonly Color NeutralColor = new Color(0.94f, 0.90f, 0.82f);

        // ------------------------------------------------------------------ anchors
        private sealed class Anchor
        {
            public CombatantState Combatant;
            public Transform Transform;
            public Renderer Renderer;
            public Vector3 World;
            public Vector2 Screen;
            public float Radius = 60f;
            public bool Visible;
            public int Frame = -1;
        }

        // -------------------------------------------------------------------- beats
        private enum BeatKind { Generic, Damage, Heal, Shield, Round, Turn, Telegraph, Travel, WindUp, Cast }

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

            protected void SimulateParticles(CombatFeedbackVfx fx, float delta)
            {
                VfxQuadBuffer buffer = fx._buffer;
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
                    if (particle.Texture == VfxTexture.Spark)
                    {
                        float length = particle.Size * (1.6f + Mathf.Min(2.5f, particle.Velocity.magnitude / 220f));
                        buffer.Sprite(VfxTexture.Spark, particle.Additive, particle.Position,
                            new Vector2(length, particle.Size * 0.45f) * (0.4f + 0.6f * life), color, rotation);
                    }
                    else
                    {
                        buffer.Sprite(particle.Texture, particle.Additive, particle.Position,
                            particle.Size * (0.5f + 0.5f * life), color, rotation);
                    }
                }
            }
        }

        private sealed class ReticleActor : Actor
        {
            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float enter = BackOut(Mathf.Clamp01(elapsed / 0.45f));
                float exit = Mathf.Clamp01((Duration - elapsed) / 0.25f);
                Color color = Alpha(Color, exit);
                Vector2 center = Anchor.Screen;
                float radius = Anchor.Radius * (1.25f + 1.4f * (1f - enter));
                float spin = elapsed * 40f;
                for (int arc = 0; arc < 3; arc++)
                    buffer.Arc(center, radius * 1.65f, 3f, spin + arc * 120f, spin + arc * 120f + 68f, Alpha(color, 0.75f));
                float pulse = 1f + 0.05f * Mathf.Sin(elapsed * 9f);
                buffer.Sprite(VfxTexture.Ring, true, center, radius * 2.35f * pulse, Alpha(color, 0.9f));
                buffer.Sprite(VfxTexture.Dot, true, center, radius * 1.7f, Alpha(color, 0.22f + 0.14f * Mathf.Sin(elapsed * 12f)));
                float bracket = radius * 1.12f;
                float length = radius * 0.5f;
                for (int corner = 0; corner < 4; corner++)
                {
                    float sx = (corner & 1) == 0 ? -1f : 1f;
                    float sy = (corner & 2) == 0 ? -1f : 1f;
                    Vector2 point = center + new Vector2(sx * bracket, sy * bracket);
                    buffer.Line(point, point + new Vector2(-sx * length, 0f), 4f, color);
                    buffer.Line(point, point + new Vector2(0f, -sy * length), 4f, color);
                }
                for (int tick = 0; tick < 4; tick++)
                {
                    Vector2 direction = VfxQuadBuffer.Polar(tick * 90f);
                    buffer.Line(center + direction * (radius * 0.35f), center + direction * (radius * 0.72f), 2.5f, Alpha(color, 0.8f));
                }
            }
        }

        private sealed class AimActor : Actor
        {
            public Anchor Target;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible || !Target.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.3f), Mathf.Clamp01((Duration - elapsed) / 0.25f));
                Vector2 start = Anchor.Screen;
                Vector2 end = Target.Screen;
                Vector2 delta2 = end - start;
                float length = delta2.magnitude;
                if (length < 40f) return;
                Vector2 direction = delta2 / length;
                Vector2 normal = new Vector2(-direction.y, direction.x);
                float margin = Mathf.Min(length * 0.35f, Anchor.Radius * 1.1f);
                float endMargin = Mathf.Min(length * 0.35f, Target.Radius * 1.4f);
                buffer.SoftLine(start + direction * margin, end - direction * endMargin, 10f, Alpha(Color, 0.28f * alpha));
                const float spacing = 36f;
                float offset = Mathf.Repeat(elapsed * 240f, spacing);
                for (float d = margin + offset; d < length - endMargin; d += spacing)
                {
                    Vector2 tip = start + direction * d;
                    float fade = Mathf.Clamp01((d - margin) / 60f) * Mathf.Clamp01((length - endMargin - d) / 60f);
                    Color color = Alpha(Color, 0.9f * alpha * fade);
                    buffer.Line(tip - direction * 12f + normal * 9f, tip, 3.5f, color);
                    buffer.Line(tip - direction * 12f - normal * 9f, tip, 3.5f, color);
                }
            }
        }

        private sealed class ProjectileActor : Actor
        {
            public Anchor Target;
            public float Travel;
            public bool Heavy;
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
                    float head = Mathf.Pow(t, 1.25f);
                    Vector2 headPosition = Arc(start, end, head);
                    float scale = Heavy ? 1.35f : 1f;
                    for (int i = 1; i <= 12; i++)
                    {
                        float back = head - i * 0.035f;
                        if (back <= 0f) break;
                        float fraction = 1f - i / 12f;
                        buffer.Sprite(VfxTexture.Dot, true, Arc(start, end, back), (14f + 30f * fraction) * scale, Alpha(Color, fraction * 0.85f));
                    }
                    buffer.Sprite(VfxTexture.Dot, true, headPosition, 58f * scale, Alpha(Color, 0.75f));
                    buffer.Sprite(VfxTexture.Dot, true, headPosition, 26f * scale, Color.white);
                    _spawnAccumulator += delta * 90f;
                    while (_spawnAccumulator >= 1f)
                    {
                        _spawnAccumulator -= 1f;
                        Vector2 velocity = Random.insideUnitCircle * 140f;
                        Emit(headPosition + Random.insideUnitCircle * 6f, velocity, Random.Range(0.25f, 0.5f),
                            Random.Range(9f, 16f) * scale, Color, VfxTexture.Spark, 520f, 1.2f, true);
                    }
                }
                SimulateParticles(fx, delta);
            }

            private static Vector2 Arc(Vector2 start, Vector2 end, float t)
            {
                float height = Mathf.Min(120f, (end - start).magnitude * 0.22f + 24f);
                return Vector2.Lerp(start, end, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * height);
            }
        }

        private sealed class TransferActor : Actor
        {
            public Anchor Target;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible || !Target.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float t = Progress(now);
                Vector2 start = Anchor.Screen;
                Vector2 end = Target.Screen;
                float height = Mathf.Min(140f, (end - start).magnitude * 0.3f + 30f);
                for (int i = 0; i < 7; i++)
                {
                    float local = Mathf.Clamp01(t * 1.35f - i * 0.05f);
                    if (local <= 0f) continue;
                    float eased = local * local * (3f - 2f * local);
                    Vector2 point = Vector2.Lerp(start, end, eased) + Vector2.up * (Mathf.Sin(eased * Mathf.PI) * height)
                                    + VfxQuadBuffer.Polar(i * 51f + t * 400f) * (6f + i * 2f);
                    float fade = local >= 1f ? Mathf.Clamp01((1.05f - t) * 8f) : 1f;
                    buffer.Sprite(VfxTexture.Dot, true, point, 26f - i * 2f, Alpha(Color, 0.85f * fade));
                    buffer.Sprite(VfxTexture.Dot, true, point, 9f, Alpha(Color.white, 0.9f * fade));
                }
            }
        }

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
                        _burst.Material.SetColor("_CoreColor", Color.Lerp(Color, Color.white, 0.7f));
                        _burst.Material.SetFloat("_Seed", _seed);
                        _burst.Material.SetFloat("_Strength", 0.9f + 0.5f * Magnitude);
                        _burst.Rect.sizeDelta = Vector2.one * (radius * (3.4f + 1.4f * Magnitude));
                    }
                    int sparks = 14 + Mathf.RoundToInt(10f * Magnitude);
                    for (int i = 0; i < sparks; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        float speed = Random.Range(220f, 520f) * (0.8f + 0.5f * Magnitude);
                        Emit(center + direction * (radius * 0.25f), direction * speed, Random.Range(0.4f, 0.8f),
                            Random.Range(12f, 26f), Color.Lerp(Color, Color.white, Random.value * 0.5f), VfxTexture.Spark, 760f, 1.6f, true);
                    }
                    for (int i = 0; i < 8; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Emit(center + direction * (radius * 0.3f), direction * Random.Range(60f, 160f), Random.Range(0.5f, 0.9f),
                            Random.Range(18f, 34f), Alpha(Color, 0.5f), VfxTexture.Dot, 120f, 2.5f);
                    }
                }

                if (_burst != null)
                {
                    float burstProgress = Mathf.Clamp01(elapsed / 0.95f);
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
                    float slash = Mathf.Clamp01(1f - elapsed / 0.24f);
                    if (slash > 0f)
                    {
                        float length = radius * (1.6f + 0.6f * Magnitude);
                        Vector2 a = VfxQuadBuffer.Polar(52f + _seed) * length;
                        Vector2 b = VfxQuadBuffer.Polar(-38f + _seed) * (length * 0.7f);
                        buffer.SoftLine(center - a, center + a, 16f * slash, Alpha(Color.white, slash));
                        buffer.SoftLine(center - b, center + b, 9f * slash, Alpha(Color, slash));
                        buffer.Sprite(VfxTexture.Dot, true, center, radius * 2.4f * (1f + Magnitude * 0.4f), Alpha(Color.white, slash * 0.55f));
                    }
                    float ringProgress = Mathf.Clamp01(elapsed / 0.6f);
                    float ring = 1f - ringProgress;
                    buffer.Sprite(VfxTexture.Ring, true, center, radius * Mathf.Lerp(1.1f, 4.4f, EaseOut(ringProgress)), Alpha(Color, ring * ring * 0.9f));
                }
                SimulateParticles(fx, delta);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_burst != null) CombatVfxLibrary.Release(_burst);
                _burst = null;
            }
        }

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
                        _dome.Material.SetColor("_CoreColor", Color.Lerp(Color, Color.white, 0.6f));
                        _dome.Material.SetFloat("_Scale", 7f);
                        _dome.Rect.sizeDelta = Vector2.one * (radius * 3f);
                    }
                    if (Hit)
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                            Emit(center + direction * (radius * 0.9f), direction * Random.Range(120f, 320f), Random.Range(0.5f, 0.9f),
                                Random.Range(8f, 16f), Alpha(Color, 0.95f), VfxTexture.Solid, 500f, 1.4f, false, false, Random.Range(-400f, 400f));
                        }
                    }
                }
                float fadeIn = Mathf.Clamp01(elapsed / 0.3f);
                float fadeOut = Mathf.Clamp01((Duration - elapsed) / 0.4f);
                float fade = Mathf.Min(BackOut(fadeIn), fadeOut);
                if (_dome != null)
                {
                    _dome.Rect.anchoredPosition = center;
                    _dome.Rect.localScale = Vector3.one * (0.7f + 0.3f * BackOut(fadeIn));
                    _dome.Material.SetFloat("_Fade", Mathf.Clamp01(fade));
                    _dome.Material.SetFloat("_Angle", elapsed * 0.4f);
                    _dome.Material.SetFloat("_Crack", Hit ? Mathf.Clamp01(1f - elapsed / 0.55f) : 0f);
                    _dome.Image.color = new Color(1f, 1f, 1f, Anchor.Visible ? 1f : 0f);
                }
                if (Anchor.Visible)
                {
                    VfxQuadBuffer buffer = fx._buffer;
                    buffer.Sprite(VfxTexture.Ring, true, center, radius * Mathf.Lerp(0.8f, 3.2f, EaseOut(Mathf.Clamp01(elapsed / 0.5f))),
                        Alpha(Color, (1f - Mathf.Clamp01(elapsed / 0.5f)) * 0.8f));
                    if (Hit) buffer.Sprite(VfxTexture.Dot, true, center, radius * 2.6f, Alpha(Color.white, Mathf.Clamp01(1f - elapsed / 0.2f) * 0.5f));
                }
                SimulateParticles(fx, delta);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_dome != null) CombatVfxLibrary.Release(_dome);
                _dome = null;
            }
        }

        private sealed class HealActor : Actor
        {
            private VfxShaderImage _wave;
            private bool _spawned;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float elapsed = Elapsed(now);
                float radius = Anchor.Radius;
                Vector2 center = Anchor.Screen;
                if (!_spawned)
                {
                    _spawned = true;
                    _wave = CombatVfxLibrary.Acquire(VfxShader.Shockwave, fx._underLayer);
                    if (_wave != null)
                    {
                        _wave.Material.SetColor("_Color", Color);
                        _wave.Material.SetColor("_CoreColor", Color.Lerp(Color, Color.white, 0.7f));
                        _wave.Material.SetFloat("_WaveCount", 2f);
                        _wave.Material.SetFloat("_WaveDelay", 0.22f);
                        _wave.Rect.sizeDelta = Vector2.one * (radius * 3.4f);
                    }
                    for (int i = 0; i < 18; i++)
                    {
                        Vector2 position = center + new Vector2(Random.Range(-radius, radius), Random.Range(-radius * 0.7f, radius * 0.2f));
                        Emit(position, new Vector2(Random.Range(-18f, 18f), Random.Range(70f, 150f)), Random.Range(0.9f, 1.5f),
                            Random.Range(9f, 20f), Alpha(Color, 0.9f), VfxTexture.Dot, -20f, 0.6f);
                    }
                }
                if (_wave != null)
                {
                    float waveProgress = Mathf.Clamp01(elapsed / 1.1f);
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
                    buffer.Sprite(VfxTexture.Dot, true, center, radius * 2.6f, Alpha(Color, 0.25f * Mathf.Sin(t * Mathf.PI)));
                    for (int i = 0; i < 5; i++)
                    {
                        float local = Mathf.Clamp01(t * 1.4f - i * 0.08f);
                        if (local <= 0f) continue;
                        float x = (i - 2f) * radius * 0.42f;
                        float y = -radius * 0.3f + local * radius * 1.7f + Mathf.Sin(i * 3f + local * 6f) * 8f;
                        Color plus = Alpha(Color.Lerp(Color, Color.white, 0.5f), (1f - local) * Mathf.Clamp01(local * 6f));
                        float size = 6f + (i % 2) * 3f;
                        buffer.Line(center + new Vector2(x, y - size), center + new Vector2(x, y + size), 3f, plus);
                        buffer.Line(center + new Vector2(x - size, y), center + new Vector2(x + size, y), 3f, plus);
                    }
                }
                SimulateParticles(fx, delta);
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_wave != null) CombatVfxLibrary.Release(_wave);
                _wave = null;
            }
        }

        private sealed class AuraActor : Actor
        {
            public float Strength = 1f;
            private VfxShaderImage _sunburst;
            private float _angle;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float elapsed = Elapsed(now);
                float radius = Anchor.Radius;
                if (_sunburst == null)
                {
                    _sunburst = CombatVfxLibrary.Acquire(VfxShader.Sunburst, fx._underLayer);
                    if (_sunburst != null)
                    {
                        _sunburst.Material.SetFloat("_RaySegments", 12f);
                        _sunburst.Material.SetFloat("_RaySharpness", 2.6f);
                        _sunburst.Material.SetFloat("_CoreIntensity", 0.7f);
                        _sunburst.Material.SetFloat("_HoleRadius", 0.18f);
                        _sunburst.Material.SetFloat("_HoleSoftness", 0.12f);
                    }
                }
                _angle += delta * 0.75f;
                float envelope = Mathf.Min(Mathf.Clamp01(elapsed / 0.3f), Mathf.Clamp01((Duration - elapsed) / 0.4f));
                if (_sunburst != null)
                {
                    _sunburst.Rect.anchoredPosition = Anchor.Screen;
                    _sunburst.Rect.sizeDelta = Vector2.one * (radius * 5.4f * (1f + 0.06f * Mathf.Sin(elapsed * 4f)));
                    _sunburst.Material.SetFloat("_Angle", _angle);
                    _sunburst.Material.SetFloat("_Fade", Anchor.Visible ? 1f : 0f);
                    _sunburst.Material.SetColor("_RayColor", Alpha(Color, 0.75f * Strength * envelope));
                }
                if (Anchor.Visible)
                {
                    VfxQuadBuffer buffer = fx._buffer;
                    buffer.Sprite(VfxTexture.Ring, true, Anchor.Screen, radius * (2.3f + 0.15f * Mathf.Sin(elapsed * 5f)), Alpha(Color, 0.7f * envelope));
                    buffer.Sprite(VfxTexture.Dot, true, Anchor.Screen, radius * 2.2f, Alpha(Color, 0.22f * envelope));
                }
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (_sunburst != null) CombatVfxLibrary.Release(_sunburst);
                _sunburst = null;
            }
        }

        private sealed class FocusActor : Actor
        {
            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (!Anchor.Visible) return;
                VfxQuadBuffer buffer = fx._buffer;
                float elapsed = Elapsed(now);
                float envelope = Mathf.Min(BackOut(Mathf.Clamp01(elapsed / 0.3f)), Mathf.Clamp01((Duration - elapsed) / 0.3f));
                float radius = Anchor.Radius * (1.3f + 0.5f * (1f - envelope));
                Vector2 center = Anchor.Screen;
                for (int arc = 0; arc < 2; arc++)
                {
                    float start = elapsed * 90f * (arc == 0 ? 1f : -1f) + arc * 180f;
                    buffer.Arc(center, radius * 1.15f, 6f, start, start + 110f, Alpha(Color, 0.9f * envelope), true);
                }
                buffer.Sprite(VfxTexture.Dot, true, center, radius * 2f, Alpha(Color, 0.2f * envelope));
            }
        }

        private sealed class ShockwaveActor : Actor
        {
            public float Waves = 3f;
            private VfxShaderImage _wave;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (_wave == null)
                {
                    _wave = CombatVfxLibrary.Acquire(VfxShader.Shockwave, fx._underLayer);
                    if (_wave != null)
                    {
                        _wave.Material.SetColor("_Color", Color);
                        _wave.Material.SetColor("_CoreColor", Color.Lerp(Color, Color.white, 0.6f));
                        _wave.Material.SetFloat("_WaveCount", Waves);
                        _wave.Material.SetFloat("_WaveDelay", 0.16f);
                        _wave.Rect.sizeDelta = Vector2.one * (Anchor.Radius * 4.2f);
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
                        _image.Material.SetFloat("_InnerRadius", 0.55f);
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

        private sealed class ScreenFlashActor : Actor
        {
            public float Peak = 0.3f;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                float t = Progress(now);
                float alpha = Peak * (1f - t) * (1f - t);
                Rect rect = fx._root.rect;
                fx._buffer.Sprite(VfxTexture.Dot, true, rect.center, new Vector2(rect.width * 1.9f, rect.height * 1.9f), Alpha(Color, alpha), 0f);
            }
        }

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
                    for (int i = 0; i < 18; i++)
                    {
                        Vector2 direction = VfxQuadBuffer.Polar(Random.Range(0f, 360f));
                        Color shard = Color.Lerp(new Color(0.12f, 0.02f, 0.03f, 1f), Color, Random.value * 0.6f);
                        Emit(center + direction * (radius * Random.Range(0.2f, 0.8f)), direction * Random.Range(80f, 260f) + Vector2.up * 90f,
                            Random.Range(0.7f, 1.3f), Random.Range(7f, 15f), shard, VfxTexture.Solid, 620f, 0.6f, false, false, Random.Range(-500f, 500f));
                    }
                    for (int i = 0; i < 10; i++)
                    {
                        Emit(center + Random.insideUnitCircle * radius * 0.6f, new Vector2(Random.Range(-20f, 20f), Random.Range(40f, 110f)),
                            Random.Range(0.8f, 1.4f), Random.Range(18f, 36f), Alpha(Color, 0.6f), VfxTexture.Dot, -10f, 0.8f);
                    }
                }
                if (Anchor.Visible)
                {
                    float collapse = Mathf.Clamp01(elapsed / 0.7f);
                    buffer.Sprite(VfxTexture.Ring, true, center, radius * Mathf.Lerp(3.6f, 0.9f, EaseOut(collapse)), Alpha(Color, 0.9f * (1f - collapse * 0.5f)));
                    buffer.Sprite(VfxTexture.Dot, true, center, radius * 2.8f, Alpha(Color, 0.4f * Mathf.Clamp01(1f - elapsed / 1.2f)));
                    float cross = Mathf.Clamp01(elapsed / 0.35f);
                    float size = radius * 0.7f * BackOut(cross);
                    float fade = Mathf.Clamp01((Duration - elapsed) / 0.5f);
                    buffer.Line(center + new Vector2(-size, -size), center + new Vector2(size, size), 6f, Alpha(Color, fade));
                    buffer.Line(center + new Vector2(-size, size), center + new Vector2(size, -size), 6f, Alpha(Color, fade));
                }
                SimulateParticles(fx, delta);
            }
        }

        private sealed class LabelActor : Actor
        {
            public Text Text;
            public int Lane;
            public float Size;
            public Vector2 Placement;
            public bool Placed;

            public override void Draw(CombatFeedbackVfx fx, float now, float delta)
            {
                if (Text == null) return;
                float elapsed = Elapsed(now);
                float t = Progress(now);
                bool visible = Anchor.Visible;
                if (Text.gameObject.activeSelf != visible) Text.gameObject.SetActive(visible);
                if (!visible) return;
                float pop = BackOut(Mathf.Clamp01(elapsed / 0.32f));
                float scale = Mathf.Lerp(1.9f, 1f, pop);
                float exit = Mathf.Clamp01((t - 0.68f) / 0.32f);
                float rise = 12f * Smooth(Mathf.Clamp01(t / 0.68f)) + 46f * EaseOut(exit);
                float alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.08f), 1f - Smooth(exit));
                Vector2 preferred = Anchor.Screen + new Vector2(0f, -Anchor.Radius - 30f - Lane * (Size * 1.35f));
                Vector2 target = Placed ? Placement : preferred;
                Text.rectTransform.anchoredPosition = target + new Vector2(0f, rise);
                Text.rectTransform.localScale = Vector3.one * scale;
                Color color = Color;
                color.a = alpha;
                Text.color = color;
                Outline outline = Text.GetComponent<Outline>();
                if (outline != null)
                {
                    Color shadow = outline.effectColor;
                    shadow.a = 0.96f * alpha;
                    outline.effectColor = shadow;
                }
                if (Placed && (Placement - preferred).sqrMagnitude > 36f)
                {
                    Vector2 from = Anchor.Screen + Vector2.down * (Anchor.Radius * 0.7f);
                    fx._buffer.Line(from, new Vector2(Placement.x, Placement.y + Size * 0.6f + rise), 1.5f, Alpha(Color, 0.45f * alpha));
                }
            }

            public override void Dispose(CombatFeedbackVfx fx)
            {
                if (Text != null) UnityEngine.Object.Destroy(Text.gameObject);
                Text = null;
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
        private readonly List<CombatVfxGraphic> _graphics = new List<CombatVfxGraphic>();
        private CombatController _controller;
        private RectTransform _root;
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
        /// <summary>Show the already selected target(s) before opening the dice stage.</summary>
        public IEnumerator Telegraph(CombatantState source, IReadOnlyList<HeroCombatantState> targets, string purpose)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            var beat = new Beat { Kind = BeatKind.Telegraph, Source = source, Duration = CombatPacing.Telegraph, Label = "telegraph" };
            beat.Build = b =>
            {
                Color color = source is BossCombatantState ? AttackColor : HeroColor;
                Anchor origin = Capture(source);
                int count = targets?.Count ?? 0;
                string targetName = count == 1 ? Name(targets[0]) : count > 1 ? "TODOS LOS PECADORES" : "PREPARA SU HABILIDAD";
                At(b, 0f, () =>
                {
                    _announcer.Caption($"{Name(source)}  →  {targetName}", string.IsNullOrWhiteSpace(purpose) ? "Objetivo señalado" : purpose,
                        color, CombatPacing.Telegraph + 0.3f);
                    if (origin != null)
                    {
                        Add(new AuraActor { Anchor = origin, Color = color, Duration = CombatPacing.Telegraph, Strength = 0.8f });
                        Visual(source)?.Flash(Color.Lerp(color, Color.white, 0.3f), 0.5f, 0.7f);
                    }
                    _cameraShake?.Punch(-1.6f, 0.5f);
                    for (int i = 0; i < count; i++)
                    {
                        Anchor target = Capture(targets[i]);
                        if (target == null) continue;
                        Add(new ReticleActor { Anchor = target, Color = color, Duration = CombatPacing.Telegraph, BlockUntil = CombatPacing.Telegraph });
                        AddLabel(target, "OBJETIVO", color, CombatPacing.Telegraph, 20, false);
                        if (origin != null) Add(new AimActor { Anchor = origin, Target = target, Color = color, Duration = CombatPacing.Telegraph });
                    }
                });
                At(b, 0.12f, () => _cameraShake?.Shake(0.18f, 0.35f));
            };
            Enqueue(beat);
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
        }

        /// <summary>Finish the projectile flight before the controller commits damage.</summary>
        public IEnumerator Travel(CombatantState source, IReadOnlyList<HeroCombatantState> targets)
        {
            if (!isActiveAndEnabled) yield break;
            EnsureView();
            int generation = _generation;
            var beat = new Beat { Kind = BeatKind.Travel, Source = source, Duration = CombatPacing.Travel, Label = "travel" };
            beat.Build = b =>
            {
                Color color = source is BossCombatantState ? AttackColor : HeroColor;
                Anchor origin = Capture(source);
                At(b, 0f, () =>
                {
                    if (origin == null) return;
                    Visual(source)?.Flash(Color.Lerp(color, Color.white, 0.4f), 0.35f, 0.8f);
                    for (int i = 0; i < (targets?.Count ?? 0); i++)
                    {
                        Anchor target = Capture(targets[i]);
                        if (target == null) continue;
                        if (i == 0) Visual(source)?.Lunge(target.World - origin.World, 0.45f, CombatPacing.Travel + 0.2f);
                        Add(new ProjectileActor
                        {
                            Anchor = origin, Target = target, Color = color, Travel = CombatPacing.Travel,
                            Duration = CombatPacing.Travel + 0.6f, BlockUntil = CombatPacing.Travel, Heavy = source is BossCombatantState
                        });
                    }
                });
            };
            Enqueue(beat);
            _lastTravelSource = source;
            _lastTravelAt = float.MaxValue;
            while (isActiveAndEnabled && generation == _generation && !beat.Finished) yield return null;
            _lastTravelAt = _clock;
        }

        /// <summary>The player accepted a roll: anticipate before the events resolve it.</summary>
        public void PresentRollCommitted(PendingRoll pending)
        {
            if (!isActiveAndEnabled || pending == null || pending.Actor == null) return;
            EnsureView();
            HeroCombatantState actor = pending.Actor;
            string purpose = pending.Purpose ?? "Acción";
            int total = pending.Roll != null ? pending.Roll.Total : 0;
            string notation = pending.Roll != null ? pending.Roll.Spec.Notation.ToUpperInvariant() : string.Empty;
            var beat = new Beat { Kind = BeatKind.WindUp, Source = actor, Duration = CombatPacing.WindUp, Label = "windup" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    _announcer.Caption($"{Name(actor)}  ·  {purpose.ToUpperInvariant()}", $"Tirada {total}  ·  {notation}", HeroColor, CombatPacing.WindUp + CombatPacing.Travel + 0.4f);
                    Anchor origin = Capture(actor);
                    if (origin == null) return;
                    Add(new AuraActor { Anchor = origin, Color = HeroColor, Duration = CombatPacing.WindUp + 0.3f, Strength = 1f });
                    AddLabel(origin, $"TIRADA {total}", HeroColor, CombatPacing.WindUp + 0.9f, 26, true);
                    CombatantVisualFx visual = Visual(actor);
                    visual?.Flash(Color.Lerp(HeroColor, Color.white, 0.4f), 0.5f, 0.8f);
                    visual?.Hop(0.28f, 0.45f);
                });
            };
            Enqueue(beat);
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
                case CombatEventType.Item: EnqueueItem(combatEvent); break;
                case CombatEventType.Victory:
                case CombatEventType.Defeat: EnqueueOutcome(combatEvent); break;
            }
        }

        public void ShowMessage(string message, Color color, float duration = 0f)
        {
            if (!isActiveAndEnabled || string.IsNullOrWhiteSpace(message)) return;
            EnsureView();
            _announcer.Caption(message, null, color, duration > 0f ? duration : CombatPacing.Caption);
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
            _queue.Clear();
            _current = null;
            _lastQueued = null;
            _hitStop = 0f;
            _lastTravelSource = null;
            _buffer.Clear();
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
            PerformanceFrameBudget.RequestFullRate();
            RefreshAnchors();
            AdvanceBeats();
            _buffer.Clear();
            for (int i = _actors.Count - 1; i >= 0; i--)
            {
                Actor actor = _actors[i];
                if (actor.IsFinished(_clock))
                {
                    actor.Dispose(this);
                    _actors.RemoveAt(i);
                    if (actor is LabelActor label) _labels.Remove(label);
                    continue;
                }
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
            PerformanceFrameBudget.RequestFullRate(beat.Duration + 0.2f);
        }

        private void Enqueue(Beat beat)
        {
            beat.Frame = Time.frameCount;
            _queue.Enqueue(beat);
            _lastQueued = beat;
            PerformanceFrameBudget.RequestFullRate(beat.Duration + 0.2f);
        }

        private static void At(Beat beat, float time, Action action)
        {
            beat.Steps.Add(new Step { At = time, Action = action });
        }

        private Beat FindMergeable(BeatKind kind, CombatantState source)
        {
            Beat candidate = _lastQueued;
            if (candidate == null || candidate.Started || candidate.Kind != kind) return null;
            if (candidate.Frame != Time.frameCount || candidate.Source != source) return null;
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
            beat = new Beat { Kind = BeatKind.Damage, Source = combatEvent.Source, Label = "damage" };
            beat.Events.Add(combatEvent);
            HoldStatus(combatEvent.Target);
            bool fromTravel = combatEvent.Source is BossCombatantState && _lastTravelSource == combatEvent.Source
                              && (_lastTravelAt == float.MaxValue || _clock - _lastTravelAt < 2.5f);
            bool selfHit = combatEvent.Source == null || combatEvent.Source == combatEvent.Target;
            bool projectile = !fromTravel && !selfHit;
            float impactAt = projectile ? CombatPacing.Travel : fromTravel ? 0.02f : 0.15f;
            beat.Duration = impactAt + CombatPacing.ImpactHold;
            beat.Build = b => BuildDamage(b, projectile, impactAt);
            Enqueue(beat);
        }

        private void BuildDamage(Beat beat, bool projectile, float impactAt)
        {
            CombatantState source = beat.Source;
            bool heroSource = source is HeroCombatantState;
            Color sourceColor = heroSource ? HeroColor : AttackColor;
            Anchor origin = Capture(source);
            if (projectile && origin != null)
            {
                At(beat, 0f, () =>
                {
                    Visual(source)?.Flash(Color.Lerp(sourceColor, Color.white, 0.4f), 0.4f, 0.8f);
                    for (int i = 0; i < beat.Events.Count; i++)
                    {
                        Anchor target = Capture(beat.Events[i].Target);
                        if (target == null) continue;
                        if (i == 0) Visual(source)?.Lunge(target.World - origin.World, 0.5f, CombatPacing.Travel + 0.25f);
                        Add(new ProjectileActor
                        {
                            Anchor = origin, Target = target, Color = sourceColor, Travel = CombatPacing.Travel,
                            Duration = CombatPacing.Travel + 0.6f, BlockUntil = CombatPacing.Travel, Heavy = !heroSource
                        });
                    }
                });
            }

            At(beat, impactAt, () =>
            {
                int totalDamage = 0;
                float strongest = 0f;
                for (int i = 0; i < beat.Events.Count; i++)
                {
                    CombatEvent hit = beat.Events[i];
                    PresentHit(hit, source, out float magnitude);
                    totalDamage += hit.Amount;
                    strongest = Mathf.Max(strongest, magnitude);
                }
                if (totalDamage > 0)
                {
                    _hitStop = CombatPacing.HitStop * (0.6f + 0.6f * strongest);
                    _cameraShake?.Shake(0.28f + 0.55f * strongest, 0.42f + 0.25f * strongest);
                    Add(new ScreenFlashActor { Color = source is BossCombatantState ? AttackColor : HeroColor, Peak = 0.07f + 0.13f * strongest, Duration = 0.22f });
                }
                else
                {
                    _cameraShake?.Shake(0.14f, 0.3f);
                }
                _announcer.Caption(DamageTitle(beat), DamageDetail(beat), totalDamage > 0 ? AttackColor : BlockColor, CombatPacing.ImpactHold + 0.5f);
            });
        }

        private void PresentHit(CombatEvent hit, CombatantState source, out float magnitude)
        {
            magnitude = 0f;
            Anchor target = Capture(hit.Target);
            bool defended = hit.PreventedByImmunity || (hit.Amount <= 0 && hit.AbsorbedAmount > 0);
            int reference = hit.Target != null ? Mathf.Max(1, hit.Target.MaxHealth) : 20;
            magnitude = Mathf.Clamp01(hit.Amount / (reference * 0.45f));
            ReleaseStatus(hit.Target);
            if (target == null) return;
            CombatantVisualFx visual = Visual(hit.Target);
            if (hit.Amount > 0)
            {
                Add(new ImpactActor { Anchor = target, Color = AttackColor, Duration = 1.1f, BlockUntil = 0.45f, Magnitude = magnitude });
                visual?.Flash(Color.Lerp(Color.white, AttackColor, 0.35f), 0.45f, 1f);
                visual?.Shake(0.08f + 0.16f * magnitude, 0.42f);
                AddLabel(target, $"−{hit.Amount} PV", AttackColor, CombatPacing.FloatingValue, 38, true);
                if (hit.AbsorbedAmount > 0)
                {
                    Add(new ShieldActor { Anchor = target, Color = ShieldColor, Duration = 1f, Hit = true });
                    AddLabel(target, $"ESCUDO −{hit.AbsorbedAmount}", ShieldColor, CombatPacing.FloatingValue, 24, true);
                }
            }
            else if (hit.PreventedByImmunity)
            {
                Add(new ShieldActor { Anchor = target, Color = BlockColor, Duration = 1.3f, BlockUntil = 0.4f, Hit = true });
                visual?.Flash(BlockColor, 0.4f, 0.6f);
                AddLabel(target, "INMUNE", BlockColor, CombatPacing.FloatingValue, 34, true);
            }
            else if (defended)
            {
                Add(new ShieldActor { Anchor = target, Color = ShieldColor, Duration = 1.3f, BlockUntil = 0.4f, Hit = true });
                visual?.Flash(ShieldColor, 0.4f, 0.7f);
                visual?.Shake(0.05f, 0.3f);
                AddLabel(target, $"BLOQUEADO  −{hit.AbsorbedAmount} ESC", ShieldColor, CombatPacing.FloatingValue, 30, true);
            }
            else
            {
                Add(new FocusActor { Anchor = target, Color = NeutralColor, Duration = 0.9f });
                AddLabel(target, "SIN DAÑO", NeutralColor, CombatPacing.FloatingValue, 30, true);
            }
        }

        private void EnqueueValue(CombatEvent combatEvent, BeatKind kind)
        {
            Beat beat = FindMergeable(kind, combatEvent.Source);
            if (beat != null)
            {
                beat.Events.Add(combatEvent);
                HoldStatus(combatEvent.Target);
                return;
            }
            beat = new Beat { Kind = kind, Source = combatEvent.Source, Label = kind.ToString() };
            beat.Events.Add(combatEvent);
            HoldStatus(combatEvent.Target);
            bool transfer = combatEvent.Source != null && combatEvent.Source != combatEvent.Target;
            float applyAt = transfer ? 0.5f : 0.1f;
            beat.Duration = applyAt + CombatPacing.ImpactHold * 0.9f;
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
                    Visual(source)?.Flash(Color.Lerp(color, Color.white, 0.4f), 0.4f, 0.7f);
                    Visual(source)?.Hop(0.16f, 0.4f);
                    for (int i = 0; i < beat.Events.Count; i++)
                    {
                        Anchor target = Capture(beat.Events[i].Target);
                        if (target != null && target != origin)
                            Add(new TransferActor { Anchor = origin, Target = target, Color = color, Duration = applyAt + 0.15f, BlockUntil = applyAt });
                    }
                });
            }
            At(beat, applyAt, () =>
            {
                for (int i = 0; i < beat.Events.Count; i++)
                {
                    CombatEvent change = beat.Events[i];
                    ReleaseStatus(change.Target);
                    Anchor target = Capture(change.Target);
                    if (target == null) continue;
                    CombatantVisualFx visual = Visual(change.Target);
                    visual?.Flash(Color.Lerp(color, Color.white, 0.35f), 0.5f, 0.8f);
                    visual?.Hop(0.14f, 0.5f);
                    if (heal)
                    {
                        Add(new HealActor { Anchor = target, Color = color, Duration = 1.6f, BlockUntil = 0.5f });
                        AddLabel(target, change.Amount > 0 ? $"+{change.Amount} PV" : "PV AL MÁXIMO", color,
                            CombatPacing.FloatingValue, change.Amount > 0 ? 36 : 26, true);
                    }
                    else
                    {
                        Add(new ShieldActor { Anchor = target, Color = color, Duration = 1.5f, BlockUntil = 0.5f });
                        AddLabel(target, $"+{change.Amount} ESC", color, CombatPacing.FloatingValue, 36, true);
                    }
                }
                _cameraShake?.Shake(0.1f, 0.25f);
                _announcer.Caption(ValueTitle(beat, heal), ValueDetail(beat, heal), color, CombatPacing.ImpactHold + 0.5f);
            });
        }

        private void EnqueueDeath(CombatEvent combatEvent)
        {
            var beat = new Beat { Kind = BeatKind.Generic, Source = combatEvent.Target, Duration = CombatPacing.Announcement, Label = "death" };
            HoldStatus(combatEvent.Target);
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    ReleaseStatus(combatEvent.Target);
                    _announcer.Announce(Name(combatEvent.Target) + " HA CAÍDO", "Fuera del combate", DeathColor, CombatPacing.Announcement, false);
                    Add(new VignetteActor { Color = new Color(0.45f, 0f, 0.02f, 1f), Peak = 0.75f, Duration = CombatPacing.Announcement });
                    Anchor target = Capture(combatEvent.Target);
                    if (target == null) return;
                    Add(new DeathActor { Anchor = target, Color = DeathColor, Duration = 1.8f, BlockUntil = 1.2f });
                    AddLabel(target, "CAÍDO", DeathColor, CombatPacing.Announcement, 34, true);
                    CombatantVisualFx visual = Visual(combatEvent.Target);
                    visual?.Flash(DeathColor, 0.5f, 1f);
                    visual?.Shake(0.22f, 0.6f);
                    visual?.SetTint(new Color(0.05f, 0.02f, 0.03f), 0.85f, 1.2f);
                    _cameraShake?.Shake(0.55f, 0.6f);
                });
            };
            Enqueue(beat);
        }

        private void EnqueueAbility(CombatEvent combatEvent)
        {
            CombatantState source = combatEvent.Source;
            bool bonus = combatEvent.Target != null && combatEvent.Amount > 0;
            var beat = new Beat { Kind = BeatKind.Cast, Source = source, Duration = bonus ? CombatPacing.Cast * 0.9f : CombatPacing.Cast, Label = "ability" };
            beat.Build = b =>
            {
                Color color = source is BossCombatantState ? AttackColor : HeroColor;
                At(b, 0f, () =>
                {
                    if (bonus)
                    {
                        Anchor target = Capture(combatEvent.Target);
                        _announcer.Caption($"{Name(combatEvent.Target)}  ·  +{combatEvent.Amount} AL PRÓXIMO ATAQUE", combatEvent.Message, color, CombatPacing.Cast + 0.6f);
                        if (target == null) return;
                        Add(new FocusActor { Anchor = target, Color = color, Duration = CombatPacing.Cast });
                        AddLabel(target, $"+{combatEvent.Amount} ATAQUE", color, CombatPacing.FloatingValue, 30, true);
                        Visual(combatEvent.Target)?.Flash(color, 0.45f, 0.7f);
                        return;
                    }
                    string ability = AbilityName(source);
                    _announcer.Caption($"{Name(source)} USA {ability.ToUpperInvariant()}", combatEvent.Message, color, CombatPacing.Cast + 0.6f);
                    Anchor origin = Capture(source);
                    if (origin == null) return;
                    Add(new AuraActor { Anchor = origin, Color = color, Duration = CombatPacing.Cast, BlockUntil = CombatPacing.Cast * 0.6f, Strength = 1.2f });
                    Add(new ShockwaveActor { Anchor = origin, Color = color, Duration = 1.1f, Waves = 2f });
                    CombatantVisualFx visual = Visual(source);
                    visual?.Flash(Color.Lerp(color, Color.white, 0.5f), 0.6f, 1f);
                    visual?.Hop(0.32f, 0.55f);
                    _cameraShake?.Punch(-1.2f, 0.45f);
                });
            };
            Enqueue(beat);
        }

        private void EnqueuePhase(CombatEvent combatEvent)
        {
            var beat = new Beat { Kind = BeatKind.Generic, Source = combatEvent.Source, Duration = CombatPacing.Announcement, Label = "phase" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    _announcer.Announce(Name(combatEvent.Source) + "  ·  NUEVA FASE", combatEvent.Message, AttackColor, CombatPacing.Announcement);
                    Add(new VignetteActor { Color = new Color(0.5f, 0.02f, 0.02f, 1f), Peak = 0.7f, Duration = CombatPacing.Announcement });
                    Anchor origin = Capture(combatEvent.Source);
                    if (origin == null) return;
                    Add(new ShockwaveActor { Anchor = origin, Color = AttackColor, Duration = 1.4f, Waves = 3f });
                    Add(new AuraActor { Anchor = origin, Color = AttackColor, Duration = CombatPacing.Announcement, Strength = 1.2f });
                    CombatantVisualFx visual = Visual(combatEvent.Source);
                    visual?.Flash(Color.Lerp(AttackColor, Color.white, 0.4f), 0.8f, 1f);
                    visual?.Shake(0.25f, 0.8f);
                    _cameraShake?.Shake(0.7f, 0.8f);
                    _cameraShake?.Punch(-2.5f, 0.7f);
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
            var beat = new Beat { Kind = BeatKind.Turn, Source = actor, Duration = boss ? CombatPacing.Announcement : CombatPacing.Announcement * 0.85f, Label = "turn" };
            beat.Build = b => BuildTurn(b, actor, boss, null);
            Enqueue(beat);
        }

        private void BuildTurn(Beat beat, CombatantState actor, bool boss, string titleOverride)
        {
            At(beat, 0f, () =>
            {
                Color color = boss ? AttackColor : HeroColor;
                string title = titleOverride ?? ("TURNO DE " + Name(actor));
                _announcer.Announce(title, TurnSubtitle(actor, boss), color, beat.Duration);
                Anchor origin = Capture(actor);
                if (origin == null) return;
                Add(new AuraActor { Anchor = origin, Color = color, Duration = beat.Duration, Strength = boss ? 1f : 0.9f });
                CombatantVisualFx visual = Visual(actor);
                visual?.Flash(Color.Lerp(color, Color.white, 0.5f), 0.6f, 0.7f);
                visual?.Hop(boss ? 0.2f : 0.3f, 0.5f);
                if (boss)
                {
                    Add(new VignetteActor { Color = new Color(0.4f, 0f, 0.02f, 1f), Peak = 0.5f, Duration = beat.Duration });
                    _cameraShake?.Shake(0.3f, 0.5f);
                }
            });
        }

        private void EnqueueRound(CombatEvent combatEvent)
        {
            var beat = new Beat { Kind = BeatKind.Round, Source = null, Duration = CombatPacing.Announcement, Label = "round" };
            int round = combatEvent.Round;
            beat.Build = b =>
            {
                CombatEvent turn = default;
                bool hasTurn = false;
                for (int i = 0; i < b.Events.Count; i++)
                    if (b.Events[i].Type == CombatEventType.Turn) { turn = b.Events[i]; hasTurn = true; }
                if (hasTurn && turn.Source != null)
                {
                    BuildTurn(b, turn.Source, turn.Source is BossCombatantState, $"RONDA {round}  ·  TURNO DE {Name(turn.Source)}");
                    return;
                }
                At(b, 0f, () => _announcer.Announce($"RONDA {round}", "Nuevas casillas especiales en el tablero", NeutralColor, b.Duration));
            };
            Enqueue(beat);
        }

        private void EnqueueMovement(CombatEvent combatEvent)
        {
            CombatantState mover = combatEvent.Target ?? combatEvent.Source;
            var beat = new Beat { Kind = BeatKind.Generic, Source = mover, Duration = 0.5f, Label = "move" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    _announcer.Caption(Name(mover) + " SE MUEVE", combatEvent.Message, HeroColor, CombatPacing.Caption * 0.7f);
                    Anchor target = Capture(mover);
                    if (target != null) Add(new FocusActor { Anchor = target, Color = HeroColor, Duration = 1.1f });
                });
            };
            Enqueue(beat);
        }

        private void EnqueueSlotEffect(CombatEvent combatEvent)
        {
            if (combatEvent.Target == null) return;
            var beat = new Beat { Kind = BeatKind.Cast, Source = combatEvent.Target, Duration = CombatPacing.Cast, Label = "slot" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    Anchor target = Capture(combatEvent.Target);
                    string title = combatEvent.Amount > 0
                        ? $"{Name(combatEvent.Target)}  ·  +{combatEvent.Amount} A LA PRÓXIMA TIRADA"
                        : Name(combatEvent.Target) + " ACTIVA UNA CASILLA ESPECIAL";
                    _announcer.Caption(title, combatEvent.Message, UtilityColor, CombatPacing.Cast + 0.8f);
                    if (target == null) return;
                    Add(new ShockwaveActor { Anchor = target, Color = UtilityColor, Duration = 1.2f, Waves = 2f });
                    Add(new FocusActor { Anchor = target, Color = UtilityColor, Duration = CombatPacing.Cast });
                    if (combatEvent.Amount > 0)
                        AddLabel(target, $"+{combatEvent.Amount} TIRADA", UtilityColor, CombatPacing.FloatingValue, 30, true);
                    CombatantVisualFx visual = Visual(combatEvent.Target);
                    visual?.Flash(Color.Lerp(UtilityColor, Color.white, 0.4f), 0.5f, 0.8f);
                    visual?.Hop(0.2f, 0.45f);
                });
            };
            Enqueue(beat);
        }

        private void EnqueueItem(CombatEvent combatEvent)
        {
            CombatantState focus = combatEvent.Target ?? combatEvent.Source;
            var beat = new Beat { Kind = BeatKind.Cast, Source = focus, Duration = CombatPacing.Cast * 0.85f, Label = "item" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    _announcer.Caption("OBJETO", combatEvent.Message, UtilityColor, CombatPacing.Cast + 0.8f);
                    Anchor target = Capture(focus);
                    if (target == null) return;
                    Add(new FocusActor { Anchor = target, Color = UtilityColor, Duration = CombatPacing.Cast });
                    Add(new ShockwaveActor { Anchor = target, Color = UtilityColor, Duration = 1f, Waves = 1f });
                    Visual(focus)?.Flash(Color.Lerp(UtilityColor, Color.white, 0.4f), 0.45f, 0.7f);
                });
            };
            Enqueue(beat);
        }

        private void EnqueueOutcome(CombatEvent combatEvent)
        {
            bool victory = combatEvent.Type == CombatEventType.Victory;
            var beat = new Beat { Kind = BeatKind.Generic, Duration = CombatPacing.Outcome, Label = "outcome" };
            beat.Build = b =>
            {
                At(b, 0f, () =>
                {
                    Color color = victory ? HeroColor : DeathColor;
                    _announcer.Announce(victory ? "VICTORIA" : "DERROTA",
                        victory ? Name(combatEvent.Target) + " ha sido derrotado" : "Todos los pecadores han caído", color, CombatPacing.Outcome);
                    Add(new VignetteActor { Color = victory ? new Color(0.35f, 0.2f, 0f, 1f) : new Color(0.3f, 0f, 0.02f, 1f), Peak = 0.75f, Duration = CombatPacing.Outcome });
                    Add(new ScreenFlashActor { Color = color, Peak = 0.35f, Duration = 0.5f });
                    _cameraShake?.Shake(victory ? 0.4f : 0.6f, 0.9f);
                    _cameraShake?.Punch(victory ? -3f : 2f, 1.2f);
                });
            };
            Enqueue(beat);
        }

        // ------------------------------------------------------------ text helpers
        private static string DamageTitle(Beat beat)
        {
            CombatEvent first = beat.Events[0];
            if (beat.Events.Count > 1) return Name(beat.Source) + "  →  TODOS LOS PECADORES";
            if (beat.Source == null || beat.Source == first.Target) return Name(first.Target) + " SE HIERE";
            return Name(beat.Source) + "  →  " + Name(first.Target);
        }

        private static string DamageDetail(Beat beat)
        {
            var text = new StringBuilder();
            if (beat.Events.Count == 1)
            {
                CombatEvent hit = beat.Events[0];
                if (hit.PreventedByImmunity) text.Append("Inmune · sin daño");
                else if (hit.Amount > 0) text.Append('−').Append(hit.Amount).Append(" PV");
                else if (hit.AbsorbedAmount > 0) text.Append("Bloqueado por el escudo");
                else text.Append("Sin daño");
                if (hit.AbsorbedAmount > 0 && !hit.PreventedByImmunity) text.Append(" · escudo absorbe ").Append(hit.AbsorbedAmount);
                if (hit.Target != null) text.Append("  ·  ").Append(hit.Target.DisplayName).Append(' ').Append(hit.Target.Health).Append('/').Append(hit.Target.MaxHealth).Append(" PV");
                if (hit.Target != null && hit.Target.Shield > 0) text.Append(" · escudo ").Append(hit.Target.Shield);
                return text.ToString();
            }
            for (int i = 0; i < beat.Events.Count; i++)
            {
                CombatEvent hit = beat.Events[i];
                if (i > 0) text.Append("   ·   ");
                text.Append(hit.Target != null ? hit.Target.DisplayName : "?").Append(' ');
                if (hit.PreventedByImmunity) text.Append("inmune");
                else if (hit.Amount > 0) text.Append('−').Append(hit.Amount);
                else if (hit.AbsorbedAmount > 0) text.Append("bloqueado");
                else text.Append("sin daño");
            }
            return text.ToString();
        }

        private static string ValueTitle(Beat beat, bool heal)
        {
            CombatEvent first = beat.Events[0];
            bool self = beat.Source == null || beat.Source == first.Target;
            if (beat.Events.Count > 1) return Name(beat.Source) + (heal ? " CURA A SUS ALIADOS" : " PROTEGE A SUS ALIADOS");
            if (self) return Name(first.Target) + (heal ? " SE CURA" : " SE PROTEGE");
            return Name(beat.Source) + (heal ? " CURA A " : " PROTEGE A ") + Name(first.Target);
        }

        private static string ValueDetail(Beat beat, bool heal)
        {
            var text = new StringBuilder();
            for (int i = 0; i < beat.Events.Count; i++)
            {
                CombatEvent change = beat.Events[i];
                if (i > 0) text.Append("   ·   ");
                if (beat.Events.Count > 1) text.Append(change.Target != null ? change.Target.DisplayName : "?").Append(' ');
                if (heal && change.Amount <= 0) text.Append("ya al máximo");
                else text.Append('+').Append(change.Amount).Append(heal ? " PV" : " ESC");
                if (change.Target != null)
                {
                    if (heal) text.Append(" (").Append(change.Target.Health).Append('/').Append(change.Target.MaxHealth).Append(" PV)");
                    else text.Append(" (escudo ").Append(change.Target.Shield).Append(')');
                }
            }
            return text.ToString();
        }

        private string TurnSubtitle(CombatantState actor, bool boss)
        {
            if (boss)
            {
                int budget = _controller != null && _controller.Session != null ? _controller.Session.BossActionBudget : 0;
                return budget > 0 ? $"{actor.DisplayName} realizará {budget} {(budget == 1 ? "acción" : "acciones")}" : $"{actor.DisplayName} prepara sus acciones";
            }
            return $"{actor.Health}/{actor.MaxHealth} PV  ·  escudo {actor.Shield}  ·  elige atacar, usar habilidad o mover";
        }

        private static string AbilityName(CombatantState source)
        {
            if (source is HeroCombatantState hero && hero.Definition != null && hero.Definition.Ability != null)
                return hero.Definition.Ability.DisplayName;
            if (source is BossCombatantState boss && boss.Definition != null && !string.IsNullOrWhiteSpace(boss.Definition.TimedAbilityName))
                return boss.Definition.TimedAbilityName;
            return "SU HABILIDAD";
        }

        private static string Name(CombatantState state) => state?.DisplayName?.ToUpperInvariant() ?? "EFECTO";

        // -------------------------------------------------------- actor helpers
        private void Add(Actor actor)
        {
            actor.Started = _clock;
            if (actor.Duration <= 0f) actor.Duration = 1f;
            _actors.Add(actor);
            PerformanceFrameBudget.RequestFullRate(actor.Duration + 0.2f);
        }

        private void AddLabel(Anchor anchor, string text, Color color, float duration, int size, bool floating)
        {
            if (anchor == null || string.IsNullOrWhiteSpace(text)) return;
            int lane = 0;
            for (int i = 0; i < _labels.Count; i++)
                if (_labels[i].Anchor == anchor && _labels[i].Elapsed(_clock) < _labels[i].Duration * 0.6f) lane++;
            Text label = CombatUIFactory.CreateText("CombatValue", _labelLayer, text);
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = false;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(460f, size + 20f);
            Outline outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.01f, 0.02f, 0.96f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            var actor = new LabelActor
            {
                Anchor = anchor, Text = label, Color = color, Duration = duration, Lane = floating ? lane : 0, Size = size,
                BlockUntil = floating ? Mathf.Min(duration, 0.6f) : 0f
            };
            Add(actor);
            _labels.Add(actor);
        }

        private void ArrangeLabels()
        {
            _labelBounds.Clear();
            for (int i = 0; i < _labels.Count; i++)
            {
                LabelActor label = _labels[i];
                if (label.Text == null || !label.Anchor.Visible) continue;
                RectTransform rect = label.Text.rectTransform;
                Vector2 size = new Vector2(label.Text.preferredWidth, label.Text.preferredHeight) + new Vector2(14f, 10f);
                Vector2 preferred = label.Anchor.Screen + new Vector2(0f, -label.Anchor.Radius - 30f - label.Lane * (label.Size * 1.35f));
                if (label.Placed) preferred = label.Placement;
                Rect placement = new Rect(preferred - size * 0.5f, size);
                float bestDistance = float.PositiveInfinity;
                for (int row = 0; row < 6; row++)
                for (int column = -3; column <= 3; column++)
                {
                    Vector2 center = preferred + new Vector2(column * (size.x + 10f), -row * (size.y + 6f));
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
                rect.SetAsLastSibling();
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
            if (target == null) return null;
            if (!_anchors.TryGetValue(target, out Anchor anchor))
            {
                Renderer renderer = target.GetComponent<Renderer>();
                if (renderer == null) renderer = target.GetComponentInChildren<Renderer>();
                anchor = new Anchor { Transform = target, Renderer = renderer, World = renderer != null ? renderer.bounds.center : target.position };
                _anchors[target] = anchor;
            }
            anchor.Combatant = combatant;
            Project(anchor);
            return anchor;
        }

        private void RefreshAnchors()
        {
            foreach (KeyValuePair<Transform, Anchor> pair in _anchors) Project(pair.Value);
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
            if (live) anchor.World = anchor.Renderer != null ? anchor.Renderer.bounds.center : anchor.Transform.position;
            Vector3 screen = _camera.WorldToScreenPoint(anchor.World);
            if (screen.z <= 0f) return;
            Canvas rootCanvas = _canvas.rootCanvas;
            Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, uiCamera, out anchor.Screen);
            anchor.Visible = true;
            if (anchor.Renderer == null || !live) return;
            Bounds bounds = anchor.Renderer.bounds;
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
            anchor.Radius = Mathf.Clamp(Mathf.Max(maximum.x - minimum.x, maximum.y - minimum.y) * 0.6f, 44f, 130f);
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
                _threatVignette.Material.SetFloat("_InnerRadius", 0.72f);
                _threatVignette.Material.SetFloat("_OuterRadius", 1.75f);
                _threatVignette.Image.color = new Color(0.32f, 0f, 0.02f, 1f);
            }
            StretchToRoot(_threatVignette.Rect);
            _threatVignette.Material.SetFloat("_Aspect", _root.rect.width / Mathf.Max(1f, _root.rect.height));
            _threatVignette.Material.SetFloat("_Fade", (0.5f + 0.06f * Mathf.Sin(Time.unscaledTime * 2.2f)) * _threat);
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
                if (_graphics[i] != null) _graphics[i].SetVerticesDirty();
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

            CreateGraphic(VfxTexture.Solid, false);
            CreateGraphic(VfxTexture.Dot, false);
            CreateGraphic(VfxTexture.Ring, true);
            CreateGraphic(VfxTexture.Dot, true);
            CreateGraphic(VfxTexture.Spark, true);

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

        private void CreateGraphic(VfxTexture texture, bool additive)
        {
            var obj = new GameObject($"Layer_{texture}_{(additive ? "Add" : "Blend")}", typeof(RectTransform), typeof(CanvasRenderer), typeof(CombatVfxGraphic));
            obj.transform.SetParent(_strokeLayer, false);
            Stretch((RectTransform)obj.transform);
            CombatVfxGraphic graphic = obj.GetComponent<CombatVfxGraphic>();
            graphic.Buffer = _buffer;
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
