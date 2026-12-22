using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class Portal
{
    // One snapshot per body, even for compound colliders and overlapping portal pairs.
    private static readonly Dictionary<Rigidbody, Vector3> Starts = new();
    private static Collider[] nearby = new Collider[32];
    private static readonly List<TrailRenderer> Trails = new();

    private bool Accepts(int layer) => (objectLayers.value & (1 << layer)) != 0;

    private void FixedUpdate()
    {
        if (!Connected || objectLayers.value == 0) return;

        // Sample before simulation, including a step of travel for fast shots.
        // Query all collider layers because child colliders can differ from the body.
        var scale = transform.lossyScale;
        float radius = hitboxRadius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y))
                       + 200f * Time.fixedDeltaTime;
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(transform.position, radius, nearby,
                   Physics.AllLayers, QueryTriggerInteraction.Collide)) == nearby.Length)
            System.Array.Resize(ref nearby, nearby.Length * 2);

        for (int i = 0; i < count; i++)
        {
            var body = nearby[i].attachedRigidbody;
            nearby[i] = null;
            if (!body || body.isKinematic || !Accepts(body.gameObject.layer) || Starts.ContainsKey(body))
                continue;
            if (body.TryGetComponent<KineticPlayerMotor>(out _) || body.TryGetComponent<Joint>(out _))
                continue;
            Starts.Add(body, body.worldCenterOfMass);
        }
    }

    private IEnumerator AfterPhysics()
    {
        var step = new WaitForFixedUpdate();
        while (true)
        {
            yield return step;
            // The first portal to resume processes all entries once per physics step.
            if (Starts.Count == 0) continue;
            foreach (var sample in Starts)
            {
                var body = sample.Key;
                if (!body || body.isKinematic || !body.gameObject.activeInHierarchy) continue;
                var entry = FirstCrossing(sample.Value, body.worldCenterOfMass, body.gameObject.layer);
                if (entry) entry.TraverseBody(body);
            }
            Starts.Clear();
        }
    }

    private void TraverseBody(Rigidbody body)
    {
        var rotation = Rotation;
        var position = Map(body.position);
        var orientation = rotation * body.rotation;
        var velocity = rotation * body.linearVelocity;
        var spin = rotation * body.angularVelocity;
        body.position = position;
        body.rotation = orientation;
        body.transform.SetPositionAndRotation(position, orientation);
        body.linearVelocity = velocity;
        body.angularVelocity = spin;

        // Start a new trail at the exit instead of drawing across the whole level.
        body.GetComponentsInChildren(true, Trails);
        foreach (var trail in Trails) trail.Clear();
        Trails.Clear();
    }
}
