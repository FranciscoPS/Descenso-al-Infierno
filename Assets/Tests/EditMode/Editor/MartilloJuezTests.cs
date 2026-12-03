using System.Collections.Generic;
using System.Linq;
using DescensoCartas3D.Combat;
using DescensoCartas3D.Vfx;
using NUnit.Framework;
using UnityEngine;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// El mazo del Juez (DAI-28), con el prefab y los tiempos del juego: aparece en el centro de su casilla, se inclina hacia
    /// arriba, espera medio segundo y cae de golpe, más rápido de lo que subió. También hacia dónde mira el mango y en qué orden
    /// caen, con las casillas del tablero de MesaAuto (a 1,2 m unas de otras, con el Juez en el centro).
    /// </summary>
    public class MartilloJuezTests
    {
        private const float Paso = 1f / 240f;
        private const float Eps = 1e-3f;
        /// <summary>Lo alto de la losa sobre el origen de la casilla: nada del mazo puede quedar por debajo.</summary>
        private const float AltoLosa = 0.024f;
        private static readonly Vector3 Casilla = new Vector3(2.4f, 0.1f, 1.2f);

        private VfxCatalogo _catalogo;
        private MartilloJuez _mazo;
        private MartilloJuez.Ritmo _ritmo;

        [SetUp]
        public void SetUp()
        {
            _catalogo = VfxCatalogo.Cargar();
            Assert.That(_catalogo, Is.Not.Null, "No se encontró Resources/Vfx/CatalogoVfx.");
            Assert.That(_catalogo.martillo != null, Is.True, "El catálogo de VFX no tiene mazo.");
            _mazo = Object.Instantiate(_catalogo.martillo);
            CombatPacing.Apply(new CombatPacingProfile());
            _ritmo = CombatPacing.GavelTiming;
        }

        [TearDown]
        public void TearDown()
        {
            if (_mazo != null) Object.DestroyImmediate(_mazo.gameObject);
        }

        // ------------------------------------------------------------------ el gesto

        [Test]
        public void Ritmo_OfTheGame_WaitsHalfASecondAndFallsFasterThanItRises()
        {
            // Assert
            Assert.That(_ritmo.Espera, Is.EqualTo(0.5f));
            Assert.That(_ritmo.Cae, Is.LessThan(_ritmo.Sube * 0.5f));
            Assert.That(CombatPacing.GavelStagger, Is.GreaterThanOrEqualTo(_ritmo.Reposa + _ritmo.Sale),
                "Un mazo se ha ido cuando cae el siguiente: los mangos de dos casillas vecinas no se cruzan.");
        }

        [Test]
        public void En_WhileItAppears_GrowsFromNothingLyingFlat()
        {
            // Arrange
            float mayor = 0f;

            // Act
            for (float t = 0f; t < _ritmo.Aparece; t += Paso)
            {
                MartilloJuez.Pose pose = _mazo.En(t, _ritmo);
                Assert.That(pose.Angulo, Is.EqualTo(0f));
                Assert.That(pose.Alto, Is.EqualTo(0f));
                mayor = Mathf.Max(mayor, pose.Tamano);
            }

            // Assert
            Assert.That(_mazo.En(0f, _ritmo).Tamano, Is.EqualTo(0f).Within(Eps));
            Assert.That(mayor, Is.GreaterThan(1.02f), "Se pasa un poco de su tamaño antes de asentarse.");
            Assert.That(_mazo.En(_ritmo.Aparece, _ritmo).Tamano, Is.EqualTo(1f).Within(Eps));
        }

        [Test]
        public void En_WhileItWaits_StaysUp()
        {
            // Arrange
            float llega = _ritmo.Aparece + _ritmo.Sube;
            MartilloJuez.Pose arriba = _mazo.En(llega, _ritmo);

            // Act + Assert
            Assert.That(arriba.Angulo, Is.GreaterThan(45f));
            for (float t = llega; t < llega + _ritmo.Espera; t += Paso)
            {
                MartilloJuez.Pose pose = _mazo.En(t, _ritmo);
                Assert.That(pose.Angulo, Is.GreaterThanOrEqualTo(arriba.Angulo - Eps));
                Assert.That(pose.Alto, Is.EqualTo(arriba.Alto).Within(Eps));
            }
        }

        [Test]
        public void En_InTheFall_NeverStopsAndIsFlatExactlyAtTheBlow()
        {
            // Arrange
            float anterior = float.MaxValue;

            // Act + Assert
            for (float t = _ritmo.Golpe - _ritmo.Cae + Paso; t < _ritmo.Golpe; t += Paso)
            {
                float angulo = _mazo.En(t, _ritmo).Angulo;
                Assert.That(angulo, Is.LessThan(anterior).And.GreaterThan(0f));
                anterior = angulo;
            }
            MartilloJuez.Pose golpe = _mazo.En(_ritmo.Golpe, _ritmo);
            Assert.That(golpe.Angulo, Is.EqualTo(0f).Within(Eps));
            Assert.That(golpe.Alto, Is.EqualTo(0f).Within(Eps));
            Assert.That(golpe.Tamano, Is.EqualTo(1f).Within(Eps));
        }

        [Test]
        public void En_AfterTheBlow_ReboundsALittleLiesStillAndVanishes()
        {
            // Arrange
            float rebote = 0f;

            // Act
            for (float t = _ritmo.Golpe; t < _ritmo.Golpe + _ritmo.Reposa; t += Paso)
                rebote = Mathf.Max(rebote, _mazo.En(t, _ritmo).Angulo);

            // Assert
            Assert.That(rebote, Is.GreaterThan(0f).And.LessThan(12f));
            Assert.That(_mazo.En(_ritmo.Golpe + _ritmo.Reposa * 0.75f, _ritmo).Angulo, Is.EqualTo(0f).Within(Eps));
            Assert.That(_mazo.En(_ritmo.Total, _ritmo).Tamano, Is.EqualTo(0f).Within(Eps));
            Assert.That(_mazo.En(_ritmo.Total + 1f, _ritmo).Tamano, Is.EqualTo(0f).Within(Eps));
        }

        // ------------------------------------------------------------------ el prefab

        /// <summary>Los vértices de madera y oro en el mundo, tal como está posado el mazo.</summary>
        private List<Vector3> Vertices()
        {
            var vertices = new List<Vector3>();
            foreach (MeshFilter pieza in _mazo.transform.Find("Cuerpo").GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in pieza.sharedMesh.vertices) vertices.Add(pieza.transform.TransformPoint(v));
            return vertices;
        }

        [Test]
        public void Posar_AtEveryInstant_KeepsEveryPartOverTheSlot()
        {
            for (float t = 0f; t <= _ritmo.Total; t += 1f / 60f)
            {
                // Act
                _mazo.Posar(Casilla, t, _ritmo);

                // Assert
                Assert.That(Vertices().Min(v => v.y), Is.GreaterThanOrEqualTo(Casilla.y + AltoLosa), $"A los {t:F2} s el mazo se mete en la casilla.");
            }
        }

        [Test]
        public void Posar_AtTheBlow_LaysTheFaceOnTheCentreOfTheSlotAndTakesTheShadowAway()
        {
            // Act
            _mazo.Posar(Casilla, _ritmo.Golpe, _ritmo);

            // Assert: lo más bajo es la cara que golpea, centrada y casi tocando la losa
            List<Vector3> vertices = Vertices();
            float suelo = vertices.Min(v => v.y);
            List<Vector3> cara = vertices.Where(v => v.y < suelo + Eps).ToList();
            Assert.That(suelo - Casilla.y, Is.LessThan(AltoLosa + 0.02f));
            Assert.That(cara.Average(v => v.x), Is.EqualTo(Casilla.x).Within(0.01f));
            Assert.That(cara.Average(v => v.z), Is.EqualTo(Casilla.z).Within(0.01f));
            Assert.That(_mazo.transform.Find("Sombra").localScale, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Posar_BeforeTheBlow_ShowsTheShadowWhereItWillFall()
        {
            // Act
            _mazo.Posar(Casilla, _ritmo.Golpe - _ritmo.Cae, _ritmo);

            // Assert
            Transform sombra = _mazo.transform.Find("Sombra");
            Assert.That(sombra.localScale, Is.EqualTo(Vector3.one));
            Assert.That(sombra.position.x, Is.EqualTo(Casilla.x).Within(Eps));
            Assert.That(sombra.position.z, Is.EqualTo(Casilla.z).Within(Eps));
            Assert.That(sombra.position.y, Is.GreaterThan(Casilla.y + AltoLosa), "Va sobre la losa, no dentro.");
        }

        [Test]
        public void Catalogue_HasWhatFliesOffWithTheBlow()
        {
            // Assert
            Assert.That(_catalogo.martillazo != null, Is.True);
            Assert.That(_catalogo.martillazo.GetComponentsInChildren<ParticleSystem>().Length, Is.GreaterThan(0));
        }

        // ------------------------------------------------------------------ hacia dónde mira y en qué orden caen

        [TestCase(-3.6f, 0f, 1f)]
        [TestCase(-2.4f, 1.2f, 1f)]
        [TestCase(3.6f, -1.2f, -1f)]
        [TestCase(2.4f, 0f, -1f)]
        [TestCase(-1.2f, -3.6f, 1f)]
        [TestCase(1.2f, -2.4f, -1f)]
        [TestCase(0f, -2.4f, 1f)] // En la columna del Juez no hay lado: a la derecha.
        public void Giro_OfASlot_PutsTheHandleOnTheJudgesSideAlmostAcrossTheScreen(float x, float z, float expectedSide)
        {
            // Act
            Vector3 mango = _mazo.Giro(new Vector3(x, 0f, z), Vector3.zero, Vector3.right) * Vector3.right;

            // Assert
            Assert.That(Mathf.Sign(mango.x), Is.EqualTo(expectedSide));
            Assert.That(Vector3.Angle(mango, Vector3.right * expectedSide), Is.LessThan(21f), "De lado se lee como un mazo; de punta, como un barril.");
            Assert.That(mango.y, Is.EqualTo(0f).Within(Eps));
        }

        [Test]
        public void DeFueraADentro_OneSlotPerColumn_GoesFromTheEdgesToTheJudgesColumnLeftFirst()
        {
            // Arrange
            var casillas = new List<Vector3>();
            foreach (float x in new[] { 0f, 2.4f, -1.2f, 3.6f, -2.4f, 1.2f, -3.6f }) casillas.Add(new Vector3(x, 0f, -x * 0.5f));

            // Act
            casillas.Sort((a, b) => MartilloJuez.DeFueraADentro(a, b, Vector3.zero, Vector3.right));

            // Assert
            Assert.That(casillas.Select(c => c.x), Is.EqualTo(new[] { -3.6f, 3.6f, -2.4f, 2.4f, -1.2f, 1.2f, 0f }));
        }

        [Test]
        public void DeFueraADentro_TwoSlotsOfAColumn_TheNearerToTheCameraGoesFirst()
        {
            // Arrange
            Vector3 lejos = new Vector3(-2.4f, 0f, 1.2f), cerca = new Vector3(-2.4f, 0f, -1.2f);

            // Act
            int orden = MartilloJuez.DeFueraADentro(cerca, lejos, Vector3.zero, Vector3.right);

            // Assert: el mazo en alto de la de delante taparía el golpe de la de atrás
            Assert.That(orden, Is.LessThan(0));
        }
    }
}
