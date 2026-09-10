using System;
using System.Collections.Generic;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.EditorTools
{
    public static class DiceValidation
    {
        [MenuItem("Tools/Descenso al Infierno/Validar dados físicos")]
        public static void Run()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Entra en Play Mode antes de validar la escena física local.");
            SimulationMode previousMode = Physics.simulationMode;
            int throws = 0, recoveries = 0;
            foreach (int sides in new[] { 6, 8, 10 })
            {
                ValidateGeometry(sides);
                foreach (int count in new[] { 1, 2, 10 })
                {
                    for (int seed = 1; seed <= 12; seed++)
                    {
                        using (var arena = new PhysicalDiceArena(new DiceSpec(count, sides), seed * 7919))
                        {
                            for (int step = 0; step < 1201 && !arena.IsComplete && !arena.HasFailed; step++) arena.Step();
                            Require(arena.IsComplete, $"{count}d{sides}, semilla {seed}: no se estabilizó.");
                            for (int i = 0; i < count; i++)
                            {
                                Rigidbody body = arena.Bodies[i];
                                Require(arena.Geometry.TryReadTopFace(body.rotation, out int face)
                                    && face == arena.Values[i], "El resultado no coincide con la cara superior.");
                                Require(arena.Geometry.LowestPoint(body.position - PhysicalDiceArena.Origin, body.rotation) < 0.065f,
                                    "Se aceptó un dado apilado.");
                            }
                            recoveries += arena.RecoveryCount;
                            throws++;
                        }
                    }
                }
            }
            Require(Physics.simulationMode == previousMode, "La bandeja cambió la física del tablero.");
            ValidateSession();
            Debug.Log($"[DiceValidation] PASS: geometría d6/d8/d10, {throws} tiradas físicas (1/2/10 dados), "
                + $"{recoveries} recuperaciones, bloqueo de aceptación/objetos, valores inválidos, callbacks obsoletos, "
                + "bonos y repetición de tirada. Física global intacta.");
        }

        private static void ValidateGeometry(int sides)
        {
            DiceGeometry geometry = DiceGeometry.Create(sides);
            Require(geometry.Faces.Count == sides, "Número de caras incorrecto.");
            var values = new HashSet<int>();
            foreach (DiceGeometry.Face face in geometry.Faces)
            {
                Require(values.Add(face.Value) && face.Value >= 1 && face.Value <= sides, "Numeración inválida.");
                Require(face.Vertices.Length == (sides == 8 ? 3 : 4), "Polígono de cara incorrecto.");
                Require(Vector3.Dot(Vector3.Cross(face.Vertices[1] - face.Vertices[0],
                    face.Vertices[2] - face.Vertices[0]).normalized, face.Normal) > 0.99f, "Cara invertida.");
                bool opposite = false;
                foreach (DiceGeometry.Face candidate in geometry.Faces)
                    if (Vector3.Dot(face.Normal, candidate.Normal) < -0.999f)
                    {
                        opposite = true;
                        Require(face.Value + candidate.Value == sides + 1, "Caras opuestas mal numeradas.");
                    }
                Require(opposite, "Falta una cara opuesta paralela.");
                Quaternion rotation = Quaternion.FromToRotation(face.Normal, Vector3.up);
                Require(geometry.TryReadTopFace(rotation, out int result) && result == face.Value,
                    "Lectura incorrecta de una orientación conocida.");
            }
            if (sides == 6)
                Require(!geometry.TryReadTopFace(Quaternion.Euler(0f, 0f, 45f), out _), "Se aceptó una arista como resultado.");
        }

        private static void ValidateSession()
        {
            CombatCatalog catalog = CombatCatalog.CreateRuntimeDefaults();
            try
            {
                var random = new FirstRandom();
                var session = new CombatSession(catalog, new EmptyBoard(), random,
                    physicalPlayerRolls: true);
                var heroes = new List<HeroCombatantState>();
                for (int i = 0; i < 3; i++) heroes.Add(new HeroCombatantState(catalog.Heroes[i], i));
                Require(session.Start(heroes, new BossCombatantState(catalog.Boss)).Succeeded, "No inició la sesión.");
                foreach (CombatItemKind wanted in new[] { CombatItemKind.Rewinder, CombatItemKind.DarkSeal, CombatItemKind.LoadedDie })
                {
                    ItemRewardOffer offer = session.ActiveRewardOffer;
                    int index = -1;
                    for (int i = 0; i < offer.Options.Count; i++) if (offer.Options[i].Kind == wanted) index = i;
                    Require(index >= 0 && session.AcceptItemReward(index).Succeeded, "No se pudo preparar el inventario de prueba.");
                }
                Require(session.Execute(new BasicAttackCommand()).Succeeded, "No inició el ataque.");
                PendingRoll pending = session.PendingRoll;
                int revision = pending.Roll.Revision;
                Require(!pending.Roll.IsResolved && !session.ConfirmPendingRoll().Succeeded, "Aceptó una tirada sin detenerse.");
                Require(!session.CanUseItem(CombatItemKind.LoadedDie, out _), "Permitió objetos mientras ruedan los dados.");
                Require(!session.CompletePhysicalRoll(pending, revision, new[] { 0 }), "Aceptó una cara cero.");
                Require(!session.CompletePhysicalRoll(pending, revision, new[] { 11 }), "Aceptó una cara fuera de rango.");
                Require(!session.CompletePhysicalRoll(pending, revision, new[] { 1, 2 }), "Aceptó una cantidad incorrecta.");
                Require(!session.CompletePhysicalRoll(pending, revision + 1, new[] { 3 }), "Aceptó otra revisión.");
                Require(session.CompletePhysicalRoll(pending, revision, new[] { 3 }), "Rechazó un resultado físico válido.");
                UseItem(session, CombatItemKind.LoadedDie);
                UseItem(session, CombatItemKind.DarkSeal);
                Require(pending.Roll.Total == 14, "No aplicó +4 y x2.");
                UseItem(session, CombatItemKind.Rewinder);
                Require(!pending.Roll.IsResolved && pending.Roll.Revision != revision, "No invalidó la tirada anterior.");
                Require(!session.CompletePhysicalRoll(pending, revision, new[] { 10 }), "Aceptó un callback obsoleto.");
                Require(session.CompletePhysicalRoll(pending, pending.Roll.Revision, new[] { 2 }), "Falló la repetición.");
                Require(pending.Roll.Total == 12, "La repetición perdió los modificadores.");
                Require(!session.CompletePhysicalRoll(pending, pending.Roll.Revision, new[] { 10 }), "Aplicó dos veces el resultado.");
                int before = session.Boss.Health;
                Require(session.ConfirmPendingRoll().Succeeded && session.Boss.Health == before - 12,
                    "El daño no coincide con caras y modificadores.");
                Require(!session.CompletePhysicalRoll(pending, pending.Roll.Revision, new[] { 1 }), "Aceptó una tirada cerrada.");

                var seeded = new SeededDiceRoller(new SystemRandomSource(42));
                DiceRoll roll = seeded.Roll(new DiceSpec(2, 6, 3));
                Require(roll.IsResolved && roll.BaseTotal == roll.FaceTotal + 3, "Regresión del modo de simulación con semilla.");
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        private static void UseItem(CombatSession session, CombatItemKind item)
        {
            Require(session.Execute(new UseItemCommand(item)).Succeeded && session.ConfirmItemUse().Succeeded,
                $"No se pudo usar {item}.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[DiceValidation] " + message);
        }

        private sealed class FirstRandom : IRandomSource
        {
            public int NextInclusive(int minimum, int maximum) => minimum;
        }

        private sealed class EmptyBoard : ICombatSpatialService
        {
            public bool HasActiveSlotEffect => false;
            public void FillAdjacentAllies(HeroCombatantState hero, ICollection<HeroCombatantState> results) => results.Clear();
            public HeroCombatantState GetBehind(HeroCombatantState hero) => null;
            public IReadOnlyList<SlotEffectSpawn> SpawnRoundEffects(IReadOnlyList<SlotEffectDefinition> effects, IRandomSource random)
                => Array.Empty<SlotEffectSpawn>();
            public SlotEffectDefinition ConsumeEffect(HeroCombatantState hero) => null;
            public string GetLocation(HeroCombatantState hero) => "prueba";
            public void ClearEffects() { }
        }
    }
}
