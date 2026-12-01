using UnityEngine;
using T = Prototype.Noodle.NoodleTuning;

namespace Prototype.Noodle
{
    /// <summary>
    /// The sound of water coming to the boil, all synthesised at start: a low rumble, a looping simmer, and single
    /// bubbles that come one at a time at first and then faster and faster. Muffled early on, so it could be anything.
    /// </summary>
    public class NoodleAudio : MonoBehaviour
    {
        const int Rate = 44100;

        /// <summary>0 silent .. 1 a rolling boil.</summary>
        public float intensity;
        /// <summary>0 clear .. 1 heard from inside a bubble.</summary>
        public float muffle;
        /// <summary>Overall level (the ending fades it as you float away).</summary>
        public float master = 1f;

        AudioSource rumble, simmer;
        AudioSource[] voices;
        AudioLowPassFilter[] filters;
        AudioClip[] blips;
        float nextBlip;
        int voice;
        System.Random rng;

        public int BlipsPlayed { get; private set; }
        public float RumbleVolume => rumble.volume;
        public float SimmerVolume => simmer.volume;
        public float Cutoff => filters[0].cutoffFrequency;
        public AudioClip SimmerClip => simmer.clip;

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Awake()
        {
            rng = new System.Random(71);
            blips = new AudioClip[14];
            for (int i = 0; i < blips.Length; i++)
            {
                float f = Mathf.Lerp(150f, 720f, i / (float)(blips.Length - 1));
                var data = new float[(int)(Rate * 0.22f)];
                AddBlip(data, 0, f * Rand(0.9f, 1.1f), Rand(0.06f, 0.13f), 0.8f, false);
                blips[i] = Clip("Blip" + i, data);
            }

            voices = new AudioSource[8];
            filters = new AudioLowPassFilter[voices.Length + 2];
            for (int i = 0; i < voices.Length; i++) voices[i] = Source("Bubble" + i, null, out filters[i]);
            rumble = Source("Rumble", Clip("Rumble", MakeRumble(5f)), out filters[voices.Length]);
            simmer = Source("Simmer", Clip("Simmer", MakeSimmer(7f)), out filters[voices.Length + 1]);
            nextBlip = 1f;
        }

        AudioSource Source(string name, AudioClip loop, out AudioLowPassFilter filter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 500f;
            if (loop != null)
            {
                s.clip = loop;
                s.loop = true;
                s.volume = 0f;
                s.Play();
            }
            return s;
        }

        static AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create("N_" + name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        // ------------------------------------------------------------------ synthesis

        /// <summary>One bubble: a sine that slides up in pitch as it dies away.</summary>
        static void AddBlip(float[] data, int start, float freq, float decay, float gain, bool wrap)
        {
            int len = (int)(Rate * decay * 5f);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                int at = start + i;
                if (at >= data.Length)
                {
                    if (!wrap) return;
                    at %= data.Length;
                }
                float t = i / (float)Rate;
                float f = freq * (1f + 0.9f * t / decay * 0.4f);
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t / decay) * Mathf.Clamp01((len - i) / 200f);
                data[at] += Mathf.Sin(phase) * env * gain;
            }
        }

        float[] MakeSimmer(float seconds)
        {
            var d = new float[(int)(Rate * seconds)];
            int count = (int)(seconds * 34f);
            for (int i = 0; i < count; i++)
            {
                float f = Mathf.Lerp(110f, 900f, Mathf.Pow((float)rng.NextDouble(), 1.8f));
                AddBlip(d, rng.Next(d.Length), f, Rand(0.025f, 0.09f), Rand(0.15f, 0.6f), true);
            }
            Normalise(d, 0.85f);
            return d;
        }

        float[] MakeRumble(float seconds)
        {
            int n = (int)(Rate * seconds), fade = Rate / 2;
            var raw = new float[n + fade];
            float a = 0f, b = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                a += ((float)rng.NextDouble() * 2f - 1f - a) * 0.012f;   // two one-pole low-passes over noise
                b += (a - b) * 0.012f;
                raw[i] = b * (1f + 0.35f * Mathf.Sin(i * 2f * Mathf.PI * 1.6f / Rate));
            }
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = raw[i];
            for (int i = 0; i < fade; i++)                                // cross-fade the tail into the start
            {
                float k = i / (float)fade;
                d[i] = raw[i] * k + raw[n + i] * (1f - k);
            }
            Normalise(d, 0.9f);
            return d;
        }

        static void Normalise(float[] d, float peak)
        {
            float m = 1e-5f;
            foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] *= peak / m;
        }

        // ------------------------------------------------------------------ playing

        void Update()
        {
            float dt = Time.deltaTime;
            float i = Mathf.Clamp01(intensity);
            rumble.volume = Mathf.MoveTowards(rumble.volume, 0.45f * i * master, dt * 0.4f);
            simmer.volume = Mathf.MoveTowards(simmer.volume, 0.6f * i * i * master, dt * 0.4f);

            float open = Mathf.Lerp(420f, 6500f, i * i);
            float cut = Mathf.Lerp(open, 380f, muffle);
            foreach (var f in filters) f.cutoffFrequency = Mathf.Lerp(f.cutoffFrequency, cut, 1f - Mathf.Exp(-3f * dt));

            if (i <= 0f) return;
            nextBlip -= dt;
            if (nextBlip <= 0f)
            {
                float perSecond = Mathf.Lerp(0.45f, 9f, i * i);
                nextBlip = -Mathf.Log(1f - (float)rng.NextDouble() * 0.98f) / perSecond;
                // a lone bubble has to be heard; in a rolling boil each is one of many
                Blip(Mathf.Lerp(0.55f, 0.4f, i) * Rand(0.5f, 1f));
            }
        }

        void Blip(float volume)
        {
            var s = voices[voice++ % voices.Length];
            s.panStereo = Rand(-0.7f, 0.7f);
            s.pitch = Rand(0.85f, 1.2f);
            s.PlayOneShot(blips[rng.Next(blips.Length)], volume * master);
            BlipsPlayed++;
        }

        /// <summary>A little cluster of bubbles, e.g. when a noodle goes under nearby.</summary>
        public void Burst(float size)
        {
            StartCoroutine(BurstRoutine(size));
        }

        System.Collections.IEnumerator BurstRoutine(float size)
        {
            int n = 1 + Mathf.RoundToInt(size * 6f * Mathf.Clamp01(intensity));   // a single one early on
            for (int k = 0; k < n; k++)
            {
                Blip(Rand(0.25f, 0.55f) * size);
                yield return new WaitForSeconds(Rand(0.04f, 0.2f));
            }
        }
    }
}
