using System;

namespace LostKingdom.Audio
{
    /// <summary>
    /// Small offline DSP toolkit used to generate the game's music, ambience and effects at load time.
    /// Pure C# (no Unity API) so generation can run on a worker thread.
    /// </summary>
    public sealed class Rng
    {
        uint s;
        public Rng(int seed) { s = (uint)(seed * 747796405 + 2891336453); if (s == 0) s = 1; }
        public float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
        public float Range(float a, float b) => a + (b - a) * Next();
        public float Signed() => Next() * 2 - 1;
        public int Int(int max) => (int)(Next() * max) % Math.Max(1, max);
    }

    public static class Synth
    {
        public const float TAU = (float)(Math.PI * 2);

        public static float Sin(float phase) => (float)Math.Sin(phase);
        public static float Exp(float x) => (float)Math.Exp(x);
        public static float Clamp01(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float Smooth(float t) { t = Clamp01(t); return t * t * (3 - 2 * t); }
        public static float MidiToHz(float note) => 440f * (float)Math.Pow(2, (note - 69) / 12f);

        /// <summary>Simple attack/release envelope over a note of given length.</summary>
        public static float AR(float t, float attack, float length, float release)
        {
            if (t < 0) return 0;
            if (t < attack) return t / attack;
            if (t < length) return 1;
            return Math.Max(0, 1 - (t - length) / release);
        }

        public static void Normalize(float[] data, float peak)
        {
            float max = 1e-5f;
            for (int i = 0; i < data.Length; i++) { float a = Math.Abs(data[i]); if (a > max) max = a; }
            float g = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= g;
        }

        public static void SoftClip(float[] data)
        {
            for (int i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i]);
        }

        /// <summary>Crossfades the tail into the head so the clip loops seamlessly. Returns the shortened buffer.</summary>
        public static float[] MakeLoop(float[] data, int fade)
        {
            int n = data.Length - fade;
            var result = new float[n];
            Array.Copy(data, result, n);
            for (int i = 0; i < fade; i++)
            {
                float t = i / (float)fade;
                result[i] = data[i] * (float)Math.Sqrt(t) + data[n + i] * (float)Math.Sqrt(1 - t);
            }
            return result;
        }

        public static void FadeEdges(float[] data, int fadeIn, int fadeOut)
        {
            for (int i = 0; i < fadeIn && i < data.Length; i++) data[i] *= i / (float)fadeIn;
            for (int i = 0; i < fadeOut && i < data.Length; i++) data[data.Length - 1 - i] *= i / (float)fadeOut;
        }

        // ---------------- filters ----------------
        public struct OnePole
        {
            float z; public float a;
            public static OnePole LowPass(float cutoff, int rate) => new OnePole { a = 1 - Exp(-TAU * cutoff / rate) };
            public float Low(float x) { z += a * (x - z); return z; }
            public float High(float x) { z += a * (x - z); return x - z; }
            public void SetCutoff(float cutoff, int rate) { a = 1 - Exp(-TAU * cutoff / rate); }
        }

        /// <summary>RBJ biquad (band-pass constant peak gain, low-pass, high-pass).</summary>
        public struct Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            public static Biquad BandPass(float freq, float q, int rate) { var b = new Biquad(); b.SetBandPass(freq, q, rate); return b; }
            public static Biquad LowPass(float freq, float q, int rate) { var b = new Biquad(); b.SetLowPass(freq, q, rate); return b; }
            public void SetBandPass(float freq, float q, int rate)
            {
                float w = TAU * freq / rate, alpha = (float)Math.Sin(w) / (2 * q), cos = (float)Math.Cos(w), a0 = 1 + alpha;
                b0 = alpha / a0; b1 = 0; b2 = -alpha / a0; a1 = -2 * cos / a0; a2 = (1 - alpha) / a0;
            }
            public void SetLowPass(float freq, float q, int rate)
            {
                float w = TAU * freq / rate, alpha = (float)Math.Sin(w) / (2 * q), cos = (float)Math.Cos(w), a0 = 1 + alpha;
                b0 = (1 - cos) * .5f / a0; b1 = (1 - cos) / a0; b2 = b0; a1 = -2 * cos / a0; a2 = (1 - alpha) / a0;
            }
            public float Process(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        /// <summary>Pink noise (Paul Kellet's economy filter).</summary>
        public struct Pink
        {
            float b0, b1, b2;
            public float Next(Rng r) { float w = r.Signed(); b0 = .99765f * b0 + w * .0990460f; b1 = .96300f * b1 + w * .2965164f; b2 = .57000f * b2 + w * 1.0526913f; return (b0 + b1 + b2 + w * .1848f) * .25f; }
        }

        public struct Brown
        {
            float v;
            public float Next(Rng r) { v = (v + r.Signed() * .02f) * .998f; return v * 3.5f; }
        }

        // ---------------- reverb ----------------
        /// <summary>Freeverb-style mono reverb: 4 damped combs into 2 allpasses.</summary>
        public static void Reverb(float[] data, int rate, float roomSize, float damping, float wet, int seed = 0)
        {
            int[] combs = { 1116, 1188, 1277, 1356, 1422, 1491 };
            int[] alls = { 556, 441 };
            float scale = rate / 44100f * (.7f + roomSize * .6f);
            var combBuf = new float[combs.Length][]; var combIdx = new int[combs.Length]; var combStore = new float[combs.Length];
            for (int c = 0; c < combs.Length; c++) combBuf[c] = new float[Math.Max(8, (int)((combs[c] + seed * 23) * scale))];
            var allBuf = new float[alls.Length][]; var allIdx = new int[alls.Length];
            for (int a = 0; a < alls.Length; a++) allBuf[a] = new float[Math.Max(8, (int)(alls[a] * scale))];
            float feedback = .7f + roomSize * .27f;
            for (int i = 0; i < data.Length; i++)
            {
                float input = data[i] * .12f, sum = 0;
                for (int c = 0; c < combs.Length; c++)
                {
                    var buf = combBuf[c]; int idx = combIdx[c];
                    float o = buf[idx];
                    combStore[c] = o * (1 - damping) + combStore[c] * damping;
                    buf[idx] = input + combStore[c] * feedback;
                    combIdx[c] = (idx + 1) % buf.Length;
                    sum += o;
                }
                for (int a = 0; a < alls.Length; a++)
                {
                    var buf = allBuf[a]; int idx = allIdx[a];
                    float b = buf[idx];
                    buf[idx] = sum + b * .5f;
                    sum = b - sum;
                    allIdx[a] = (idx + 1) % buf.Length;
                }
                data[i] = data[i] * (1 - wet * .5f) + sum * wet;
            }
        }

        // ---------------- voices ----------------
        /// <summary>Karplus-Strong plucked string, mixed into the buffer.</summary>
        public static void Pluck(float[] buffer, int rate, int start, float freq, float gain, float decay, Rng rng, float brightness = .5f)
        {
            int period = Math.Max(2, (int)(rate / freq));
            var line = new float[period];
            for (int i = 0; i < period; i++) line[i] = rng.Signed();
            float prev = 0;
            int length = (int)(rate * decay * 1.6f);
            float blend = .5f + brightness * .45f;
            for (int i = 0; i < length && start + i < buffer.Length; i++)
            {
                int idx = i % period;
                float cur = line[idx];
                float next = blend * cur + (1 - blend) * prev;
                prev = cur;
                line[idx] = next * (1 - 1f / (rate * decay * .02f + 1));
                float env = i < 40 ? i / 40f : 1;
                if (start + i >= 0) buffer[start + i] += cur * gain * env;
            }
        }

        /// <summary>Inharmonic bell/chime partials.</summary>
        public static void Bell(float[] buffer, int rate, int start, float freq, float gain, float decay)
        {
            float[] ratios = { 1f, 2.01f, 2.76f, 4.07f, 5.43f };
            float[] amps = { 1f, .55f, .38f, .22f, .12f };
            int length = (int)(rate * decay * 1.5f);
            for (int p = 0; p < ratios.Length; p++)
            {
                float f = freq * ratios[p], d = decay / (1 + p * .6f);
                for (int i = 0; i < length && start + i < buffer.Length; i++)
                {
                    if (start + i < 0) continue;
                    float t = i / (float)rate;
                    float env = Math.Min(1, t * 400) * Exp(-t / d);
                    buffer[start + i] += Sin(TAU * f * t) * env * amps[p] * gain;
                }
            }
        }

        /// <summary>Warm detuned saw pad through a gently moving low-pass filter.</summary>
        public static void Pad(float[] buffer, int rate, int start, int length, float[] notes, float gain, float attack, float release, float cutoff, Rng rng)
        {
            foreach (float note in notes)
            {
                float f = MidiToHz(note);
                for (int v = 0; v < 3; v++)
                {
                    float detune = 1 + (v - 1) * .0045f + rng.Signed() * .0008f;
                    float phase = rng.Next();
                    var lp = Biquad.LowPass(cutoff, .7f, rate);
                    float inc = f * detune / rate;
                    int total = length + (int)(release * rate);
                    for (int i = 0; i < total && start + i < buffer.Length; i++)
                    {
                        phase += inc; if (phase >= 1) phase -= 1;
                        float saw = phase * 2 - 1;
                        float tri = 1 - 4 * Math.Abs(phase - .5f);
                        float s = lp.Process(saw * .55f + tri * .45f);
                        float env = AR(i / (float)rate, attack, length / (float)rate, release);
                        if (start + i >= 0) buffer[start + i] += s * env * gain / notes.Length;
                    }
                }
            }
        }

        /// <summary>Breathy choir-like voice: band-passed noise at vowel formants plus a soft sine.</summary>
        public static void Choir(float[] buffer, int rate, int start, int length, float note, float gain, Rng rng)
        {
            float f = MidiToHz(note);
            var f1 = Biquad.BandPass(700, 6, rate); var f2 = Biquad.BandPass(1150, 8, rate);
            var pink = new Pink();
            float phase = 0;
            for (int i = 0; i < length && start + i < buffer.Length; i++)
            {
                float t = i / (float)rate;
                phase += TAU * f * (1 + .003f * Sin(TAU * 5.1f * t)) / rate;
                float voiced = Sin(phase) + .35f * Sin(phase * 2) + .18f * Sin(phase * 3);
                float formant = f1.Process(voiced) * 1.4f + f2.Process(voiced) * .8f + pink.Next(rng) * .05f;
                float env = Smooth(t / 1.6f) * Smooth((length / (float)rate - t) / 1.8f);
                if (start + i >= 0) buffer[start + i] += (formant * .6f + voiced * .12f) * env * gain;
            }
        }
    }
}
