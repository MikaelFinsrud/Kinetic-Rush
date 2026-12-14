using UnityEngine;

public class CoinPickup : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Coin coin;
    [SerializeField] private PushPullTarget _pushPullTarget;

    private bool _wasPulled;
    private CoinShooter _shooter;
    private int _shooterContacts;

    private void Start()
    {
        if (coin.Shooter != null)
            coin.Shooter.TryGetComponent(out _shooter);
        coin.OnImpact += HandleImpact;
        coin.OnTrigger += HandleTrigger;
        coin.OnExitTrigger += HandleExitTrigger;
        _pushPullTarget.OnPulled += HandlePulled;
    }

    private void HandleImpact(Collider c) 
    {
        if (c.GetComponentInParent<CoinShooter>() != _shooter)
            _wasPulled = false;
    }

    private void HandlePulled()
    {
        _wasPulled = true;
        if (_shooter != null && _shooterContacts > 0)
            _shooter.RecoverCoin(coin);
    }

    private void HandleTrigger(Collider c)
    {
        if (_shooter == null || c.GetComponentInParent<CoinShooter>() != _shooter)
            return;

        _shooterContacts++;
        if (_wasPulled)
            _shooter.RecoverCoin(coin);
    }

    private void HandleExitTrigger(Collider c)
    {
        if (_shooter != null && _shooterContacts > 0 && c.GetComponentInParent<CoinShooter>() == _shooter)
            _shooterContacts--;
    }
}
