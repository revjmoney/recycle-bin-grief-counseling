using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A pretend Recycle Bin: per drive, key -> (index bytes, item facts).
class FakeBin : IBinSource {
    public class It { public byte[] Index; public DateTime Born; public bool Folder, ItemThere = true, BornHidden; public int Files = 1; }
    public Dictionary<string, Dictionary<string, It>> D = new Dictionary<string, Dictionary<string, It>>();
    public HashSet<string> Back = new HashSet<string>(), Unreadable = new HashSet<string>();
    public int ItemCalls;
    public FakeBin() { D["C:\\"] = new Dictionary<string, It>(); D["D:\\"] = new Dictionary<string, It>(); }
    public List<string> Drives() { return new List<string>(D.Keys); }
    public int Lists;
    public bool List(string drive, out List<string> keys, out HashSet<string> items) {
        Lists++; keys = null; items = null; Dictionary<string, It> m;
        if (Unreadable.Contains(drive) || !D.TryGetValue(drive, out m)) return false;
        keys = new List<string>(m.Keys); items = new HashSet<string>(); foreach (KeyValuePair<string, It> k in m) if (k.Value.ItemThere) items.Add(k.Key);
        return true;
    }
    public byte[] Index(string drive, string key) { return D[drive][key].Index; }
    public bool Item(string drive, string key, out DateTime born, out bool folder, out int files) {
        ItemCalls++; It i = D[drive][key]; born = i.BornHidden ? DateTime.MinValue : i.Born; folder = i.Folder; files = i.Files; return i.ItemThere;
    }
    public bool Returned(BinEntry e) { return Back.Contains(e.Path); }
    static int next;
    public string Add(string drive, string path, long size, DateTime deleted, DateTime born) {
        string key = "X" + (++next).ToString("00000") + System.IO.Path.GetExtension(path);
        It i = new It(); i.Index = BinIndex.Build(2, path, size, deleted); i.Born = born;
        if (!D.ContainsKey(drive)) D[drive] = new Dictionary<string, It>();
        D[drive][key] = i; return key;
    }
    public void Remove(string drive, string key) { D[drive].Remove(key); }
}

static partial class Tests {
    static int passes, fails;
    static DateTime clock = new DateTime(2026, 12, 4, 9, 0, 0);
    static string root;
    static void Ok(bool b, string what) { if (b) passes++; else { fails++; Console.WriteLine("FAIL " + what); } }

    [STAThread]
    static int Main() {
        root = Path.Combine(Path.GetTempPath(), "grief_tests_" + System.Diagnostics.Process.GetCurrentProcess().Id);
        Directory.CreateDirectory(root);
        try {
            BinTests();
            EulogyTests();
            SoundTests();
            BookTests();
            LayoutTests();
            AppTests();
            QuietTests();
        } catch (Exception e) { fails++; Console.WriteLine("CRASH " + e); }
        try { Directory.Delete(root, true); } catch (Exception) { }
        Console.WriteLine(passes + " passed, " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }

    static void BinTests() {
        DateTime del = new DateTime(2026, 12, 4, 8, 59, 0);
        // Version 2 (Windows 10 and 11)
        BinEntry e = BinIndex.Parse(BinIndex.Build(2, @"C:\Users\rev\Downloads\budget_v2.xlsx", 49152, del));
        Ok(e != null && e.Name == "budget_v2.xlsx" && e.Size == 49152 && e.Deleted == del && e.Path == @"C:\Users\rev\Downloads\budget_v2.xlsx", "parse v2");
        // Version 1 (Vista to 8.1)
        e = BinIndex.Parse(BinIndex.Build(1, @"D:\old\report.doc", 1000, del));
        Ok(e != null && e.Name == "report.doc" && e.Size == 1000, "parse v1");
        Ok(BinIndex.Parse(null) == null && BinIndex.Parse(new byte[10]) == null, "short index rejected");
        byte[] g = BinIndex.Build(2, @"C:\a.txt", 1, del); g[0] = 7; Ok(BinIndex.Parse(g) == null, "unknown version rejected");
        g = BinIndex.Build(2, @"C:\a.txt", 1, del); Array.Resize(ref g, g.Length - 4); Ok(BinIndex.Parse(g) == null, "truncated v2 rejected");
        g = BinIndex.Build(2, @"C:\a.txt", 1, del); g[24] = 0xFF; g[25] = 0xFF; g[26] = 0xFF; g[27] = 0x7F; Ok(BinIndex.Parse(g) == null, "absurd length rejected");
        Random r = new Random(1); for (int i = 0; i < 300; i++) { byte[] junk = new byte[r.Next(0, 700)]; r.NextBytes(junk); BinIndex.Parse(junk); } Ok(true, "garbage never throws");
        Ok(BinIndex.NameOf(@"C:\Users\rev\Pictures\Trip\") == "Trip", "folder name");

        // Scans
        DateTime start = clock; FakeBin b = new FakeBin();
        b.Add("C:\\", @"C:\old.txt", 5, start.AddDays(-3), start.AddDays(-30));
        BinWatch w = new BinWatch(b, start);
        ScanResult s = w.Scan();
        Ok(s.Empty && w.Known == 1, "baseline: old items are known, nobody mourned");
        string k = b.Add("C:\\", @"C:\Users\rev\Downloads\budget_v2.xlsx", 49152, start.AddMinutes(1), start.AddYears(-3));
        s = w.Scan();
        Ok(s.Deaths.Count == 1 && s.Deaths[0].Name == "budget_v2.xlsx" && s.Deaths[0].Born == start.AddYears(-3) && s.Deaths[0].BornKnown && s.Deaths[0].Drive == "C:\\", "death found");
        Ok(w.Scan().Empty, "a death is reported once");
        // Windows restores by moving the item out and leaving the index behind (seen on the real PC).
        b.Back.Add(@"C:\Users\rev\Downloads\budget_v2.xlsx"); b.D["C:\\"][k].ItemThere = false;
        s = w.Scan(); Ok(s.Restored.Count == 1 && s.Interred.Count == 0, "restore is a miracle");
        Ok(w.Scan().Empty && w.Scan().Empty, "the leftover index is not a new death");
        b.Remove("C:\\", k); Ok(w.Scan().Empty, "Windows tidying the leftover index is nothing");
        b.Back.Clear();
        string k2 = b.Add("D:\\", @"D:\x\gone.bin", 10, start.AddMinutes(2), start);
        Ok(w.Scan().Deaths.Count == 1, "death on D:");
        b.Remove("D:\\", k2); b.D["C:\\"].Clear();
        s = w.Scan(); Ok(s.Interred.Count == 2 && s.Restored.Count == 0 && s.Deaths.Count == 0, "emptying: old and new both laid to rest");

        // An index still being written is retried, and reported exactly once.
        string k3 = b.Add("C:\\", @"C:\half.txt", 3, start.AddMinutes(3), start);
        byte[] full = b.D["C:\\"][k3].Index; b.D["C:\\"][k3].Index = new byte[10];
        Ok(w.Scan().Empty, "partial index skipped");
        b.D["C:\\"][k3].Index = full;
        s = w.Scan(); Ok(s.Deaths.Count == 1 && s.Deaths[0].Name == "half.txt", "partial index reported next time");
        Ok(w.Scan().Empty, "and only once");

        // The item itself not there yet: one more scan, then reported with its age unknown.
        string k4 = b.Add("C:\\", @"C:\late.txt", 3, start.AddMinutes(4), start); b.D["C:\\"][k4].ItemThere = false;
        Ok(w.Scan().Empty, "missing item waits a scan");
        Ok(w.Scan().Empty && w.Scan().Empty, "an index with no item is a leftover, never a death");
        string k4b = b.Add("C:\\", @"C:\late2.txt", 3, start.AddMinutes(4), start); b.D["C:\\"][k4b].ItemThere = false;
        Ok(w.Scan().Empty, "item late");
        b.D["C:\\"][k4b].ItemThere = true; s = w.Scan(); Ok(s.Deaths.Count == 1 && s.Deaths[0].BornKnown, "item arrives on the next scan: a death");

        // A drive whose Bin cannot be read is skipped, and its known items are not declared buried.
        string k5 = b.Add("D:\\", @"D:\keep.txt", 3, start.AddMinutes(5), start); w.Scan();
        b.Unreadable.Add("D:\\");
        Ok(w.Scan().Empty, "unreadable drive skipped, nothing buried");
        b.Unreadable.Clear(); Ok(w.Scan().Empty, "readable again, nothing new");
        // A drive that appears later with old items does not flood in.
        b.Add("E:\\", @"E:\ancient1.txt", 3, start.AddDays(-100), start.AddDays(-200));
        b.Add("E:\\", @"E:\ancient2.txt", 3, start.AddDays(-100), start.AddDays(-200));
        Ok(w.Scan().Deaths.Count == 0, "new drive's old items are not deaths");
        // Folder facts pass through.
        string k6 = b.Add("C:\\", @"C:\Users\rev\Pictures\Trip", 5000, start.AddMinutes(6), start.AddDays(-9));
        b.D["C:\\"][k6].Folder = true; b.D["C:\\"][k6].Files = 51;
        s = w.Scan(); Ok(s.Deaths.Count == 1 && s.Deaths[0].Folder && s.Deaths[0].Files == 51 && s.Deaths[0].Name == "Trip", "folder death");
        GC.KeepAlive(k5);

        // An item whose dates cannot be read is still a death, of unknown age.
        string k7 = b.Add("C:\\", @"C:\locked.txt", 3, start.AddMinutes(7), start); b.D["C:\\"][k7].BornHidden = true;
        s = w.Scan(); Ok(s.Deaths.Count == 1 && !s.Deaths[0].BornKnown, "unreadable dates: a death of unknown age");
        // A leftover index whose item turns up later (Windows reusing the name) is looked at again.
        string k8 = b.Add("C:\\", @"C:\ghost.txt", 3, start.AddMinutes(8), start); b.D["C:\\"][k8].ItemThere = false;
        w.Scan(); w.Scan(); Ok(w.Orphans >= 1, "leftover index set aside");
        b.D["C:\\"][k8].Index = BinIndex.Build(2, @"C:\reborn.txt", 9, start.AddMinutes(9)); b.D["C:\\"][k8].ItemThere = true;
        s = w.Scan(); Ok(s.Deaths.Count == 1 && s.Deaths[0].Name == "reborn.txt", "a reused name is a new death");
        // Old items are only listed, never looked at closely; one listing per drive per scan.
        FakeBin ob = new FakeBin(); for (int i = 0; i < 500; i++) ob.Add("C:\\", @"C:\old\f" + i + ".txt", 1, start.AddDays(-1), start.AddDays(-2));
        BinWatch ow = new BinWatch(ob, start); ow.Scan(); ow.Scan();
        Ok(ob.ItemCalls == 0 && ob.Lists == 2 * ob.D.Count && ow.Known == 500, "old items cost one listing, no item reads (" + ob.ItemCalls + " reads, " + ob.Lists + " lists)");
        // Out of time: new deaths wait for the next scan, never lost.
        FakeBin tb = new FakeBin(); BinWatch tw = new BinWatch(tb, start, -1); tw.Scan();
        tb.Add("C:\\", @"C:\later.txt", 1, start.AddMinutes(1), start);
        Ok(tw.Scan().Empty && tw.Known == 0, "over the time budget: nothing claimed yet");
    }
}
