using UnityEngine;

public class CoinTarget : MonoBehaviour, IResettable
{
    [SerializeField] private CoinTargetDefinitionSO definition;

    private bool _used;

    private GameObject _currentVfx;

    public bool TryHit(in CoinHitContext ctx)
    {
        if (_used || definition == null) return false;

        if (TryGetComponent(out ICoinHitReceiver receiver) && !receiver.CanBeHit(definition, in ctx))
            return false;

        // Check applicability
        if (definition.requireAllEffectsApplicable)
        {
            for (int i = 0; i < definition.effects.Count; i++)
            {
                CoinHitEffectSO effect = definition.effects[i];
                if (effect && !effect.CanApply(in ctx))
                {
                    return false;
                }
            }
        }

        // OneShotBreak disables the colliders, so capture the volume before applying effects.
        bool breaking = definition.vfxPrefab && TryGetComponent<IBreakable>(out _);
        var box = breaking ? GetComponentInChildren<BoxCollider>() : null;
        Vector3 origin = breaking ? transform.position : ctx.HitPoint;
        if (box) origin = box.transform.TransformPoint(box.center);

        // Apply
        for (int i = 0; i < definition.effects.Count; i++)
        {
            CoinHitEffectSO effect = definition.effects[i];
            if (effect && effect.CanApply(in ctx))
                definition.effects[i].Apply(in ctx);
        }

        // Feedback (optional)
        if (definition.vfxPrefab)
        {
            var rotation = Quaternion.LookRotation(ctx.HitNormal);
            if (box)
            {
                rotation = box.transform.rotation;
                if (Vector3.Dot(box.transform.forward, ctx.HitNormal) < 0)
                    rotation *= Quaternion.Euler(0, 180, 0);
            }
            _currentVfx = Instantiate(definition.vfxPrefab, origin, rotation);
            if (box && _currentVfx.TryGetComponent<ParticleSystem>(out var burst))
            {
                // Box emitters cover the entire pane, including resized windows.
                var shape = burst.shape;
                if (shape.shapeType == ParticleSystemShapeType.Box)
                {
                    Vector3 size = Vector3.Scale(box.size, box.transform.lossyScale);
                    shape.scale = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                }
            }
        }
        if (definition.sfx) { AudioSource.PlayClipAtPoint(definition.sfx, ctx.HitPoint, definition.sfxVolume); }

        receiver?.OnHit(definition, in ctx);

        if (definition.disableAfterHit)
        {
            _used = true;
            gameObject.SetActive(false);
        }

        return true;
    }

    public void CaptureInitialState()
    {

    }

    public void RestoreInitialState()
    {
        _used = false;
        gameObject.SetActive(true);

        if (_currentVfx != null)
        {
            Destroy(_currentVfx);
        }
    }
}
