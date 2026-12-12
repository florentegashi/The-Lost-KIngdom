using System;
using LostKingdom.Audio;

namespace LostKingdom
{
    public enum Sfx
    {
        UIHover, UIClick, MapOpen, MapClose, Notify, Discover, CrystalCollect, RuneActivate, RuneWrong, PuzzleSolved,
        PlateDown, StoneGrind, Footstep, FootstepStone, Jump, Land, Hurt, TrapWhoosh, MechanismClunk, Whoosh, CurseBoom, Shimmer, CrowCaw, BatScreech
    }
    public enum Music { None, Menu, Forest, Cave, Temple, Victory }
    public enum Ambience { None, Night, Forest, Cave, Temple }

    /// <summary>Procedural sound definitions. Each generator returns mono samples at the given rate.</summary>
    public static class SoundBank
    {
        public const int SfxRate = 32000, LongRate = 22050;

        public static float[] Generate(Sfx id)
        {
            int r = SfxRate; var rng = new Rng((int)id + 11);
            switch (id)
            {
                case Sfx.UIHover: return Tone(r, .09f, (b) => Synth.Bell(b, r, 0, 1760, .18f, .05f));
                case Sfx.UIClick: return Tone(r, .4f, (b) => { Synth.Pluck(b, r, 0, 392, .5f, .25f, rng, .7f); Synth.Bell(b, r, 0, 1568, .08f, .12f); });
                case Sfx.Notify: return Tone(r, 1.4f, (b) => { Synth.Bell(b, r, 0, 880, .25f, .6f); Synth.Bell(b, r, (int)(r * .11f), 1318.5f, .2f, .7f); Synth.Reverb(b, r, .6f, .4f, .35f); });
                case Sfx.Discover: return Tone(r, 2.6f, (b) => { float[] n = { 74, 81, 86, 93 }; for (int i = 0; i < n.Length; i++) Synth.Bell(b, r, (int)(r * i * .14f), Synth.MidiToHz(n[i]), .22f, 1.1f); Synth.Reverb(b, r, .8f, .3f, .5f); });
                case Sfx.CrystalCollect: return Crystal(r, rng);
                case Sfx.RuneActivate: return Tone(r, 2.2f, (b) => { Thump(b, r, 0, 70, .7f, .35f); Synth.Bell(b, r, 0, 523.25f, .35f, 1.2f); Synth.Bell(b, r, 0, 784, .18f, 1f); Synth.Reverb(b, r, .7f, .35f, .45f); });
                case Sfx.RuneWrong: return Tone(r, 1.2f, (b) => { Thump(b, r, 0, 55, .8f, .3f); for (int i = 0; i < b.Length; i++) { float t = i / (float)r; b[i] += (Synth.Sin(Synth.TAU * 155 * t) * Synth.Sin(Synth.TAU * 163 * t)) * Synth.Exp(-t * 4) * .35f; } Synth.Reverb(b, r, .5f, .5f, .3f); });
                case Sfx.PuzzleSolved: return Tone(r, 4f, (b) => { float[] n = { 62, 69, 74, 78, 81, 86 }; for (int i = 0; i < n.Length; i++) Synth.Bell(b, r, (int)(r * i * .12f), Synth.MidiToHz(n[i]), .2f, 1.8f); Synth.Pad(b, r, 0, (int)(r * 2.2f), new float[] { 50, 57, 62, 66 }, .25f, .4f, 1.4f, 1400, rng); Synth.Reverb(b, r, .85f, .3f, .55f); });
                case Sfx.PlateDown: return Tone(r, .7f, (b) => { Thump(b, r, 0, 90, .9f, .12f); NoiseBurst(b, r, 0, .08f, 900, .4f, rng); Synth.Reverb(b, r, .4f, .5f, .25f); });
                case Sfx.StoneGrind: return Grind(r, 2.2f, rng);
                case Sfx.MechanismClunk: return Tone(r, 1.2f, (b) => { Thump(b, r, 0, 60, 1f, .2f); NoiseBurst(b, r, 0, .05f, 2200, .5f, rng); Thump(b, r, (int)(r * .18f), 95, .5f, .1f); NoiseBurst(b, r, (int)(r * .18f), .04f, 3000, .35f, rng); Synth.Reverb(b, r, .6f, .4f, .35f); });
                case Sfx.Footstep: return Step(r, rng, 700, .12f);
                case Sfx.FootstepStone: return Step(r, rng, 1600, .09f);
                case Sfx.Jump: return Tone(r, .35f, (b) => { NoiseBurst(b, r, 0, .18f, 1200, .25f, rng); Thump(b, r, 0, 120, .25f, .08f); });
                case Sfx.Land: return Tone(r, .4f, (b) => { Thump(b, r, 0, 80, .8f, .1f); NoiseBurst(b, r, 0, .09f, 600, .5f, rng); });
                case Sfx.Hurt: return Tone(r, .6f, (b) => { Thump(b, r, 0, 65, 1f, .18f); NoiseBurst(b, r, 0, .12f, 400, .5f, rng); for (int i = 0; i < b.Length; i++) { float t = i / (float)r; b[i] += Synth.Sin(Synth.TAU * (220 - t * 180) * t) * Synth.Exp(-t * 9) * .25f; } });
                case Sfx.TrapWhoosh: return Whoosh(r, .55f, 1800, rng, .9f);
                case Sfx.Whoosh: return Whoosh(r, 1.6f, 900, rng, .7f);
                case Sfx.MapOpen: return Paper(r, rng, .5f);
                case Sfx.MapClose: return Paper(r, rng, .35f);
                case Sfx.CurseBoom: return Tone(r, 5f, (b) => { var brown = new Synth.Brown(); for (int i = 0; i < b.Length; i++) { float t = i / (float)r; b[i] += (brown.Next(rng) * .8f + Synth.Sin(Synth.TAU * (48 - t * 6) * t) * .9f) * Synth.Exp(-t * .9f) * Math.Min(1, t * 30); } for (int i = 0; i < b.Length; i++) { float t = i / (float)r; b[i] += Synth.Sin(Synth.TAU * 311 * t) * Synth.Sin(Synth.TAU * 2.3f * t) * Synth.Exp(-t * .7f) * .12f; } Synth.Reverb(b, r, .95f, .25f, .6f); });
                case Sfx.CrowCaw: return Caw(r, rng);
                case Sfx.BatScreech: return Screech(r, rng);
                case Sfx.Shimmer: return Tone(r, 3f, (b) => { for (int i = 0; i < 14; i++) Synth.Bell(b, r, (int)(r * rng.Range(0, 1.4f)), Synth.MidiToHz(84 + new[] { 0, 2, 4, 7, 9, 12 }[rng.Int(6)]), .08f, .8f); Synth.Reverb(b, r, .9f, .2f, .6f); });
            }
            return new float[1];
        }

/// <summary>A harsh two-call crow "kraa-kraa": a raspy buzz through nasal formants, falling in pitch.</summary>
        static float[] Caw(int r, Rng rng)
        {
            return Tone(r, 1.25f, (b) =>
            {
                var f1 = Synth.Biquad.BandPass(1100, 2.2f, r); var f2 = Synth.Biquad.BandPass(2300, 3f, r); var f3 = Synth.Biquad.BandPass(650, 2f, r);
                for (int call = 0; call < 2; call++)
                {
                    int start = (int)(r * call * .5f); float len = .36f - call * .03f, ph = 0;
                    for (int i = 0; i < (int)(r * len) && start + i < b.Length; i++)
                    {
                        float t = i / (float)r, u = t / len;
                        float f = 520 - 160 * u + 25 * Synth.Sin(Synth.TAU * 38 * t);
                        ph += f / r; float saw = (ph % 1f) * 2 - 1;
                        float src = saw * .8f + rng.Signed() * .35f * (1 + (float)Math.Sin(Synth.TAU * 70 * t));
                        float env = Math.Min(1, t * 60) * (float)Math.Pow(1 - u, .6f);
                        b[start + i] += (f1.Process(src) * 1.2f + f2.Process(src) * .7f + f3.Process(src) * .6f) * env;
                    }
                }
                Synth.Reverb(b, r, .55f, .45f, .3f);
            });
        }

        /// <summary>A shrill bat chitter: fast, high, sweeping clicks.</summary>
        static float[] Screech(int r, Rng rng)
        {
            return Tone(r, .9f, (b) =>
            {
                for (int k = 0; k < 9; k++)
                {
                    int start = (int)(r * (k * .075f + rng.Range(0, .02f))); float len = .045f + rng.Range(0, .02f), ph = 0, top = rng.Range(3800, 5200);
                    for (int i = 0; i < (int)(r * len) && start + i < b.Length; i++)
                    {
                        float t = i / (float)r, u = t / len;
                        ph += (top - 2200 * u) / r;
                        b[start + i] += Synth.Sin(Synth.TAU * ph) * Synth.Sin((float)Math.PI * u) * (1 - k * .06f);
                    }
                }
                for (int i = 0; i < b.Length; i++) { float t = i / (float)r; b[i] += Synth.Sin(Synth.TAU * (2400 + 900 * Synth.Sin(Synth.TAU * 9 * t)) * t) * Synth.Exp(-t * 4) * .25f; }
                Synth.Reverb(b, r, .4f, .5f, .25f);
            });
        }

        static float[] Tone(int rate, float seconds, Action<float[]> fill)
        {
            var b = new float[(int)(rate * seconds)];
            fill(b);
            Synth.Normalize(b, .9f);
            Synth.FadeEdges(b, 16, Math.Min(b.Length / 4, rate / 20));
            return b;
        }

        static void Thump(float[] b, int rate, int start, float freq, float gain, float decay)
        {
            for (int i = 0; start + i < b.Length; i++)
            {
                float t = i / (float)rate; if (t > decay * 6) break;
                float f = freq * (1 + 1.5f * Synth.Exp(-t * 40));
                b[start + i] += Synth.Sin(Synth.TAU * f * t) * Synth.Exp(-t / decay) * gain;
            }
        }

        static void NoiseBurst(float[] b, int rate, int start, float length, float cutoff, float gain, Rng rng)
        {
            var bp = Synth.Biquad.BandPass(cutoff, .8f, rate);
            int n = (int)(rate * length * 4);
            for (int i = 0; i < n && start + i < b.Length; i++)
            {
                float t = i / (float)rate;
                b[start + i] += bp.Process(rng.Signed()) * Synth.Exp(-t / length) * gain * 2;
            }
        }

        static float[] Step(int rate, Rng rng, float cutoff, float length)
        {
            var b = new float[(int)(rate * .25f)];
            NoiseBurst(b, rate, 0, length * .35f, cutoff, .8f, rng);
            Thump(b, rate, 0, 110, .35f, .03f);
            Synth.Normalize(b, .8f);
            return b;
        }

        static float[] Whoosh(int rate, float seconds, float center, Rng rng, float gain)
        {
            var b = new float[(int)(rate * seconds)];
            var bp = Synth.Biquad.BandPass(center, 1.2f, rate);
            var pink = new Synth.Pink();
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                bp.SetBandPass(center * (.5f + t * 1.4f), 1.4f, rate);
                b[i] = bp.Process(pink.Next(rng)) * (float)Math.Sin(Math.PI * t) * gain * 4;
            }
            Synth.Normalize(b, .85f);
            return b;
        }

        static float[] Paper(int rate, Rng rng, float seconds)
        {
            var b = new float[(int)(rate * seconds)];
            var hp = Synth.Biquad.BandPass(3200, .7f, rate);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)rate;
                float crackle = rng.Next() > .985f ? rng.Signed() * 2 : 0;
                float env = (float)Math.Sin(Math.PI * Math.Min(1, t / seconds)) * (.6f + .4f * Synth.Sin(Synth.TAU * 13 * t));
                b[i] = hp.Process(rng.Signed() * .6f + crackle) * env;
            }
            Synth.Normalize(b, .7f);
            return b;
        }

        static float[] Grind(int rate, float seconds, Rng rng)
        {
            var b = new float[(int)(rate * seconds)];
            var brown = new Synth.Brown(); var bp = Synth.Biquad.BandPass(220, 1.5f, rate);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)rate;
                float jitter = .6f + .4f * Synth.Sin(Synth.TAU * 7.3f * t) * Synth.Sin(Synth.TAU * 2.1f * t);
                float env = Synth.Smooth(t / .2f) * Synth.Smooth((seconds - t) / .4f);
                b[i] = (bp.Process(rng.Signed()) * 1.8f + brown.Next(rng) * .6f) * env * jitter;
            }
            Synth.Reverb(b, rate, .5f, .5f, .3f);
            Synth.Normalize(b, .8f);
            return b;
        }

        static float[] Crystal(int r, Rng rng)
        {
            var b = new float[(int)(r * 5.5f)];
            float[] arp = { 69, 73, 76, 81, 85, 88, 93 };
            for (int i = 0; i < arp.Length; i++) Synth.Bell(b, r, (int)(r * i * .09f), Synth.MidiToHz(arp[i]), .2f, 2.2f);
            Synth.Pad(b, r, (int)(r * .3f), (int)(r * 2.5f), new float[] { 57, 64, 69, 73, 76 }, .45f, .6f, 2.2f, 2200, rng);
            for (int i = 0; i < 18; i++) Synth.Bell(b, r, (int)(r * rng.Range(.4f, 2.8f)), Synth.MidiToHz(88 + new[] { 0, 4, 7, 9, 12 }[rng.Int(5)]), .05f, .9f);
            Synth.Reverb(b, r, .92f, .25f, .6f);
            Synth.Normalize(b, .9f);
            Synth.FadeEdges(b, 16, r);
            return b;
        }

        // ---------------- ambience ----------------
        public static float[] Generate(Ambience id)
        {
            int r = LongRate; float seconds = 32; var rng = new Rng(100 + (int)id);
            var b = new float[(int)(r * (seconds + 2))];
            var pink = new Synth.Pink(); var brown = new Synth.Brown();
            switch (id)
            {
                case Ambience.Forest:
                case Ambience.Night:
                {
                    var windLp = Synth.Biquad.LowPass(500, .6f, r);
                    var water = Synth.Biquad.BandPass(2400, .6f, r);
                    bool night = id == Ambience.Night;
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)r;
                        float gust = .55f + .45f * Synth.Sin(Synth.TAU * t / 11f) * Synth.Sin(Synth.TAU * t / 4.3f + 1);
                        windLp.SetLowPass(300 + 500 * gust, .6f, r);
                        b[i] = windLp.Process(pink.Next(rng)) * gust * .9f;
                        if (!night) b[i] += water.Process(rng.Signed()) * .05f * (.8f + .2f * Synth.Sin(Synth.TAU * 3.1f * t));
                    }
                    int calls = night ? 10 : 26;
                    for (int c = 0; c < calls; c++)
                    {
                        int start = (int)(rng.Range(.5f, seconds - 1) * r);
                        if (night) Cricket(b, r, start, rng); else Bird(b, r, start, rng);
                    }
                    if (night) for (int c = 0; c < 2; c++) Owl(b, r, (int)(rng.Range(3, seconds - 3) * r));
                    break;
                }
                case Ambience.Cave:
                {
                    var lp = Synth.Biquad.LowPass(160, .7f, r);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)r;
                        b[i] = lp.Process(brown.Next(rng)) * (1.1f + .3f * Synth.Sin(Synth.TAU * t / 9f)) + Synth.Sin(Synth.TAU * 41 * t) * .04f;
                    }
                    for (int d = 0; d < 34; d++) Drip(b, r, (int)(rng.Range(0, seconds) * r), rng);
                    Synth.Reverb(b, r, .95f, .3f, .55f, 3);
                    break;
                }
                case Ambience.Temple:
                {
                    var bp = Synth.Biquad.BandPass(700, 2.5f, r);
                    for (int i = 0; i < b.Length; i++)
                    {
                        float t = i / (float)r;
                        float sweep = .5f + .5f * Synth.Sin(Synth.TAU * t / 13f);
                        bp.SetBandPass(420 + 600 * sweep, 3, r);
                        b[i] = bp.Process(pink.Next(rng)) * 1.6f * (.5f + sweep * .6f)
                             + (Synth.Sin(Synth.TAU * 55 * t) + Synth.Sin(Synth.TAU * 82.6f * t) * .6f) * .05f * (.7f + .3f * Synth.Sin(Synth.TAU * t / 7));
                    }
                    for (int d = 0; d < 8; d++) Drip(b, r, (int)(rng.Range(0, seconds) * r), rng);
                    Synth.Reverb(b, r, .97f, .2f, .6f, 5);
                    break;
                }
            }
            var loop = Synth.MakeLoop(b, r * 2);
            Synth.Normalize(loop, .7f);
            return loop;
        }

        static void Bird(float[] b, int r, int start, Rng rng)
        {
            int notes = 2 + rng.Int(5);
            float baseF = rng.Range(2600, 4600), gain = rng.Range(.05f, .14f);
            int pos = start;
            for (int n = 0; n < notes; n++)
            {
                float len = rng.Range(.05f, .14f), f0 = baseF * rng.Range(.85f, 1.15f), f1 = f0 * rng.Range(.7f, 1.4f);
                float phase = 0;
                int count = (int)(len * r);
                for (int i = 0; i < count && pos + i < b.Length; i++)
                {
                    float t = i / (float)count;
                    phase += Synth.TAU * Synth.Lerp(f0, f1, t) / r;
                    b[pos + i] += Synth.Sin(phase) * (float)Math.Sin(Math.PI * t) * gain;
                }
                pos += count + (int)(rng.Range(.02f, .09f) * r);
            }
        }

        static void Cricket(float[] b, int r, int start, Rng rng)
        {
            float f = rng.Range(3800, 4600), g = rng.Range(.02f, .05f);
            for (int chirp = 0; chirp < 6; chirp++)
            {
                int s = start + (int)(chirp * .18f * r);
                int len = (int)(.08f * r);
                for (int i = 0; i < len && s + i < b.Length; i++) { float t = i / (float)r; b[s + i] += Synth.Sin(Synth.TAU * f * t) * (Synth.Sin(Synth.TAU * 60 * t) > 0 ? 1 : 0) * g; }
            }
        }

        static void Owl(float[] b, int r, int start)
        {
            for (int hoot = 0; hoot < 2; hoot++)
            {
                int s = start + (int)(hoot * .55f * r), len = (int)(.42f * r);
                for (int i = 0; i < len && s + i < b.Length; i++) { float t = i / (float)r; float env = (float)Math.Sin(Math.PI * i / len); b[s + i] += Synth.Sin(Synth.TAU * (390 - 40 * t) * t) * env * .07f; }
            }
        }

        static void Drip(float[] b, int r, int start, Rng rng)
        {
            float f = rng.Range(900, 1900), g = rng.Range(.08f, .2f);
            int len = (int)(.25f * r);
            for (int i = 0; i < len && start + i < b.Length; i++)
            {
                float t = i / (float)r;
                b[start + i] += Synth.Sin(Synth.TAU * f * (1 + t * 3) * t) * Synth.Exp(-t * 30) * g;
            }
        }

        // ---------------- music ----------------
        public static float[] Generate(Music id)
        {
            int r = LongRate; var rng = new Rng(500 + (int)id);
            float bar; float[][] chords; float[] scale; int root; float pluckDensity; float padGain = .5f, cutoff = 1300; bool choir = false; bool bells = false;
            switch (id)
            {
                case Music.Menu: bar = 6.5f; root = 50; chords = new[] { new float[] { 50, 57, 62, 65 }, new float[] { 46, 53, 58, 62 }, new float[] { 48, 55, 60, 64 }, new float[] { 45, 52, 57, 61 } }; scale = new float[] { 62, 64, 65, 69, 72, 74, 77 }; pluckDensity = .45f; choir = true; break;
                case Music.Forest: bar = 6f; root = 57; chords = new[] { new float[] { 45, 52, 57, 60 }, new float[] { 43, 50, 55, 62 }, new float[] { 41, 48, 57, 60 }, new float[] { 43, 50, 55, 59 } }; scale = new float[] { 69, 71, 72, 76, 78, 81, 83 }; pluckDensity = .7f; cutoff = 1600; break;
                case Music.Cave: bar = 8f; root = 40; chords = new[] { new float[] { 40, 47, 52 }, new float[] { 41, 48, 52 }, new float[] { 40, 47, 52 }, new float[] { 38, 45, 50 } }; scale = new float[] { 64, 65, 67, 71, 72, 76 }; pluckDensity = .25f; padGain = .55f; cutoff = 700; bells = true; break;
                case Music.Temple: bar = 7f; root = 52; chords = new[] { new float[] { 40, 47, 52, 55 }, new float[] { 41, 48, 53, 57 }, new float[] { 43, 50, 55, 59 }, new float[] { 41, 48, 53, 57 } }; scale = new float[] { 64, 65, 67, 69, 71, 72, 76 }; pluckDensity = .35f; choir = true; cutoff = 1000; break;
                default: bar = 4.5f; root = 48; chords = new[] { new float[] { 48, 55, 60, 64 }, new float[] { 53, 57, 60, 65 }, new float[] { 45, 52, 57, 60 }, new float[] { 55, 59, 62, 67 } }; scale = new float[] { 72, 74, 76, 79, 81, 84 }; pluckDensity = 1.4f; cutoff = 2600; bells = true; break;
            }
            int bars = 8;
            float seconds = bar * bars;
            var b = new float[(int)(r * (seconds + 4))];
            for (int i = 0; i < bars; i++)
            {
                var chord = chords[i % chords.Length];
                int start = (int)(i * bar * r);
                Synth.Pad(b, r, start, (int)(bar * r), chord, padGain, bar * .35f, bar * .55f, cutoff, rng);
                // sub drone on the chord root
                for (int s = 0; s < (int)(bar * r) && start + s < b.Length; s++)
                {
                    float t = s / (float)r;
                    b[start + s] += Synth.Sin(Synth.TAU * Synth.MidiToHz(chord[0] - 12) * t) * .12f * Synth.Smooth(t / 1.5f) * Synth.Smooth((bar - t) / 1.5f);
                }
                if (choir && i % 2 == 0) Synth.Choir(b, r, start, (int)(bar * 2 * r), chord[chord.Length - 1] + 12, .08f, rng);
                int plucks = (int)(bar * pluckDensity);
                for (int p = 0; p < plucks; p++)
                {
                    float when = (float)Math.Round(rng.Range(0, bar) * 2) / 2f;
                    float note = scale[rng.Int(scale.Length)];
                    if (bells) Synth.Bell(b, r, start + (int)(when * r), Synth.MidiToHz(note), .07f, 2f);
                    else Synth.Pluck(b, r, start + (int)(when * r), Synth.MidiToHz(note), .16f, 2.2f, rng, .45f);
                }
            }
            Synth.Reverb(b, r, .9f, .35f, .55f, 1);
            var loop = Synth.MakeLoop(b, r * 4);
            Synth.SoftClip(loop);
            Synth.Normalize(loop, .75f);
            return loop;
        }
    }
}
