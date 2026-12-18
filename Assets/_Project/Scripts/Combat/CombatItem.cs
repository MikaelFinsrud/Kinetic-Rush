using UnityEngine;

// Shared by held equipment, thrown weapons and pooled ammunition.
[RequireComponent(typeof(Coin), typeof(Rigidbody), typeof(PushPullTarget))]
[RequireComponent(typeof(Collider))]
public sealed class CombatItem : MonoBehaviour
{
    [SerializeField] private bool _metal = true;
    [SerializeField, Min(0)] private float _lifetime = 12;
    [SerializeField] private Vector3 _gripOffset;
    [SerializeField] private Vector3 _gripRotation;
    [SerializeField] private bool _useHandRotation;
    private Collider _shape;
    private Rigidbody _body;
    private PushPullTarget _target;
    private Coin _coin;
    private Transform _hand;
    private Collider _owner;
    private Collider _separatingFrom;
    private float _restoreContactAt;
    private float _expires;
    private bool _hostile;

    public bool Held => _hand;
    public bool Hostile => _hostile;
    public bool Metal => _metal;
    public bool Available => !gameObject.activeSelf;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _shape = GetComponent<Collider>();
        // Share coin collision filtering while retaining lethal player contact.
        gameObject.layer = LayerMask.NameToLayer("CoinPhysics");
        _shape.includeLayers |= 1 << 6;
        _target = GetComponent<PushPullTarget>();
        _coin = GetComponent<Coin>();
        _target.enabled = _metal;
    }

    public void Equip(Transform hand, Collider owner)
    {
        gameObject.SetActive(true);
        ClearSeparation();
        _coin.ResetFlight();
        _hostile = false;
        _expires = 0;
        _hand = hand;
        _owner = owner;
        _shape.isTrigger = true;
        _body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        _body.isKinematic = true;
        _body.useGravity = false;
        FollowHand();
    }

    private void FollowHand()
    {
        _body.position = _hand.TransformPoint(_gripOffset);
        _body.rotation = (_useHandRotation ? _hand.rotation : _owner.transform.rotation) * Quaternion.Euler(_gripRotation);
    }

    public void Fire(Collider owner, Vector3 origin, Vector3 velocity)
    {
        gameObject.SetActive(true);
        _coin.ResetFlight();
        _hand = null;
        _owner = owner;
        _hostile = true;
        _expires = Time.time + _lifetime;
        _shape.isTrigger = false;
        _body.isKinematic = false;
        _body.useGravity = false;
        _body.position = origin;
        _body.rotation = Quaternion.LookRotation(velocity);
        _body.angularVelocity = Vector3.zero;
        _body.linearVelocity = velocity;
        IgnoreOwner(owner, true);
    }

    private void IgnoreOwner(Collider owner, bool ignore)
    {
        Physics.IgnoreCollision(_shape, owner, ignore);
        if (owner.TryGetComponent(out EnemyCombat enemy)) enemy.IgnoreShot(_shape, ignore);
    }

    public void Release()
    {
        if (_owner) IgnoreOwner(_owner, false);
        _owner = null;
        _hand = null;
        _hostile = false;
        _shape.isTrigger = false;
        _body.isKinematic = false;
        _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _body.useGravity = true;
    }

    public void Redirect(bool impulse)
    {
        if (!Held && !Hostile && !impulse) return;
        // A hand can be inside the owner's capsule. Do not turn a disarm into
        // an immediate point-blank hit or let depenetration redirect the weapon.
        Collider formerOwner = Held ? _owner : null;
        Release();
        if (formerOwner)
        {
            _separatingFrom = formerOwner;
            _restoreContactAt = Time.fixedTime + 2 * Time.fixedDeltaTime;
            IgnoreOwner(formerOwner, true);
        }
        _body.linearVelocity = Vector3.zero;
        _body.angularVelocity = Vector3.zero;
        _body.useGravity = false;
    }

    private void FixedUpdate()
    {
        if (_separatingFrom && Time.fixedTime >= _restoreContactAt &&
            !_shape.bounds.Intersects(_separatingFrom.bounds)) ClearSeparation();
        if (_hand) FollowHand();
        else if (_lifetime > 0 && _expires > 0 && Time.time >= _expires && !_target.IsAnchored)
            Recycle();
    }

    private void ClearSeparation()
    {
        if (_separatingFrom) IgnoreOwner(_separatingFrom, false);
        _separatingFrom = null;
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (!_hostile) return;
        if (hit.collider.TryGetComponent(out PlayerCombat player)) player.Strike(this);
        if (!_metal) Recycle();
        else Release();
    }

    public void Recycle()
    {
        if (Available) return;
        ClearSeparation();
        Release();
        gameObject.SetActive(false);
    }
}
