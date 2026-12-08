using System;
using System.Collections.Generic;
using System.IO;
using System.Media;

namespace TreinSnake
{
    /// <summary>
    /// Zelf gecomponeerd, vrolijk chiptune-deuntje met een "tsjoeke-tsjoek"-ritme.
    /// Wordt bij de eerste keer afspelen in het geheugen omgezet naar een WAV en daarna eindeloos herhaald.
    /// Er zijn dus geen losse geluidsbestanden nodig.
    /// </summary>
    class Music : IDisposable
    {
        const int Rate = 22050;
        const double Bpm = 150;
        const int StepsPerBar = 8;   // achtste noten

        // Melodie per maat: noot (bv. E5), "." = vorige noot aanhouden, "-" = rust.
        static readonly string[] Melody =
        {
            "E5 . G5 . C6 . G5 E5",
            "F5 . A5 . C6 . A5 F5",
            "G5 . B5 . D6 . B5 G5",
            "E5 G5 C6 . . . - -",
            "A5 . C6 . E6 . C6 A5",
            "F5 A5 C6 A5 F5 . E5 F5",
            "G5 . D5 . G5 . B5 .",
            "C6 . G5 . E5 . C5 .",
        };

        // Grondtoon van de bas per maat (C - F - G - C - Am - F - G - C).
        static readonly string[] BassRoots = { "C3", "F2", "G2", "C3", "A2", "F2", "G2", "C3" };

        SoundPlayer player;
        MemoryStream stream;
        bool playing;

        public bool IsPlaying { get { return playing; } }

        public void Play()
        {
            if (playing) return;
            if (player == null)
            {
                stream = new MemoryStream(BuildWav());
                player = new SoundPlayer(stream);
                player.Load();
            }
            player.PlayLooping();
            playing = true;
        }

        public void Stop()
        {
            if (!playing) return;
            player.Stop();
            playing = false;
        }

        public void Dispose()
        {
            if (player != null) { player.Stop(); player.Dispose(); player = null; }
            if (stream != null) { stream.Dispose(); stream = null; }
            playing = false;
        }

        // ================================================================
        //  Synthese
        // ================================================================

        static byte[] BuildWav()
        {
            int stepLen = (int)(Rate * 60.0 / Bpm / 2);   // samples per achtste noot
            int totalSteps = Melody.Length * StepsPerBar;
            float[] buf = new float[totalSteps * stepLen];
            Random noise = new Random(7);

            // Melodie (blokgolf)
            for (int bar = 0; bar < Melody.Length; bar++)
            {
                string[] tok = Melody[bar].Split(' ');
                for (int i = 0; i < tok.Length; i++)
                {
                    if (tok[i] == "." || tok[i] == "-") continue;
                    int len = 1;
                    while (i + len < tok.Length && tok[i + len] == ".") len++;
                    int start = (bar * StepsPerBar + i) * stepLen;
                    AddTone(buf, start, len * stepLen, Freq(tok[i]), 0.26f, Wave.Square);
                }
            }

            // Bas (driehoeksgolf), springt per achtste tussen grondtoon en octaaf.
            for (int bar = 0; bar < BassRoots.Length; bar++)
            {
                double root = Freq(BassRoots[bar]);
                for (int s = 0; s < StepsPerBar; s++)
                {
                    double f = (s % 2 == 0) ? root : root * 2;
                    int start = (bar * StepsPerBar + s) * stepLen;
                    AddTone(buf, start, (int)(stepLen * 0.85), f, 0.30f, Wave.Triangle);
                }
            }

            // Ritme van de trein: bom op 1 en 3, "tsjk" op 2 en 4, zachte hihat op elke achtste.
            for (int step = 0; step < totalSteps; step++)
            {
                int start = step * stepLen;
                int inBar = step % StepsPerBar;
                if (inBar == 0 || inBar == 4) AddKick(buf, start, 0.40f);
                if (inBar == 2 || inBar == 6) AddNoise(buf, start, 0.10, 0.16f, noise);
                AddNoise(buf, start, 0.03, (inBar % 2 == 1) ? 0.06f : 0.035f, noise);
            }

            return ToWav(buf);
        }

        enum Wave { Square, Triangle }

        static double Freq(string note)
        {
            string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            string name = note.Substring(0, note.Length - 1);
            int octave = note[note.Length - 1] - '0';
            int semitone = Array.IndexOf(names, name);
            int midi = 12 * (octave + 1) + semitone;
            return 440.0 * Math.Pow(2, (midi - 69) / 12.0);
        }

        static void AddTone(float[] buf, int start, int len, double freq, float amp, Wave wave)
        {
            int attack = (int)(Rate * 0.005);
            int release = Math.Min(len / 3, (int)(Rate * 0.04));
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double t = (double)i / Rate;
                double phase = t * freq - Math.Floor(t * freq);
                double v = wave == Wave.Square
                    ? (phase < 0.5 ? 1.0 : -1.0)
                    : 4.0 * Math.Abs(phase - 0.5) - 1.0;

                double env = 0.65 + 0.35 * Math.Exp(-t * 10);            // korte "pluk" en dan aanhouden
                if (i < attack) env *= (double)i / attack;
                if (i > len - release) env *= (double)(len - i) / release;
                buf[start + i] += (float)(v * env * amp);
            }
        }

        static void AddKick(float[] buf, int start, float amp)
        {
            int len = (int)(Rate * 0.12);
            double phase = 0;
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double t = (double)i / Rate;
                double f = 50 + 90 * Math.Exp(-t * 35);   // toonhoogte zakt snel
                phase += f / Rate;
                buf[start + i] += (float)(Math.Sin(2 * Math.PI * phase) * Math.Exp(-t * 25) * amp);
            }
        }

        static void AddNoise(float[] buf, int start, double seconds, float amp, Random rnd)
        {
            int len = (int)(Rate * seconds);
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double t = (double)i / Rate;
                double v = rnd.NextDouble() * 2 - 1;
                buf[start + i] += (float)(v * Math.Exp(-t * 4.0 / seconds) * amp);
            }
        }

        static byte[] ToWav(float[] buf)
        {
            float peak = 0.001f;
            foreach (float s in buf) peak = Math.Max(peak, Math.Abs(s));
            float gain = 0.45f / peak;   // rustig volume

            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                int dataLen = buf.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataLen);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);          // PCM
                w.Write((short)1);          // mono
                w.Write(Rate);
                w.Write(Rate * 2);          // bytes per seconde
                w.Write((short)2);          // block align
                w.Write((short)16);         // bits per sample
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataLen);
                foreach (float s in buf)
                    w.Write((short)Math.Max(short.MinValue, Math.Min(short.MaxValue, s * gain * short.MaxValue)));
                w.Flush();
                return ms.ToArray();
            }
        }
    }
}
