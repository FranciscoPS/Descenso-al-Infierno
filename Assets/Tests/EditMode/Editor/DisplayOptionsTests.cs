using System.Collections.Generic;
using DescensoCartas3D.Menus;
using NUnit.Framework;
using UnityEngine;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>
    /// Reglas de Opciones sin pantalla: qué resoluciones se ofrecen (de menor a mayor, con la nativa al final), cómo se
    /// llaman, qué tamaño de render piden unas opciones y qué límites de FPS y niveles de antialiasing se ofrecen.
    /// </summary>
    public class DisplayOptionsTests
    {
        private static readonly Vector2Int Ultrawide = new Vector2Int(3440, 1440);

        private static List<Vector2Int> UltrawideModes() => new List<Vector2Int>
        {
            new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1080),
            new Vector2Int(3440, 1440), new Vector2Int(2560, 1440), new Vector2Int(1920, 1080), // misma medida a otra frecuencia
            new Vector2Int(800, 600), new Vector2Int(640, 480)
        };

        [Test]
        public void BuildResolutionChoices_UltrawideMonitor_PutsNativeLast()
        {
            // Act
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(UltrawideModes(), Ultrawide);

            // Assert: la flecha derecha lleva a la más grande, que es la nativa.
            Assert.That(choices[choices.Count - 1].IsNative, Is.True);
            Assert.That(choices[choices.Count - 1].Size, Is.EqualTo(Ultrawide));
            Assert.That(choices.FindAll(c => c.IsNative).Count, Is.EqualTo(1));
        }

        [Test]
        public void BuildResolutionChoices_RepeatedModes_AppearOnce()
        {
            // Act
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(UltrawideModes(), Ultrawide);

            // Assert: 3440 × 1440 solo como nativa y 1920 × 1080 una sola vez aunque el monitor la liste dos veces.
            Assert.That(choices.FindAll(c => c.Size == Ultrawide).Count, Is.EqualTo(1));
            Assert.That(choices.FindAll(c => c.Size == new Vector2Int(1920, 1080)).Count, Is.EqualTo(1));
        }

        [Test]
        public void BuildResolutionChoices_TinyModes_AreDropped()
        {
            // Act
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(UltrawideModes(), Ultrawide);

            // Assert
            Assert.That(choices.Exists(c => c.Width < DisplayOptions.MinWidth || c.Height < DisplayOptions.MinHeight), Is.False);
        }

        [Test]
        public void BuildResolutionChoices_Ultrawide_GoFromSmallestToLargest()
        {
            // Act
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(UltrawideModes(), Ultrawide);

            // Assert: ◄ 1280 × 720, 1920 × 1080, 2560 × 1080, 2560 × 1440, 3440 × 1440 (nativa) ►.
            var expected = new[]
            {
                new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1080),
                new Vector2Int(2560, 1440), Ultrawide
            };
            Assert.That(choices.Count, Is.EqualTo(expected.Length));
            for (int i = 0; i < expected.Length; i++) Assert.That(choices[i].Size, Is.EqualTo(expected[i]));
        }

        [Test]
        public void BuildResolutionChoices_SameHeight_NarrowerComesFirst()
        {
            // Arrange: un 32:9 lista 1920 × 1080, 2560 × 1080 y 3840 × 1080 (todas del mismo alto).
            var modes = new List<Vector2Int> { new Vector2Int(3840, 1080), new Vector2Int(1920, 1080), new Vector2Int(2560, 1080) };

            // Act
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(modes, new Vector2Int(5120, 1440));

            // Assert
            Assert.That(choices[0].Size, Is.EqualTo(new Vector2Int(1920, 1080)));
            Assert.That(choices[1].Size, Is.EqualTo(new Vector2Int(2560, 1080)));
            Assert.That(choices[2].Size, Is.EqualTo(new Vector2Int(3840, 1080)));
        }

        [Test]
        public void BuildResolutionChoices_ModeLargerThanMonitor_IsDropped()
        {
            // Arrange: un portátil 1600 × 900 que lista un modo mayor.
            var modes = new List<Vector2Int> { new Vector2Int(2560, 1440), new Vector2Int(1280, 720) };

            // Act
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(modes, new Vector2Int(1600, 900));

            // Assert: ni 2560 × 1440 ni 1920 × 1080 caben.
            Assert.That(choices.Exists(c => c.Width > 1600 || c.Height > 900), Is.False);
        }

        [Test]
        public void BuildResolutionChoices_MonitorDoesNotListFullHd_StillOffersIt()
        {
            // Arrange
            var modes = new List<Vector2Int> { new Vector2Int(2560, 1080) };

            // Act
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(modes, Ultrawide);

            // Assert
            Assert.That(choices.Exists(c => c.Size == new Vector2Int(1920, 1080)), Is.True);
        }

        [Test]
        public void IndexOf_NativeSetting_SelectsNativeEntry()
        {
            // Arrange
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(UltrawideModes(), Ultrawide);
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.nativeResolution = true;

            // Act
            int index = DisplayOptions.IndexOf(choices, settings);

            // Assert
            Assert.That(choices[index].IsNative, Is.True);
        }

        [Test]
        public void IndexOf_DefaultSettings_SelectsNative()
        {
            // Arrange
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(UltrawideModes(), Ultrawide);

            // Act
            int index = DisplayOptions.IndexOf(choices, GameSettingsData.Defaults);

            // Assert
            Assert.That(choices[index].IsNative, Is.True);
        }

        [Test]
        public void IndexOf_ChosenSize_SelectsThatSize()
        {
            // Arrange
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(UltrawideModes(), Ultrawide);
            GameSettingsData settings = DisplayOptions.WithResolution(GameSettingsData.Defaults, new ResolutionChoice(2560, 1080, false));

            // Act
            int index = DisplayOptions.IndexOf(choices, settings);

            // Assert
            Assert.That(choices[index].Size, Is.EqualTo(new Vector2Int(2560, 1080)));
            Assert.That(choices[index].IsNative, Is.False);
        }

        [Test]
        public void IndexOf_SavedSizeMissingOnThisMonitor_FallsBackToNative()
        {
            // Arrange: se guardó 3840 × 1600 en otro monitor.
            List<ResolutionChoice> choices = DisplayOptions.BuildResolutionChoices(UltrawideModes(), Ultrawide);
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.nativeResolution = false;
            settings.width = 3840;
            settings.height = 1600;

            // Act
            int index = DisplayOptions.IndexOf(choices, settings);

            // Assert
            Assert.That(choices[index].IsNative, Is.True);
        }

        [Test]
        public void WithResolution_NativeChoice_StoresTheNativeFlag()
        {
            // Act
            GameSettingsData settings = DisplayOptions.WithResolution(GameSettingsData.Defaults, new ResolutionChoice(3440, 1440, true));

            // Assert
            Assert.That(settings.nativeResolution, Is.True);
        }

        [TestCase(2560, 1080, "21:9")]
        [TestCase(3440, 1440, "21:9")]
        [TestCase(3840, 1600, "21:9")]
        [TestCase(5120, 1440, "32:9")]
        [TestCase(3840, 1080, "32:9")]
        [TestCase(1920, 1080, "16:9")]
        [TestCase(1366, 768, "16:9")]
        [TestCase(1920, 1200, "16:10")]
        [TestCase(1024, 768, "4:3")]
        [TestCase(1280, 1024, "5:4")]
        [TestCase(3024, 1964, "")]
        public void AspectLabel_KnownMonitors_UseTheirCommercialName(int width, int height, string expected)
        {
            // Act
            string label = DisplayOptions.AspectLabel(width, height);

            // Assert
            Assert.That(label, Is.EqualTo(expected));
        }

        [Test]
        public void ResolutionDetail_Native_SaysNativeAndAspect()
        {
            // Act
            string detail = DisplayOptions.ResolutionDetail(new ResolutionChoice(3440, 1440, true));

            // Assert
            Assert.That(detail, Is.EqualTo("Nativa · 21:9"));
        }

        [Test]
        public void TargetSize_FullscreenNative_IsTheMonitor()
        {
            // Arrange
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.nativeResolution = true;

            // Act
            Vector2Int size = DisplayOptions.TargetSize(settings, Ultrawide);

            // Assert
            Assert.That(size, Is.EqualTo(Ultrawide));
        }

        [Test]
        public void TargetSize_WindowedNative_IsAFullHdWindow()
        {
            // Arrange: una ventana del tamaño del monitor no cabe con su barra.
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.nativeResolution = true;
            settings.fullscreen = false;

            // Act
            Vector2Int size = DisplayOptions.TargetSize(settings, Ultrawide);

            // Assert
            Assert.That(size, Is.EqualTo(new Vector2Int(1920, 1080)));
        }

        [Test]
        public void TargetSize_DefaultSettings_IsTheMonitor()
        {
            // Act: por defecto, nativa a pantalla completa.
            Vector2Int size = DisplayOptions.TargetSize(GameSettingsData.Defaults, Ultrawide);

            // Assert
            Assert.That(size, Is.EqualTo(Ultrawide));
        }

        [Test]
        public void TargetSize_ChosenSizeInFullscreen_IsThatSize()
        {
            // Arrange
            GameSettingsData settings = DisplayOptions.WithResolution(GameSettingsData.Defaults, new ResolutionChoice(1920, 1080, false));

            // Act
            Vector2Int size = DisplayOptions.TargetSize(settings, Ultrawide);

            // Assert
            Assert.That(size, Is.EqualTo(new Vector2Int(1920, 1080)));
        }

        [Test]
        public void TargetSize_SizeLargerThanMonitorInFullscreen_UsesTheMonitor()
        {
            // Arrange
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.nativeResolution = false;
            settings.width = 5120;
            settings.height = 1440;

            // Act
            Vector2Int size = DisplayOptions.TargetSize(settings, Ultrawide);

            // Assert
            Assert.That(size, Is.EqualTo(Ultrawide));
        }

        [Test]
        public void TargetSize_WindowLargerThanMonitor_ShrinksKeepingProportion()
        {
            // Arrange: ventana de 1920 × 1080 en un portátil de 1600 × 900.
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.fullscreen = false;

            // Act
            Vector2Int size = DisplayOptions.TargetSize(settings, new Vector2Int(1600, 900));

            // Assert
            Assert.That(size, Is.EqualTo(new Vector2Int(1600, 900)));
        }

        [Test]
        public void BuildFpsChoices_OddMonitor_AddsItsRefreshAndEndsUnlimited()
        {
            // Act: un ultrawide de 175 Hz.
            List<int> choices = DisplayOptions.BuildFpsChoices(175.0);

            // Assert
            Assert.That(choices, Is.EqualTo(new List<int> { 30, 60, 90, 120, 144, 165, 175, 240, 0 }));
        }

        [Test]
        public void BuildFpsChoices_StandardMonitor_DoesNotRepeatIt()
        {
            // Act: 59,94 Hz se redondea a 60, que ya está.
            List<int> choices = DisplayOptions.BuildFpsChoices(59.94);

            // Assert
            Assert.That(choices.FindAll(f => f == 60).Count, Is.EqualTo(1));
        }

        [Test]
        public void IndexOfFps_MissingLimit_PicksTheClosest()
        {
            // Arrange
            List<int> choices = DisplayOptions.BuildFpsChoices(60.0);

            // Act
            int index = DisplayOptions.IndexOfFps(choices, 100);

            // Assert
            Assert.That(choices[index], Is.EqualTo(90));
        }

        [Test]
        public void BackdropFov_NarrowerThanBackdrop_KeepsTheSceneFov()
        {
            // Act: 16:9 cabe en un fondo que cubre hasta 1,85.
            float fov = BackdropAspectFit.FittedFov(36f, 16f / 9f, 1.85f);

            // Assert
            Assert.That(fov, Is.EqualTo(36f));
        }

        [Test]
        public void BackdropFov_SuperUltrawide_KeepsTheBackdropWidth()
        {
            // Act: 32:9 en un fondo que cubre hasta 1,85.
            float fov = BackdropAspectFit.FittedFov(36f, 32f / 9f, 1.85f);

            // Assert: el ancho que se ve (tan del medio campo × proporción) es el mismo que a 1,85.
            float seen = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * (32f / 9f);
            float backdrop = Mathf.Tan(18f * Mathf.Deg2Rad) * 1.85f;
            Assert.That(seen, Is.EqualTo(backdrop).Within(1e-4f));
            Assert.That(fov, Is.LessThan(36f));
        }

        [Test]
        public void BuildAntiAliasingChoices_GoFromOffTo8x()
        {
            // Act
            List<int> choices = DisplayOptions.BuildAntiAliasingChoices();

            // Assert
            Assert.That(choices, Is.EqualTo(new List<int> { 0, 2, 4, 8 }));
        }

        [TestCase(0, "Desactivado", "")]
        [TestCase(2, "2×", "MSAA")]
        [TestCase(4, "4×", "MSAA")]
        [TestCase(8, "8×", "MSAA")]
        public void AntiAliasingLabel_EachLevel_HasItsName(int samples, string label, string detail)
        {
            // Act + Assert
            Assert.That(DisplayOptions.AntiAliasingLabel(samples), Is.EqualTo(label));
            Assert.That(DisplayOptions.AntiAliasingDetail(samples), Is.EqualTo(detail));
        }

        [Test]
        public void IndexOfAntiAliasing_Defaults_Picks4x()
        {
            // Arrange
            List<int> choices = DisplayOptions.BuildAntiAliasingChoices();

            // Act
            int index = DisplayOptions.IndexOfAntiAliasing(choices, GameSettingsData.Defaults.antiAliasing);

            // Assert
            Assert.That(choices[index], Is.EqualTo(4));
        }

        [Test]
        public void IndexOfAntiAliasing_UnsupportedLevel_PicksTheOneBelow()
        {
            // Arrange
            List<int> choices = DisplayOptions.BuildAntiAliasingChoices();

            // Act
            int index = DisplayOptions.IndexOfAntiAliasing(choices, 6);

            // Assert
            Assert.That(choices[index], Is.EqualTo(4));
        }

        [Test]
        public void IndexOfFps_Unlimited_PicksUnlimited()
        {
            // Arrange
            List<int> choices = DisplayOptions.BuildFpsChoices(144.0);

            // Act
            int index = DisplayOptions.IndexOfFps(choices, 0);

            // Assert
            Assert.That(choices[index], Is.EqualTo(0));
            Assert.That(DisplayOptions.FpsLabel(choices[index]), Is.EqualTo("Sin límite"));
        }
    }
}
