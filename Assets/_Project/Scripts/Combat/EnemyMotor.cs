using UnityEngine;
using UnityEngine.AI;

public enum EnemyMovement { Static, Patrol, Follow }

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class EnemyMotor : MonoBehaviour
{
    [SerializeField] private EnemyMovement _movement;
    [SerializeField] private bool _flying;
    [SerializeField, Min(0)] private float _speed = 3;
    [SerializeField, Min(0)] private float _acceleration = 16;
    [SerializeField, Min(0)] private float _turnRate = 280;
    [SerializeField, Min(0)] private float _stopDistance = 1.5f;
    [SerializeField, Min(0)] private float _aggroRadius = 35;
    [SerializeField] private float _flightHeight = 2;
    [Tooltip("Offsets from spawn, in world axes. Also used as navigation nodes for flight and unbaked levels.")]
    [SerializeField] private Vector3[] _waypoints = { Vector3.left * 4, Vector3.right * 4 };
    [SerializeField] private LayerMask _obstacles = 2057;
    [SerializeField, Min(.05f)] private float _repathInterval = .3f;
    [Header("Knockdown")]
    [SerializeField, Min(.1f)] private float _knockdownSpeed = 6;
    [SerializeField, Min(.1f)] private float _recoverSeconds = 1.6f;
    [SerializeField, Min(.1f)] private float _fatalDrop = 10;

    private Rigidbody _body;
    private CapsuleCollider _capsule;
    private Vector3 _spawn, _next;
    private Quaternion _rotation;
    private float _peak, _recoverAt, _repathAt, _coastUntil;
    private int _index;
    private readonly Vector3[] _corners = new Vector3[32];
    private NavMeshPath _path;
    private float[] _cost;
    private bool[] _visited;
    public bool Down => _recoverAt > 0;
    public LayerMask Obstacles => _obstacles;

    private void OnDrawGizmosSelected()
    {
        if (_waypoints == null || _movement == EnemyMovement.Static) return;
        var origin = Application.isPlaying ? _spawn : transform.position;
        Gizmos.color = Color.cyan;
        for (int i = 0; i < _waypoints.Length; i++)
        {
            var point = origin + _waypoints[i];
            Gizmos.DrawWireSphere(point, .25f);
            if (_movement == EnemyMovement.Patrol)
                Gizmos.DrawLine(point, origin + _waypoints[(i + 1) % _waypoints.Length]);
        }
    }

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();
        _rotation = transform.rotation;
        _spawn = transform.position;
        _path = new NavMeshPath();
        _cost = new float[_waypoints.Length];
        _visited = new bool[_waypoints.Length];
        ResetMotion();
    }

    public void ResetMotion()
    {
        _peak = _spawn.y;
        _index = 0;
        _recoverAt = _coastUntil = _repathAt = 0;
        _body.position = _spawn;
        _body.rotation = _rotation;
        _body.linearVelocity = _body.angularVelocity = Vector3.zero;
        Stand();
    }

    private void Stand()
    {
        _recoverAt = 0;
        _body.useGravity = !_flying;
        _body.angularVelocity = Vector3.zero;
        _body.constraints = RigidbodyConstraints.FreezeRotation;
        _body.rotation = Quaternion.Euler(0, _body.rotation.eulerAngles.y, 0);
    }

    public void Impulse(Vector3 velocityChange)
    {
        _coastUntil = Time.time + .35f;
        if (velocityChange.sqrMagnitude < _knockdownSpeed * _knockdownSpeed) return;
        _recoverAt = Time.time + _recoverSeconds;
        _body.constraints = RigidbodyConstraints.None;
        _body.useGravity = true;
        _body.angularVelocity = Vector3.Cross(Vector3.up, velocityChange.normalized) * 9f + Vector3.right;
    }

    public bool Step(Vector3 player, bool engaged)
    {
        Vector3 position = _body.position;
        _peak = Mathf.Max(_peak, position.y);
        if (_peak - position.y >= _fatalDrop) return false;
        bool grounded = Physics.Raycast(position, Vector3.down, _capsule.height * .5f + .12f, _obstacles, QueryTriggerInteraction.Ignore);
        if (grounded || (_flying && !Down)) _peak = position.y;
        if (Down)
        {
            if (Time.time < _recoverAt || (!grounded && !_flying)) return true;
            if (grounded && Physics.Raycast(position, Vector3.down, out var floor, _capsule.height, _obstacles, QueryTriggerInteraction.Ignore))
                _body.position = floor.point + Vector3.up * (_capsule.height * .5f + .02f);
            Stand();
        }
        if (Time.time < _coastUntil || (!grounded && !_flying)) return true;

        Vector3 goal = position;
        bool following = _movement == EnemyMovement.Follow && (player - position).sqrMagnitude <= _aggroRadius * _aggroRadius;
        if (following)
            goal = player + (_flying ? Vector3.up * _flightHeight : Vector3.zero);
        else if (_movement == EnemyMovement.Patrol && _waypoints.Length > 0)
        {
            goal = _spawn + _waypoints[_index];
            if ((goal - position).sqrMagnitude < .64f)
            {
                _index = (_index + 1) % _waypoints.Length;
                _repathAt = 0;
            }
        }
        Vector3 desired = Vector3.zero;
        float stop = following ? _stopDistance : .15f;
        if ((position - goal).sqrMagnitude > stop * stop)
        {
            if (Time.time >= _repathAt)
            {
                _next = NextCorner(position, goal);
                _repathAt = Time.time + _repathInterval;
            }
            Vector3 delta = _next - position;
            if (!_flying) delta.y = 0;
            desired = Vector3.ClampMagnitude(delta / Time.fixedDeltaTime, _speed);
        }
        if (!_flying) desired.y = _body.linearVelocity.y;
        _body.linearVelocity = Vector3.MoveTowards(_body.linearVelocity, desired, _acceleration * Time.fixedDeltaTime);
        Vector3 face = engaged || following ? player - position : desired;
        face.y = 0;
        if (face.sqrMagnitude > .001f)
            _body.MoveRotation(Quaternion.RotateTowards(_body.rotation, Quaternion.LookRotation(face), _turnRate * Time.fixedDeltaTime));
        return true;
    }

    private bool Clear(Vector3 a, Vector3 b) =>
        !Physics.SphereCast(a, _capsule.radius, b - a, out _, (b - a).magnitude, _obstacles, QueryTriggerInteraction.Ignore);

    private Vector3 NextCorner(Vector3 from, Vector3 goal)
    {
        if (!_flying && NavMesh.SamplePosition(from, out var start, 2, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(goal, out var end, 3, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, _path))
        {
            int count = _path.GetCornersNonAlloc(_corners);
            for (int i = 1; i < count; i++)
                if (Vector3.ProjectOnPlane(_corners[i] - from, Vector3.up).sqrMagnitude > .09f) return _corners[i];
            return from;
        }
        if (Clear(from, goal)) return goal;

        // Reverse Dijkstra through visible waypoint pairs. No allocations per search.
        for (int i = 0; i < _cost.Length; i++)
        {
            Vector3 node = _spawn + _waypoints[i];
            _cost[i] = Clear(goal, node) ? (node - goal).magnitude : float.PositiveInfinity;
            _visited[i] = false;
        }
        float best = float.PositiveInfinity;
        Vector3 result = from;
        while (true)
        {
            int nearest = -1;
            float min = best;
            for (int i = 0; i < _cost.Length; i++)
                if (!_visited[i] && _cost[i] < min) { nearest = i; min = _cost[i]; }
            if (nearest < 0) return result;
            _visited[nearest] = true;
            Vector3 node = _spawn + _waypoints[nearest];
            float total = min + (node - from).magnitude;
            if (total < best && Clear(from, node)) { best = total; result = node; }
            for (int i = 0; i < _cost.Length; i++)
            {
                Vector3 other = _spawn + _waypoints[i];
                float cost = min + (node - other).magnitude;
                if (!_visited[i] && cost < _cost[i] && Clear(node, other)) _cost[i] = cost;
            }
        }
    }
}
