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

    private float _noImpulseBackToPlayerTime;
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
        GetComponent<AudioSource>().pitch = UnityEngine.Random.Range(0.75f, 0.9f);
    }

    private void Start()
    {
        _pushPullTarget.OnPushed += HandleImpulse;
    }

    private void Reset()
    {
        _rb = GetComponentInParent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        Vector3 velocity = _rb.linearVelocity;
        ApplyExtraGravity(ref velocity);
        _rb.linearVelocity = velocity;
    }

    private void OnCollisionEnter(Collision c)
    {
        // Take first contact (you can average normals if you want)
        AlignFlatToSurfaceNormal(c.GetContact(0).normal);

        bool hitBreakable = c.collider.GetComponentInParent<IBreakable>() != null;
        if (hitBreakable)
        {
            _canImpulseBackToPlayer = false;
            _pushPullTarget.SuppressPushReaction();
        }
        else
        {
            UpdateSolidSurfaceContact(c);
        }

        bool hitCoinTarget = HandleImpact(c);

        if (!hitBreakable && !hitCoinTarget && _canImpulseBackToPlayer && Time.time <= _noImpulseBackToPlayerTime)
        {
            ImpulseBackToPlayer();
            _canImpulseBackToPlayer = false;
        }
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
        transform.parent = null;
        _rb.linearVelocity = velocity;
        _rb.maxAngularVelocity = 70f;
        _rb.angularVelocity = transform.right * spinRadPerSec;
    }

    public void AlignFlatToSurfaceNormal(Vector3 surfaceNormal)
    {
        // coinFaceNormal is the axis that points out of the coin's flat face.
        Vector3 coinFaceNormal = transform.up; // change to transform.up / transform.right if needed

        Quaternion delta = Quaternion.FromToRotation(coinFaceNormal, -surfaceNormal);

        _rb.angularVelocity = Vector3.zero;
        transform.rotation = delta * transform.rotation;
    }

    private void ApplyExtraGravity(ref Vector3 velocity)
    {
        velocity = GravityStep.Apply(velocity, Physics.gravity * gravityMultiplier, linearGravityDrag, Time.fixedDeltaTime);
    }

    private void HandleImpulse()
    {
        if (_pushPullTarget.IsPushReactionSuppressed)
            return;

        _noImpulseBackToPlayerTime = Time.time + impulseBackToPlayerBuffer;
        _canImpulseBackToPlayer = true;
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
