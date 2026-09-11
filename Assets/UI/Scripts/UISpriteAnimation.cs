using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class UISpriteAnimation : MonoBehaviour
{
    [Tooltip("Fotogramas de la animación, en orden. Se reproducen en bucle al activar el objeto.")]
    [SerializeField] private Sprite[] frames;
    [Tooltip("Duración de cada fotograma en segundos. El GIF infernal usa 0.12 segundos.")]
    [SerializeField, Min(0.01f)] private float frameDuration = 0.12f;

    private Image _image;
    private float _elapsed;
    private int _frameIndex;

    private void OnEnable()
    {
        _image = GetComponent<Image>();
        _elapsed = 0f;
        _frameIndex = 0;
        if (frames != null && frames.Length > 0) _image.sprite = frames[0];
    }

    private void Update()
    {
        if (frames == null || frames.Length < 2 || !_image.isActiveAndEnabled) return;

        float duration = Mathf.Max(0.01f, frameDuration);
        // Keep the GIF's timing even if the game is paused or a frame takes longer than usual.
        _elapsed = (_elapsed + Time.unscaledDeltaTime) % (duration * frames.Length);
        int nextFrame = Mathf.Min((int)(_elapsed / duration), frames.Length - 1);
        if (nextFrame == _frameIndex) return;

        _frameIndex = nextFrame;
        _image.sprite = frames[_frameIndex];
    }
}
