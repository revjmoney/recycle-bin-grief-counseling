using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

// The real Recycle Bin: X:\$Recycle.Bin\<your user id>\ on every fixed drive.
// Read only. Index files are opened with full sharing and closed at once; the deleted items are never opened.
public class RealBin : IBinSource {
    readonly string sid;
    public RealBin() { try { sid = WindowsIdentity.GetCurrent().User.Value; } catch (Exception) { sid = null; } }
    public string Folder(string drive) { return sid == null ? null : Path.Combine(drive, "$Recycle.Bin", sid); }

    public List<string> Drives() {
        List<string> l = new List<string>();
        try { foreach (DriveInfo d in DriveInfo.GetDrives()) { try { if (d.DriveType == DriveType.Fixed && d.IsReady) l.Add(d.Name); } catch (Exception) { } } } catch (Exception) { }
        return l;
    }
    public bool List(string drive, out List<string> keys, out HashSet<string> items) {
        keys = new List<string>(); items = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try {
            string f = Folder(drive); if (f == null || !Directory.Exists(f)) return false;
            foreach (string p in Directory.EnumerateFileSystemEntries(f, "$*")) {
                string n = Path.GetFileName(p); if (n.Length <= 2) continue;
                if (n.StartsWith("$I", StringComparison.Ordinal)) keys.Add(n.Substring(2));
                else if (n.StartsWith("$R", StringComparison.Ordinal)) items.Add(n.Substring(2));
            }
            return true;
        } catch (Exception) { return false; }
    }
    public byte[] Index(string drive, string key) {
        try {
            using (FileStream s = new FileStream(Path.Combine(Folder(drive), "$I" + key), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                if (s.Length > 70000) return null;
                byte[] b = new byte[s.Length]; int got = 0;
                while (got < b.Length) { int n = s.Read(b, got, b.Length - got); if (n <= 0) break; got += n; }
                if (got < b.Length) Array.Resize(ref b, got);
                return b;
            }
        } catch (Exception) { return null; }
    }
    public bool Item(string drive, string key, out DateTime born, out bool folder, out int files) {
        born = DateTime.MinValue; folder = false; files = 1;
        string p;
        try { p = Path.Combine(Folder(drive), "$R" + key); } catch (Exception) { return false; }
        try { if (Directory.Exists(p)) folder = true; else if (!File.Exists(p)) return false; } catch (Exception) { return false; }
        // It is there. If its dates or contents cannot be read, it is still a death, of unknown age.
        try { born = folder ? Directory.GetCreationTime(p) : File.GetCreationTime(p); } catch (Exception) { born = DateTime.MinValue; }
        if (folder) { try { files = Count(p, 51, 200); } catch (Exception) { files = 1; } }
        return true;
    }
    // Counts files under a folder, stopping at the cap or the time limit. Does not follow junctions or links.
    public static int Count(string dir, int cap, int ms) {
        int n = 0; Stopwatch sw = Stopwatch.StartNew(); Stack<string> todo = new Stack<string>(); todo.Push(dir);
        while (todo.Count > 0 && n < cap && sw.ElapsedMilliseconds < ms) {
            string d = todo.Pop();
            try {
                foreach (string f in Directory.EnumerateFileSystemEntries(d)) {
                    if (n >= cap || sw.ElapsedMilliseconds >= ms) break;
                    FileAttributes a;
                    try { a = File.GetAttributes(f); } catch (Exception) { continue; }
                    if ((a & FileAttributes.Directory) != 0) { if ((a & FileAttributes.ReparsePoint) == 0) todo.Push(f); }
                    else n++;
                }
            } catch (Exception) { }
        }
        return n;
    }
    public bool Returned(BinEntry e) {
        try {
            // Old items were never looked at closely: a folder of the same name, or a file of the same size, will do.
            if (!e.BornKnown && Directory.Exists(e.Path)) return true;
            if (e.Folder) return Directory.Exists(e.Path) && (!e.BornKnown || Near(Directory.GetCreationTime(e.Path), e.Born));
            if (!File.Exists(e.Path)) return false;
            if (new FileInfo(e.Path).Length != e.Size) return false;
            return !e.BornKnown || Near(File.GetCreationTime(e.Path), e.Born);
        } catch (Exception) { return false; }
    }
    static bool Near(DateTime a, DateTime b) { return Math.Abs((a - b).TotalSeconds) < 2; }
}

// One watcher per Bin folder. They only say "something changed"; the scan decides what.
// Held with full sharing, so Windows can still restore and empty. Disposed on quit.
public class BinWatchers : IDisposable {
    readonly RealBin bin; readonly Action changed;
    readonly Dictionary<string, FileSystemWatcher> w = new Dictionary<string, FileSystemWatcher>();
    readonly HashSet<string> broken = new HashSet<string>();
    public BinWatchers(RealBin b, Action onChange) { bin = b; changed = onChange; }
    public int Count { get { return w.Count; } }
    // Called at start and once a minute: drives come and go.
    public void Refresh() {
        lock (broken) {
            foreach (string d in broken) { FileSystemWatcher x; if (w.TryGetValue(d, out x)) { try { x.Dispose(); } catch (Exception) { } w.Remove(d); } }
            broken.Clear();
        }
        List<string> drives = bin.Drives(); HashSet<string> want = new HashSet<string>();
        foreach (string d in drives) {
            string f = bin.Folder(d); if (f == null) continue;
            try { if (!Directory.Exists(f)) continue; } catch (Exception) { continue; }
            want.Add(d);
            if (w.ContainsKey(d)) continue;
            try {
                FileSystemWatcher x = new FileSystemWatcher(f, "$*");
                x.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite;   // a deleted folder is a directory x.IncludeSubdirectories = false;
                FileSystemEventHandler h = delegate { Fire(); };
                x.Created += h; x.Deleted += h; x.Changed += h; x.Renamed += delegate { Fire(); };
                string drive = d;
                x.Error += delegate { lock (broken) broken.Add(drive); Fire(); };
                x.EnableRaisingEvents = true; w[d] = x;
            } catch (Exception) { }
        }
        List<string> drop = new List<string>();
        foreach (string d in w.Keys) if (!want.Contains(d)) drop.Add(d);
        foreach (string d in drop) { try { w[d].Dispose(); } catch (Exception) { } w.Remove(d); }
    }
    void Fire() { try { changed(); } catch (Exception) { } }
    public void Dispose() { foreach (FileSystemWatcher x in w.Values) { try { x.EnableRaisingEvents = false; x.Dispose(); } catch (Exception) { } } w.Clear(); }
}
