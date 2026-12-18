using UnityEngine;
using System;
using System.Collections.Generic;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-25)]
public sealed class Coin : MonoBehaviour, IResettable
{
    [Header("Refs")]
    [SerializeField] private Rigidbody _rb;
    [SerializeField] private PushPullTarget _pushPullTarget;

    [Header("Tuning")]
    [SerializeField, Min(0)] private float _killSpeed = 4f;
    [SerializeField] private float impulseBackToPlayerBuffer = 0.2f;

    public GameObject Shooter { get; set; }
    internal PushPullTarget PushTarget => _pushPullTarget;

    private float _reactionDeadline;
    private bool _shotInFlight;
    private CombatItem _item;
    private EnemySection _pendingHit;
    private bool _redirected;
    private bool _reactionQueued;
    private bool _settleOnImpact;
    private Vector3 _settledPosition;
    private float _halfThickness;
    private Vector3 _impactNormal;
    private bool _canImpulseBackToPlayer;
    private readonly HashSet<Collider> _solidSurfaceContacts = new();
    public bool isAttached = false;

    internal bool IsTouchingSolidSurface
    {
        get
        {
            foreach (Collider surface in _solidSurfaceContacts)
            {
                if (surface != null && surface.enabled && surface.gameObject.activeInHierarchy)
                    return true;
            }

            return false;
        }
    }

    public event Action<Collider> OnImpact;
    public event Action<Collider> OnTrigger;
    public event Action<Collider> OnExitTrigger;

    private void Awake()
    {
        if (TryGetComponent(out BoxCollider coinCollider))
            _halfThickness = 0.5f * coinCollider.size.y * Mathf.Abs(transform.lossyScale.y);

        TryGetComponent(out _item);
        if (TryGetComponent(out AudioSource sound)) sound.pitch = UnityEngine.Random.Range(0.75f, 0.9f);
        _pushPullTarget.OnPushed += HandleImpulse;
        _pushPullTarget.OnPulled += HandlePull;
    }

    private void Reset()
    {
        _rb = GetComponentInParent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        if (_pendingHit)
        {
            ResolveEnemyHit();
            return;
        }
        if (_impactNormal != Vector3.zero)
        {
            AlignFlatToSurfaceNormal(_impactNormal);
            _impactNormal = Vector3.zero;
        }

        if (_reactionQueued)
        {
            _reactionQueued = false;
            ImpulseBackToPlayer();
        }

        if (_settleOnImpact)
        {
            _settleOnImpact = false;
            // Changing constraints can resync the body from its Transform in this same step.
            transform.SetPositionAndRotation(_settledPosition, _rb.rotation);
            _rb.position = _settledPosition;
            _rb.linearVelocity = Vector3.zero;
        }

    }

    private void OnCollisionEnter(Collision c)
    {
        ContactPoint contact = c.GetContact(0);
        if (_item && _item.Hostile) return;
        if (c.collider.TryGetComponent(out EnemySection section))
        {
            // PhysX can report both boxes in either order during the same simulation.
            // Keep collecting contacts until the next physics step, with armor winning ties.
            if (!_pendingHit && !_shotInFlight && !_redirected) return;
            if (!section.Protected)
                section = section.Owner.BlockingArmor(contact.thisCollider, contact.point) ?? section;
            if (section.Protected || (!_pendingHit && c.relativeVelocity.sqrMagnitude >= _killSpeed * _killSpeed))
                _pendingHit = section;
            return;
        }
        if (_pendingHit) return;
        if (_item) _rb.useGravity = true;
        _impactNormal = contact.normal;

        bool hitBreakable = c.collider.GetComponentInParent<IBreakable>() != null;
        if (hitBreakable)
        {
            _pushPullTarget.SuppressPushReaction();
        }
        else
        {
            UpdateSolidSurfaceContact(c);
        }

        bool hitCoinTarget = HandleImpact(c);

        if (hitBreakable || hitCoinTarget)
        {
            CancelPushReaction();
            return;
        }

        if (_shotInFlight && _solidSurfaceContacts.Contains(c.collider))
        {
            // Rotating a spinning coin flat can leave its face above the contact plane.
            float height = Vector3.Dot(_rb.position - contact.point, contact.normal);
            _settledPosition = _rb.position + contact.normal * (_halfThickness - height);
            _settleOnImpact = true;
        }

        // A launched coin carries its initial push through the flight, even after E is released.
        if (_canImpulseBackToPlayer && (_shotInFlight || Time.time <= _reactionDeadline))
            _reactionQueued = true;
        CancelPushReaction();
    }

    private void OnCollisionStay(Collision collision)
    {
        UpdateSolidSurfaceContact(collision);
    }

    private void OnCollisionExit(Collision collision)
    {
        _solidSurfaceContacts.Remove(collision.collider);
    }

    private void UpdateSolidSurfaceContact(Collision collision)
    {
        Collider surface = collision.collider;
        Rigidbody body = surface.attachedRigidbody;
        if ((body == null || body.isKinematic) && surface.GetComponentInParent<IBreakable>() == null)
        {
            for (int i = 0; i < collision.contactCount; i++)
            {
                // Upward and sideways contact normals support the coin against a floor or wall.
                if (collision.GetContact(i).normal.y >= -0.25f)
                {
                    _solidSurfaceContacts.Add(surface);
                    return;
                }
            }
        }

        _solidSurfaceContacts.Remove(surface);
    }

    private void OnTriggerEnter(Collider other)
    {
        OnTrigger?.Invoke(other);
    }

    private void OnTriggerExit(Collider other)
    {
        OnExitTrigger?.Invoke(other);
    }

    private bool HandleImpact(Collision collision)
    {
        OnImpact?.Invoke(collision.collider);

        // Contact (avoid collision.contacts which allocates)
        ContactPoint cp = collision.GetContact(0);

        // Prefer relative velocity for impact strength
        float impactSpeed = collision.relativeVelocity.magnitude;

        // Try to find a CoinTarget on the collider or its parents
        CoinTarget target = collision.collider.GetComponentInParent<CoinTarget>();

        if (target == null)
        {
            return false;
        }

        var ctx = new CoinHitContext(
            shooter: Shooter,
            coin: gameObject,
            target: target.gameObject,
            hitPoint: cp.point,
            hitNormal: cp.normal,
            impactSpeed: impactSpeed,
            rayHit: null // no raycast here
        );

        target.TryHit(in ctx);

        return true;
    }

    public void Launch(Vector3 velocity, float spinRadPerSec, Rigidbody launchParent)
    {
        _shotInFlight = true;
        transform.parent = null;
        _rb.useGravity = false;
        _rb.linearVelocity = velocity;
        _rb.maxAngularVelocity = 70f;
        _rb.angularVelocity = transform.right * spinRadPerSec;
    }

    public void AlignFlatToSurfaceNormal(Vector3 surfaceNormal)
    {
        Quaternion delta = Quaternion.FromToRotation(_rb.rotation * Vector3.up, -surfaceNormal);

        _rb.angularVelocity = Vector3.zero;
        _rb.rotation = delta * _rb.rotation;
    }

    private void ResolveEnemyHit()
    {
        var section = _pendingHit;
        _pendingHit = null;
        var enemy = section.Owner;
        if (enemy && !enemy.IsDead)
        {
            if (!section.Protected) enemy.Die();
            else if (PlayerPushPull.Instance)
            {
                enemy.SelectArmor(section);
                PlayerPushPull.Instance.PushArmor(_pushPullTarget, enemy.ArmorTarget);
            }
        }

        if (_item) _item.Recycle();
        else
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    internal void ResetFlight()
    {
        _pendingHit = null;
        _rb.isKinematic = false;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _rb.detectCollisions = true;
        CancelPushReaction();
        _redirected = _reactionQueued = _settleOnImpact = false;
        _impactNormal = Vector3.zero;
        _solidSurfaceContacts.Clear();
        _pushPullTarget.SetAnchored(false);
        _pushPullTarget.BeginPush();
    }

    private void HandleImpulse()
    {
        _redirected = true;
        if (_item) _shotInFlight = true;
        if (_pushPullTarget.IsPushReactionSuppressed || _pushPullTarget.IsAnchored)
        {
            CancelPushReaction();
            return;
        }

        _reactionDeadline = Time.time + impulseBackToPlayerBuffer;
        _canImpulseBackToPlayer = true;
    }

    private void HandlePull()
    {
        _redirected = true;
        CancelPushReaction();
    }

    private void CancelPushReaction()
    {
        _shotInFlight = false;
        _canImpulseBackToPlayer = false;
    }

    public void Attach()
    {
        _rb.constraints = RigidbodyConstraints.FreezePosition;
        isAttached = true;
    }

    private void ImpulseBackToPlayer()
    {
        if (PlayerPushPull.Instance != null)
        {
            PlayerPushPull.Instance.ImpulseBackToPlayer(_pushPullTarget);
        }
    }

    public void CaptureInitialState()
    {
        
    }

    public void RestoreInitialState()
    {
        _pendingHit = null;
        if (!_item) Destroy(gameObject);
    }
}
