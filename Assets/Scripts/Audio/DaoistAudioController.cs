using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

namespace Homm3.Audio
{
    /// <summary>
    /// Implements GameDev Skills Dim 5 Audio Architecture:
    /// - Decibel slider mapping: 20 * log10(max(s*s, 0.0001)) with -80dB mute floor
    /// - Dedicated MusicDuck bus ducking under Boss Voice / big impacts (never overwrites user slider)
    /// - 3-5% random pitch variation with pooled AudioSources to avoid machine-gun repetition
    /// </summary>
    public sealed class DaoistAudioController : MonoBehaviour
    {
        [SerializeField] private AudioMixer masterMixer;
        [SerializeField] private AudioSource[] sfxPool;
        [SerializeField, Range(0.03f, 0.06f)] private float pitchJitterRatio = 0.04f;

        private int _poolCursor;
        private Coroutine _duckRoutine;

        public void SetBusVolume01(string exposedParamName, float slider01)
        {
            if (masterMixer == null) return;
            float clamped = Mathf.Clamp01(slider01);
            float db = clamped <= 0.0001f ? -80f : 20f * Mathf.Log10(Mathf.Max(clamped * clamped, 0.0001f));
            masterMixer.SetFloat(exposedParamName, db);
        }

        public void PlaySfxVaried(AudioClip clip, float volume = 1f)
        {
            if (clip == null || sfxPool == null || sfxPool.Length == 0) return;
            var src = sfxPool[_poolCursor % sfxPool.Length];
            _poolCursor++;
            if (src == null) return;
            src.pitch = 1f + Random.Range(-pitchJitterRatio, pitchJitterRatio);
            src.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public void DuckMusicUnderVoice(bool active)
        {
            if (masterMixer == null) return;
            if (_duckRoutine != null) StopCoroutine(_duckRoutine);
            _duckRoutine = StartCoroutine(TweenDuckBus(active ? -10f : 0f, 0.25f));
        }

        private IEnumerator TweenDuckBus(float targetDb, float durationSec)
        {
            masterMixer.GetFloat("MusicDuckVolume", out float startDb);
            float t = 0f;
            while (t < durationSec)
            {
                t += Time.unscaledDeltaTime;
                masterMixer.SetFloat("MusicDuckVolume", Mathf.Lerp(startDb, targetDb, Mathf.Clamp01(t / durationSec)));
                yield return null;
            }
            masterMixer.SetFloat("MusicDuckVolume", targetDb);
        }
    }
}
