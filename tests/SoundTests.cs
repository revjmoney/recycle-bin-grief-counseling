using System;

static partial class Tests {
    static double Seconds(byte[] w) { return BitConverter.ToInt32(w, 40) / 2.0 / Sounds.Rate; }
    static int Peak(byte[] w) { int p = 0; for (int i = 44; i + 1 < w.Length; i += 2) p = Math.Max(p, Math.Abs((int)BitConverter.ToInt16(w, i))); return p; }
    static bool Header(byte[] w) { return w.Length > 44 && BitConverter.ToInt32(w, 4) == w.Length - 8 && BitConverter.ToInt32(w, 40) == w.Length - 44 && BitConverter.ToInt32(w, 24) == Sounds.Rate; }

    static void SoundTests() {
        byte[] h = Sounds.Hymn(false), s = Sounds.Hymn(true), c = Sounds.Chime();
        Ok(Seconds(h) >= 18 && Seconds(h) <= 24, "hymn about 20 s: " + Seconds(h));
        Ok(Seconds(s) >= 36 && Seconds(s) <= 46, "state hymn about 40 s: " + Seconds(s));
        Ok(Seconds(c) >= 0.4 && Seconds(c) <= 0.9, "chime short");
        Ok(Header(h) && Header(s) && Header(c), "wav headers consistent");
        Ok(Peak(h) < 14000 && Peak(s) < 14000 && Peak(c) < 14000, "quiet: peaks " + Peak(h) + " " + Peak(s) + " " + Peak(c));
        Ok(Peak(h) > 3000, "but audible");
        Ok(Convert.ToBase64String(Sounds.Chime()) == Convert.ToBase64String(c), "same chime every time");
    }
}
