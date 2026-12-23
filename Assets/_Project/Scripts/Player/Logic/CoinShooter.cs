using System;
using UnityEngine;

[RequireComponent(typeof(PlayerPushPull))]
public sealed class CoinShooter : MonoBehaviour, IResettable
{
    [Header("Refs")]
    [SerializeField] private Transform _muzzle;
    [SerializeField] private Coin _coinPrefab;
    [SerializeField] private Collider[] _playerColliders;
    [SerializeField] private Rigidbody _playerRigidbody;

    [Header("Shoot Input")]
    [SerializeField] private KeyCode shootKey = KeyCode.E;

    [Header("Tuning")]
    [SerializeField] private float _shootCooldown = 0.15f;
    [SerializeField] private float _coinSpinRadPerSec = 20f;
    [SerializeField] private float yInherit = 0.5f;

    private float _nextShotTime;
    private bool _shotQueued = false;
    private bool _shotHeld;
    private Coin _currentCoin;
    private KineticPlayerMotor _motor;

    internal bool ShotHeld => _shotHeld;

    public event Action OnCoinRecovered;

    public float CooldownProgress => _shootCooldown > 0f
        ? 1f - Mathf.Clamp01((_nextShotTime - Time.time) / _shootCooldown)
        : 1f;

    private void Awake() => TryGetComponent(out _motor);

    private void Update()
    {
        _shotHeld = Input.GetKey(shootKey);
        if (Input.GetKeyDown(shootKey))
        {
            Shoot();
        }
    }

    public void Shoot()
    {
        if (_motor == null || !_motor.ControlsLocked)
            _shotQueued = true;
    }

    internal void CancelShotRequest() => _shotQueued = false;

    private void OnDisable()
    {
        _shotQueued = _shotHeld = false;
    }

    internal bool ConsumeShotRequest()
    {
        if (!_shotQueued) return false;
        _shotQueued = false;
        return Time.time >= _nextShotTime && _muzzle != null && _coinPrefab != null;
    }

    internal Coin SpawnCoin()
    {
        if (_currentCoin != null)
        {
            Destroy(_currentCoin.gameObject); // Prevent more than one coin at a time
        }

        _nextShotTime = Time.time + _shootCooldown;

        var coin = Instantiate(_coinPrefab, _muzzle.position, Quaternion.identity);
        coin.transform.forward = _muzzle.forward;
        _currentCoin = coin;

        Vector3 inherited = Vector3.zero;
        if (_playerRigidbody != null)
        {
            inherited = _playerRigidbody.GetPointVelocity(_muzzle.position);
            inherited = new Vector3(inherited.x, inherited.y * yInherit, inherited.z);
        }

        coin.Shooter = gameObject;
        coin.Launch(inherited, _coinSpinRadPerSec, _playerRigidbody);
        return coin;
    }

    public void RecoverCoin(Coin coin)
    {
        if (coin == null || _currentCoin != coin)
            return;

        _currentCoin = null;
        _nextShotTime = 0f;
        coin.gameObject.SetActive(false);
        Destroy(coin.gameObject);
        OnCoinRecovered?.Invoke();
    }

    public void CaptureInitialState()
    {
    }

    public void RestoreInitialState()
    {
        _nextShotTime = 0f;
        _shotQueued = _shotHeld = false;
        _currentCoin = null;
    }
}
