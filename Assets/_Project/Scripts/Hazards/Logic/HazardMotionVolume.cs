using UnityEngine;

/// <summary>Player-only trigger. Keep solid coin hit geometry on a separate collider.</summary>
[RequireComponent(typeof(Collider))]
[DisallowMultipleComponent]
public sealed class HazardMotionVolume : MonoBehaviour
{
    [SerializeField] private LayerMask _affectedLayers = Physics.AllLayers;
    [Header("On entry")]
    [SerializeField, Tooltip("Local velocity change in m/s.")]
    private Vector3 _velocityChange;
    [SerializeField, Min(0f)] private float _controlLockSeconds;
    [Header("While inside")]
    [SerializeField, Tooltip("Local acceleration in m/s².")]
    private Vector3 _acceleration;

    private void Reset()
    {
        _affectedLayers = LayerMask.GetMask("Player");
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!TryGetPlayer(other, out var player)) return;

        player.AddVelocityChange(transform.TransformDirection(_velocityChange));
        player.LockControls(_controlLockSeconds);
    }

    private void OnTriggerStay(Collider other)
    {
        if (_acceleration.sqrMagnitude > 0f && TryGetPlayer(other, out var player))
            player.AddAcceleration(transform.TransformDirection(_acceleration));
    }

    private bool TryGetPlayer(Collider other, out KineticPlayerMotor player)
    {
        player = null;
        // Only the motor's body capsule counts. Child sensors must not multiply effects.
        return isActiveAndEnabled && !other.isTrigger && other is CapsuleCollider
            && (_affectedLayers.value & (1 << other.gameObject.layer)) != 0
            && other.TryGetComponent(out player) && player.isActiveAndEnabled;
    }
}
