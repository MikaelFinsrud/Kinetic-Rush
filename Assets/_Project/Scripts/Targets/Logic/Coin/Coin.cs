using KineticRush.Physics;
using UnityEngine;
using System;
using System.Collections.Generic;

[DisallowMultipleComponent]
public sealed class Coin : MonoBehaviour, IResettable
{
    [Header("Refs")]
    [SerializeField] private Rigidbody _rb;
    [SerializeField] private PushPullTarget _pushPullTarget;

    [Header("Tuning")]
    [SerializeField] private float gravityMultiplier = 2f;
    [SerializeField] private float linearGravityDrag;
    [SerializeField] private float impulseBackToPlayerBuffer = 0.2f;

    public GameObject Shooter { get; set; }
    internal PushPullTarget PushTarget => _pushPullTarget;

    private float _reactionDeadline;
    private bool _shotInFlight;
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

        GetComponent<AudioSource>().pitch = UnityEngine.Random.Range(0.75f, 0.9f);
        _pushPullTarget.OnPushed += HandleImpulse;
        _pushPullTarget.OnPulled += CancelPushReaction;
    }

    private void Reset()
    {
        _rb = GetComponentInParent<Rigidbody>();
    }

    private void FixedUpdate()
    {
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

        if (_pushPullTarget.IsAnchored)
            return;

        Vector3 velocity = _rb.linearVelocity;
        ApplyExtraGravity(ref velocity);
        _rb.linearVelocity = velocity;
    }

    private void OnCollisionEnter(Collision c)
    {
        ContactPoint contact = c.GetContact(0);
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

        if (target.TryHit(in ctx) && !target.gameObject.activeSelf && target.TryGetComponent<IBreakable>(out _))
        {
            // Consume the shot without pinning the coin to a surface that just disappeared.
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _impactNormal = Vector3.zero;
            _settleOnImpact = false;
            _reactionQueued = false;
        }

        return true;
    }

    public void Launch(Vector3 velocity, float spinRadPerSec, Rigidbody launchParent)
    {
        _shotInFlight = true;
        transform.parent = null;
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

    private void ApplyExtraGravity(ref Vector3 velocity)
    {
        velocity = GravityStep.Apply(velocity, Physics.gravity * gravityMultiplier, linearGravityDrag, Time.fixedDeltaTime);
    }

    private void HandleImpulse()
    {
        if (_pushPullTarget.IsPushReactionSuppressed || _pushPullTarget.IsAnchored)
        {
            CancelPushReaction();
            return;
        }

        _reactionDeadline = Time.time + impulseBackToPlayerBuffer;
        _canImpulseBackToPlayer = true;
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
        Destroy(gameObject);
    }
}
