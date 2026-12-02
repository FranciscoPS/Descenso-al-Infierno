using System;
using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using static DescensoCartas3D.Tests.EditMode.CombatTestKit;
using Object = UnityEngine.Object;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Tooltips de las marcas y los chips de las placas (DAI-44): qué marcas tiene cada combatiente y con qué valor, que la
    /// placa pinte justo esas, que el prefab TooltipMarca tenga un texto completo para cada una y que el panel no tape la
    /// marca ni salga de la pantalla. Los textos se editan en el prefab: ningún test fija su redacción.
    /// </summary>
    public class StatusMarkTooltipTests
    {
        private const int BaseMultiplier = 10;
        private const int WardHealth = 10;
        private const int PactBonus = 6;
        private const int SlotBonus = 2;
        private const int HalfMultiplier = 5; // la mitad del base: se lee «50%»
        private const int Poison = -5;
        private const int Shield = 40;
        private const int AbilityCooldown = 3;
        private const string ValuePlaceholder = "{valor}";
        private const string PlateWorld = "CombatCardStatusWorld";

        private static readonly Rect Screen1080 = new Rect(-960f, -540f, 1920f, 1080f);
        private static readonly Vector2 PanelSize = new Vector2(420f, 150f);
        private static readonly Vector2 PointerOffset = new Vector2(18f, -18f);
        private const float Gap = 8f;

        private readonly List<StatusMark> _marks = new List<StatusMark>();
        private readonly List<ShownStatusMark> _shown = new List<ShownStatusMark>();
        private readonly List<GameObject> _hosts = new List<GameObject>();
        private bool _hadPlateWorld;

        [SetUp]
        public void SetUp()
        {
            _marks.Clear();
            _shown.Clear();
            _hadPlateWorld = GameObject.Find(PlateWorld) != null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject host in _hosts)
            {
                RectTransform plate = host.GetComponent<CombatCardStatusUI>().ViewRoot;
                if (plate != null) Object.DestroyImmediate(plate.gameObject);
                Object.DestroyImmediate(host);
            }
            _hosts.Clear();
            // La placa suelta cuelga de un objeto que el código crea la primera vez.
            GameObject world = GameObject.Find(PlateWorld);
            if (world != null && !_hadPlateWorld) Object.DestroyImmediate(world);
        }

        private static HeroCombatantState HeroWithAbility()
        {
            var ability = new AbilityDefinition("Habilidad", AbilityCooldown, new DiceSpec(1, 6), CombatTargetPattern.Self);
            return new HeroCombatantState(Hero("h0", 3, ability: ability), 0);
        }

        /// <summary>Un héroe con las seis marcas de la fila y los dos chips.</summary>
        private static HeroCombatantState HeroWithEverything()
        {
            HeroCombatantState hero = HeroWithAbility();
            hero.GrantDeathWard(WardHealth);
            hero.AddExtraAction();
            hero.SetNextAttackBonus(PactBonus);
            hero.AddNextRollBonus(SlotBonus);
            hero.AddNextRollMultiplier(HalfMultiplier);
            hero.AddIncomingBossReduction(HalfMultiplier);
            hero.SetShield(Shield);
            hero.StartAbilityCooldown();
            return hero;
        }

        /// <summary>La placa de verdad (Resources/UI/PlacaEstadoHeroe), sin escena ni controlador.</summary>
        private CombatCardStatusUI NewPlate()
        {
            var host = new GameObject("PlacaDePrueba");
            _hosts.Add(host);
            return host.AddComponent<CombatCardStatusUI>();
        }

        private static StatusMarkTooltipView LoadPrefab()
        {
            var prefab = Resources.Load<StatusMarkTooltipView>(CombatUIViews.ResourceFolder + StatusMarkTooltipUI.PrefabName);
            Assert.That(prefab, Is.Not.Null, "Falta Resources/UI/TooltipMarca.prefab o su vista.");
            return prefab;
        }

        // ---------------------------------------------------------------- qué marcas hay y con qué valor
        [Test]
        public void Collect_HeroWithEverythingPending_GivesEachMarkWithItsValueInRowOrder()
        {
            // Arrange
            HeroCombatantState hero = HeroWithEverything();

            // Act
            StatusMarks.Collect(hero, Poison, BaseMultiplier, _marks);

            // Assert: el veneno es del Juez, así que un héroe no lo lleva aunque esté pendiente.
            Assert.That(_marks.Select(mark => mark.Kind), Is.EqualTo(new[]
            {
                StatusMarkKind.DeathWard, StatusMarkKind.ExtraAction, StatusMarkKind.AttackBonus,
                StatusMarkKind.RollBonus, StatusMarkKind.Fury, StatusMarkKind.Guard
            }));
            Assert.That(_marks.Select(mark => mark.Value), Is.EqualTo(new[] { "", "+1", "+6", "+2", "+50%", "−50%" }));
            Assert.That(_marks[0].Amount, Is.EqualTo(WardHealth.ToString()), "La frase de la protección usa los PV con que deja al héroe.");
        }

        [Test]
        public void Collect_StackedSlots_ShowsTheSum()
        {
            // Arrange
            HeroCombatantState hero = HeroWithAbility();
            hero.AddNextRollMultiplier(HalfMultiplier);
            hero.AddNextRollMultiplier(HalfMultiplier);
            hero.AddNextRollBonus(SlotBonus);
            hero.AddNextRollBonus(SlotBonus);

            // Act
            StatusMarks.Collect(hero, 0, BaseMultiplier, _marks);

            // Assert
            Assert.That(_marks.Select(mark => mark.Value), Is.EqualTo(new[] { "+4", "+100%" }));
        }

        [TestCase(1, "−50%")]
        [TestCase(2, "−100%")]
        [TestCase(3, "−100%")]
        public void Collect_StackedGuardias_StopAtMinusHundredPercent(int guardias, string expected)
        {
            // Arrange
            HeroCombatantState hero = HeroWithAbility();
            for (int i = 0; i < guardias; i++) hero.AddIncomingBossReduction(HalfMultiplier);

            // Act
            StatusMarks.Collect(hero, 0, BaseMultiplier, _marks);

            // Assert
            Assert.That(_marks.Select(mark => mark.Value), Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void Collect_BossWithPoison_GivesOnlyThePoison()
        {
            // Arrange
            var boss = new BossCombatantState(PassiveBoss());

            // Act
            StatusMarks.Collect(boss, Poison, BaseMultiplier, _marks);

            // Assert
            Assert.That(_marks.Count, Is.EqualTo(1));
            Assert.That(_marks[0].Kind, Is.EqualTo(StatusMarkKind.Poison));
            Assert.That(_marks[0].Value, Is.EqualTo("-5"));
        }

        [Test]
        public void Collect_NothingPending_EmptiesTheList()
        {
            // Arrange
            _marks.Add(new StatusMark(StatusMarkKind.Fury, "+50%"));

            // Act
            StatusMarks.Collect(HeroWithAbility(), 0, BaseMultiplier, _marks);

            // Assert
            Assert.That(_marks, Is.Empty);
        }

        [Test]
        public void Collect_FallenHero_GivesNone()
        {
            // Arrange
            HeroCombatantState hero = HeroWithEverything();
            hero.SetHealth(0);

            // Act
            StatusMarks.Collect(hero, 0, BaseMultiplier, _marks);

            // Assert
            Assert.That(_marks, Is.Empty);
        }

        // ---------------------------------------------------------------- la placa pinta lo mismo que se explica
        [Test]
        public void ShownMarks_OnTheRealPlate_MatchWhatThePlatePaints()
        {
            // Arrange
            HeroCombatantState hero = HeroWithEverything();
            CombatCardStatusUI plate = NewPlate();

            // Act
            plate.Configure((Card3D)null, hero, null);
            plate.AddShownMarks(_shown);

            // Assert
            Assert.That(_shown.Select(shown => shown.Mark.Kind), Is.EqualTo(new[]
            {
                StatusMarkKind.DeathWard, StatusMarkKind.ExtraAction, StatusMarkKind.AttackBonus, StatusMarkKind.RollBonus,
                StatusMarkKind.Fury, StatusMarkKind.Guard, StatusMarkKind.Shield, StatusMarkKind.Cooldown
            }));
            for (int i = 0; i < _shown.Count; i++)
            {
                StatusMark mark = _shown[i].Mark;
                RectTransform painted = _shown[i].Rect;
                Assert.That(painted.gameObject.activeInHierarchy, Is.True, mark.Kind + ": no se ve.");
                Assert.That(painted.GetComponentInChildren<Text>(true).text, Is.EqualTo(mark.Value),
                    mark.Kind + ": el panel diría otro valor que la placa.");
                VfxIcon icon = StatusMarks.Icon(mark.Kind);
                if (icon == VfxIcon.None) continue; // los chips llevan el pictograma de su prefab
                Assert.That(painted.GetComponentInChildren<RawImage>(true).texture, Is.SameAs(CombatVfxIcons.Get(icon)),
                    mark.Kind + ": la placa pinta otro pictograma.");
            }
            Assert.That(_shown[6].Mark.Value, Is.EqualTo(Shield.ToString()));
            Assert.That(_shown[7].Mark.Value, Is.EqualTo(AbilityCooldown.ToString()));
        }

        [Test]
        public void ShownMarks_HeroWithNothingPending_AreNone()
        {
            // Arrange
            CombatCardStatusUI plate = NewPlate();

            // Act
            plate.Configure((Card3D)null, HeroWithAbility(), null);
            plate.AddShownMarks(_shown);

            // Assert: ni los chips apagados ni la plantilla de la fila cuentan.
            Assert.That(_shown, Is.Empty);
        }

        [Test]
        public void ShownMarks_WhileABlowIsNotShownYet_KeepTheValueOnScreen()
        {
            // Arrange
            HeroCombatantState hero = HeroWithEverything();
            CombatCardStatusUI plate = NewPlate();
            plate.Configure((Card3D)null, hero, null);
            plate.HoldPresentation();

            // Act: el golpe ya bajó el escudo en las reglas, pero la placa espera a que se vea.
            hero.SetShield(Shield / 2);
            plate.AddShownMarks(_shown);

            // Assert
            Assert.That(_shown.Single(shown => shown.Mark.Kind == StatusMarkKind.Shield).Mark.Value, Is.EqualTo(Shield.ToString()));
        }

        [Test]
        public void MarksVersion_WhenThePlateShowsTheBlow_GrowsAndTheMarkSaysTheNewValue()
        {
            // Arrange
            HeroCombatantState hero = HeroWithEverything();
            CombatCardStatusUI plate = NewPlate();
            plate.Configure((Card3D)null, hero, null);
            plate.HoldPresentation();
            hero.SetShield(Shield / 2);
            int heldVersion = plate.MarksVersion;

            // Act
            plate.ReleasePresentation();
            plate.AddShownMarks(_shown);

            // Assert: con ese cambio, el tooltip abierto se vuelve a escribir.
            Assert.That(plate.MarksVersion, Is.GreaterThan(heldVersion));
            Assert.That(_shown.Single(shown => shown.Mark.Kind == StatusMarkKind.Shield).Mark.Value, Is.EqualTo((Shield / 2).ToString()));
        }

        // ---------------------------------------------------------------- el prefab y sus textos
        [Test]
        public void Prefab_EveryKind_HasOneCompleteText()
        {
            // Arrange
            StatusMarkTooltipView view = LoadPrefab();

            foreach (StatusMarkKind kind in Enum.GetValues(typeof(StatusMarkKind)))
            {
                // Act
                int entries = view.marcas.Count(entry => entry.marca == kind);
                view.TryGetText(kind, out StatusMarkText text);

                // Assert
                Assert.That(entries, Is.EqualTo(1), kind + ": tiene que haber un elemento, ni más ni menos.");
                Assert.That(text.nombre, Is.Not.Empty, kind + ": sin nombre.");
                Assert.That(text.queHace, Is.Not.Empty, kind + ": sin qué hace.");
                Assert.That(text.cuandoSeGasta, Is.Not.Empty, kind + ": sin cuándo se gasta.");
                Assert.That(text.color.a, Is.EqualTo(1f), kind + ": nombre transparente.");
            }
        }

        [Test]
        public void Prefab_Panel_NeverBlocksThePointer()
        {
            // Arrange
            StatusMarkTooltipView view = LoadPrefab();

            // Act
            Graphic[] graphics = view.GetComponentsInChildren<Graphic>(true);
            GraphicRaycaster[] raycasters = view.GetComponentsInChildren<GraphicRaycaster>(true);

            // Assert
            Assert.That(view.tooltipText, Is.Not.Null, "La vista no tiene asignado su texto.");
            Assert.That(graphics, Is.Not.Empty);
            Assert.That(graphics.Where(graphic => graphic.raycastTarget), Is.Empty, "Taparía los clics de lo que tenga debajo.");
            Assert.That(raycasters, Is.Empty);
        }

        [TestCase(StatusMarkKind.DeathWard, "", "10")]
        [TestCase(StatusMarkKind.ExtraAction, "+1", null)]
        [TestCase(StatusMarkKind.AttackBonus, "+6", null)]
        [TestCase(StatusMarkKind.RollBonus, "+2", null)]
        [TestCase(StatusMarkKind.Fury, "+50%", null)]
        [TestCase(StatusMarkKind.Guard, "−50%", null)]
        [TestCase(StatusMarkKind.Poison, "-5", null)]
        [TestCase(StatusMarkKind.Shield, "40", null)]
        [TestCase(StatusMarkKind.Cooldown, "3", null)]
        public void Compose_EachKind_SaysItsNameItsValueAndItsTexts(StatusMarkKind kind, string value, string amount)
        {
            // Arrange
            StatusMarkTooltipView view = LoadPrefab();
            Assert.That(view.TryGetText(kind, out StatusMarkText text), Is.True, "El prefab no tiene texto para esta marca.");
            var mark = new StatusMark(kind, value, amount);
            string title = value.Length > 0 ? $"<b>{text.nombre} {value}</b>" : $"<b>{text.nombre}</b>";

            // Act
            string panel = StatusMarkTooltipUI.Compose(text, mark, view.colorCuandoSeGasta);

            // Assert: nombre y valor, qué hace y cuándo se gasta, en ese orden y tal como estén escritos en el prefab.
            int titleAt = panel.IndexOf(title, StringComparison.Ordinal);
            int effectAt = panel.IndexOf(text.queHace.Replace(ValuePlaceholder, mark.Amount), StringComparison.Ordinal);
            int spentAt = panel.IndexOf(text.cuandoSeGasta.Replace(ValuePlaceholder, mark.Amount), StringComparison.Ordinal);
            Assert.That(titleAt, Is.GreaterThanOrEqualTo(0), panel);
            Assert.That(effectAt, Is.GreaterThan(titleAt), panel);
            Assert.That(spentAt, Is.GreaterThan(effectAt), panel);
            Assert.That(panel, Does.Not.Contain(ValuePlaceholder), "Quedó un hueco sin rellenar.");
        }

        [Test]
        public void Compose_Protection_SaysTheHealthItLeaves()
        {
            // Arrange
            var text = new StatusMarkText { nombre = "Protección", queHace = "Queda con {valor} PV.", cuandoSeGasta = "Se gasta al salvarlo." };
            HeroCombatantState hero = HeroWithAbility();
            hero.GrantDeathWard(WardHealth);
            StatusMarks.Collect(hero, 0, BaseMultiplier, _marks);

            // Act
            string panel = StatusMarkTooltipUI.Compose(text, _marks[0], Color.gray);

            // Assert: su marca no lleva número; el de la frase son los PV con que deja al héroe.
            Assert.That(panel, Does.Contain("<b>Protección</b>"));
            Assert.That(panel, Does.Contain("Queda con 10 PV."));
        }

        [Test]
        public void Compose_EmptyTexts_LeaveNoBlankLines()
        {
            // Arrange
            var text = new StatusMarkText { nombre = "Furia", queHace = "", cuandoSeGasta = null };

            // Act
            string panel = StatusMarkTooltipUI.Compose(text, new StatusMark(StatusMarkKind.Fury, "+50%"), Color.gray);

            // Assert
            Assert.That(panel.Split('\n').Length, Is.EqualTo(1), panel);
        }

        // ---------------------------------------------------------------- el panel no tapa la marca ni sale de la pantalla
        [TestCase(0f, 0f)]
        [TestCase(0f, 520f)]
        [TestCase(0f, -520f)]
        [TestCase(-940f, 0f)]
        [TestCase(940f, 0f)]
        [TestCase(-940f, 520f)]
        [TestCase(940f, 520f)]
        [TestCase(-940f, -520f)]
        [TestCase(940f, -520f)]
        public void PlacePanel_AnywhereOnScreen_StaysInsideAndOffTheMark(float x, float y)
        {
            // Arrange
            var pointer = new Vector2(x, y);
            var mark = new Rect(x - 20f, y - 10f, 40f, 20f);

            // Act
            Vector2 corner = StatusMarkTooltipUI.PlacePanel(Screen1080, mark, pointer, PanelSize, PointerOffset, Gap);

            // Assert: PlacePanel da la esquina de arriba a la izquierda.
            var panel = new Rect(corner.x, corner.y - PanelSize.y, PanelSize.x, PanelSize.y);
            Assert.That(panel.Overlaps(mark), Is.False, $"{panel} tapa la marca {mark}.");
            Assert.That(panel.Contains(pointer), Is.False, "El panel queda bajo el puntero.");
            Assert.That(panel.xMin, Is.GreaterThanOrEqualTo(Screen1080.xMin));
            Assert.That(panel.xMax, Is.LessThanOrEqualTo(Screen1080.xMax));
            Assert.That(panel.yMin, Is.GreaterThanOrEqualTo(Screen1080.yMin));
            Assert.That(panel.yMax, Is.LessThanOrEqualTo(Screen1080.yMax));
        }

        [Test]
        public void PlacePanel_WithRoomBelow_GoesBelowAndBesideThePointer()
        {
            // Arrange
            var mark = new Rect(-20f, -10f, 40f, 20f);

            // Act
            Vector2 corner = StatusMarkTooltipUI.PlacePanel(Screen1080, mark, Vector2.zero, PanelSize, PointerOffset, Gap);

            // Assert
            Assert.That(corner.x, Is.EqualTo(PointerOffset.x));
            Assert.That(corner.y, Is.LessThanOrEqualTo(mark.yMin - Gap));
        }

        [Test]
        public void PlacePanel_WithoutRoomBelow_GoesAbove()
        {
            // Arrange
            var pointer = new Vector2(0f, -500f);
            var mark = new Rect(-20f, -510f, 40f, 20f);

            // Act
            Vector2 corner = StatusMarkTooltipUI.PlacePanel(Screen1080, mark, pointer, PanelSize, PointerOffset, Gap);

            // Assert
            Assert.That(corner.y - PanelSize.y, Is.GreaterThanOrEqualTo(mark.yMax + Gap));
        }
    }
}
