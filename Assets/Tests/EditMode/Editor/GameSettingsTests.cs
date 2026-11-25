using DescensoCartas3D.Menus;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>Las opciones se guardan y se leen sin perder nada, y lo imposible se corrige al leerlo.</summary>
    public class GameSettingsTests
    {
        [Test]
        public void Load_EmptyStore_ReturnsDefaults()
        {
            // Arrange
            var store = new MemorySettingsStore();

            // Act
            GameSettingsData settings = GameSettingsSerializer.Load(store);

            // Assert
            Assert.That(settings, Is.EqualTo(GameSettingsData.Defaults));
        }

        [Test]
        public void Defaults_KeepTheOldBudget()
        {
            // Act
            GameSettingsData settings = GameSettingsData.Defaults;

            // Assert: 1920 × 1080 a pantalla completa, sin VSync, 60 FPS, ahorro en reposo y sin contador.
            Assert.That(settings.nativeResolution, Is.False);
            Assert.That(settings.width, Is.EqualTo(1920));
            Assert.That(settings.height, Is.EqualTo(1080));
            Assert.That(settings.fullscreen, Is.True);
            Assert.That(settings.vSync, Is.False);
            Assert.That(settings.fpsLimit, Is.EqualTo(60));
            Assert.That(settings.idleSaver, Is.True);
            Assert.That(settings.showFps, Is.False);
        }

        [Test]
        public void SaveThenLoad_EveryValue_RoundTrips()
        {
            // Arrange
            var store = new MemorySettingsStore();
            var saved = new GameSettingsData
            {
                nativeResolution = true,
                width = 3440,
                height = 1440,
                fullscreen = false,
                vSync = true,
                fpsLimit = 144,
                idleSaver = false,
                showFps = true
            };

            // Act
            GameSettingsSerializer.Save(store, saved);
            GameSettingsData loaded = GameSettingsSerializer.Load(store);

            // Assert
            Assert.That(loaded, Is.EqualTo(saved));
            Assert.That(store.Saves, Is.EqualTo(1));
        }

        [Test]
        public void Load_ImpossibleValues_AreCorrected()
        {
            // Arrange
            var store = new MemorySettingsStore();
            store.SetInt(GameSettingsSerializer.WidthKey, 0);
            store.SetInt(GameSettingsSerializer.HeightKey, -5);
            store.SetInt(GameSettingsSerializer.FpsLimitKey, 3);

            // Act
            GameSettingsData settings = GameSettingsSerializer.Load(store);

            // Assert
            Assert.That(settings.width, Is.EqualTo(GameSettingsData.DefaultWidth));
            Assert.That(settings.height, Is.EqualTo(GameSettingsData.DefaultHeight));
            Assert.That(settings.fpsLimit, Is.EqualTo(GameSettingsData.MinFpsLimit));
        }

        [Test]
        public void Load_NegativeLimit_FallsBackToDefault()
        {
            // Arrange
            var store = new MemorySettingsStore();
            store.SetInt(GameSettingsSerializer.FpsLimitKey, -1);

            // Act
            GameSettingsData settings = GameSettingsSerializer.Load(store);

            // Assert
            Assert.That(settings.fpsLimit, Is.EqualTo(GameSettingsData.DefaultFpsLimit));
        }

        [Test]
        public void Load_UnlimitedLimit_StaysUnlimited()
        {
            // Arrange
            var store = new MemorySettingsStore();
            store.SetInt(GameSettingsSerializer.FpsLimitKey, 0);

            // Act
            GameSettingsData settings = GameSettingsSerializer.Load(store);

            // Assert
            Assert.That(settings.fpsLimit, Is.EqualTo(0));
        }
    }
}
