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
            int throws = 0;
            ValidateSettledDiceStayFixed();
            ValidateUnresolvedDiceWaitForRetry();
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
                            throws++;
                        }
                    }
                }
            }
            // The loop above is fair dice off (free physics); this one is fair dice on.
            int fairThrows = ValidateFairDice();
            Require(Physics.simulationMode == previousMode, "La bandeja cambió la física del tablero.");
            ValidateSession();
            Debug.Log($"[DiceValidation] PASS: geometría y simetrías d6/d8/d10, {throws} tiradas físicas (1/2/10 dados), "
                + $"{fairThrows} tiradas de dados justos que cayeron en la cara del mazo, "
                + "sin relanzamientos automáticos, reposo individual resistente a choques tardíos, "
                + "atascos sin resultados inventados, bloqueo de aceptación/objetos, valores inválidos, callbacks obsoletos, "
                + "bonos y repetición de tirada. Física global intacta.");
        }

        private static void ValidateSettledDiceStayFixed()
        {
            using (var arena = new PhysicalDiceArena(new DiceSpec(2, 6), 7919))
            {
                Rigidbody resting = arena.Bodies[0];
                Rigidbody waiting = arena.Bodies[1];
                Quaternion faceUp = Quaternion.FromToRotation(arena.Geometry.Faces[0].Normal, Vector3.up);
                float floorHeight = -arena.Geometry.LowestPoint(Vector3.zero, faceUp);
                PlaceAtRest(resting, new Vector3(-1f, floorHeight, 0f), faceUp);
                PlaceAtRest(waiting, new Vector3(1.5f, 2f, 0f), faceUp);
                waiting.constraints = RigidbodyConstraints.FreezeAll;
                for (int step = 0; step < 36; step++) arena.Step();
                Require(resting.isKinematic && !arena.IsComplete && arena.Values[0] == arena.Geometry.Faces[0].Value,
                    "Un dado válido debe quedar fijado antes de terminar el resto de la tirada.");
                Vector3 position = resting.position;
                Quaternion rotation = resting.rotation;
                int value = arena.Values[0];
                Vector3 waitingPosition = waiting.position;
                // Cross both former automatic-relaunch deadlines (1.5 and 5 seconds).
                for (int step = 0; step < 360; step++) arena.Step();
                RequireUnchanged(resting, position, rotation, "El dado asentado cambió mientras esperaba.");
                RequireUnchanged(waiting, waitingPosition, faceUp, "Se relanzó automáticamente el dado pendiente.");
                Require(arena.Values[1] == 0 && !arena.IsComplete && !arena.HasFailed,
                    "Un dado suspendido no debe producir un resultado ni cancelar prematuramente la tirada.");

                // Send a still-rolling die into the accepted one; sleeping alone would let it move.
                waiting.constraints = RigidbodyConstraints.None;
                waiting.position = position + Vector3.right * 2f;
                waiting.linearVelocity = Vector3.left * 4f;
                waiting.WakeUp();
                for (int step = 0; step < 180; step++)
                {
                    arena.Step();
                    RequireUnchanged(resting, position, rotation, "Un choque tardío cambió un dado asentado.");
                    Require(arena.Values[0] == value, "Un choque tardío cambió el resultado aceptado.");
                }
            }
        }

        private static void ValidateUnresolvedDiceWaitForRetry()
        {
            foreach (string scenario in new[] { "arista", "apilado", "fuera de bandeja" })
            using (var arena = new PhysicalDiceArena(new DiceSpec(1, 6), 7919))
            {
                Rigidbody body = arena.Bodies[0];
                Quaternion rotation = scenario == "arista" ? Quaternion.Euler(0f, 0f, 45f) : Quaternion.identity;
                Vector3 localPosition = new Vector3(0f, -arena.Geometry.LowestPoint(Vector3.zero, rotation), 0f);
                if (scenario == "apilado") localPosition.y += 1f;
                if (scenario == "fuera de bandeja") localPosition.x = arena.Size.x;
                PlaceAtRest(body, localPosition, rotation);
                // Hold an invalid rest state deterministically instead of relying on rare natural jams.
                body.constraints = RigidbodyConstraints.FreezeAll;
                Vector3 position = body.position;
                for (int step = 0; step < 1201; step++)
                {
                    arena.Step();
                    RequireUnchanged(body, position, rotation, "Se relanzó sin permiso un dado en " + scenario);
                    Require(arena.Values[0] == 0 && !arena.IsComplete,
                        "Se inventó un resultado para un dado en " + scenario);
                }
                Require(arena.HasFailed, "Un dado en " + scenario + " debe habilitar el reintento al agotar el tiempo.");
            }
        }

        private static void PlaceAtRest(Rigidbody body, Vector3 localPosition, Quaternion rotation)
        {
            body.position = PhysicalDiceArena.Origin + localPosition;
            body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
        }

        private static void RequireUnchanged(Rigidbody body, Vector3 position, Quaternion rotation, string message)
        {
            Require((body.position - position).sqrMagnitude < 0.000001f
                && Quaternion.Angle(body.rotation, rotation) < 0.01f, message);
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

            // Labels turned by any symmetry must still be a legal numbering of the same die.
            Require(geometry.Symmetries.Count == (sides == 10 ? 10 : 24), "Número de simetrías incorrecto.");
            foreach (Quaternion symmetry in geometry.Symmetries)
            {
                var labels = new HashSet<int>();
                foreach (DiceGeometry.Face face in geometry.Faces)
                {
                    int label = geometry.LabelOn(face.Value, symmetry);
                    Require(labels.Add(label) && label >= 1 && label <= sides, "Una simetría rompe la numeración.");
                    Require(label + geometry.LabelOn(sides + 1 - face.Value, symmetry) == sides + 1,
                        "Una simetría separa las caras opuestas.");
                }
            }
        }

        // Fair dice on (DAI-39, AC-5): only the labels are turned before the launch, and each die rests on its dealt face.
        private static int ValidateFairDice()
        {
            var settings = new FairDiceSettings();
            int throws = 0;
            foreach (int sides in new[] { 6, 8, 10 })
            {
                foreach (int count in new[] { 1, 2, 10 })
                {
                    for (int seed = 1; seed <= 12; seed++)
                    {
                        var spec = new DiceSpec(count, sides);
                        var deck = new FairDiceDeck(new SystemRandomSource(seed), settings.copiesPerFace, settings.repeatWeight);
                        using (PhysicalDiceArena arena = PhysicalDiceArena.CreateForFaces(spec, seed * 7919, deck.Draw(spec)))
                        {
                            for (int step = 0; step < 1201 && !arena.IsComplete && !arena.HasFailed; step++) arena.Step();
                            string name = $"Dados justos, {count}d{sides}, semilla {seed}";
                            Require(arena.IsComplete, $"{name}: no se estabilizó.");
                            Require(arena.PlannedFaces != null, $"{name}: la bandeja exploradora no se estabilizó.");
                            for (int i = 0; i < count; i++)
                            {
                                Require(arena.Values[i] == arena.PlannedFaces[i], $"{name}: el dado no cayó en la cara del mazo.");
                                Require(arena.Geometry.TryReadTopFace(arena.Bodies[i].rotation, out int top)
                                    && arena.Values[i] == arena.Geometry.LabelOn(top, arena.LabelRotations[i]),
                                    $"{name}: el resultado no es la etiqueta de la cara superior.");
                            }
                            throws++;
                        }
                    }
                }
            }
            return throws;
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
                Require(pending.Roll.Total == (3 + 4) * catalog.BaseMultiplier * 2, "No aplicó +4 y x2 sobre el multiplicador base.");
                UseItem(session, CombatItemKind.Rewinder);
                Require(!pending.Roll.IsResolved && pending.Roll.Revision != revision, "No invalidó la tirada anterior.");
                Require(!session.CompletePhysicalRoll(pending, revision, new[] { 10 }), "Aceptó un callback obsoleto.");
                Require(session.CompletePhysicalRoll(pending, pending.Roll.Revision, new[] { 2 }), "Falló la repetición.");
                Require(pending.Roll.Total == (2 + 4) * catalog.BaseMultiplier * 2, "La repetición perdió los modificadores.");
                Require(!session.CompletePhysicalRoll(pending, pending.Roll.Revision, new[] { 10 }), "Aplicó dos veces el resultado.");
                int before = session.Boss.Health;
                Require(session.ConfirmPendingRoll().Succeeded && session.Boss.Health == before - (2 + 4) * catalog.BaseMultiplier * 2,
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
            public void FillQuakeSlots(List<QuakeSlot> results) => results.Clear();
            public bool Relocate(IReadOnlyList<HeroRelocation> moves) => false;
            public int BreakSlots(IReadOnlyList<int> slotIds) => 0;
        }
    }
}
