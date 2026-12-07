using System;
using UnityEngine;
using Object = UnityEngine.Object;

public class CheckpointManager : MonoBehaviour
{
    public static CheckpointManager Instance { get; private set; }
    public static event Action OnAllCheckpointsReached;

    [SerializeField] private PickupDefinitionSO checkpointPickupDefinition;

    private int _checkpointsReached;
    private int _totalCheckpoints;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("CheckpointManager already exists!.");
            Destroy(this.gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        Pickup[] allPickups = Object.FindObjectsByType<Pickup>();

        foreach (Pickup pickup in allPickups)
        {
            if (pickup.GetSODefinition() == checkpointPickupDefinition)
            {
                _totalCheckpoints++;
            }
        }

    }

    private void OnEnable()
    {
        CheckpointEffectSO.OnCheckpointReached += HandleCheckpointReached;
    }

    private void OnDisable()
    {
        CheckpointEffectSO.OnCheckpointReached -= HandleCheckpointReached;
    }

    private void HandleCheckpointReached()
    {
        _checkpointsReached++;

        if (_checkpointsReached >= _totalCheckpoints)
        {
            OnAllCheckpointsReached?.Invoke();
        }
    }
}
