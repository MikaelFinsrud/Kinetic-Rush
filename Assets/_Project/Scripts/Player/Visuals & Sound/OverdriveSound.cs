using UnityEngine;

[System.Serializable]
internal sealed class OverdriveSound
{
    [SerializeField] private AudioClip _clip;
    [SerializeField, Range(0f, 1f)] private float _volume;
    [SerializeField, Range(0.1f, 3f)] private float _pitch = 1f;

    private AudioSource _source;

    internal OverdriveSound(float volume) => _volume = volume;

    internal void Initialize(GameObject owner, bool loop = false)
    {
        _source = owner.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.loop = loop;
        _source.clip = _clip;
        ApplyMix();
    }

    internal void ApplyMix()
    {
        if (_source.volume != _volume) _source.volume = _volume;
        if (_source.pitch != _pitch) _source.pitch = _pitch;
    }

    internal void Play()
    {
        if (!_clip) return;
        ApplyMix();
        _source.Play();
    }

    internal void Stop() => _source.Stop();
}
