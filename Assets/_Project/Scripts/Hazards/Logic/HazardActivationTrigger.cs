using UnityEngine;

/// <summary>One player crossing can start several hazards. Stays armed until restart.</summary>
[RequireComponent(typeof(BoxCollider))]
[DisallowMultipleComponent]
public sealed class HazardActivationTrigger : MonoBehaviour, IResettable
{
    public bool Activated { get; private set; }

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other) => TryActivate(other);

    // Restart can leave the player inside without another enter callback.
    private void OnTriggerStay(Collider other) => TryActivate(other);

    private void TryActivate(Collider other)
    {
        if (Activated || !isActiveAndEnabled || other.isTrigger) return;
        if (other.TryGetComponent<KineticPlayerMotor>(out var motor) && motor.isActiveAndEnabled)
            Activated = true;
    }

    public void CaptureInitialState() => Activated = false;
    public void RestoreInitialState() => Activated = false;
}
