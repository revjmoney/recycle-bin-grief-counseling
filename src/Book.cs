using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public class Settings {
    public bool Mute, Quiet, Notices = true; public int Services;
    string path;
    public static Settings Load(string dir) {
        Settings s = new Settings(); s.path = Path.Combine(dir, "settings.txt");
        try {
            if (File.Exists(s.path)) foreach (string line in File.ReadAllLines(s.path)) {
                int i = line.IndexOf('='); if (i < 0) continue; string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim(); int n;
                if (k == "mute") s.Mute = v == "1";
                else if (k == "quiet") s.Quiet = v == "1";
                else if (k == "notices") s.Notices = v != "0";
                else if (k == "services" && int.TryParse(v, out n) && n >= 0) s.Services = n;
            }
        } catch (Exception) { }
        return s;
    }
    public void Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "mute=" + (Mute ? 1 : 0) + "\r\nquiet=" + (Quiet ? 1 : 0) + "\r\nnotices=" + (Notices ? 1 : 0) + "\r\nservices=" + Services + "\r\n");
        } catch (Exception) { }
    }
}

// One service, as remembered. File names only, never where they lived.
public class Record {
    public DateTime When; public string Kind = "Funeral", Closing = "", Flowers;
    public List<string> Names = new List<string>(), Guests = new List<string>();
}

// The Book of Remembrance: a plain text file in %LOCALAPPDATA%\GriefCounseling. The last 500 services.
public class Book {
    public const int Cap = 500, GuestMax = 200;
    public readonly List<Record> Records = new List<Record>();
    string path;
    public string FilePath { get { return path; } }
    public static Book Load(string dir) {
        Book b = new Book(); b.path = Path.Combine(dir, "book.txt");
        try {
            if (!File.Exists(b.path)) return b;
            Record r = null;
            foreach (string line in File.ReadAllLines(b.path, Encoding.UTF8)) {
                if (line.StartsWith("=== ")) {
                    r = new Record(); string[] p = line.Substring(4).Split(new[] { " | " }, 2, StringSplitOptions.None);
                    DateTime w; if (!DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out w)) { r = null; continue; }
                    r.When = w; if (p.Length > 1) r.Kind = p[1];
                    b.Records.Add(r); continue;
                }
                if (r == null) continue;
                int i = line.IndexOf(": "); if (i < 0) continue;
                string k = line.Substring(0, i), v = line.Substring(i + 2);
                if (k == "name") r.Names.Add(v); else if (k == "guest") r.Guests.Add(v); else if (k == "closing") r.Closing = v; else if (k == "flowers") r.Flowers = v;
            }
            b.Trim();
        } catch (Exception) { }
        return b;
    }
    static string One(string s, int max) {
        if (s == null) return "";
        StringBuilder b = new StringBuilder(); foreach (char c in s) b.Append(char.IsControl(c) ? ' ' : c);
        string t = b.ToString().Trim(); return t.Length > max ? t.Substring(0, max) : t;
    }
    void Trim() { if (Records.Count > Cap) Records.RemoveRange(0, Records.Count - Cap); }
    public void Add(Record r) {
        for (int i = 0; i < r.Names.Count; i++) r.Names[i] = One(r.Names[i], 300);
        Records.Add(r); Trim(); Save();
    }
    // Returns the text as kept (cleaned, at most 200 characters), or null if there was nothing to keep.
    public string Sign(Record r, string who, string text) {
        string t = One(text, GuestMax); if (t.Length == 0) return null;
        string line = One(who, 60) + ": " + t; r.Guests.Add(line); Save(); return line;
    }
    public void Flowers(Record r, string who) { r.Flowers = One(who, 60); Save(); }
    public void Save() {
        try {
            StringBuilder s = new StringBuilder();
            foreach (Record r in Records) {
                s.Append("=== ").Append(r.When.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(" | ").Append(One(r.Kind, 40)).Append("\r\n");
                foreach (string n in r.Names) s.Append("name: ").Append(One(n, 300)).Append("\r\n");
                if (r.Closing.Length > 0) s.Append("closing: ").Append(One(r.Closing, 200)).Append("\r\n");
                if (r.Flowers != null) s.Append("flowers: ").Append(One(r.Flowers, 60)).Append("\r\n");
                foreach (string g in r.Guests) s.Append("guest: ").Append(One(g, 300)).Append("\r\n");
                s.Append("\r\n");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".new"; File.WriteAllText(tmp, s.ToString(), Encoding.UTF8);
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        } catch (Exception) { }
    }
    public void Clear() { Records.Clear(); try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { } }
}
