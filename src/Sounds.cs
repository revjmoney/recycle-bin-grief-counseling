using System;
using System.IO;

// Every sound is made here from arithmetic: no recordings, no downloads. Short and quiet.
public static class Sounds {
    public const int Rate = 22050;
    static byte[] Wav(double[] mix, double gain) {
        MemoryStream s = new MemoryStream(); BinaryWriter w = new BinaryWriter(s); int n = mix.Length;
        w.Write("RIFF".ToCharArray()); w.Write(36 + n * 2); w.Write("WAVEfmt ".ToCharArray());
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(n * 2);
        for (int i = 0; i < n; i++) w.Write((short)(Math.Tanh(mix[i]) * gain));
        w.Flush(); return s.ToArray();
    }

    // An original hymn for the Department (not any existing tune): four voices, D minor, ending in D major. One chord per row:
    // bass, tenor, alto, soprano as MIDI note numbers, then length in beats. 60 beats a minute.
    static readonly int[][] verse = {
        new[] { 50, 57, 65, 69, 1 }, new[] { 43, 58, 62, 70, 1 }, new[] { 48, 55, 64, 72, 1 }, new[] { 41, 57, 65, 69, 2 },
        new[] { 46, 58, 65, 74, 1 }, new[] { 43, 58, 67, 70, 1 }, new[] { 45, 57, 64, 69, 2 },
        new[] { 50, 57, 65, 74, 1 }, new[] { 46, 62, 65, 70, 1 }, new[] { 43, 58, 62, 67, 1 }, new[] { 45, 55, 61, 64, 1 },
        new[] { 50, 57, 62, 65, 1 }, new[] { 46, 55, 62, 67, 1 }, new[] { 45, 57, 61, 64, 2 }, new[] { 38, 54, 62, 66, 4 }
    };
    public static int VerseBeats { get { int n = 0; foreach (int[] c in verse) n += c[4]; return n; } }

    static byte[] hymn, stateHymn;
    // About 22 s; the state funeral gets a second verse with the tune an octave up and the pedals an octave down (about 43 s).
    public static byte[] Hymn(bool state) {
        if (state) { if (stateHymn == null) stateHymn = MakeHymn(true); return stateHymn; }
        if (hymn == null) hymn = MakeHymn(false); return hymn;
    }
    static byte[] MakeHymn(bool state) {
        double beat = 1.0, tail = 1.2; int verses = state ? 2 : 1;
        double len = VerseBeats * beat * verses + tail; int n = (int)(len * Rate);
        double[] dry = new double[n]; double t0 = 0;
        for (int v = 0; v < verses; v++)
            foreach (int[] c in verse) {
                double d = c[4] * beat;
                for (int voice = 0; voice < 4; voice++) {
                    int note = c[voice];
                    if (v == 1 && voice == 3) note += 12;
                    if (v == 1 && voice == 0) note -= 12;
                    Pipe(dry, t0, d, note, voice == 0 ? 0.32 : 0.22);
                }
                t0 += d;
            }
        // A small stone church: a few late copies of everything.
        double[] mix = new double[n]; double[] tap = { 0, 0.11, 0.23, 0.37, 0.53 }, amt = { 1, 0.35, 0.22, 0.12, 0.06 };
        for (int k = 0; k < tap.Length; k++) { int off = (int)(tap[k] * Rate); for (int i = off; i < n; i++) mix[i] += dry[i - off] * amt[k]; }
        // Gentle tremulant.
        for (int i = 0; i < n; i++) mix[i] *= 1 + 0.06 * Math.Sin(2 * Math.PI * 5.5 * i / Rate);
        return Wav(mix, 9000);
    }
    // One organ pipe sounding: a few harmonics like stops pulled together, slow to speak, quick to stop.
    static void Pipe(double[] buf, double start, double dur, int midi, double level) {
        double f = 440 * Math.Pow(2, (midi - 69) / 12.0);
        double[] h = { 1, 2, 3, 4 }, w = { 1, 0.5, 0.25, 0.15 };
        int a = (int)(start * Rate), b = Math.Min(buf.Length, (int)((start + dur) * Rate)); double hold = dur - 0.05;
        for (int i = a; i < b; i++) {
            double t = (i - a) / (double)Rate;
            double env = Math.Min(1, t / 0.07) * (t > hold ? Math.Max(0, 1 - (t - hold) / 0.05) : 1);
            double s = 0;
            for (int k = 0; k < h.Length; k++) { double fk = f * h[k]; if (fk < Rate / 2.2) s += w[k] * Math.Sin(2 * Math.PI * fk * t); }
            buf[i] += s * env * level * 0.55;
        }
    }

    // The notice: one soft bell.
    public static byte[] Chime() {
        int n = (int)(0.6 * Rate); double[] m = new double[n];
        double[] r = { 1, 2.76, 5.4 }, w = { 1, 0.4, 0.15 };
        for (int i = 0; i < n; i++) {
            double t = i / (double)Rate, s = 0;
            for (int k = 0; k < r.Length; k++) s += w[k] * Math.Sin(2 * Math.PI * 784 * r[k] * t) * Math.Exp(-t * (5 + k * 4));
            m[i] = s * Math.Min(1, t / 0.004) * 0.8;
        }
        return Wav(m, 6000);
    }
}
