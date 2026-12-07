using UnityEngine;
using UnityEngine.UI;

public class EnergyBarUI : MonoBehaviour
{
    [SerializeField] private Image _energyBar;

    private void Start()
    {
        if (PlayerEnergy.Instance != null)
        {
            PlayerEnergy.Instance.OnEnergyChanged += HandleEnergyChanged;
        }
    }

    private void HandleEnergyChanged(float current, float maximum)
    {
        _energyBar.fillAmount = current / maximum;
    }
}
