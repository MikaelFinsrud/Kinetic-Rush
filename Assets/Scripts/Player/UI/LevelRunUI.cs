using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public sealed class LevelRunUI : MonoBehaviour
{
    [SerializeField] private LevelRunManager _run;
    [SerializeField] private GameObject _clock;
    [SerializeField] private Text _timer;
    [SerializeField] private Text _status;
    [SerializeField] private GameObject _results;
    [SerializeField] private Text _finalTime;

    private Coroutine _refresh;
    private long _lastMilliseconds = -1;
    private int _lastReached = -1;
    private int _lastTotal = -1;
    private LevelRunManager.RunState? _lastState;

    private void OnEnable()
    {
        _lastMilliseconds = -1;
        _lastState = null;
        _refresh = StartCoroutine(Refresh());
    }

    private void OnDisable()
    {
        if (_refresh != null)
            StopCoroutine(_refresh);

        _refresh = null;
    }

    private IEnumerator Refresh()
    {
        var interval = new WaitForSecondsRealtime(0.05f);
        while (true)
        {
            RefreshLabels();
            yield return interval;
        }
    }

    private void RefreshLabels()
    {
        if (_run == null)
            return;

        long milliseconds = (long)Math.Floor(Math.Max(0d, _run.ElapsedSeconds) * 1000d);
        if (milliseconds != _lastMilliseconds)
        {
            long minutes = milliseconds / 60_000;
            long seconds = milliseconds / 1000 % 60;
            _timer.text = $"{minutes:00}:{seconds:00}.{milliseconds % 1000:000}";
            _lastMilliseconds = milliseconds;
        }

        var state = _run.State;
        int reached = _run.CheckpointsReached;
        int total = _run.TotalCheckpoints;

        if (state != _lastState)
        {
            bool complete = state == LevelRunManager.RunState.Complete;
            if (_clock != null)
                _clock.SetActive(!complete);
            _results.SetActive(complete);
            if (complete)
                _finalTime.text = _timer.text;
        }

        if (state != _lastState || reached != _lastReached || total != _lastTotal)
        {
            _status.text = state == LevelRunManager.RunState.Waiting
                ? "MOVE TO START"
                : $"CHECKPOINTS  {reached} / {total}";
        }

        _lastState = state;
        _lastReached = reached;
        _lastTotal = total;
    }
}
