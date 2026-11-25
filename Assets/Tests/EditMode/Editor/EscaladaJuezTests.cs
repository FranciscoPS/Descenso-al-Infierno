using DescensoCartas3D.Entorno;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// El escenario que acompaña la pelea: qué etapa dispara cada aviso. La isla se parte con la segunda fase del Juez y se
    /// desmorona y arde cuando le queda un 25 % de vida.
    /// </summary>
    public class EscaladaJuezTests
    {
        private static EscaladaJuez.Etapa[] EtapasDelJuez() => new[]
        {
            new EscaladaJuez.Etapa { disparo = DisparoEtapa.FaseDelJuez, fase = 0 },
            new EscaladaJuez.Etapa { disparo = DisparoEtapa.VidaDelJuez, vida = 0.25f }
        };

        [Test]
        public void EtapaDeFase_SecondPhaseAnnounced_PicksTheIslandBreak()
        {
            // Act
            int etapa = EscaladaJuez.EtapaDeFase(EtapasDelJuez(), 0);

            // Assert
            Assert.That(etapa, Is.EqualTo(0));
        }

        [Test]
        public void EtapaDeFase_PhaseWithoutStage_PicksNothing()
        {
            // Act
            int etapa = EscaladaJuez.EtapaDeFase(EtapasDelJuez(), 1);

            // Assert
            Assert.That(etapa, Is.EqualTo(-1));
        }

        [TestCase(0.6f, -1)]
        [TestCase(0.26f, -1)]
        [TestCase(0.25f, 1)]
        [TestCase(0.1f, 1)]
        [TestCase(0f, 1)]
        public void UltimaEtapaPorVida_JudgeHealth_CrumblesAtAQuarter(float vida, int esperada)
        {
            // Act
            int etapa = EscaladaJuez.UltimaEtapaPorVida(EtapasDelJuez(), vida);

            // Assert
            Assert.That(etapa, Is.EqualTo(esperada));
        }

        [Test]
        public void UltimaEtapaPorVida_TwoThresholdsCrossedAtOnce_PicksTheLastOne()
        {
            // Arrange
            var etapas = new[]
            {
                new EscaladaJuez.Etapa { disparo = DisparoEtapa.VidaDelJuez, vida = 0.5f },
                new EscaladaJuez.Etapa { disparo = DisparoEtapa.VidaDelJuez, vida = 0.25f }
            };

            // Act
            int etapa = EscaladaJuez.UltimaEtapaPorVida(etapas, 0.2f);

            // Assert
            Assert.That(etapa, Is.EqualTo(1));
        }
    }
}
