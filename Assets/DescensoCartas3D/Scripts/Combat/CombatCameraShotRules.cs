using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>Which authored shot the camera should be on.</summary>
    public enum CameraShotKind
    {
        /// <summary>The Main Camera pose saved in the scene: placing cards before READY.</summary>
        Preparation,
        /// <summary>Planning view of the whole table (Plano_Mesa), optionally leaning towards the active hero.</summary>
        Table,
        /// <summary>Top-down view of the whole board (Plano_Tactico) to choose where to move.</summary>
        Tactical,
        /// <summary>The boss and the rows around it (Plano_Jefe).</summary>
        Boss,
        /// <summary>Close shot of one combatant: the PlanoFoco of its card, or Plano_Jefe for the boss.</summary>
        Focus,
        /// <summary>Between the boss shot and the focus of its single victim.</summary>
        TwoShot,
        /// <summary>Victory or defeat (Plano_Final).</summary>
        Outcome,
        /// <summary>Close shot of a place on the board: a slot that is becoming special.</summary>
        Place,
        /// <summary>Keep whatever shot is on: the gaps between the boss's actions.</summary>
        Hold
    }

    /// <summary>A shot to go to, and for whom.</summary>
    public readonly struct CameraShotRequest
    {
        public CameraShotRequest(CameraShotKind kind, CombatantState subject = null, CombatantState partner = null, float blendSeconds = -1f,
            bool fromBeat = false, Transform place = null)
        {
            Kind = kind;
            Subject = subject;
            Partner = partner;
            BlendSeconds = blendSeconds;
            FromBeat = fromBeat;
            Place = place;
        }

        public CameraShotKind Kind { get; }
        /// <summary>Who the shot is about: the focused combatant, the hero the table leans to, the victim of a two-shot.</summary>
        public CombatantState Subject { get; }
        /// <summary>The other side of a two-shot (the boss).</summary>
        public CombatantState Partner { get; }
        /// <summary>The place a <see cref="CameraShotKind.Place"/> shot looks at (a board slot).</summary>
        public Transform Place { get; }
        /// <summary>Seconds of the transition into this shot; negative uses the shot's own value.</summary>
        public float BlendSeconds { get; }
        /// <summary>Asked for by a presentation beat (changes at once) rather than by the phase (waits a moment).</summary>
        public bool FromBeat { get; }
        public bool HasBlendOverride => BlendSeconds >= 0f;

        public bool SameShot(in CameraShotRequest other)
            => Kind == other.Kind && Subject == other.Subject && Partner == other.Partner && Place == other.Place;

        public override string ToString()
        {
            string who = Subject != null ? " " + Subject.DisplayName : string.Empty;
            return Kind + who;
        }
    }

    /// <summary>Switches of the director, mirrored from its Inspector.</summary>
    public struct CameraDirectorOptions
    {
        /// <summary>Close shot of a hero's card while "TURNO DE …" plays.</summary>
        public bool FocusTurnCard;
        /// <summary>Top-down view while a hero chooses where to move.</summary>
        public bool TacticalOnMove;
        /// <summary>Follow the heroes' wind-up, impacts, heals, shields and slots.</summary>
        public bool FollowHeroActions;
        /// <summary>Follow the boss: its turn, its aim, its projectile and its impacts.</summary>
        public bool FollowBoss;
        /// <summary>Accessibility: ignore every action shot and only move between the phase shots.</summary>
        public bool ReducedMotion;
        /// <summary>Visit each slot while it becomes special (start of combat, new boss phase).</summary>
        public bool FocusSlotSpawns;
        /// <summary>
        /// Close shots of the boss (its turn, its aim, the hits it takes). Off, the boss acts on the whole table:
        /// a shot centred on it pushes the back row of the bottom section under the title card.
        /// </summary>
        public bool BossCloseUps;

        public static CameraDirectorOptions Everything => new CameraDirectorOptions
        {
            FocusTurnCard = true, TacticalOnMove = true, FollowHeroActions = true, FollowBoss = true, FocusSlotSpawns = true,
            BossCloseUps = true
        };
    }

    /// <summary>Everything the shot choice depends on, read from the session and the presentation each frame.</summary>
    public struct CameraDirectorContext
    {
        public bool HasSession;
        public CombatPhase Phase;
        public CombatantState CurrentHero;
        /// <summary>The player pressed the tactical key in this phase: top-down while planning, back to the table while moving.</summary>
        public bool ManualTactical;
        /// <summary>The player is holding a card to place it (before READY): the same top-down view as moving.</summary>
        public bool HoldingCard;
        public bool HasBeat;
        public CombatBeatInfo Beat;
        public CameraDirectorOptions Options;
        /// <summary>Flight time of a hero's projectile, so the camera lands on the boss with the impact.</summary>
        public float ProjectileSeconds;
    }

    /// <summary>
    /// The camera grammar of the combat, as a pure function: given the phase and the beat on screen,
    /// which shot to be on. Phase shots are where the player plans (they show every slot); beat
    /// shots underline an action for as long as it plays and are never needed to read the board.
    /// </summary>
    public static class CombatCameraShotRules
    {
        public static CameraShotRequest Select(in CameraDirectorContext context)
        {
            // Special slots are dealt before READY too: the camera visits each one as it appears.
            if (context.HasBeat && context.Beat.Kind == CombatBeatKind.SlotSpawn && context.Beat.Place != null
                && context.Options.FocusSlotSpawns && !context.Options.ReducedMotion)
                return new CameraShotRequest(CameraShotKind.Place, fromBeat: true, place: context.Beat.Place);
            if (!context.HasSession || context.Phase == CombatPhase.Preparation) return PreparationShot(context);
            if (context.HasBeat && TryBeatShot(context, out CameraShotRequest beat)) return beat;
            return PhaseShot(context);
        }

        /// <summary>The shot for the phase alone, ignoring any beat: where the camera rests when nothing is playing.</summary>
        public static CameraShotRequest PhaseShot(in CameraDirectorContext context)
        {
            if (!context.HasSession) return PreparationShot(context);
            CameraDirectorOptions options = context.Options;
            switch (context.Phase)
            {
                case CombatPhase.Preparation:
                    return PreparationShot(context);
                case CombatPhase.Victory:
                case CombatPhase.Defeat:
                    return new CameraShotRequest(CameraShotKind.Outcome);
                case CombatPhase.BossTurn:
                    if (!options.FollowBoss) return new CameraShotRequest(CameraShotKind.Table);
                    return new CameraShotRequest(options.ReducedMotion ? CameraShotKind.Boss : CameraShotKind.Hold);
                case CombatPhase.Movement:
                case CombatPhase.ItemTargeting:
                    // Moving and giving an item to a hero both pull back to the whole board from above. The tactical
                    // key flips whatever that view is by default.
                    return options.TacticalOnMove != context.ManualTactical
                        ? new CameraShotRequest(CameraShotKind.Tactical)
                        : new CameraShotRequest(CameraShotKind.Table, context.CurrentHero);
                case CombatPhase.PlayerAction:
                case CombatPhase.PostAction:
                    return context.ManualTactical
                        ? new CameraShotRequest(CameraShotKind.Tactical)
                        : new CameraShotRequest(CameraShotKind.Table, context.CurrentHero);
                default:
                    return new CameraShotRequest(CameraShotKind.Table, context.CurrentHero);
            }
        }

        /// <summary>Placing the party: the scene's own view, and the top-down board while a card is held, as when moving.</summary>
        private static CameraShotRequest PreparationShot(in CameraDirectorContext context)
        {
            bool topDown = context.HoldingCard && context.Options.TacticalOnMove && !context.Options.ReducedMotion;
            return new CameraShotRequest(topDown ? CameraShotKind.Tactical : CameraShotKind.Preparation);
        }

        private static bool TryBeatShot(in CameraDirectorContext context, out CameraShotRequest request)
        {
            request = default;
            CombatBeatInfo beat = context.Beat;
            CameraDirectorOptions options = context.Options;
            if (beat.Kind == CombatBeatKind.Outcome)
            {
                request = FromBeat(CameraShotKind.Outcome);
                return true;
            }
            if (options.ReducedMotion) return false;

            bool bossSource = beat.Source is BossCombatantState;
            bool heroSource = beat.Source is HeroCombatantState;
            bool singleHeroTarget = beat.TargetCount == 1 && beat.Target is HeroCombatantState;
            // Without close-ups the boss is shown on the whole table.
            CameraShotKind bossShot = options.BossCloseUps ? CameraShotKind.Boss : CameraShotKind.Table;
            switch (beat.Kind)
            {
                case CombatBeatKind.Turn:
                case CombatBeatKind.Round:
                    if (bossSource) return Follow(options.FollowBoss, bossShot, null, out request);
                    if (heroSource) return Follow(options.FocusTurnCard, CameraShotKind.Focus, beat.Source, out request);
                    return false;

                case CombatBeatKind.Phase:
                    return Follow(options.FollowBoss, bossShot, null, out request);

                case CombatBeatKind.Telegraph:
                case CombatBeatKind.Charge:
                case CombatBeatKind.Chain:
                    if (!bossSource || !options.FollowBoss) return false;
                    request = singleHeroTarget && options.BossCloseUps
                        ? new CameraShotRequest(CameraShotKind.TwoShot, beat.Target, beat.Source, fromBeat: true)
                        : FromBeat(bossShot);
                    return true;

                case CombatBeatKind.Quake:
                case CombatBeatKind.Gavel:
                    // Every card flies, or the gavels break slots of every section: the whole table, never a close-up.
                    return Follow(options.FollowBoss, CameraShotKind.Table, null, out request);

                case CombatBeatKind.Travel:
                    if (!options.FollowBoss) return false;
                    request = singleHeroTarget
                        ? new CameraShotRequest(CameraShotKind.Focus, beat.Target, blendSeconds: beat.Duration, fromBeat: true)
                        : FromBeat(CameraShotKind.Table);
                    return true;

                case CombatBeatKind.Damage:
                    if (bossSource && !options.FollowBoss) return false;
                    if (heroSource && !options.FollowHeroActions) return false;
                    if (beat.Target is BossCombatantState)
                    {
                        // A hero's projectile: arrive on the boss together with the impact.
                        float flight = heroSource ? context.ProjectileSeconds : -1f;
                        request = new CameraShotRequest(bossShot, blendSeconds: flight, fromBeat: true);
                        return true;
                    }
                    request = singleHeroTarget
                        ? new CameraShotRequest(CameraShotKind.Focus, beat.Target, fromBeat: true)
                        : FromBeat(CameraShotKind.Table);
                    return true;

                case CombatBeatKind.Heal:
                case CombatBeatKind.Shield:
                    if (heroSource && !options.FollowHeroActions) return false;
                    if (singleHeroTarget) return Follow(true, CameraShotKind.Focus, beat.Target, out request);
                    // Area support lands on the caster's neighbours, which share its section: frame the caster.
                    if (heroSource) return Follow(true, CameraShotKind.Focus, beat.Source, out request);
                    return false;

                case CombatBeatKind.WindUp:
                case CombatBeatKind.Cast:
                    if (bossSource) return Follow(options.FollowBoss, bossShot, null, out request);
                    return heroSource && Follow(options.FollowHeroActions, CameraShotKind.Focus, beat.Source, out request);

                case CombatBeatKind.Slot:
                case CombatBeatKind.Item:
                    return beat.Target is HeroCombatantState
                           && Follow(options.FollowHeroActions, CameraShotKind.Focus, beat.Target, out request);

                case CombatBeatKind.Death:
                    return beat.Target is HeroCombatantState
                           && Follow(true, CameraShotKind.Focus, beat.Target, out request);

                default:
                    // Move, SlotSpawn and the rest keep the phase shot.
                    return false;
            }
        }

        private static bool Follow(bool enabled, CameraShotKind kind, CombatantState subject, out CameraShotRequest request)
        {
            request = enabled ? new CameraShotRequest(kind, subject, fromBeat: true) : default;
            return enabled;
        }

        private static CameraShotRequest FromBeat(CameraShotKind kind) => new CameraShotRequest(kind, fromBeat: true);
    }
}
