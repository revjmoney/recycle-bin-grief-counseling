using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

// One item in the Recycle Bin, as Windows described it in its index file.
public class BinEntry {
    public string Drive, Key, Path, Name;
    public long Size;
    public DateTime Deleted, Born;
    public bool Folder, BornKnown;
    public int Files = 1;
}

// The Recycle Bin's index files ($I...): who died, where they lived, how big they were, when.
public static class BinIndex {
    public static BinEntry Parse(byte[] d) {
        try {
            if (d == null || d.Length < 24) return null;
            long ver = BitConverter.ToInt64(d, 0), size = BitConverter.ToInt64(d, 8), ft = BitConverter.ToInt64(d, 16);
            string path;
            if (ver == 1) {
                if (d.Length < 24 + 520) return null;
                path = Encoding.Unicode.GetString(d, 24, 520);
            } else if (ver == 2) {
                if (d.Length < 28) return null;
                int chars = BitConverter.ToInt32(d, 24);
                if (chars <= 0 || chars > 32768 || d.Length < 28 + chars * 2) return null;
                path = Encoding.Unicode.GetString(d, 28, chars * 2);
            } else return null;
            int z = path.IndexOf('\0'); if (z >= 0) path = path.Substring(0, z);
            if (path.Length == 0 || size < 0) return null;
            BinEntry e = new BinEntry(); e.Path = path; e.Size = size;
            e.Name = NameOf(path);
            try { e.Deleted = DateTime.FromFileTime(ft); } catch (ArgumentException) { return null; }
            return e;
        } catch (Exception) { return null; }
    }
    public static string NameOf(string path) {
        string p = path.TrimEnd('\\', '/'); int i = Math.Max(p.LastIndexOf('\\'), p.LastIndexOf('/'));
        string n = i >= 0 ? p.Substring(i + 1) : p;
        return n.Length == 0 ? path : n;
    }
    // Test helper and documentation of the format: version 2, as Windows 10 and 11 write it.
    public static byte[] Build(int ver, string path, long size, DateTime deleted) {
        MemoryStream s = new MemoryStream(); BinaryWriter w = new BinaryWriter(s);
        w.Write((long)ver); w.Write(size); w.Write(deleted.ToFileTime());
        if (ver == 2) { w.Write(path.Length + 1); w.Write(Encoding.Unicode.GetBytes(path + "\0")); }
        else { byte[] b = new byte[520]; byte[] p = Encoding.Unicode.GetBytes(path); Array.Copy(p, b, Math.Min(p.Length, 518)); w.Write(b); }
        w.Flush(); return s.ToArray();
    }
}

// Where the Bin is read from. The real one only reads; tests use a pretend Bin.
public interface IBinSource {
    List<string> Drives();
    // One look at a Bin folder: the names after "$I" (index files) and after "$R" (items still in the Bin). False if it cannot be read.
    bool List(string drive, out List<string> keys, out HashSet<string> items);
    byte[] Index(string drive, string key);          // null on any failure
    // The deleted item itself ($R...): whether it is there, when it was created (MinValue if that cannot be read),
    // whether it is a folder, and how many files (stops counting at 51).
    bool Item(string drive, string key, out DateTime born, out bool folder, out int files);
    // Is this exact file back where it lived (same creation time, and same size for a file)?
    bool Returned(BinEntry e);
}

public class ScanResult {
    public List<BinEntry> Deaths = new List<BinEntry>(), Restored = new List<BinEntry>(), Interred = new List<BinEntry>();
    public bool Empty { get { return Deaths.Count == 0 && Restored.Count == 0 && Interred.Count == 0; } }
}

// Compares the Bin now with the Bin last time. Only items deleted after the program started are deaths,
// so a drive that appears later, or an old index that was unreadable before, never floods in.
// Anything that leaves the Bin (old or new) is either restored or laid to rest.
// Windows restores an item by moving it out and leaving its index behind, so "in the Bin" means both are there.
public class BinWatch {
    readonly IBinSource src; readonly DateTime since; readonly int budgetMs;
    readonly Dictionary<string, BinEntry> known = new Dictionary<string, BinEntry>();
    readonly Dictionary<string, int> itemTries = new Dictionary<string, int>();
    readonly HashSet<string> orphans = new HashSet<string>();   // index files with no item: ignored until the item appears or Windows tidies them
    public BinWatch(IBinSource s, DateTime started) : this(s, started, 1500) { }
    public BinWatch(IBinSource s, DateTime started, int budget) { src = s; since = started.AddSeconds(-5); budgetMs = budget; }
    public int Known { get { return known.Count; } }
    public int Orphans { get { return orphans.Count; } }

    public ScanResult Scan() {
        ScanResult r = new ScanResult(); Stopwatch clock = Stopwatch.StartNew();
        HashSet<string> present = new HashSet<string>(), listed = new HashSet<string>(), readable = new HashSet<string>();
        List<string> drives;
        try { drives = src.Drives() ?? new List<string>(); } catch (Exception) { drives = new List<string>(); }
        foreach (string drive in drives) {
            List<string> keys; HashSet<string> items;
            bool ok; try { ok = src.List(drive, out keys, out items); } catch (Exception) { ok = false; keys = null; items = null; }
            if (!ok || keys == null || items == null) continue;
            readable.Add(drive);
            foreach (string key in keys) {
                string id = drive + "|" + key; listed.Add(id);
                bool there = items.Contains(key);
                if (orphans.Contains(id)) { if (!there) continue; orphans.Remove(id); }   // an item turned up after all: look again
                if (known.ContainsKey(id)) { if (there) present.Add(id); continue; }
                if (!there) {
                    // The item may not be there yet: give it one more scan. After that it is a leftover index, not a death.
                    int n; itemTries.TryGetValue(id, out n); itemTries[id] = n + 1;
                    if (n >= 1) { itemTries.Remove(id); orphans.Add(id); }
                    continue;
                }
                BinEntry e = BinIndex.Parse(Safe(delegate { return src.Index(drive, key); }));
                if (e == null) continue;   // still being written: next scan
                e.Drive = drive; e.Key = key; itemTries.Remove(id);
                // Old items only need to be known. New ones get looked at, within the scan's time budget (the rest wait for the next scan).
                if (e.Deleted >= since) {
                    if (clock.ElapsedMilliseconds > budgetMs) continue;
                    DateTime born; bool folder; int files;
                    bool got; try { got = src.Item(drive, key, out born, out folder, out files); } catch (Exception) { got = false; born = DateTime.MinValue; folder = false; files = 1; }
                    if (got) { e.Born = born; e.BornKnown = born != DateTime.MinValue; e.Folder = folder; e.Files = Math.Max(1, files); }
                    r.Deaths.Add(e);
                }
                known[id] = e; present.Add(id);
            }
        }
        orphans.RemoveWhere(delegate(string id) { return readable.Contains(id.Substring(0, id.IndexOf('|'))) && !listed.Contains(id); });
        foreach (string id in new List<string>(itemTries.Keys)) if (!listed.Contains(id)) itemTries.Remove(id);
        List<string> gone = new List<string>();
        foreach (KeyValuePair<string, BinEntry> k in known) if (readable.Contains(k.Value.Drive) && !present.Contains(k.Key)) gone.Add(k.Key);
        foreach (string id in gone) {
            BinEntry e = known[id]; known.Remove(id);
            if (listed.Contains(id)) orphans.Add(id);   // its index is still there: do not mistake it for a new death later
            bool back = false; try { back = src.Returned(e); } catch (Exception) { }
            (back ? r.Restored : r.Interred).Add(e);
        }
        return r;
    }
    static byte[] Safe(Func<byte[]> f) { try { return f(); } catch (Exception) { return null; } }
}
