using UnityEngine;

public sealed class KillReward : MonoBehaviour
{
    [SerializeField] private ParticleSystem _burst;
    [SerializeField] private AudioSource _pop;
    [SerializeField] private Transform[] _orbs;
    [SerializeField, Min(.1f)] private float _flightTime = .65f;
    private float _start, _energy;
    private PlayerCombat _player;

    private void Awake() => Cancel();

    public void Play(Vector3 origin, PlayerCombat player, float energy)
    {
        transform.position = origin;
        _start = Time.time;
        _player = player;
        _energy = energy;
        enabled = true;
        _burst.Play();
        if (_pop) _pop.Play();
        foreach (var orb in _orbs)
        {
            orb.position = origin;
            orb.gameObject.SetActive(player);
        }
    }

    private void Update()
    {
        if (!_player || _player.Dead) { CancelFlight(); return; }
        for (int i = 0; i < _orbs.Length; i++)
        {
            var orb = _orbs[i];
            if (!orb.gameObject.activeSelf) continue;
            float t = Mathf.Clamp01((Time.time - _start - i * .06f) / _flightTime);
            Vector3 arc = new Vector3(Mathf.Cos(i * 2.4f), 1.2f, Mathf.Sin(i * 2.4f));
            orb.position = Vector3.Lerp(transform.position, _player.Center, t * t) + arc * Mathf.Sin(Mathf.PI * t);
            if (t < 1) continue;
            _player.Absorb(_energy / _orbs.Length);
            orb.gameObject.SetActive(false);
            if (i == _orbs.Length - 1) enabled = false;
        }
    }

    private void CancelFlight()
    {
        enabled = false;
        foreach (var orb in _orbs) orb.gameObject.SetActive(false);
    }

    public void Cancel()
    {
        CancelFlight();
        _burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (_pop) _pop.Stop();
    }
}
