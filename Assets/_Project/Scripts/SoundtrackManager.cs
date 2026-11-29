using UnityEngine;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Manages background soundtrack playback for the active gameplay loop.
    /// Pauses during menus/freezes, and provides master/soundtrack volume controls.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SoundtrackManager : MonoBehaviour
    {
        private const string VolumePrefKey = "LuckyNumbers_SoundVolume";

        [SerializeField] private AudioClip _soundtrackClip;
        [SerializeField] private float _startTimeSeconds = 16.0f;
        [Range(0f, 1f)]
        [SerializeField] private float _defaultVolume = 0.8f;

        public float CurrentVolume { get; private set; } = 0.8f;
        public bool IsPlaying => _audioSource != null && _audioSource.isPlaying;

        private AudioSource _audioSource;

        private void Awake()
        {
            EnsureAudioSource();
            CurrentVolume = PlayerPrefs.GetFloat(VolumePrefKey, _defaultVolume);
            ApplyVolume(CurrentVolume);
        }

        private void EnsureAudioSource()
        {
            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
            }

            if (_audioSource != null)
            {
                _audioSource.loop = true;
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0f; // 2D stereo for UI/BGM
                if (_soundtrackClip != null && _audioSource.clip == null)
                {
                    _audioSource.clip = _soundtrackClip;
                }
            }
        }

        public void PlaySoundtrack()
        {
            EnsureAudioSource();
            if (_audioSource == null || _audioSource.clip == null) return;

            if (!_audioSource.isPlaying)
            {
                _audioSource.UnPause();
                if (!_audioSource.isPlaying)
                {
                    if (_audioSource.time < _startTimeSeconds || _audioSource.time >= _audioSource.clip.length)
                    {
                        _audioSource.time = Mathf.Clamp(_startTimeSeconds, 0f, Mathf.Max(0f, _audioSource.clip.length - 0.1f));
                    }
                    _audioSource.Play();
                }
            }
        }

        public void PauseSoundtrack()
        {
            if (_audioSource != null && _audioSource.isPlaying)
            {
                _audioSource.Pause();
            }
        }

        public void StopSoundtrack()
        {
            if (_audioSource != null)
            {
                _audioSource.Stop();
            }
        }

        public void RestartSoundtrack()
        {
            if (_audioSource != null)
            {
                _audioSource.Stop();
                if (_audioSource.clip != null)
                {
                    _audioSource.time = Mathf.Clamp(_startTimeSeconds, 0f, Mathf.Max(0f, _audioSource.clip.length - 0.1f));
                }
                _audioSource.Play();
            }
        }

        public void SetVolume(float volume)
        {
            CurrentVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(VolumePrefKey, CurrentVolume);
            ApplyVolume(CurrentVolume);
        }

        private void ApplyVolume(float volume)
        {
            if (_audioSource != null)
            {
                _audioSource.volume = volume;
            }
            AudioListener.volume = volume;
        }
    }
}
