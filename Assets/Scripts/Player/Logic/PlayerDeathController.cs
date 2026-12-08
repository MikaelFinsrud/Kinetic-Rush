using UnityEngine;
using System;

[DisallowMultipleComponent]
public sealed class PlayerDeathController : MonoBehaviour, IDeathReceiver, IResettable
{
    public bool IsDead { get; private set; }

    public event Action<KillInfo> Died;

    [Header("Optional refs")]
    [SerializeField] private Rigidbody _rb;
    [SerializeField] private MonoBehaviour[] _disableOnDeath; // movement, input, etc.

    public void Kill(in KillInfo info)
    {
        if (IsDead) return;
        IsDead = true;

        SetGameplayScriptsEnabled(false);

        // Stop physics quickly (optional)
        if (_rb != null)
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.isKinematic = true;
        }

        Died?.Invoke(info);
    }

    private void SetGameplayScriptsEnabled(bool enabled)
    {
        if (_disableOnDeath == null)
            return;

        foreach (MonoBehaviour behaviour in _disableOnDeath)
        {
            if (behaviour != null)
                behaviour.enabled = enabled;
        }
    }

    public void CaptureInitialState()
    {

    }

    public void RestoreInitialState()
    {
        SetGameplayScriptsEnabled(true);

        IsDead = false;
    }
}
