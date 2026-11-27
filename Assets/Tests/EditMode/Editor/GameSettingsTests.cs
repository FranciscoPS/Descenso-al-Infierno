using DescensoCartas3D.Menus;
using NUnit.Framework;

namespace DescensoCartas3D.Tests.EditMode
{
    /// <summary>Las opciones se guardan y se leen sin perder nada, y lo imposible se corrige al leerlo.</summary>
    public class GameSettingsTests
    {
        /// <summary>Un almacén con la versión actual: lo que guarde Opciones de ahora en adelante.</summary>
        private static MemorySettingsStore CurrentStore()
        {
            var store = new MemorySettingsStore();
            store.SetInt(GameSettingsSerializer.VersionKey, GameSettingsSerializer.CurrentVersion);
            return store;
        }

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
        public void Defaults_NativeFullscreenUnlimitedWith4xMsaa()
        {
            // Act
            GameSettingsData settings = GameSettingsData.Defaults;

            // Assert: pedido del 27-11-2026.
            Assert.That(settings.nativeResolution, Is.True);
            Assert.That(settings.fullscreen, Is.True);
            Assert.That(settings.vSync, Is.False);
            Assert.That(settings.fpsLimit, Is.EqualTo(0), "sin límite");
            Assert.That(settings.idleSaver, Is.False);
            Assert.That(settings.showFps, Is.False);
            Assert.That(settings.antiAliasing, Is.EqualTo(4));
        }

        [Test]
        public void Load_ValuesSavedBeforeVersion2_AreReplacedByTheNewDefaults()
        {
            // Arrange: lo que guardaba Opciones antes del 27-11-2026 (sin clave de versión).
            var store = new MemorySettingsStore();
            store.SetInt(GameSettingsSerializer.NativeKey, 0);
            store.SetInt(GameSettingsSerializer.WidthKey, 1920);
            store.SetInt(GameSettingsSerializer.HeightKey, 1080);
            store.SetInt(GameSettingsSerializer.FpsLimitKey, 60);
            store.SetInt(GameSettingsSerializer.IdleSaverKey, 1);

            // Act
            GameSettingsData settings = GameSettingsSerializer.Load(store);

            // Assert
            Assert.That(settings, Is.EqualTo(GameSettingsData.Defaults));
        }

        [Test]
        public void Save_WritesTheCurrentVersion()
        {
            // Arrange
            var store = new MemorySettingsStore();

            // Act
            GameSettingsSerializer.Save(store, GameSettingsData.Defaults);

            // Assert
            Assert.That(store.GetInt(GameSettingsSerializer.VersionKey, 0), Is.EqualTo(GameSettingsSerializer.CurrentVersion));
        }

        [TestCase(-3, 0)]
        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(3, 2)]
        [TestCase(4, 4)]
        [TestCase(16, 8)]
        public void Sanitized_AntiAliasing_SnapsToASupportedLevel(int stored, int expected)
        {
            // Arrange
            GameSettingsData settings = GameSettingsData.Defaults;
            settings.antiAliasing = stored;

            // Act + Assert
            Assert.That(settings.Sanitized().antiAliasing, Is.EqualTo(expected));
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
                showFps = true,
                antiAliasing = 8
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
            var store = CurrentStore();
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
            var store = CurrentStore();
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
            var store = CurrentStore();
            store.SetInt(GameSettingsSerializer.FpsLimitKey, 0);

            // Act
            GameSettingsData settings = GameSettingsSerializer.Load(store);

            // Assert
            Assert.That(settings.fpsLimit, Is.EqualTo(0));
        }
    }
}
