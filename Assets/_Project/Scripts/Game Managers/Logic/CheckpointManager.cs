using System;
using System.Collections.Generic;
using UnityEngine;

public class CheckpointManager : MonoBehaviour, IResettable
{
    public static CheckpointManager Instance { get; private set; }
    public event Action OnAllCheckpointsReached;

    [SerializeField] private PickupDefinitionSO checkpointPickupDefinition;

    private readonly HashSet<Pickup> _checkpoints = new();
    private readonly HashSet<Pickup> _reached = new();

    public int CheckpointsReached => _reached.Count;
    public int TotalCheckpoints => _checkpoints.Count;
    public bool AllReached => TotalCheckpoints > 0 && CheckpointsReached == TotalCheckpoints;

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
        if (checkpointPickupDefinition == null)
            return;

        foreach (Pickup pickup in FindObjectsByType<Pickup>())
        {
            if (pickup.gameObject.scene == gameObject.scene && pickup.GetSODefinition() == checkpointPickupDefinition)
                _checkpoints.Add(pickup);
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

    private void HandleCheckpointReached(Pickup checkpoint)
    {
        if (_checkpoints.Contains(checkpoint) && _reached.Add(checkpoint) && AllReached)
            OnAllCheckpointsReached?.Invoke();
    }

    public void CaptureInitialState()
    {
    }

    public void RestoreInitialState()
    {
        _reached.Clear();
    }
}
