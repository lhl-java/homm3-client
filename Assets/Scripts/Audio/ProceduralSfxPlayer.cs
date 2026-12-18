using System.Collections;
using UnityEngine;

namespace Homm3.Audio
{
    public enum SfxKind
    {
        Tap,
        Move,
        Hit,
        Crit,
        SpellFire,
        SpellHeal,
        SpellThunder,
        Coin,
        Emote,
        Victory
    }

    /// <summary>
    /// Zero-footprint procedural Daoist pentatonic BGM & pooled SFX synthesizer (0 bytes binary audio assets).
    /// Applies ±4% pitch randomization, decibel slider mapping (20*log10(s^2)), and -10dB BGM ducking under Boss barks/crits.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralSfxPlayer : MonoBehaviour
    {
        private AudioSource[] _sfxPool;
        private AudioSource _bgmSource;
        private AudioClip[] _clips;
        private AudioClip _bgmClip;
        private int _poolCursor;
        private bool _muted;
        private bool _bgmStarted;
        private float _sfxBusGain = 0.85f;
        private float _bgmBusGain = 0.22f;
        private float _duckGain = 1f;
        private Coroutine _duckRoutine;

        public bool Muted => _muted;

        private void Awake()
        {
            _sfxPool = new AudioSource[4];
            _sfxPool[0] = GetComponent<AudioSource>();
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                if (_sfxPool[i] == null) _sfxPool[i] = gameObject.AddComponent<AudioSource>();
                _sfxPool[i].playOnAwake = false;
                _sfxPool[i].spatialBlend = 0f;
            }
            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;
            _bgmSource.volume = _bgmBusGain;

            BuildClips();
            _bgmClip = BuildPentatonicBgmLoop();
            _bgmSource.clip = _bgmClip;
        }

        public void SetBusVolume01(bool isBgm, float slider01)
        {
            float s = Mathf.Clamp01(slider01);
            // Per audio-design skill: dB = 20*log10(max(s*s, 0.0001)), linear amplitude = s*s (or 0 at mute floor)
            float linear = s <= 0.0001f ? 0f : Mathf.Pow(10f, (20f * Mathf.Log10(Mathf.Max(s * s, 0.0001f))) / 20f);
            if (isBgm)
            {
                _bgmBusGain = linear * 0.28f;
                ApplyBgmGain();
            }
            else
            {
                _sfxBusGain = linear;
            }
        }

        public void ToggleMute()
        {
            _muted = !_muted;
            for (int i = 0; i < _sfxPool.Length; i++)
                if (_sfxPool[i] != null) _sfxPool[i].mute = _muted;
            if (_bgmSource != null) _bgmSource.mute = _muted;
        }

        public void EnsureBgmPlaying()
        {
            if (_muted || _bgmStarted || _bgmSource == null || _bgmClip == null) return;
            _bgmStarted = true;
            ApplyBgmGain();
            _bgmSource.Play();
        }

        /// <summary>
        /// Smoothly ducks BGM by -10 dB (~0.316 linear) during Boss barks or critical impacts without overwriting user slider.
        /// </summary>
        public void DuckBgmBriefly(float holdSec = 1.1f)
        {
            if (_bgmSource == null || !_bgmSource.isPlaying) return;
            if (_duckRoutine != null) StopCoroutine(_duckRoutine);
            _duckRoutine = StartCoroutine(DuckRoutine(holdSec));
        }

        private IEnumerator DuckRoutine(float holdSec)
        {
            yield return TweenDuckGain(0.316f, 0.14f);
            yield return new WaitForSecondsRealtime(holdSec);
            yield return TweenDuckGain(1f, 0.35f);
            _duckRoutine = null;
        }

        private IEnumerator TweenDuckGain(float target, float dur)
        {
            float start = _duckGain;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                _duckGain = Mathf.Lerp(start, target, Mathf.Clamp01(t / dur));
                ApplyBgmGain();
                yield return null;
            }
            _duckGain = target;
            ApplyBgmGain();
        }

        private void ApplyBgmGain()
        {
            if (_bgmSource != null) _bgmSource.volume = _bgmBusGain * _duckGain;
        }

        public void Play(SfxKind kind)
        {
            EnsureBgmPlaying();
            if (_muted || _sfxPool == null || _clips == null) return;
            int idx = (int)kind;
            if (idx < 0 || idx >= _clips.Length || _clips[idx] == null) return;
            var src = _sfxPool[_poolCursor % _sfxPool.Length];
            _poolCursor++;
            if (src == null) return;
            src.pitch = Random.Range(0.96f, 1.04f);
            float baseVol = kind == SfxKind.Tap ? 0.35f : 0.65f;
            src.PlayOneShot(_clips[idx], baseVol * _sfxBusGain);
            if (kind == SfxKind.Crit || kind == SfxKind.Victory) DuckBgmBriefly(0.9f);
        }

        private void BuildClips()
        {
            _clips = new AudioClip[10];
            _clips[(int)SfxKind.Tap] = MakeTone("sfx_tap", 0.06f, 660f, 880f, false);
            _clips[(int)SfxKind.Move] = MakeTone("sfx_move", 0.10f, 320f, 440f, false);
            _clips[(int)SfxKind.Hit] = MakeTone("sfx_hit", 0.14f, 220f, 90f, true);
            _clips[(int)SfxKind.Crit] = MakeChord("sfx_crit", 0.24f, new[] { 523.25f, 659.25f, 1046.5f }, true);
            _clips[(int)SfxKind.SpellFire] = MakeTone("sfx_fire", 0.26f, 480f, 120f, true);
            _clips[(int)SfxKind.SpellHeal] = MakeChord("sfx_heal", 0.28f, new[] { 523.25f, 587.33f, 783.99f }, false);
            _clips[(int)SfxKind.SpellThunder] = MakeTone("sfx_thunder", 0.22f, 920f, 140f, true);
            _clips[(int)SfxKind.Coin] = MakeChord("sfx_coin", 0.18f, new[] { 880f, 1318.5f }, false);
            _clips[(int)SfxKind.Emote] = MakeChord("sfx_emote", 0.16f, new[] { 587.33f, 880f }, false);
            _clips[(int)SfxKind.Victory] = MakeChord("sfx_victory", 0.45f, new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, false);
        }

        // Gentle 8-second Chinese pentatonic (C D E G A) guzheng pluck loop for serene festive atmosphere.
        private static AudioClip BuildPentatonicBgmLoop()
        {
            const int sr = 12000;
            const float totalSec = 8f;
            int n = Mathf.RoundToInt(sr * totalSec);
            var data = new float[n];
            float[] melody = { 261.63f, 293.66f, 329.63f, 392.00f, 440.00f, 392.00f, 329.63f, 293.66f, 329.63f, 392.00f, 523.25f, 440.00f, 392.00f, 329.63f, 293.66f, 261.63f };
            float noteDur = totalSec / melody.Length;
            for (int k = 0; k < melody.Length; k++)
            {
                int start = Mathf.RoundToInt(k * noteDur * sr);
                int len = Mathf.RoundToInt(noteDur * 1.4f * sr);
                float freq = melody[k];
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Min(1f, t * 28f) * Mathf.Exp(-t * 3.8f);
                    float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.22f;
                    data[start + i] += wave * env * 0.24f;
                }
            }
            var clip = AudioClip.Create("bgm_daoist_pentatonic", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeTone(string name, float duration, float fStart, float fEnd, bool withNoise)
        {
            const int sr = 16000;
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 1.8f);
                float sample = Mathf.Sin(phase);
                if (withNoise)
                {
                    float pseudoNoise = Mathf.Sin(i * 12.9898f) * 43758.5453f;
                    pseudoNoise = (pseudoNoise - Mathf.Floor(pseudoNoise)) * 2f - 1f;
                    sample = sample * 0.65f + pseudoNoise * 0.35f;
                }
                data[i] = sample * env * 0.55f;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeChord(string name, float duration, float[] freqs, bool punch)
        {
            const int sr = 16000;
            int n = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Pow(1f - t, punch ? 1.5f : 2.1f);
                float sum = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float delay = k * 0.06f;
                    if (t < delay) continue;
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[k] * (i / (float)sr));
                }
                data[i] = (sum / Mathf.Max(1, freqs.Length)) * env * 0.5f;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
