using System;
using UnityEngine;

[CreateAssetMenu(menuName = "SOs/Pickups/Effects/Reach Checkpoint")]
public class CheckpointEffectSO : PickupEffectSO
{
    public static event Action<Pickup> OnCheckpointReached;
    public override bool CanApply(in PickupContext ctx)
    {
        return ctx.Picker.TryGetComponent(out PlayerPickupReceiver _);
    }

    public override void Apply(in PickupContext ctx)
    {
        if (ctx.PickupTransform.TryGetComponent(out Pickup checkpoint))
            OnCheckpointReached?.Invoke(checkpoint);
    }
}
