using UnityEngine;

[DisallowMultipleComponent]
public sealed class LevelRunManager : MonoBehaviour, IResettable
{
    public enum RunState
    {
        Waiting,
        Running,
        Complete,
        Failed
    }

    [SerializeField] private CheckpointManager _checkpoints;
    [SerializeField] private KineticPlayerMotor _motor;
    [SerializeField] private PlayerPushPull _pushPull;

    private PlayerDeathController _death;
    private double _startedAt;
    private double _finalTime;
    private float _timeScaleBeforeResults;
    private bool _pausedForResults;

    public RunState State { get; private set; }
    public DeathCause? FailureCause { get; private set; }
    public float PlayerHorizontalSpeed
    {
        get
        {
            Vector3 velocity = _motor != null ? _motor.Velocity : Vector3.zero;
            velocity.y = 0f;
            return velocity.magnitude;
        }
    }
    public int CheckpointsReached => _checkpoints != null ? _checkpoints.CheckpointsReached : 0;
    public int TotalCheckpoints => _checkpoints != null ? _checkpoints.TotalCheckpoints : 0;
    public double ElapsedSeconds => State == RunState.Running ? Time.timeAsDouble - _startedAt : _finalTime;

    private void Awake()
    {
        if (_motor != null)
            _death = _motor.GetComponentInParent<PlayerDeathController>();
    }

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
        if (_death != null)
            _death.Died += FailRun;

        if (State == RunState.Complete || State == RunState.Failed)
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
        if (_death != null)
            _death.Died -= FailRun;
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
        _timeScaleBeforeResults = Time.timeScale;
        _pausedForResults = true;
        Time.timeScale = 0f;
    }

    private void ResumeSimulation()
    {
        if (!_pausedForResults)
            return;

        Time.timeScale = _timeScaleBeforeResults;
        _pausedForResults = false;
    }

    private void FailRun(KillInfo info)
    {
        if (State == RunState.Complete || State == RunState.Failed)
            return;

        _finalTime = ElapsedSeconds;
        FailureCause = info.Cause;
        State = RunState.Failed;
        PauseSimulation();
    }

    public void CaptureInitialState()
    {
    }

    public void RestoreInitialState()
    {
        ResumeSimulation();
        State = RunState.Waiting;
        FailureCause = null;
        _startedAt = 0d;
        _finalTime = 0d;
    }
}
