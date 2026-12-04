using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public enum ServiceKind { Single, Joint, State }
public enum Cat { Document, Spreadsheet, Presentation, Pdf, Picture, Music, Video, Code, Archive, Program, Shortcut, Text, Temp, Folder, Unknown }

public static class Services {
    public const int StateFiles = 50; public const long StateBytes = 1073741824;
    public static int Files(List<BinEntry> d) { int n = 0; foreach (BinEntry e in d) n += Math.Max(1, e.Files); return n; }
    public static long Bytes(List<BinEntry> d) { long n = 0; foreach (BinEntry e in d) n += Math.Max(0, e.Size); return n; }
    public static ServiceKind Classify(List<BinEntry> d) {
        if (Files(d) > StateFiles || Bytes(d) > StateBytes) return ServiceKind.State;
        return d.Count <= 1 ? ServiceKind.Single : ServiceKind.Joint;
    }
}

// The Department's writer. Everything is built from the file's own particulars, and the same file always gets the same words.
public static class Eulogy {
    static readonly Dictionary<string, string> kinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, Cat> cats = new Dictionary<string, Cat>(StringComparer.OrdinalIgnoreCase);
    static void K(Cat c, string name, params string[] exts) { foreach (string x in exts) { kinds["." + x] = name; cats["." + x] = c; } }
    static Eulogy() {
        K(Cat.Document, "Word document", "doc", "docx", "docm", "dot", "dotx"); K(Cat.Document, "document", "odt", "rtf", "wpd", "wps", "pages");
        K(Cat.Spreadsheet, "Excel workbook", "xls", "xlsx", "xlsm", "xlsb"); K(Cat.Spreadsheet, "spreadsheet", "csv", "ods", "numbers");
        K(Cat.Presentation, "PowerPoint presentation", "ppt", "pptx", "pps", "ppsx"); K(Cat.Presentation, "presentation", "odp", "key");
        K(Cat.Pdf, "PDF", "pdf");
        K(Cat.Picture, "picture", "jpg", "jpeg", "png", "gif", "bmp", "tif", "tiff", "webp", "heic", "psd", "svg", "ico", "raw", "cr2", "nef");
        K(Cat.Music, "song", "mp3", "wav", "flac", "ogg", "m4a", "wma", "aac", "aiff", "mid", "midi");
        K(Cat.Video, "video", "mp4", "mkv", "avi", "mov", "wmv", "webm", "m4v", "mpg", "mpeg", "flv");
        K(Cat.Code, "source file", "cs", "js", "ts", "py", "c", "cpp", "h", "java", "go", "rs", "rb", "php", "html", "css", "json", "xml", "sql", "sh", "lua");
        K(Cat.Code, "script", "ps1", "bat", "cmd", "vbs");
        K(Cat.Archive, "archive", "zip", "rar", "7z", "tar", "gz", "bz2", "xz", "cab", "iso");
        K(Cat.Program, "program", "exe", "com", "scr"); K(Cat.Program, "installer", "msi", "msix", "appx"); K(Cat.Program, "library", "dll", "sys");
        K(Cat.Shortcut, "shortcut", "lnk", "url");
        K(Cat.Text, "text file", "txt", "md", "log", "ini", "cfg", "nfo");
        K(Cat.Temp, "temporary file", "tmp", "temp", "bak", "old", "crdownload", "part", "cache", "dmp");
    }
    public static Cat Category(BinEntry e) {
        if (e.Folder) return Cat.Folder;
        if (e.Name.StartsWith("~$")) return Cat.Temp;
        Cat c; return cats.TryGetValue(Ext(e.Name), out c) ? c : Cat.Unknown;
    }
    public static string Kind(BinEntry e) {
        if (e.Folder) return "folder";
        string k; string x = Ext(e.Name);
        if (kinds.TryGetValue(x, out k)) return k;
        return x.Length > 1 && x.Length <= 6 ? x.Substring(1).ToUpperInvariant() + " file" : "file";
    }
    static string Ext(string n) { int i = n.LastIndexOf('.'); return i > 0 ? n.Substring(i) : ""; }

    public static string Size(long b) {
        if (b < 1024) return b + (b == 1 ? " byte" : " bytes");
        double k = b / 1024.0; if (k < 1024) return Math.Round(k) + " KB";
        double m = k / 1024; if (m < 1024) return (m < 10 ? m.ToString("0.0") : Math.Round(m).ToString()) + " MB";
        double g = m / 1024; return (g < 10 ? g.ToString("0.0") : Math.Round(g).ToString()) + " GB";
    }
    // "3 years old", "4 days old", "under an hour old".
    public static string Age(BinEntry e, DateTime now) {
        if (!e.BornKnown) return "of unknown age";
        TimeSpan t = (e.Deleted == DateTime.MinValue ? now : e.Deleted) - e.Born;
        DateTime at = At(e, now);
        if (Years(e.Born, at) >= 1) return Plural(Years(e.Born, at), "year") + " old";
        if (Months(e.Born, at) >= 1) return Plural(Months(e.Born, at), "month") + " old";
        if (t.TotalDays >= 1) return Plural((int)t.TotalDays, "day") + " old";
        if (t.TotalHours >= 1) return Plural((int)t.TotalHours, "hour") + " old";
        return "under an hour old";
    }
    static DateTime At(BinEntry e, DateTime now) { return e.Deleted == DateTime.MinValue ? now : e.Deleted; }
    // Whole calendar years and months, the way people count birthdays.
    public static int Years(DateTime born, DateTime at) { int y = at.Year - born.Year; if (y > 0 && born.AddYears(y) > at) y--; return Math.Max(0, y); }
    public static int Months(DateTime born, DateTime at) { int m = (at.Year - born.Year) * 12 + at.Month - born.Month; if (m > 0 && born.AddMonths(m) > at) m--; return Math.Max(0, m); }
    static string Plural(int n, string w) { return n + " " + w + (n == 1 ? "" : "s"); }
    public static string Describe(BinEntry e, DateTime now) {
        string what = e.Folder ? (e.Files > Services.StateFiles ? "folder of more than 50 files" : "folder of " + Plural(e.Files, "file")) : Kind(e);
        return Cap(what) + ", " + Age(e, now) + ", " + Size(e.Size);
    }
    static string Cap(string s) { return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }
    // Long names are cut for notices and headstones; the whole name is kept for the record.
    public static string Short(string name, int max) { return name.Length <= max ? name : name.Substring(0, max - 3) + "..."; }

    // A stable seed from the name (string.GetHashCode differs between runs and machines).
    public static int Seed(string s) { unchecked { uint h = 2166136261; foreach (char c in s ?? "") { h ^= c; h *= 16777619; } return (int)(h & 0x7FFFFFFF); } }
    static string Pick(Random r, string[] a) { return a[r.Next(a.Length)]; }

    static readonly string[] openings = {
        "We are gathered here today to remember {0}.",
        "Friends, colleagues and assorted system processes: we are here for {0}.",
        "The Department of Bereavement has called this service for {0}.",
        "It is with deep regret, and the correct form, that we say goodbye to {0}."
    };
    static readonly Dictionary<Cat, string[]> lives = new Dictionary<Cat, string[]> {
        { Cat.Document, new[] { "a document who always had something to say", "a document of many drafts and few readers", "a document who meant every word" } },
        { Cat.Spreadsheet, new[] { "a spreadsheet who always balanced", "a workbook of many columns and one true formula", "a spreadsheet who kept careful count of everything except its own days" } },
        { Cat.Presentation, new[] { "a presentation who never got to present", "a slide deck with a bullet point for every occasion", "a presentation who believed in transitions" } },
        { Cat.Pdf, new[] { "a PDF who would not be edited", "a PDF of fixed opinions and fixed layout", "a document who held its shape to the end" } },
        { Cat.Picture, new[] { "a picture worth a thousand words, most of them unsaid", "an image who was always ready for its close-up", "a picture who captured a moment and held on a little too long" } },
        { Cat.Music, new[] { "a song who played on, until it did not", "a recording who always hit its notes", "a track who knew every beat by heart" } },
        { Cat.Video, new[] { "a video who always had the next frame ready", "a film who never made it to the big screen", "a video who buffered with dignity" } },
        { Cat.Code, new[] { "a program in its early years, full of promise and semicolons", "a script who did exactly what it was told", "source code who compiled, on a good day" } },
        { Cat.Archive, new[] { "an archive who kept everything inside", "a compressed file who made room for others", "an archive who held many and showed few" } },
        { Cat.Program, new[] { "an installer who only ever wanted to set things up", "a program who ran whenever it was asked", "an executable who was always ready to begin" } },
        { Cat.Shortcut, new[] { "a shortcut who always knew the way, but never went", "a shortcut who pointed elsewhere all its life", "a shortcut who never took the long way" } },
        { Cat.Text, new[] { "a plain text file of simple tastes", "a text file who needed no formatting to be understood", "a text file who said what it meant in plain characters" } },
        { Cat.Temp, new[] { "a temporary file who stayed longer than anyone expected", "a cache file who remembered things so others would not have to", "a temporary file who never unpacked" } },
        { Cat.Folder, new[] { "a folder who kept {1} close", "a folder who kept others safe", "a folder who was always there to hold things" } },
        { Cat.Unknown, new[] { "a file of unknown type, whose purpose was its own business", "a file whose extension we could not pronounce", "a file of private means and no fixed type" } }
    };
    static readonly string[] closings = {
        "Ashes to ashes, bytes to bytes.", "It is with the Recycle Bin now.", "May it be defragmented in peace.",
        "We commit it to the Bin, from which few return.", "Its sectors will be reallocated, but never replaced."
    };
    public static string[] Closings { get { return closings; } }

    // Where it lived, from its old path.
    public static string Home(BinEntry e) {
        string p = e.Path ?? ""; string[] parts = p.TrimEnd('\\').Split('\\');
        if (parts.Length <= 2) return "root";
        string parent = parts[parts.Length - 2];
        foreach (string s in new[] { "Downloads", "Desktop", "Documents", "Pictures", "Temp" })
            if (string.Equals(parent, s, StringComparison.OrdinalIgnoreCase)) return s;
        return parent;
    }
    static string HomeLine(BinEntry e, Random r) {
        string h = Home(e);
        switch (h) {
            case "Downloads": return Pick(r, new[] { "It served faithfully in Downloads, and was never opened.", "It came to us through Downloads, and it never really settled in." });
            case "Desktop": return Pick(r, new[] { "It lived on the Desktop, in plain sight, ignored by all.", "It kept a place on the Desktop, between two shortcuts and a sense of purpose." });
            case "Documents": return "It kept quiet company in Documents for all of its days.";
            case "Pictures": return "It hung in Pictures, though nobody came to look.";
            case "Temp": return "It lived in Temp, which should have been a warning to us all.";
            case "root": return "It lived at the very top of drive " + (e.Path.Length > 0 ? e.Path.Substring(0, 1).ToUpperInvariant() : "C") + ":, with nothing over its head.";
            default: return "It made its home in " + h + ", a folder of good standing.";
        }
    }
    static string AgeLine(BinEntry e, DateTime now) {
        if (!e.BornKnown) return "Its age was never recorded, as is the custom in some families.";
        TimeSpan t = (e.Deleted == DateTime.MinValue ? now : e.Deleted) - e.Born;
        if (t.TotalHours < 1) return "It was taken from us before it was ever saved twice.";
        if (t.TotalDays < 1) return "It knew only one day, and that day was a " + e.Born.DayOfWeek + ".";
        DateTime at = At(e, now);
        if (Months(e.Born, at) < 1) return "It was " + Plural((int)t.TotalDays, "day") + " young.";
        if (Years(e.Born, at) < 1) return "It saw " + Plural(Months(e.Born, at), "month") + " of loyal service.";
        int y = Years(e.Born, at);
        if (y < 5) return "It was with us for " + Plural(y, "year") + ", through " + (y * 12) + " rounds of Windows updates.";
        return "A veteran of more Windows updates than we can count, it was " + y + " years old.";
    }
    static string SizeLine(BinEntry e) {
        long b = e.Size;
        if (b == 0) return "It never had much to say.";
        if (b < 10240) return "It was small, and asked for little.";
        if (b < 1048576) return "It took up " + Size(b) + ", and never asked for more.";
        if (b < 104857600) return "At " + Size(b) + ", it carried its weight.";
        if (b < 1073741824) return "At " + Size(b) + ", it was a large presence in every folder it entered.";
        return "At " + Size(b) + ", it was too big to fail, and yet.";
    }
    // Something about the name itself, if the name gives us anything.
    public static string NameLine(string name) {
        int dot = name.LastIndexOf('.'); string stem = (dot > 0 ? name.Substring(0, dot) : name), low = stem.ToLowerInvariant(), ext = dot > 0 ? name.Substring(dot).ToLowerInvariant() : "";
        Match m;
        if (Regex.Matches(low, "final").Count > 1 || Regex.IsMatch(low, "final[ _-]?\\d")) return "It was called final more than once, which is how we knew.";
        if (low.Contains("final")) return "It was called final. It was not.";
        if ((m = Regex.Match(low, "(?:^|[^a-z])v(\\d{1,3})(?:$|[^0-9])")).Success) { int v = int.Parse(m.Groups[1].Value); return "It was version " + v + ". There will not be a version " + (v + 1) + "."; }
        if (low.StartsWith("new text document") || low.StartsWith("new folder") || low.StartsWith("new microsoft")) return "It was never given a proper name.";
        if ((m = Regex.Match(low, "\\((\\d{1,3})\\)\\s*$")).Success) return "It was number " + m.Groups[1].Value + " of its name, and the least remembered.";
        if (low.Contains("copy")) return "It was a copy, but we loved it like an original.";
        if (low.Contains("untitled")) return "It went through life untitled, as many great works do.";
        if (low.Contains("backup") || ext == ".bak") return "It was a backup. Nobody backed it up.";
        if (Regex.IsMatch(low, "(^|[^a-z])old($|[^a-z])")) return "It was already called old when it arrived.";
        if (ext == ".tmp" || name.StartsWith("~$")) return "It was only ever meant to be temporary. Then again, so are we all.";
        if (name.Length > 60) return "Its name was long, and we will not read all of it today.";
        int letters = 0, upper = 0; foreach (char c in stem) if (char.IsLetter(c)) { letters++; if (char.IsUpper(c)) upper++; }
        if (letters >= 4 && upper == letters) return "IT WAS ALWAYS SHOUTING, AND NOW IT IS QUIET.";
        return null;
    }

    public static string Write(BinEntry e, DateTime now) {
        Random r = new Random(Seed(e.Name));
        string files = e.Files > Services.StateFiles ? "more than 50 files" : Plural(e.Files, "file");
        List<string> s = new List<string>();
        s.Add(string.Format(Pick(r, openings), e.Name));
        s.Add(e.Name + " was " + string.Format(Pick(r, lives[Category(e)]), "", files) + ".");
        s.Add(HomeLine(e, r));
        s.Add(AgeLine(e, now));
        string n = NameLine(e.Name);
        if (n != null) s.Add(n); else s.Add(SizeLine(e));
        s.Add(Pick(r, closings));
        return string.Join(" ", s.ToArray());
    }

    public static string WriteGroup(List<BinEntry> d, DateTime now) {
        if (d.Count == 1) return Write(d[0], now);
        Random r = new Random(Seed(d[0].Name + d.Count));
        int files = Services.Files(d);
        List<string> s = new List<string>();
        s.Add("We are gathered here today for " + (files > d.Count ? Plural(files, "file") + " in " + Plural(d.Count, "item") : Plural(d.Count, "file")) + " who left us together.");
        Dictionary<string, int> homes = new Dictionary<string, int>(); string top = null;
        foreach (BinEntry e in d) { string h = Home(e); int c; homes.TryGetValue(h, out c); homes[h] = c + 1; if (top == null || homes[h] > homes[top]) top = h; }
        if (homes.Count == 1) s.Add(top == "root" ? "They lived side by side at the top of the drive." : "They served together in " + top + ".");
        else s.Add("They came from " + homes.Count + " different folders, and they leave as one.");
        s.Add("Together they weighed " + Size(Services.Bytes(d)) + ".");
        BinEntry old = null, young = null;
        foreach (BinEntry e in d) if (e.BornKnown) { if (old == null || e.Born < old.Born) old = e; if (young == null || e.Born > young.Born) young = e; }
        if (old != null && old != young) s.Add("The eldest, " + Short(old.Name, 60) + ", was " + Age(old, now) + ". The youngest, " + Short(young.Name, 60) + ", was " + Age(young, now) + ".");
        List<string> some = new List<string>(); for (int i = 0; i < d.Count && i < 3; i++) some.Add(Short(d[i].Name, 60));
        s.Add(d.Count > 3 ? "Among them were " + some[0] + ", " + some[1] + " and " + some[2] + "." : "They were " + (some.Count == 2 ? some[0] + " and " + some[1] : some[0] + ", " + some[1] + " and " + some[2]) + ".");
        s.Add(Pick(r, closings));
        return string.Join(" ", s.ToArray());
    }

    static readonly string[] mourners = {
        "Doris, Front Desk: Please return your form to the correct window.",
        "Doris, Front Desk: I stamped its papers myself. Twice.",
        "Sir Nibsworth Quillington, Esq.: I wrote nothing for the occasion, as is my custom.",
        "Sir Nibsworth Quillington, Esq.: A fine life. I would have written it in ink.",
        "Department of Gravity: We regret that it fell.",
        "The Disk Defragmenter: I will miss the space it took up.",
        "The Disk Defragmenter: I moved it four times. I never really got to know it.",
        "Accounts Payable: Please find attached our invoice for the flowers.",
        "The Night Custodian: I empty the Bins every Tuesday. Not this one, though.",
        "Office of the Budget: Its space will be returned to the general fund.",
        "Uppercase Governance: CONDOLENCES. (11 OF 15 CAPITAL LETTERS USED.)"
    };
    public static string[] AllMourners { get { return mourners; } }
    public static string Ignored { get { return mourners[0]; } }
    public static List<string> Mourners(string seed, int n) {
        Random r = new Random(Seed(seed)); List<string> pool = new List<string>(mourners), l = new List<string>();
        while (l.Count < n && pool.Count > 0) { int i = r.Next(pool.Count); l.Add(pool[i]); pool.RemoveAt(i); }
        return l;
    }

    public static string NoticeText(List<BinEntry> d, DateTime now) {
        if (d.Count == 1) return "The Department of Bereavement regrets to inform you of the passing of " + Short(d[0].Name, 60) + " (" + Describe(d[0], now) + "). Services are being held now.";
        return "The Department of Bereavement regrets to inform you of the passing of " + d.Count + " files, including " + Short(d[0].Name, 40) + " and " + Short(d[1].Name, 40) + ". A joint service is being held now.";
    }
    public static string Miracle(List<BinEntry> r) {
        if (r.Count == 1) { string h = Home(r[0]); return "A miracle has occurred. " + Short(r[0].Name, 60) + " has returned to " + (h == "root" ? "the top of its drive" : h) + ". The Department withdraws its condolences and will be sending an invoice for the flowers."; }
        return "A miracle has occurred. " + r.Count + " files have returned from the Bin. The Department withdraws its condolences and will be sending an invoice for the flowers.";
    }
    public static string Interment(int n) {
        return "Interment complete. " + (n == 1 ? "1 file has" : n + " files have") + " been laid to rest. The plots are now available.";
    }
}
