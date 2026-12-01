using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static System.FormattableString;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Measures how the dice behave today (DAI-39, AC-1): face statistics of the physical dice and of
    /// the seeded random streams, whether PhysX repeats a throw from the same seed, and what simulating
    /// a throw ahead of time costs. It reports numbers; reading them is done by hand.
    /// </summary>
    [InitializeOnLoad]
    public static class DiceFairnessReport
    {
        private const string BatchKey = "DiceFairnessReport.Batch";
        private const string ReportPath = "Logs/DiceFairness/medicion.md";

        private const int ThrowsPerDie = 600;
        private const int ThrowsPerFrame = 20;
        private const int RepeatSeeds = 30;
        private const int CostSeeds = 20;
        // Fixed so the measurement can be repeated.
        private const int ReportSeed = 20261201;
        // The tray gives up after 20 s at 60 Hz; one extra step as in DiceValidation.
        private const int MaxSimulationSteps = 1201;

        // Today's per-throw seed is TickCount * 397 + GetInstanceID() (CombatDiceView). The clock is
        // replayed from a fixed start, 4 to 9 s between throws, with a fixed instance id.
        private const int TickSeedMultiplier = 397;
        private const int FirstTick = 86_400_000;
        private const int TickGapMin = 4000;
        private const int TickGapStride = 1319;
        private const int TickGapSpread = 5000;
        private const int ViewInstanceId = -24816;

        private static readonly int[] DieSides = { 6, 8, 10 };
        // Chi-square critical values at p = 0.05 with (sides - 1) degrees of freedom.
        private static readonly Dictionary<int, double> ChiSquareCritical = new Dictionary<int, double>
        {
            { 6, 11.07 }, { 8, 14.07 }, { 10, 16.92 }
        };
        private static readonly string[] SeedStrategies = { "TickCount (hoy)", "Un generador (AC-2)" };
        // Streams of CombatController.EnsureRandomStreams; the stream number is the index plus one.
        private static readonly string[] StreamNames = { "objetivos", "casillas", "dados automáticos", "recompensas" };
        private static readonly DiceSpec[] RepeatThrows =
        {
            new DiceSpec(1, 6), new DiceSpec(2, 8), new DiceSpec(1, 10), new DiceSpec(10, 10)
        };
        private static readonly DiceSpec[] CostThrows = { new DiceSpec(1, 6), new DiceSpec(2, 8), new DiceSpec(10, 10) };

        // Section E. Streams as in CombatController.EnsureRandomStreams: free automatic dice, and the heroes' deck.
        private const int AutomaticDiceStream = 3;
        private const int HeroDeckStream = 6;
        private const int DeckThrows = 20000;
        private static readonly string[] DeckSources = { "Azar libre", "Mazo" };
        private static readonly DiceSpec[] DeckEffectThrows = { new DiceSpec(2, 8), new DiceSpec(3, 8), new DiceSpec(10, 10) };
        // Upper bounds of the Glass Cannon tiers (Cañón de cristal): <=50, 51-60, 61-70, 71-80, 81-90 and >90.
        private static readonly int[] GlassCannonBands = { 50, 60, 70, 80, 90 };

        private static IEnumerator _measurement;
        private static bool _exitWhenDone;

        static DiceFairnessReport()
        {
            // Entering Play reloads the domain, so the batch request travels in SessionState.
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(BatchKey, false)) return;
                SessionState.SetBool(BatchKey, false);
                _exitWhenDone = true;
                try { Run(); }
                catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
            };
        }

        /// <summary>Starts the measurement (Play Mode only). It runs spread over frames and writes
        /// <c>Logs/DiceFairness/medicion.md</c> when it ends.</summary>
        [MenuItem("Tools/Descenso al Infierno/Medir azar de los dados")]
        public static void Run()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Entra en Play Mode antes de medir el azar de los dados.");
            if (_measurement != null)
            {
                Debug.LogWarning("[DiceFairnessReport] Ya hay una medición en marcha.");
                return;
            }
            _measurement = Measure();
            EditorApplication.update += Pump;
            Debug.Log($"[DiceFairnessReport] Medición en marcha; al terminar escribe {ReportPath}.");
        }

        /// <summary>Batch entry point for <c>-executeMethod</c> (without <c>-quit</c>): measures in a new
        /// empty scene and exits the editor with 0, or with 1 after an exception.</summary>
        public static void RunBatch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(BatchKey, true);
            EditorApplication.isPlaying = true;
        }

        /// <summary>Counts how many times each face came up; index 0 holds face 1.</summary>
        public static int[] CountFaces(IReadOnlyList<int> faces, int sides)
        {
            var counts = new int[sides];
            for (int i = 0; i < faces.Count; i++) counts[faces[i] - 1]++;
            return counts;
        }

        /// <summary>Pearson's chi-square statistic of the faces against a uniform die.</summary>
        public static double ChiSquare(IReadOnlyList<int> faces, int sides)
        {
            double expected = (double)faces.Count / sides;
            double chiSquare = 0;
            foreach (int count in CountFaces(faces, sides))
                chiSquare += (count - expected) * (count - expected) / expected;
            return chiSquare;
        }

        /// <summary>Whether the chi-square statistic stays at or under the critical value for p = 0.05.</summary>
        public static bool PassesChiSquare(IReadOnlyList<int> faces, int sides) =>
            ChiSquare(faces, sides) <= ChiSquareCritical[sides];

        /// <summary>Percentage of throws that show the same face as the throw before.</summary>
        public static double RepeatPercent(IReadOnlyList<int> faces)
        {
            int repeats = 0;
            for (int i = 1; i < faces.Count; i++)
                if (faces[i] == faces[i - 1]) repeats++;
            return 100.0 * repeats / (faces.Count - 1);
        }

        /// <summary>Length of the longest run of one face in a row.</summary>
        public static int LongestRun(IReadOnlyList<int> faces)
        {
            int longest = 0;
            int current = 0;
            for (int i = 0; i < faces.Count; i++)
            {
                current = i > 0 && faces[i] == faces[i - 1] ? current + 1 : 1;
                if (current > longest) longest = current;
            }
            return longest;
        }

        /// <summary>Header of the statistics table; <paramref name="sourceColumn"/> names where the faces
        /// come from (seed strategy, random stream...).</summary>
        public static string StatsHeader(string sourceColumn) =>
            $"| Tipo | {sourceColumn} | n resueltos | Sin resolver | Frecuencia de cada cara | χ² | χ² crítico | Pasa "
            + "| % misma cara que la anterior | % esperado | Racha más larga |" + Environment.NewLine
            + "|---|---|---|---|---|---|---|---|---|---|---|";

        /// <summary>Formats one row of the statistics table from a sequence of faces of one die type.</summary>
        public static string FormatStatsRow(string source, int sides, IReadOnlyList<int> faces, int unresolved)
        {
            string frequencies = string.Join(" ",
                CountFaces(faces, sides).Select((count, index) => Invariant($"{index + 1}:{count}")));
            string passes = PassesChiSquare(faces, sides) ? "sí" : "no";
            return Invariant($"| d{sides} | {source} | {faces.Count} | {unresolved} | {frequencies} ")
                + Invariant($"| {ChiSquare(faces, sides):F2} | {ChiSquareCritical[sides]:F2} | {passes} ")
                + Invariant($"| {RepeatPercent(faces):F1} | {100.0 / sides:F1} | {LongestRun(faces)} |");
        }

        private static void Pump()
        {
            bool running;
            try { running = _measurement.MoveNext(); }
            catch (Exception exception)
            {
                // Leaving Play Mode halfway lands here: the tray refuses to exist outside Play.
                Debug.LogException(exception);
                Stop(1);
                return;
            }
            if (!running) Stop(0);
        }

        private static void Stop(int exitCode)
        {
            EditorApplication.update -= Pump;
            _measurement = null;
            if (_exitWhenDone) EditorApplication.Exit(exitCode);
        }

        // Each tray creates and unloads its own scene, so the sections yield to let frames pass.
        private static IEnumerator Measure()
        {
            var report = new StringBuilder();
            var summary = new List<string>();
            report.AppendLine("# Medición del azar de los dados (DAI-39)");
            report.AppendLine();
            report.AppendLine(Invariant($"Medido el {DateTime.Now:yyyy-MM-dd HH:mm} con Unity {Application.unityVersion} ({SystemInfo.processorType})."));
            report.AppendLine(Invariant($"Semilla base {ReportSeed}; {ThrowsPerDie} lanzamientos por fila en A, B y E1; χ² crítico para p = 0,05."));
            report.AppendLine();

            IEnumerator section = MeasurePhysicalDice(report, summary);
            while (section.MoveNext()) yield return null;
            MeasureRandomStreams(report, summary);
            section = MeasureRepeatability(report, summary);
            while (section.MoveNext()) yield return null;
            section = MeasureCost(report, summary);
            while (section.MoveNext()) yield return null;
            section = MeasureFairDice(report, summary);
            while (section.MoveNext()) yield return null;
            MeasureDeckEffect(report, summary);

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, report.ToString());
            Debug.Log($"[DiceFairnessReport] Informe en {Path.GetFullPath(ReportPath)}\n{string.Join("\n", summary)}");
        }

        // Section A: free physics, one die per throw, two ways of seeding each throw.
        private static IEnumerator MeasurePhysicalDice(StringBuilder report, List<string> summary)
        {
            report.AppendLine("## A. Dados físicos, física libre (como hoy)");
            report.AppendLine();
            report.AppendLine("Un dado por lanzamiento, simulado hasta el reposo. «TickCount (hoy)» reproduce la semilla actual "
                + "(`TickCount * 397 + GetInstanceID()`) con un reloj simulado que avanza entre 4 y 9 s por tirada; "
                + "«Un generador (AC-2)» saca cada semilla de un único `SystemRandomSource`. "
                + "Un lanzamiento que la bandeja da por atascado cuenta como «sin resolver», no como cara.");
            report.AppendLine();
            report.AppendLine(StatsHeader("Estrategia de semilla"));
            int rows = 0;
            int passed = 0;
            int unresolvedTotal = 0;
            foreach (int sides in DieSides)
            {
                for (int strategy = 0; strategy < SeedStrategies.Length; strategy++)
                {
                    var generator = new SystemRandomSource(ReportSeed);
                    int tick = FirstTick;
                    var faces = new List<int>(ThrowsPerDie);
                    int unresolved = 0;
                    for (int k = 0; k < ThrowsPerDie; k++)
                    {
                        int seed = strategy == 0
                            ? unchecked(tick * TickSeedMultiplier + ViewInstanceId)
                            : NextSeed(generator);
                        tick += TickGapMin + (k * TickGapStride) % TickGapSpread;
                        int[] values = ThrowDice(new DiceSpec(1, sides), seed);
                        if (values == null) unresolved++;
                        else faces.Add(values[0]);
                        if ((k + 1) % ThrowsPerFrame == 0) yield return null;
                    }
                    report.AppendLine(FormatStatsRow(SeedStrategies[strategy], sides, faces, unresolved));
                    rows++;
                    if (PassesChiSquare(faces, sides)) passed++;
                    unresolvedTotal += unresolved;
                }
            }
            report.AppendLine();
            summary.Add(Invariant($"A (dados físicos): {passed}/{rows} filas con χ² ≤ crítico, {unresolvedTotal} lanzamientos sin resolver"));
        }

        // Section B: the four seeded streams of the combat, asked for die faces directly.
        private static void MeasureRandomStreams(StringBuilder report, List<string> summary)
        {
            report.AppendLine("## B. Flujos de `SystemRandomSource`");
            report.AppendLine();
            report.AppendLine(Invariant($"Cada fila siembra el flujo con `CombatController.MixSeed({ReportSeed}, flujo)` y le pide {ThrowsPerDie} valores con `NextInclusive(1, lados)`."));
            report.AppendLine();
            report.AppendLine(StatsHeader("Flujo"));
            int rows = 0;
            int passed = 0;
            for (int stream = 1; stream <= StreamNames.Length; stream++)
            {
                foreach (int sides in DieSides)
                {
                    var random = new SystemRandomSource(CombatController.MixSeed(ReportSeed, stream));
                    var faces = new List<int>(ThrowsPerDie);
                    for (int k = 0; k < ThrowsPerDie; k++) faces.Add(random.NextInclusive(1, sides));
                    report.AppendLine(FormatStatsRow(Invariant($"{stream} {StreamNames[stream - 1]}"), sides, faces, 0));
                    rows++;
                    if (PassesChiSquare(faces, sides)) passed++;
                }
            }
            report.AppendLine();
            summary.Add(Invariant($"B (flujos): {passed}/{rows} filas con χ² ≤ crítico"));
        }

        // Section C: does a second tray with the same seed land on the same faces?
        private static IEnumerator MeasureRepeatability(StringBuilder report, List<string> summary)
        {
            report.AppendLine("## C. ¿Repite PhysX la tirada?");
            report.AppendLine();
            report.AppendLine("Por cada semilla se lanza, se guardan las caras y se descarta la bandeja; acto seguido, sin dejar "
                + "pasar cuadros, se lanza otra bandeja con la misma semilla y se comparan todas las caras. "
                + "«Sin resolver» son las semillas en las que alguna de las dos bandejas se atascó.");
            report.AppendLine();
            report.AppendLine("| Tirada | Semillas | Repitió | Sin resolver | Primera semilla que no repitió |");
            report.AppendLine("|---|---|---|---|---|");
            var results = new List<string>();
            foreach (DiceSpec spec in RepeatThrows)
            {
                var seeds = new SystemRandomSource(ReportSeed);
                int repeated = 0;
                int unresolved = 0;
                int? firstMismatch = null;
                for (int i = 0; i < RepeatSeeds; i++)
                {
                    int seed = NextSeed(seeds);
                    int[] first = ThrowDice(spec, seed);
                    // No frame in between: the first tray's scene is still unloading, as it will be in the game.
                    int[] second = ThrowDice(spec, seed);
                    if (first == null || second == null) unresolved++;
                    else if (first.SequenceEqual(second)) repeated++;
                    else if (firstMismatch == null) firstMismatch = seed;
                    yield return null;
                }
                string mismatch = firstMismatch?.ToString(CultureInfo.InvariantCulture) ?? "—";
                report.AppendLine(Invariant($"| {spec.Notation} | {RepeatSeeds} | {repeated}/{RepeatSeeds} | {unresolved} | {mismatch} |"));
                results.Add(Invariant($"{spec.Notation} {repeated}/{RepeatSeeds}"));
            }
            report.AppendLine();
            summary.Add("C (misma semilla, misma tirada): " + string.Join(", ", results));
        }

        // Section D: wall-clock cost of simulating a whole throw in one go.
        private static IEnumerator MeasureCost(StringBuilder report, List<string> summary)
        {
            report.AppendLine("## D. Coste de simular antes");
            report.AppendLine();
            report.AppendLine(Invariant($"Tiempo del bucle de `Step()` hasta el reposo, {CostSeeds} semillas por tirada. «Con constructor» suma la creación de la bandeja y de su escena física."));
            report.AppendLine();
            report.AppendLine("| Tirada | ms medio | ms máximo | ms medio con constructor | Pasos medios |");
            report.AppendLine("|---|---|---|---|---|");
            var results = new List<string>();
            foreach (DiceSpec spec in CostThrows)
            {
                var seeds = new SystemRandomSource(ReportSeed);
                double simulationMs = 0;
                double maxMs = 0;
                double withConstructorMs = 0;
                int steps = 0;
                for (int i = 0; i < CostSeeds; i++)
                {
                    Stopwatch withConstructor = Stopwatch.StartNew();
                    using (var arena = new PhysicalDiceArena(spec, NextSeed(seeds)))
                    {
                        Stopwatch simulation = Stopwatch.StartNew();
                        steps += Simulate(arena);
                        double elapsed = simulation.Elapsed.TotalMilliseconds;
                        withConstructorMs += withConstructor.Elapsed.TotalMilliseconds;
                        simulationMs += elapsed;
                        if (elapsed > maxMs) maxMs = elapsed;
                    }
                    yield return null;
                }
                report.AppendLine(Invariant($"| {spec.Notation} | {simulationMs / CostSeeds:F2} | {maxMs:F2} | {withConstructorMs / CostSeeds:F2} | {(double)steps / CostSeeds:F0} |"));
                results.Add(Invariant($"{spec.Notation} {simulationMs / CostSeeds:F2} ms"));
            }
            report.AppendLine();
            summary.Add("D (ms medio de simular, sin constructor): " + string.Join(", ", results));
        }

        // Section E1: fair dice on. The deck deals the face and the tray comes to rest on it.
        private static IEnumerator MeasureFairDice(StringBuilder report, List<string> summary)
        {
            var settings = new FairDiceSettings();
            report.AppendLine("## E. Dados justos encendidos");
            report.AppendLine();
            report.AppendLine("### E1. Dados físicos con el mazo");
            report.AppendLine();
            report.AppendLine(Invariant($"Un dado por lanzamiento. La cara la reparte un `FairDiceDeck` ({settings.copiesPerFace} copias por cara, peso de repetir {settings.repeatWeight:F2}) sembrado con `CombatController.MixSeed({ReportSeed}, {HeroDeckStream})`; la bandeja sale de `PhysicalDiceArena.CreateForFaces` con semillas de un único generador."));
            report.AppendLine();
            report.AppendLine(StatsHeader("Origen de la cara"));
            var landedRows = new List<string>();
            int rows = 0;
            int passed = 0;
            int landedTotal = 0;
            foreach (int sides in DieSides)
            {
                var spec = new DiceSpec(1, sides);
                var seeds = new SystemRandomSource(ReportSeed);
                var deck = new FairDiceDeck(new SystemRandomSource(CombatController.MixSeed(ReportSeed, HeroDeckStream)),
                    settings.copiesPerFace, settings.repeatWeight);
                var faces = new List<int>(ThrowsPerDie);
                int unresolved = 0;
                int landed = 0;
                for (int k = 0; k < ThrowsPerDie; k++)
                {
                    using (PhysicalDiceArena arena = PhysicalDiceArena.CreateForFaces(spec, NextSeed(seeds), deck.Draw(spec)))
                    {
                        Simulate(arena);
                        if (!arena.IsComplete) unresolved++;
                        else
                        {
                            faces.Add(arena.Values[0]);
                            if (arena.PlannedFaces != null && arena.Values[0] == arena.PlannedFaces[0]) landed++;
                        }
                    }
                    // Two trays per throw (the scout and the real one), so half as many throws per frame.
                    if ((k + 1) % (ThrowsPerFrame / 2) == 0) yield return null;
                }
                report.AppendLine(FormatStatsRow(DeckSources[1], sides, faces, unresolved));
                landedRows.Add(Invariant($"| d{sides} | {landed}/{ThrowsPerDie} |"));
                rows++;
                if (PassesChiSquare(faces, sides)) passed++;
                landedTotal += landed;
            }
            report.AppendLine();
            report.AppendLine("| Tipo | Cayó en la cara del mazo |");
            report.AppendLine("|---|---|");
            foreach (string row in landedRows) report.AppendLine(row);
            report.AppendLine();
            summary.Add(Invariant($"E1 (dados justos, física): cayó en la cara del mazo {landedTotal}/{rows * ThrowsPerDie}; {passed}/{rows} filas con χ² ≤ crítico"));
        }

        // Section E2: what the deck does to throws of several dice, without physics.
        private static void MeasureDeckEffect(StringBuilder report, List<string> summary)
        {
            var settings = new FairDiceSettings();
            report.AppendLine("### E2. Efecto del mazo en tiradas de varios dados");
            report.AppendLine();
            report.AppendLine(Invariant($"Sin física, {DeckThrows} tiradas seguidas por fila. «{DeckSources[0]}» es el `SeededDiceRoller` de hoy (flujo {AutomaticDiceStream}); «{DeckSources[1]}» es un `FairDiceRoller` (flujo {HeroDeckStream}) cuyo mazo reparte todas las tiradas de la fila."));
            report.AppendLine();
            report.AppendLine("| Tirada | Origen | Suma media | Suma mínima | Suma máxima | % con todos los dados iguales |");
            report.AppendLine("|---|---|---|---|---|---|");
            var bandNames = new List<string> { Invariant($"≤{GlassCannonBands[0]}") };
            for (int i = 1; i < GlassCannonBands.Length; i++)
                bandNames.Add(Invariant($"{GlassCannonBands[i - 1] + 1}–{GlassCannonBands[i]}"));
            bandNames.Add(Invariant($">{GlassCannonBands[GlassCannonBands.Length - 1]}"));
            var bandRows = new List<string>();
            var results = new List<string>();
            foreach (DiceSpec spec in DeckEffectThrows)
            {
                for (int source = 0; source < DeckSources.Length; source++)
                {
                    IDiceRoller roller = source == 0
                        ? (IDiceRoller)new SeededDiceRoller(new SystemRandomSource(CombatController.MixSeed(ReportSeed, AutomaticDiceStream)))
                        : new FairDiceRoller(new FairDiceDeck(new SystemRandomSource(CombatController.MixSeed(ReportSeed, HeroDeckStream)),
                            settings.copiesPerFace, settings.repeatWeight));
                    long total = 0;
                    int minimum = int.MaxValue;
                    int maximum = 0;
                    int allEqual = 0;
                    var bands = new int[GlassCannonBands.Length + 1];
                    for (int k = 0; k < DeckThrows; k++)
                    {
                        DiceRoll roll = roller.Roll(spec);
                        int sum = roll.FaceTotal;
                        total += sum;
                        if (sum < minimum) minimum = sum;
                        if (sum > maximum) maximum = sum;
                        if (roll.Faces.All(face => face == roll.Faces[0])) allEqual++;
                        int band = 0;
                        while (band < GlassCannonBands.Length && sum > GlassCannonBands[band]) band++;
                        bands[band]++;
                    }
                    double mean = (double)total / DeckThrows;
                    double equalPercent = 100.0 * allEqual / DeckThrows;
                    report.AppendLine(Invariant($"| {spec.Notation} | {DeckSources[source]} | {mean:F2} | {minimum} | {maximum} | {equalPercent:F2} |"));
                    results.Add(Invariant($"{spec.Notation} {DeckSources[source]} {mean:F2} / {equalPercent:F2}"));
                    // The tiers only say something about a throw that can leave the first one.
                    if (spec.Count * spec.Sides > GlassCannonBands[0])
                        bandRows.Add($"| {spec.Notation} | {DeckSources[source]} | "
                            + string.Join(" | ", bands.Select(count => Invariant($"{100.0 * count / DeckThrows:F2}"))) + " |");
                }
            }
            report.AppendLine();
            report.AppendLine(Invariant($"Reparto de la suma por tramos del Cañón de cristal (% de las {DeckThrows} tiradas):"));
            report.AppendLine();
            report.AppendLine("| Tirada | Origen | " + string.Join(" | ", bandNames) + " |");
            report.AppendLine("|---|---|" + string.Concat(bandNames.Select(_ => "---|")));
            foreach (string row in bandRows) report.AppendLine(row);
            report.AppendLine();
            summary.Add("E2 (mazo sin física, suma media / % todos iguales): " + string.Join("; ", results));
        }

        private static int NextSeed(IRandomSource random) => random.NextInclusive(1, int.MaxValue - 1);

        // Steps the tray until the dice rest or it gives up; returns the steps taken.
        private static int Simulate(PhysicalDiceArena arena)
        {
            int steps = 0;
            while (steps < MaxSimulationSteps && !arena.IsComplete && !arena.HasFailed)
            {
                arena.Step();
                steps++;
            }
            return steps;
        }

        // Throws with the seed and returns the resting faces, or null when the tray gives up.
        private static int[] ThrowDice(DiceSpec spec, int seed)
        {
            using (var arena = new PhysicalDiceArena(spec, seed))
            {
                Simulate(arena);
                return arena.IsComplete ? arena.Values.ToArray() : null;
            }
        }
    }
}
