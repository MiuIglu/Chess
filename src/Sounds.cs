using System;
using System.IO;
using System.Media;

namespace Chess
{
    // Sound effects, synthesized in memory as WAV (no sound files needed)
    public static class Sounds
    {
        const int Rate = 22050;
        static SoundPlayer checkPlayer, capturePlayer;

        public static void Check()
        {
            if (!Theme.SoundCheck) return;
            if (checkPlayer == null) checkPlayer = Make(CheckSamples());
            Play(checkPlayer);
        }

        public static void Capture()
        {
            if (!Theme.SoundCapture) return;
            if (capturePlayer == null) capturePlayer = Make(CaptureSamples());
            Play(capturePlayer);
        }

        // for the "test" buttons in the settings, plays even when switched off
        public static void PreviewCheck() { if (checkPlayer == null) checkPlayer = Make(CheckSamples()); Play(checkPlayer); }
        public static void PreviewCapture() { if (capturePlayer == null) capturePlayer = Make(CaptureSamples()); Play(capturePlayer); }

        static void Play(SoundPlayer p)
        {
            try { p.Stream.Position = 0; p.Play(); }
            catch { }
        }

        // Check: a bright two-note chime
        static float[] CheckSamples()
        {
            int n = (int)(Rate * 0.42);
            float[] s = new float[n];
            AddTone(s, 0, 0.2f, 988, 0.5f);     // B5
            AddTone(s, 0.11f, 0.3f, 1319, 0.45f); // E6
            return s;
        }

        static void AddTone(float[] s, float start, float length, double freq, float vol)
        {
            int a = (int)(start * Rate), len = (int)(length * Rate);
            for (int i = 0; i < len && a + i < s.Length; i++)
            {
                double t = (double)i / Rate;
                double env = Math.Min(1, i / (Rate * 0.005)) * Math.Exp(-t * 9);
                double v = Math.Sin(2 * Math.PI * freq * t) + 0.3 * Math.Sin(2 * Math.PI * freq * 2 * t);
                s[a + i] += (float)(v * env * vol);
            }
        }

        // Capture: a short wooden "clack" (noise burst + low knock)
        static float[] CaptureSamples()
        {
            int n = (int)(Rate * 0.16);
            float[] s = new float[n];
            Random r = new Random(5);
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                float noise = (float)(r.NextDouble() * 2 - 1);
                lp += (noise - lp) * 0.35f; // soften the noise
                double click = lp * Math.Exp(-t * 60) * 0.9;
                double knock = Math.Sin(2 * Math.PI * 190 * t) * Math.Exp(-t * 28) * 0.7
                             + Math.Sin(2 * Math.PI * 420 * t) * Math.Exp(-t * 45) * 0.3;
                s[i] = (float)(click + knock);
            }
            return s;
        }

        static SoundPlayer Make(float[] samples)
        {
            MemoryStream ms = new MemoryStream();
            BinaryWriter w = new BinaryWriter(ms);
            int dataLen = samples.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + dataLen);
            w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(dataLen);
            foreach (float f in samples) w.Write((short)(Math.Max(-1, Math.Min(1, f * 0.8f)) * 32767));
            w.Flush();
            ms.Position = 0;
            SoundPlayer p = new SoundPlayer(ms);
            try { p.Load(); } catch { }
            return p;
        }
    }
}
