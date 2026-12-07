using UnityEngine;

[DisallowMultipleComponent]
public sealed class LevelRunManager : MonoBehaviour, IResettable
{
    public enum RunState
    {
        Waiting,
        Running,
        Complete
    }

    [SerializeField] private CheckpointManager _checkpoints;
    [SerializeField] private KineticPlayerMotor _motor;
    [SerializeField] private PlayerPushPull _pushPull;

    private double _startedAt;
    private double _finalTime;
    private float _timeScaleBeforeCompletion;
    private bool _pausedForCompletion;

    public RunState State { get; private set; }
    public int CheckpointsReached => _checkpoints != null ? _checkpoints.CheckpointsReached : 0;
    public int TotalCheckpoints => _checkpoints != null ? _checkpoints.TotalCheckpoints : 0;
    public double ElapsedSeconds => State == RunState.Running ? Time.timeAsDouble - _startedAt : _finalTime;

    private void OnEnable()
    {
        if (_motor == null || _pushPull == null || _checkpoints == null)
        {
            Debug.LogError($"{nameof(LevelRunManager)} needs its player and checkpoint references.", this);
            enabled = false;
            return;
        }

        _motor.OnMovement += StartRun;
        _pushPull.OnPlayerForceApplied += StartRun;
        _checkpoints.OnAllCheckpointsReached += CompleteRun;

        if (State == RunState.Complete)
            PauseSimulation();
    }

    private void OnDisable()
    {
        if (_motor != null)
            _motor.OnMovement -= StartRun;
        if (_pushPull != null)
            _pushPull.OnPlayerForceApplied -= StartRun;
        if (_checkpoints != null)
            _checkpoints.OnAllCheckpointsReached -= CompleteRun;
        ResumeSimulation();
    }

    private void StartRun()
    {
        if (State != RunState.Waiting)
            return;

        _startedAt = Time.timeAsDouble;
        State = RunState.Running;

        if (_checkpoints.AllReached)
            CompleteRun();
    }

    private void CompleteRun()
    {
        if (State != RunState.Running)
            return;

        _finalTime = ElapsedSeconds;
        State = RunState.Complete;
        PauseSimulation();
    }

    private void PauseSimulation()
    {
        _timeScaleBeforeCompletion = Time.timeScale;
        _pausedForCompletion = true;
        Time.timeScale = 0f;
    }

    private void ResumeSimulation()
    {
        if (!_pausedForCompletion)
            return;

        Time.timeScale = _timeScaleBeforeCompletion;
        _pausedForCompletion = false;
    }

    public void CaptureInitialState()
    {
    }

    public void RestoreInitialState()
    {
        ResumeSimulation();
        State = RunState.Waiting;
        _startedAt = 0d;
        _finalTime = 0d;
    }
}
