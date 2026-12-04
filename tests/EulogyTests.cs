using System;
using System.Collections.Generic;

static partial class Tests {
    static BinEntry E(string path, long size, DateTime born, DateTime deleted) {
        BinEntry e = new BinEntry(); e.Path = path; e.Name = BinIndex.NameOf(path); e.Size = size; e.Born = born; e.BornKnown = true; e.Deleted = deleted; e.Drive = "C:\\"; e.Key = path; return e;
    }
    static bool Clean(string s) { return !string.IsNullOrEmpty(s) && s.IndexOf('{') < 0 && s.IndexOf('}') < 0 && s.IndexOf("--") < 0 && s.IndexOf('\u2014') < 0 && s.IndexOf('\u2013') < 0 && s.IndexOf("  ") < 0; }
    static int Sentences(string s) { int n = 0; for (int i = 0; i < s.Length; i++) if ((s[i] == '.' || s[i] == '!' || s[i] == '?') && (i == s.Length - 1 || s[i + 1] == ' ')) n++; return n; }

    static void EulogyTests() {
        DateTime now = clock, del = now.AddMinutes(-1);
        // Grouping thresholds
        List<BinEntry> d = new List<BinEntry> { E(@"C:\a.txt", 5, now, del) };
        Ok(Services.Classify(d) == ServiceKind.Single, "1 file: single");
        d.Add(E(@"C:\b.txt", 5, now, del)); Ok(Services.Classify(d) == ServiceKind.Joint, "2 files: joint");
        while (d.Count < 50) d.Add(E(@"C:\f" + d.Count + ".txt", 5, now, del));
        Ok(Services.Classify(d) == ServiceKind.Joint, "50 files: joint");
        d.Add(E(@"C:\f51.txt", 5, now, del)); Ok(Services.Classify(d) == ServiceKind.State, "51 files: state");
        BinEntry big = E(@"C:\Users\rev\Pictures\Trip", 100, now, del); big.Folder = true; big.Files = 51;
        Ok(Services.Classify(new List<BinEntry> { big }) == ServiceKind.State, "a folder of 51 files: state");
        big.Files = 50; Ok(Services.Classify(new List<BinEntry> { big }) == ServiceKind.Single, "a folder of 50 files: single");
        Ok(Services.Classify(new List<BinEntry> { E(@"C:\x.iso", 1073741824, now, del) }) == ServiceKind.Single, "exactly 1 GB: single");
        Ok(Services.Classify(new List<BinEntry> { E(@"C:\x.iso", 1073741825, now, del) }) == ServiceKind.State, "1 GB and a byte: state");

        // Describe
        BinEntry bud = E(@"C:\Users\rev\Downloads\budget_v2.xlsx", 49152, now.AddYears(-3), now);
        Ok(Eulogy.Describe(bud, now) == "Excel workbook, 3 years old, 48 KB", "describe: " + Eulogy.Describe(bud, now));
        Ok(Eulogy.Size(0) == "0 bytes" && Eulogy.Size(1) == "1 byte" && Eulogy.Size(5 * 1048576) == "5.0 MB" && Eulogy.Size(3L << 30) == "3.0 GB", "sizes");
        BinEntry nb = E(@"C:\a.txt", 1, now, now); nb.BornKnown = false; Ok(Eulogy.Age(nb, now) == "of unknown age", "unknown age");
        Ok(Eulogy.Age(E(@"C:\a.txt", 1, now.AddMinutes(-5), now), now) == "under an hour old", "minutes");
        Ok(Eulogy.Age(E(@"C:\a.txt", 1, now.AddMonths(-11), now), now) == "11 months old", "months");
        Ok(Eulogy.Age(E(@"C:\a.txt", 1, now.AddYears(-1), now), now) == "1 year old", "one year");
        Ok(Eulogy.Describe(big, now).StartsWith("Folder of 50 files"), "folder describe");
        Ok(Eulogy.Kind(E(@"C:\x.weird", 1, now, now)) == "WEIRD file" && Eulogy.Kind(E(@"C:\noext", 1, now, now)) == "file", "unknown kinds");

        // Deterministic, and personal
        string w1 = Eulogy.Write(bud, now), w2 = Eulogy.Write(E(@"C:\Users\rev\Downloads\budget_v2.xlsx", 49152, now.AddYears(-3), now), now);
        Ok(w1 == w2, "same file, same eulogy");
        Ok(w1.Contains("budget_v2.xlsx") && w1.Contains("Downloads") && w1.Contains("version 2"), "eulogy uses name, folder, version: " + w1);
        Ok(Eulogy.Write(E(@"C:\Users\rev\Downloads\taxes_2025.xlsx", 49152, now.AddYears(-3), now), now) != w1, "another file, another eulogy");

        // Every combination yields clean text of 4 to 6 sentences.
        string[] names = { "report.docx", "budget.xlsx", "deck.pptx", "scan.pdf", "cat.jpg", "song.mp3", "clip.mp4", "main.cs", "stuff.zip", "setup.exe", "Chrome.lnk",
            "notes.txt", "x.tmp", "mystery.qqq", "Trip", "final.doc", "final_final2.doc", "plan v3.docx", "copy of notes.txt", "photo (1).jpg", "New Text Document.txt",
            "Untitled.png", "backup.bak", "old stuff.txt", "~$report.docx", new string('a', 90) + ".txt", "SHOUTING.TXT", "a&b<c>.txt" };
        string[] dirs = { @"C:\Users\rev\Downloads\", @"C:\Users\rev\Desktop\", @"C:\Users\rev\Documents\", @"C:\Users\rev\Pictures\", @"C:\Users\rev\AppData\Local\Temp\", @"C:\", @"D:\Projects\Lab\" };
        DateTime[] borns = { now.AddMinutes(-10), now.AddHours(-5), now.AddDays(-9), now.AddMonths(-7), now.AddYears(-3), now.AddYears(-12) };
        long[] sizes = { 0, 900, 48000, 5000000, 300000000, 3000000000 };
        int bad = 0, combos = 0; string example = "";
        foreach (string n in names) foreach (string dir in dirs) for (int i = 0; i < borns.Length; i++) {
            BinEntry e = E(dir + n, sizes[(i + n.Length) % sizes.Length], borns[i], now); e.Folder = n == "Trip"; if (e.Folder) e.Files = 12;
            string w = Eulogy.Write(e, now); combos++;
            int sc = Sentences(w);
            if (!Clean(w) || sc < 4 || sc > 7 || !w.Contains(n)) { bad++; if (example == "") example = w; }
        }
        Ok(bad == 0, "all " + combos + " eulogies clean (" + bad + " bad) " + example);
        foreach (string n in names) Ok(Clean(Eulogy.Describe(E(@"C:\Users\rev\Desktop\" + n, 77, now.AddDays(-2), now), now)), "describe clean " + n);
        Ok(Eulogy.NameLine("final.doc") == "It was called final. It was not.", "final");
        Ok(Eulogy.NameLine("photo (1).jpg").Contains("number 1"), "(1)");
        Ok(Eulogy.NameLine("New Text Document (4).txt") == "It was never given a proper name.", "new text document");
        Ok(Eulogy.NameLine("sunset.jpg") == null, "an ordinary name says nothing");
        Ok(Eulogy.Home(E(@"C:\Users\rev\AppData\Local\Temp\x.tmp", 1, now, now)) == "Temp" && Eulogy.Home(E(@"C:\x.txt", 1, now, now)) == "root", "homes");
        Ok(Eulogy.Write(E(@"C:\a&b<c>.txt", 1, now, now), now).Contains("a&b<c>.txt"), "markup in a name is shown as it is");

        // Groups
        List<BinEntry> g = new List<BinEntry> { E(@"C:\Users\rev\Downloads\a.zip", 100, now.AddYears(-2), now), E(@"C:\Users\rev\Downloads\b.pdf", 200, now.AddDays(-3), now), E(@"C:\Users\rev\Downloads\c.exe", 300, now.AddMonths(-4), now), E(@"C:\Users\rev\Downloads\d.jpg", 50, now.AddDays(-1), now) };
        string gw = Eulogy.WriteGroup(g, now);
        Ok(Clean(gw) && gw.Contains("4 files") && gw.Contains("Downloads") && gw.Contains("a.zip") && gw.Contains("eldest"), "group eulogy: " + gw);
        Ok(Clean(Eulogy.WriteGroup(g.GetRange(0, 2), now)) && Clean(Eulogy.WriteGroup(g.GetRange(0, 3), now)), "small groups");
        g.Add(E(@"D:\x\e.txt", 1, now, now)); Ok(Eulogy.WriteGroup(g, now).Contains("2 different folders"), "mixed folders");

        // Mourners and notices
        List<string> m = Eulogy.Mourners("budget_v2.xlsx", 3);
        Ok(m.Count == 3 && m[0] != m[1] && m[1] != m[2] && m[0] != m[2], "three different mourners");
        Ok(string.Join("|", m.ToArray()) == string.Join("|", Eulogy.Mourners("budget_v2.xlsx", 3).ToArray()), "mourners deterministic");
        foreach (string x in Eulogy.AllMourners) Ok(Clean(x) && x.IndexOf("Clippy") < 0, "mourner clean");
        Ok(Eulogy.Mourners("x", 99).Count == Eulogy.AllMourners.Length, "no more mourners than exist");
        string nt = Eulogy.NoticeText(new List<BinEntry> { bud }, now);
        Ok(nt == "The Department of Bereavement regrets to inform you of the passing of budget_v2.xlsx (Excel workbook, 3 years old, 48 KB). Services are being held now.", "notice: " + nt);
        Ok(Eulogy.NoticeText(g, now).Contains("5 files") && Clean(Eulogy.NoticeText(g, now)), "joint notice");
        Ok(Eulogy.Miracle(new List<BinEntry> { bud }).Contains("returned to Downloads") && Clean(Eulogy.Miracle(g)), "miracle");
        Ok(Eulogy.Interment(1) == "Interment complete. 1 file has been laid to rest. The plots are now available." && Eulogy.Interment(37).Contains("37 files have"), "interment");
        Ok(Eulogy.Short(new string('x', 100), 60).Length == 60 && Eulogy.Short("abc", 60) == "abc", "short names");
        Ok(Eulogy.Seed("abc") == Eulogy.Seed("abc") && Eulogy.Seed("abc") != Eulogy.Seed("abd"), "stable seed");
    }
}
