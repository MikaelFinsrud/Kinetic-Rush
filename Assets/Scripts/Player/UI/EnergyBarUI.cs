using UnityEngine;
using UnityEngine.UI;

public class EnergyBarUI : MonoBehaviour
{
    private const float k_FlashDuration = 0.26f;
    private const float k_FlashInterval = 0.55f;
    private static readonly Color s_DeniedColor = new Color(1f, 0.18f, 0.22f, 0.68f);

    [SerializeField] private Image _energyBar;

    private PlayerEnergy _energy;
    private Image _flash;
    private float _flashRemaining;
    private float _nextFlashTime;

    private void Start()
    {
        _energy = PlayerEnergy.Instance;
        if (_energy == null || _energyBar == null)
            return;

        // Draw across the whole track so the warning is visible with an empty fill.
        var overlay = new GameObject("Insufficient Energy Flash", typeof(Image));
        overlay.layer = _energyBar.gameObject.layer;
        _flash = overlay.GetComponent<Image>();
        RectTransform rect = _flash.rectTransform;
        rect.SetParent(_energyBar.rectTransform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        _flash.sprite = _energyBar.overrideSprite;
        _flash.preserveAspect = _energyBar.preserveAspect;
        _flash.raycastTarget = false;
        _flash.enabled = false;

        _energy.OnEnergyChanged += HandleEnergyChanged;
        _energy.OnInsufficientEnergy += HandleInsufficientEnergy;
        HandleEnergyChanged(_energy.Current, _energy.Max);
    }

    private void OnDisable()
    {
        _flashRemaining = 0f;
        _nextFlashTime = 0f;
        if (_flash != null)
            _flash.enabled = false;
    }

    private void OnDestroy()
    {
        if (_energy != null)
        {
            _energy.OnEnergyChanged -= HandleEnergyChanged;
            _energy.OnInsufficientEnergy -= HandleInsufficientEnergy;
        }

        if (_flash != null)
            Destroy(_flash.gameObject);
    }

    private void Update()
    {
        if (_flashRemaining <= 0f)
            return;

        _flashRemaining = Mathf.Max(0f, _flashRemaining - Time.unscaledDeltaTime);
        float intensity = _flashRemaining / k_FlashDuration;
        Color color = s_DeniedColor;
        color.a *= intensity * intensity;
        _flash.color = color;
        _flash.enabled = _flashRemaining > 0f;
    }

    private void HandleInsufficientEnergy()
    {
        if (!isActiveAndEnabled || Time.unscaledTime < _nextFlashTime)
            return;

        _nextFlashTime = Time.unscaledTime + k_FlashInterval;
        _flashRemaining = k_FlashDuration;
        _flash.color = s_DeniedColor;
        _flash.enabled = true;
    }

    private void HandleEnergyChanged(float current, float maximum)
    {
        _energyBar.fillAmount = maximum > 0f ? current / maximum : 0f;
    }
}
