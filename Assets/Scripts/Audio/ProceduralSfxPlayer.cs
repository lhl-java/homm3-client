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
    /// Zero-footprint procedural Daoist & combat SFX synthesizer for Mobile/WebGL (0 bytes binary audio assets).
    /// Applies ±4% pitch randomization per GameDev 5-dim audio guidelines.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralSfxPlayer : MonoBehaviour
    {
        private AudioSource _source;
        private AudioClip[] _clips;
        private bool _muted;

        public bool Muted => _muted;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            BuildClips();
        }

        public void ToggleMute()
        {
            _muted = !_muted;
            if (_source != null) _source.mute = _muted;
        }

        public void Play(SfxKind kind)
        {
            if (_muted || _source == null || _clips == null) return;
            int idx = (int)kind;
            if (idx < 0 || idx >= _clips.Length || _clips[idx] == null) return;
            _source.pitch = Random.Range(0.96f, 1.04f);
            _source.PlayOneShot(_clips[idx], kind == SfxKind.Tap ? 0.35f : 0.65f);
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
