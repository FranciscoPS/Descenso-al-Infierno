using System.Collections.Generic;
using UnityEngine;

namespace DescensoCartas3D.Menus
{
    /// <summary>
    /// El panel de Opciones (prefab <c>Opciones</c>, el mismo en el menú principal y en la pausa). Cada control
    /// aplica y guarda su valor al momento (<see cref="GameSettings.Set"/>):
    /// <list type="bullet">
    /// <item><b>Resolución:</b> las del monitor de menor a mayor (◄ más pequeña, ► más grande), con la nativa al final.
    /// En el editor se ve gris con el tamaño de la vista Game (ahí la resolución la decide esa vista).</item>
    /// <item><b>Pantalla completa</b> y <b>VSync:</b> grises en el editor, por la misma razón.</item>
    /// <item><b>Antialiasing:</b> MSAA desactivado, 2×, 4× u 8×. Funciona también en el editor.</item>
    /// <item><b>Límite de FPS:</b> con VSync se ve gris y muestra la frecuencia del monitor, que es la que manda.</item>
    /// <item><b>Ahorro en reposo</b> (30 FPS con la mesa quieta) y <b>Mostrar FPS</b> (contador arriba a la izquierda).</item>
    /// </list>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MenuScreen))]
    public sealed class OptionsPanel : MonoBehaviour
    {
        [SerializeField] private OptionSelector resolution;
        [SerializeField] private OptionSwitch fullscreen;
        [SerializeField] private OptionSelector antiAliasing;
        [SerializeField] private OptionSwitch vSync;
        [SerializeField] private OptionSelector fpsLimit;
        [SerializeField] private OptionSwitch idleSaver;
        [SerializeField] private OptionSwitch showFps;
        [Tooltip("Nota que solo se ve en el editor: la resolución, la pantalla completa y el VSync se prueban en el ejecutable.")]
        [SerializeField] private GameObject editorNote;

        private MenuScreen _screen;
        private bool _wired;
        private bool _refreshing;
        private readonly List<ResolutionChoice> _resolutions = new List<ResolutionChoice>();
        private readonly List<int> _fps = new List<int>();
        private readonly List<int> _antiAliasing = new List<int>();
        private readonly List<string> _labels = new List<string>();
        private readonly List<string> _details = new List<string>();

        private MenuScreen Menu => _screen != null ? _screen : _screen = GetComponent<MenuScreen>();

        /// <summary>Si el panel está abierto (y no cerrándose).</summary>
        public bool IsOpen => Menu.IsOpen;

        /// <summary>Abre el panel (con su entrada).</summary>
        public void Open() => Menu.Open();

        /// <summary>Botón Volver.</summary>
        public void Close() => Menu.Close();

        private void Awake() => Wire();

        private void Wire()
        {
            if (_wired) return;
            _wired = true;
            if (resolution != null) resolution.Changed += OnResolution;
            if (fpsLimit != null) fpsLimit.Changed += OnFpsLimit;
            if (antiAliasing != null) antiAliasing.Changed += OnAntiAliasing;
            if (fullscreen != null)
                fullscreen.Changed += value =>
                {
                    GameSettingsData s = GameSettings.Current;
                    s.fullscreen = value;
                    Save(s);
                };
            if (vSync != null)
                vSync.Changed += value =>
                {
                    GameSettingsData s = GameSettings.Current;
                    s.vSync = value;
                    Save(s);
                };
            if (idleSaver != null)
                idleSaver.Changed += value =>
                {
                    GameSettingsData s = GameSettings.Current;
                    s.idleSaver = value;
                    Save(s);
                };
            if (showFps != null)
                showFps.Changed += value =>
                {
                    GameSettingsData s = GameSettings.Current;
                    s.showFps = value;
                    Save(s);
                };
        }

        private void OnEnable()
        {
            Wire();
            GameSettings.Changed += OnSettingsChanged;
            Refresh();
        }

        private void OnDisable() => GameSettings.Changed -= OnSettingsChanged;

        private void OnSettingsChanged(GameSettingsData settings) => Refresh();

        private void Save(GameSettingsData settings)
        {
            if (_refreshing) return;
            GameSettings.Set(settings);
        }

        private void OnResolution(int index)
        {
            if (index < 0 || index >= _resolutions.Count) return;
            Save(DisplayOptions.WithResolution(GameSettings.Current, _resolutions[index]));
        }

        private void OnFpsLimit(int index)
        {
            if (index < 0 || index >= _fps.Count) return;
            GameSettingsData settings = GameSettings.Current;
            settings.fpsLimit = _fps[index];
            Save(settings);
        }

        private void OnAntiAliasing(int index)
        {
            if (index < 0 || index >= _antiAliasing.Count) return;
            GameSettingsData settings = GameSettings.Current;
            settings.antiAliasing = _antiAliasing[index];
            Save(settings);
        }

        /// <summary>Pone cada control con el valor en uso y decide cuáles se pueden usar.</summary>
        public void Refresh()
        {
            _refreshing = true;
            try
            {
                GameSettingsData settings = GameSettings.Current;
                bool editor = Application.isEditor;
                bool canDisplay = GameDisplaySettings.CanChangeDisplay;

                if (resolution != null)
                {
                    if (canDisplay)
                    {
                        var sizes = new List<Vector2Int>();
                        foreach (Resolution mode in Screen.resolutions) sizes.Add(new Vector2Int(mode.width, mode.height));
                        _resolutions.Clear();
                        _resolutions.AddRange(DisplayOptions.BuildResolutionChoices(sizes, GameDisplaySettings.NativeSize));
                        _labels.Clear();
                        _details.Clear();
                        foreach (ResolutionChoice choice in _resolutions)
                        {
                            _labels.Add(DisplayOptions.SizeLabel(choice.Width, choice.Height));
                            _details.Add(DisplayOptions.ResolutionDetail(choice));
                        }
                        resolution.SetOptions(_labels, _details, DisplayOptions.IndexOf(_resolutions, settings));
                        resolution.SetInteractable(_resolutions.Count > 1);
                    }
                    else
                    {
                        int width = Screen.width;
                        int height = Screen.height;
                        resolution.ShowFixed(DisplayOptions.SizeLabel(width, height), "Vista Game");
                        resolution.SetInteractable(false);
                    }
                }

                if (fullscreen != null)
                {
                    fullscreen.SetValue(settings.fullscreen, true);
                    fullscreen.SetInteractable(canDisplay);
                }
                if (antiAliasing != null)
                {
                    _antiAliasing.Clear();
                    _antiAliasing.AddRange(DisplayOptions.BuildAntiAliasingChoices());
                    _labels.Clear();
                    _details.Clear();
                    foreach (int samples in _antiAliasing)
                    {
                        _labels.Add(DisplayOptions.AntiAliasingLabel(samples));
                        _details.Add(DisplayOptions.AntiAliasingDetail(samples));
                    }
                    antiAliasing.SetOptions(_labels, _details, DisplayOptions.IndexOfAntiAliasing(_antiAliasing, settings.antiAliasing));
                    antiAliasing.SetInteractable(true);
                }
                if (vSync != null)
                {
                    vSync.SetValue(settings.vSync, true);
                    vSync.SetInteractable(!editor);
                }

                if (fpsLimit != null)
                {
                    double refresh = Screen.currentResolution.refreshRateRatio.value;
                    int monitor = DisplayOptions.MonitorFps(refresh);
                    if (settings.vSync && !editor)
                    {
                        fpsLimit.ShowFixed(monitor > 0 ? DisplayOptions.FpsLabel(monitor) : "Monitor", "Monitor · VSync");
                        fpsLimit.SetInteractable(false);
                    }
                    else
                    {
                        _fps.Clear();
                        _fps.AddRange(DisplayOptions.BuildFpsChoices(refresh));
                        _labels.Clear();
                        _details.Clear();
                        foreach (int fps in _fps)
                        {
                            _labels.Add(DisplayOptions.FpsLabel(fps));
                            _details.Add(fps <= 0 ? string.Empty : fps == monitor ? "FPS · Monitor" : "FPS");
                        }
                        fpsLimit.SetOptions(_labels, _details, DisplayOptions.IndexOfFps(_fps, settings.fpsLimit));
                        fpsLimit.SetInteractable(true);
                    }
                }

                if (idleSaver != null)
                {
                    idleSaver.SetValue(settings.idleSaver, true);
                    idleSaver.SetInteractable(true);
                }
                if (showFps != null)
                {
                    showFps.SetValue(settings.showFps, true);
                    showFps.SetInteractable(true);
                }
                if (editorNote != null && editorNote.activeSelf != editor) editorNote.SetActive(editor);
            }
            finally
            {
                _refreshing = false;
            }
        }
    }
}
