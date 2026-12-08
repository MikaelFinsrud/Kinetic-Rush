using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class Hazard : MonoBehaviour
{
    [SerializeField] private DeathCause _cause = DeathCause.Spikes;

    private void OnCollisionEnter(Collision collision)
    {
        var contact = collision.GetContact(0);
        TryKill(collision.collider, contact.point, contact.normal);
    }

    private void OnTriggerEnter(Collider other)
    {
        Vector3 point = other.bounds.ClosestPoint(transform.position);
        Vector3 normal = (other.bounds.center - transform.position).normalized;
        TryKill(other, point, normal);
    }

    private void TryKill(Collider other, Vector3 point, Vector3 normal)
    {
        var death = other.GetComponentInParent<IDeathReceiver>();
        if (death == null || death.IsDead)
            return;

        var info = new KillInfo(_cause, point, normal, this);
        death.Kill(in info);
    }
}
