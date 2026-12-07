using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Pickup : MonoBehaviour, IResettable
{
    [SerializeField] private PickupDefinitionSO definition;

    private bool _consumed;

    private GameObject _currentVfx;

    private void Awake()
    {
        GetComponentInParent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_consumed || definition == null) return;

        var picker = other.gameObject;
        var context = new PickupContext(picker, transform);

        if (picker.TryGetComponent(out IPickupReceiver receiver) && !receiver.CanReceive(in context))
            return;

        // Validate every effect before applying any of them.
        for (int i = 0; i < definition.effects.Count; i++)
        {
            PickupEffectSO effect = definition.effects[i];
            if (effect && !effect.CanApply(in context))
                return;
        }

        for (int i = 0; i < definition.effects.Count; i++)
        {
            PickupEffectSO effect = definition.effects[i];
            if (effect)
                effect.Apply(in context);
        }

        OnConsumed();
    }

    private void OnConsumed()
    {
        _consumed = true;

        if (definition.vfxPrefab) _currentVfx = Instantiate(definition.vfxPrefab, transform.position, Quaternion.identity);
        if (definition.sfx) AudioSource.PlayClipAtPoint(definition.sfx, transform.position, definition.sfxVolume);

        if (definition.consumeOnSuccess)
        {
            // Keep the object available for level restarts.
            gameObject.SetActive(false);
        }
    }

    public void CaptureInitialState()
    {

    }

    public void RestoreInitialState()
    {
        _consumed = false;
        gameObject.SetActive(true);

        if (_currentVfx != null)
        {
            Destroy(_currentVfx);
        }
    }

    public PickupDefinitionSO GetSODefinition()
    {
        return definition;
    }
}
