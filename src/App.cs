using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// One service: who died, and everything said about them.
public class Service {
    public ServiceKind Kind; public List<BinEntry> Dead = new List<BinEntry>(); public int Number; public Record Record = new Record();
    public string Eulogy = "", Headline = "", Subline = "", Dates = "", Notice = "";
    public List<string> Procession = new List<string>();
    public bool Attended, Sample, InBook; public DateTime Opened, Queued;
    public void Build(DateTime now) {
        Kind = Services.Classify(Dead);
        Eulogy = global::Eulogy.WriteGroup(Dead, now);
        Notice = global::Eulogy.NoticeText(Dead, now);
        int files = Services.Files(Dead);
        if (Dead.Count == 1) {
            BinEntry e = Dead[0];
            Headline = global::Eulogy.Short(e.Name, 30); Subline = global::Eulogy.Describe(e, now);
            Dates = e.BornKnown ? e.Born.ToString("d MMM yyyy") + " to " + e.Deleted.ToString("d MMM yyyy") : "Deleted " + e.Deleted.ToString("d MMM yyyy");
        } else {
            Headline = files > Services.StateFiles && files > Dead.Count ? "More than " + Services.StateFiles + " files" : (files > Dead.Count ? files + " files" : Dead.Count + " files");
            Subline = "Together, " + global::Eulogy.Size(Services.Bytes(Dead));
            Dates = "Deleted " + Dead[Dead.Count - 1].Deleted.ToString("d MMM yyyy");
        }
        Procession.Clear();
        for (int i = 0; i < Dead.Count && i < 50; i++) Procession.Add(global::Eulogy.Short(Dead[i].Name, 60));
        if (Dead.Count > 50) Procession.Add("and " + (Dead.Count - 50).ToString("#,0") + " others");
        Record.Names.Clear();
        for (int i = 0; i < Dead.Count && i < 50; i++) Record.Names.Add(Dead[i].Name);
        if (Dead.Count > 50) Record.Names.Add("and " + (Dead.Count - 50) + " others");
        Record.Kind = Kind == ServiceKind.State ? "State funeral" : Kind == ServiceKind.Joint ? "Joint service" : "Funeral";
        string[] c = global::Eulogy.Closings; Record.Closing = c[global::Eulogy.Seed(Dead[0].Name + Dead.Count) % c.Length];
        foreach (string cl in c) if (Eulogy.EndsWith(cl)) Record.Closing = cl;
    }
}

public class App {
    public const string Dept = "Department of Bereavement", Repo = "https://github.com/revjmoney/office-of-useless-software";
    public readonly IShell Shell; public readonly Func<DateTime> Now;
    public Settings Set; public Book Book; public BinWatch Watch;
    public NoticeWindow Notice; public Service NoticeSvc; public FuneralWindow Funeral; public BookWindow BookWin;
    public readonly Queue<string[]> Infos = new Queue<string[]>();
    public readonly List<Service> Waiting = new List<Service>();
    public bool Ended, Holder; public DateTime HymnUntil;
    public string LastNotice = "";
    int dirty; DateTime? firstDirty, scanAt; DateTime nextPoll, nextRefresh, lastRetry;
    // The Department of Quiet Hours: asked at most once a second; quiet lasts 2 minutes past what it says.
    public const double QuietGrace = 120;
    public bool QuietNow; DateTime quietChecked, quietEnded;
    public bool Hushed(DateTime now) {
        if ((now - quietChecked).TotalSeconds >= 1 || now < quietChecked) {
            quietChecked = now; bool q = false;
            try { q = Shell.OfficeQuiet(); } catch (Exception) { }
            if (QuietNow && !q) quietEnded = now;
            if (q && !QuietNow) Infos.Clear();   // words of miracles and interments are not saved up
            QuietNow = q;
        }
        if (now < quietEnded) quietEnded = now;   // the clock went back: the grace starts again, never ends early
        return QuietNow || (now - quietEnded).TotalSeconds < QuietGrace;
    }
    int noticeAction = -1;   // what the person pressed on the notice, handled on the next tick
    Host host; ContextMenuStrip menu; bool ending; DateTime started;
    readonly List<KeyValuePair<DateTime, Action>> demo = new List<KeyValuePair<DateTime, Action>>();

    public App(IShell s, Func<DateTime> now) { Shell = s; Now = now; }
    public IntPtr HostHandle { get { return host.Handle; } }
    public ContextMenuStrip Menu { get { return menu; } }

    // Ctrl+Alt+Q is shared by every Office program: the first one holds it, later ones listen for the leave message.
    public bool Start() {
        host = new Host(this); IntPtr h = host.Handle;
        if (Shell.RegisterQuit(h)) { Holder = true; Shell.HoldOffice(); }
        else if (!Shell.OfficeHolds()) { host.Dispose(); Ended = true; return false; }
        Set = Settings.Load(Shell.SettingsDir); Book = Book.Load(Shell.SettingsDir);
        started = Now(); lastRetry = started;
        Watch = new BinWatch(Shell.Bin, started);
        Watch.Scan();   // what is already in the Bin is nobody's business
        Shell.Watch(Changed);
        nextPoll = started.AddSeconds(30); nextRefresh = started.AddSeconds(60);
        BuildMenu();
        return true;
    }

    // From the Bin watchers, on any thread: just note it. The tick does the work.
    public void Changed() { Interlocked.Exchange(ref dirty, 1); }

    public void Tick() {
        if (Ended) return;
        DateTime now = Now();
        if (!Holder && (now - lastRetry).TotalSeconds >= 5) { lastRetry = now; if (Shell.RegisterQuit(host.Handle)) { Holder = true; Shell.HoldOffice(); } }
        if (now >= nextRefresh) { nextRefresh = now.AddSeconds(60); try { Shell.Watch(Changed); } catch (Exception) { } }
        // Gather bursts: scan 1.5 s after the last change, but never more than 5 s after the first.
        if (Interlocked.Exchange(ref dirty, 0) == 1) {
            if (firstDirty == null) firstDirty = now;
            DateTime at = now.AddSeconds(1.5), cap = firstDirty.Value.AddSeconds(5);
            scanAt = at < cap ? at : cap;
        }
        if ((scanAt != null && now >= scanAt.Value) || now >= nextPoll) {
            scanAt = null; firstDirty = null; nextPoll = now.AddSeconds(30);
            Handle(Watch.Scan());
        }
        for (int i = demo.Count - 1; i >= 0; i--) if (now >= demo[i].Key) { Action a = demo[i].Value; demo.RemoveAt(i); a(); }
        Hushed(now);   // asked every tick, so the end of quiet is noticed on time
        TickNotice(now);
        TickFunerals(now);
    }

    public void Handle(ScanResult r) {
        if (Ended || r == null) return;
        if (r.Deaths.Count > 0) Deaths(r.Deaths);
        // Emptying a big Bin takes several scans: it all adds up into one notice, never a pile of them.
        if (r.Restored.Count > 0) { if (!Pending(Miracles)) miracles.Clear(); miracles.AddRange(r.Restored); Info(Miracles, Eulogy.Miracle(miracles)); }
        if (r.Interred.Count > 0) { if (!Pending(Interments)) interred = 0; interred += r.Interred.Count; Info(Interments, Eulogy.Interment(interred)); }
    }

    Monitor Here() { return Layout.Under(Shell.Monitors(), Shell.Cursor); }

    // Somebody died. Where the service goes depends on what is already happening and what the person has asked for.
    public void Deaths(List<BinEntry> d) {
        DateTime now = Now();
        // A big delete arrives over several scans: it all joins the state funeral open or waiting, for two minutes.
        Service st = null;
        foreach (Service w in Waiting) if (w.Kind == ServiceKind.State && !w.Sample && (now - w.Queued).TotalMinutes < 2) st = w;
        if (st == null && Funeral != null && Funeral.Svc.Kind == ServiceKind.State && !Funeral.Svc.Sample && (now - Funeral.Svc.Opened).TotalMinutes < 2) st = Funeral.Svc;
        if (st != null) {
            st.Dead.AddRange(d); st.Build(now);
            if (st.InBook) Book.Save();
            if (Funeral != null && Funeral.Svc == st) Funeral.Refit();
            return;
        }
        // A sample notice never takes in real deaths: it makes way.
        if (NoticeSvc != null && NoticeSvc.Sample) CloseNotice();
        List<BinEntry> all = new List<BinEntry>(d);
        if (NoticeSvc != null) all.InsertRange(0, NoticeSvc.Dead);
        Service s = NoticeSvc ?? NewService();
        s.Dead = all; s.Build(now);
        if (!Set.Notices) { CloseNotice(); Quiet(s); return; }
        if (Hushed(now)) {
            // Quiet hours: a quiet service at once (a notice still up is taken down). One state funeral may wait for the end of quiet; any more are held quietly.
            CloseNotice();
            bool one = s.Kind == ServiceKind.State; foreach (Service w in Waiting) if (!w.Attended && !w.Sample) one = false;
            if (one) { s.Queued = now; Waiting.Add(s); } else Quiet(s);
            return;
        }
        if (s.Kind == ServiceKind.State) { CloseNotice(); s.Queued = now; Waiting.Add(s); return; }
        if (NoticeSvc != null) { Notice.SetBody(s.Notice); Notice.Dies = now.AddSeconds(12); Notice.Opacity = 1; Place(Notice, noticeMon); LastNotice = s.Notice; return; }
        Monitor m = Here();
        if (Shell.FullScreen(m)) { Quiet(s); return; }
        if (Notice != null) {
            // A miracle or interment notice goes back to the front of the line; one that already got its flowers simply goes.
            if (!Notice.HasButtons) { List<string[]> l = new List<string[]>(Infos); Infos.Clear(); Infos.Enqueue(new[] { Notice.Title, Notice.Body }); foreach (string[] x in l) Infos.Enqueue(x); }
            CloseNotice();
        }
        ShowNotice(Dept, s.Notice, true, 12, s, m);
    }
    Monitor noticeMon;

    Service NewService() { Set.Services++; Set.Save(); Service s = new Service(); s.Number = Set.Services; s.Record.When = Now(); UpdateTip(); return s; }
    void UpdateTip() { Shell.TrayTip(Dept + ": " + Set.Services + (Set.Services == 1 ? " service held" : " services held")); }

    // Held without anyone: recorded in the Book, with Doris's word on the matter.
    void Quiet(Service s) {
        s.Record.Kind = "Quiet service" + (s.Kind == ServiceKind.Single ? "" : " (" + s.Record.Kind.ToLowerInvariant() + ")");
        s.Record.Guests.Add(Eulogy.Ignored);
        AddToBook(s);
    }
    void AddToBook(Service s) { if (s.Sample || s.InBook) return; s.InBook = true; Book.Add(s.Record); if (BookWin != null && !BookWin.IsDisposed) BookWin.Fill(Book); }

    public const string Miracles = Dept + ": Miracles", Interments = Dept + ": Interments";
    readonly List<BinEntry> miracles = new List<BinEntry>(); int interred;
    bool Pending(string title) {
        if (Notice != null && !Notice.HasButtons && Notice.Title == title) return true;
        foreach (string[] i in Infos) if (i[0] == title) return true;
        return false;
    }
    // Miracles and interments. One of a kind at a time: a newer word replaces the one showing or waiting. With notices off they are not announced.
    public void Info(string title, string body) { Info(title, body, false); }
    // asked: part of a demonstration the person started, so quiet hours do not apply.
    void Info(string title, string body, bool asked) {
        if (Ended || !Set.Notices || (!asked && Hushed(Now()))) return;
        if (Notice != null && !Notice.HasButtons && Notice.Title == title) { Notice.SetBody(body); Notice.Dies = Now().AddSeconds(6); Notice.Opacity = 1; Place(Notice, noticeMon); LastNotice = body; return; }
        foreach (string[] i in Infos) if (i[0] == title) { i[1] = body; return; }
        Infos.Enqueue(new[] { title, body });
    }

    void ShowNotice(string title, string body, bool buttons, double secs, Service s, Monitor m) {
        NoticeWindow n = new NoticeWindow(title, body, buttons, m.Scale);
        n.Dies = Now().AddSeconds(secs);
        n.Attend = delegate { noticeAction = 0; }; n.Flowers = delegate { noticeAction = 1; }; n.Dismissed = delegate { noticeAction = 2; };
        Notice = n; NoticeSvc = s; noticeAction = -1; LastNotice = body; noticeMon = m;
        Place(n, m);
        n.Show();
        Chime();
    }
    void Place(NoticeWindow n, Monitor m) { Rectangle r = Layout.NoticeAt(m, n.Size); r.Offset(Shell.Offset); n.Bounds = r; }
    // Never over the organ, and never while a service is open.
    void Chime() { if (!Set.Mute && Now() >= HymnUntil && Funeral == null) Shell.Play(Sounds.Chime()); }
    void CloseNotice() {
        if (Notice != null) { Kill(Notice); }
        Notice = null; NoticeSvc = null; noticeAction = -1;
    }

    void TickNotice(DateTime now) {
        if (Notice != null) {
            int act = noticeAction; noticeAction = -1;
            Service s = NoticeSvc;
            if (act == 0 && s != null) { CloseNotice(); s.Attended = true; Open(s); }
            else if (act == 1 && s != null && !Notice.Wreath) {
                s.Record.Flowers = Shell.UserName; s.Record.Kind += " (flowers sent)"; AddToBook(s);
                Notice.ShowWreath(); Notice.Dies = now.AddSeconds(1.5); NoticeSvc = null;
            }
            else if (act == 2) { if (s != null) Quiet(s); CloseNotice(); }
            else if (now >= Notice.Dies) { if (s != null) Quiet(s); CloseNotice(); }
            else { double left = (Notice.Dies - now).TotalSeconds; Notice.Opacity = left < 1 ? Math.Max(0.05, left) : 1; }
        }
        if (Notice == null && Infos.Count > 0 && (!Hushed(now) || DemoRunning)) {
            string[] i = Infos.Dequeue();
            ShowNotice(i[0], i[1], false, 6, null, Here());
        }
    }

    void TickFunerals(DateTime now) {
        if (Funeral != null && (Funeral.IsDisposed || !Funeral.Visible)) FuneralGone();
        if (!Set.Notices)   // notices turned off: what was waiting is held quietly instead
            foreach (Service w in Waiting.ToArray()) if (!w.Attended) { Waiting.Remove(w); if (!w.Sample) Quiet(w); }
        if (Funeral != null || Waiting.Count == 0) return;
        Monitor m = Here(); bool full = Shell.FullScreen(m), hush = Hushed(now);
        Service s = null;
        if (!hush) { s = Waiting[0]; if (!s.Attended && full) return; }   // a state funeral waits for the film to end (as always)
        // During quiet hours one the person asked for (attended, or a demonstration) does not wait behind the held state funeral.
        else foreach (Service w in Waiting) if (w.Attended || (!full && w.Sample)) { s = w; break; }
        if (s == null) return;
        Waiting.Remove(s);
        Open(s, m);
    }

    public void Open(Service s) { Open(s, Here()); }
    void Open(Service s, Monitor m) {
        if (Ended) return;
        if (Funeral != null) { Waiting.Add(s); return; }
        if (s.Record.Guests.Count == 0) s.Record.Guests.AddRange(Eulogy.Mourners(s.Dead[0].Name + s.Number, s.Kind == ServiceKind.State ? 3 : 2));
        AddToBook(s);
        bool organAllowed = !Set.Mute && !Set.Quiet;
        bool quietly = !s.Attended || !Shell.MayActivate;
        FuneralWindow f = new FuneralWindow(s, m.Scale, quietly, organAllowed && !s.Attended);
        s.Opened = Now();
        Rectangle r = Layout.CenterIn(m, f.Size); r.Offset(Shell.Offset); f.Bounds = r;
        f.BeginService = delegate { Organ(s); };
        f.Signed = delegate(string t) { string line = Book.Sign(s.Record, Shell.UserName, t); if (line != null) f.AddGuest(line); };
        // Closing is the window's own business; we only stop the organ (never dispose a window from inside its own handler).
        f.FormClosed += delegate { if (Funeral == f) { Funeral = null; StopOrgan(); } };
        Funeral = f;
        f.Show();
        if (quietly) f.Flash();
        if (s.Attended && organAllowed) Organ(s);
    }
    void Organ(Service s) {
        if (Ended || Set.Mute || Set.Quiet) return;
        byte[] h = Sounds.Hymn(s.Kind == ServiceKind.State);
        Shell.Play(h); HymnUntil = Now().AddSeconds(BitConverter.ToInt32(h, 40) / 2.0 / Sounds.Rate);
    }
    void FuneralGone() {
        FuneralWindow f = Funeral; Funeral = null;
        if (Now() < HymnUntil) { Shell.StopSound(); HymnUntil = DateTime.MinValue; }
        if (f != null && !f.IsDisposed) Kill(f);
    }

    // Samples for showing people. Nothing real is involved.
    public static List<BinEntry> SampleDead(DateTime now, int n) {
        string[] names = { "New Text Document (4).txt", "budget_FINAL_v2.xlsx", "IMG_20190704_1534.jpg", "setup (1).exe", "notes.txt", "Untitled.png", "resume_old.docx", "song.mp3" };
        string[] dirs = { @"C:\Users\You\Desktop\", @"C:\Users\You\Documents\", @"C:\Users\You\Pictures\", @"C:\Users\You\Downloads\" };
        List<BinEntry> l = new List<BinEntry>();
        for (int i = 0; i < n; i++) {
            BinEntry e = new BinEntry(); string nm = names[i % names.Length]; if (i >= names.Length) nm = "file_" + i.ToString("0000") + Path.GetExtension(nm);
            e.Path = dirs[(i * 7 + 3) % dirs.Length] + nm; e.Name = nm; e.Size = 1000L + (i * 7919L % 900000); e.Drive = "C:\\"; e.Key = "sample" + i;
            e.Deleted = now; e.Born = now.AddDays(-(17 + i * 41 % 2000)); e.BornKnown = true; l.Add(e);
        }
        return l;
    }
    public void Sample(bool state) {
        if (Ended) return;
        Service s = new Service(); s.Sample = true; s.Number = 0; s.Record.When = Now(); s.Attended = true;
        s.Dead = SampleDead(Now(), state ? 120 : 1); s.Build(Now());
        if (Funeral != null) Kill(Funeral);
        FuneralGone();
        Open(s);
    }
    // The whole repertoire, for showing people: a notice, a joint service, a state funeral, a miracle and an interment.
    public void RunDemo() {
        if (Ended) return;
        DateTime n = Now(); demoUntil = n.AddSeconds(45);
        demo.Add(new KeyValuePair<DateTime, Action>(n, delegate { DemoNotice(1); }));
        demo.Add(new KeyValuePair<DateTime, Action>(n.AddSeconds(14), delegate { DemoNotice(4); }));
        demo.Add(new KeyValuePair<DateTime, Action>(n.AddSeconds(28), delegate { Service s = new Service(); s.Sample = true; s.Dead = SampleDead(Now(), 120); s.Build(Now()); Waiting.Add(s); }));
        demo.Add(new KeyValuePair<DateTime, Action>(n.AddSeconds(30), delegate { Info(Dept + ": Miracles", Eulogy.Miracle(SampleDead(Now(), 1)), true); Info(Dept + ": Interments", Eulogy.Interment(37), true); }));
    }
    public bool DemoRunning { get { return demo.Count > 0 || demoUntil > Now(); } }
    DateTime demoUntil;
    void DemoNotice(int count) {
        if (NoticeSvc != null && !NoticeSvc.Sample) Quiet(NoticeSvc);
        CloseNotice();
        Service s = new Service(); s.Sample = true; s.Dead = SampleDead(Now(), count); s.Build(Now());
        ShowNotice(Dept, s.Notice, true, 12, s, Here());
    }

    public void ShowBook() {
        if (Ended) return;
        if (BookWin != null && !BookWin.IsDisposed) { BookWin.Fill(Book); if (Shell.MayActivate) BookWin.Activate(); return; }
        Monitor m = Here();
        BookWindow w = new BookWindow(Book, m.Scale);
        Rectangle r = Layout.CenterIn(m, w.Size); r.Offset(Shell.Offset); w.Bounds = r;
        w.ClearAsked = delegate { if (Shell.Ask("Clear every page of the Book of Remembrance? This cannot be undone.", "Book of Remembrance")) { Book.Clear(); w.Fill(Book); } };
        w.FormClosed += delegate { if (BookWin == w) BookWin = null; };
        BookWin = w; w.Show();
    }
    public void Forget() {
        if (!Shell.Ask("Forget everything? This deletes the Book of Remembrance and the Department's settings. Your files are not touched.", "Department of Bereavement")) return;
        Book.Clear(); Forget(Shell.SettingsDir);
        Set = Settings.Load(Shell.SettingsDir); UpdateTip();
        if (BookWin != null && !BookWin.IsDisposed) BookWin.Fill(Book);
        foreach (KeyValuePair<ToolStripMenuItem, Func<bool>> t in toggles) t.Key.Checked = t.Value();
    }
    public static void Forget(string dir) { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { } }

    void BuildMenu() {
        menu = new ContextMenuStrip();
        menu.Items.Add(Item("Book of Remembrance...", ShowBook));
        menu.Items.Add(Item("Hold a sample funeral", delegate { Sample(false); }));
        menu.Items.Add(Item("Hold a sample state funeral", delegate { Sample(true); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Toggle("Notices", delegate { return Set.Notices; }, delegate { Set.Notices = !Set.Notices; }));
        menu.Items.Add(Toggle("Quiet services (no organ)", delegate { return Set.Quiet; }, delegate { Set.Quiet = !Set.Quiet; if (Set.Quiet) StopOrgan(); }));
        menu.Items.Add(Toggle("Mute", delegate { return Set.Mute; }, delegate { Set.Mute = !Set.Mute; if (Set.Mute) StopOrgan(); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item("About the Department...", About));
        menu.Items.Add(Item("Forget everything...", Forget));
        menu.Items.Add(Item("Leave (Ctrl+Alt+Q)", Quit));
        Shell.ShowTray(menu, Pictures.TrayIcon(), "Recycle Bin Grief Counseling");
        UpdateTip();
    }
    void StopOrgan() { if (Now() < HymnUntil) { Shell.StopSound(); HymnUntil = DateTime.MinValue; } }
    ToolStripMenuItem Item(string text, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(text); i.Click += delegate { if (!Ended) a(); }; return i; }
    readonly List<KeyValuePair<ToolStripMenuItem, Func<bool>>> toggles = new List<KeyValuePair<ToolStripMenuItem, Func<bool>>>();
    ToolStripMenuItem Toggle(string text, Func<bool> get, Action flip) {
        ToolStripMenuItem i = new ToolStripMenuItem(text); i.Checked = get(); toggles.Add(new KeyValuePair<ToolStripMenuItem, Func<bool>>(i, get));
        i.Click += delegate { if (Ended) return; flip(); Set.Save(); i.Checked = get(); };
        return i;
    }
    void About() {
        if (Shell.Ask("Recycle Bin Grief Counseling, No. 4 of The Office of Useless Software.\r\n\r\nThe Department of Bereavement holds a service for everything you send to the Recycle Bin. It only reads the Bin. It never deletes, restores or changes a file.\r\n\r\nFree software under the GPL-3.0. By Rev. J. Money, jmscnc.com.\r\n\r\nOpen the Office's catalog in your browser?", "About the Department"))
            Shell.Open(Repo);
    }

    // Ctrl+Alt+Q: every Office program leaves.
    public void Quit() { if (Ended) return; if (Holder) Shell.BroadcastLeave(); End(); }
    static void Kill(Form f) { try { f.Close(); f.Dispose(); } catch (Exception) { } }
    public void End() {
        if (Ended || ending) return;
        ending = true; Ended = true; demo.Clear(); Infos.Clear();
        Action[] steps = {
            // Services still pending are recorded as held quietly, so nothing is lost on the way out.
            delegate { if (NoticeSvc != null && !NoticeSvc.Sample) Quiet(NoticeSvc); foreach (Service w in Waiting) if (!w.Sample) Quiet(w); Waiting.Clear(); },
            delegate { if (Holder) Shell.UnregisterQuit(host.Handle); Holder = false; },
            delegate { CloseNotice(); },
            delegate { FuneralWindow f = Funeral; Funeral = null; if (f != null) Kill(f); },
            delegate { List<Form> left = new List<Form>(); foreach (Form f in Application.OpenForms) if (f != host) left.Add(f); foreach (Form f in left) Kill(f); },
            delegate { Shell.Dispose(); },
            delegate { if (menu != null) menu.Dispose(); },
            delegate { host.Dispose(); } };
        foreach (Action s in steps) { try { s(); } catch (Exception) { } }
    }

    // A hidden top-level window (not message-only), so the Office leave broadcast reaches it.
    class Host : Form {
        readonly App a;
        // Never shown, so it has no taskbar button anyway. ShowInTaskbar = false would give it a hidden owner, and broadcasts skip owned windows.
        public Host(App app) { a = app; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Location = new Point(-32000, -32000); Size = new Size(1, 1); }
        protected override void WndProc(ref Message m) {
            try {
                if (m.Msg == 0x312) { if (m.WParam.ToInt32() == 95) a.Quit(); return; }
                if (a.Shell != null && m.Msg == a.Shell.LeaveMessage && m.Msg != 0) { a.End(); return; }
            } catch (Exception) { a.End(); return; }
            base.WndProc(ref m);
        }
    }
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static App app;
    static void Crash() { try { if (app != null) app.End(); } catch (Exception) { } Environment.Exit(1); }
    [STAThread]
    static void Main(string[] args) {
        try { if (!SetProcessDpiAwarenessContext((IntPtr)(-4))) SetProcessDPIAware(); } catch (Exception) { try { SetProcessDPIAware(); } catch (Exception) { } }
        Application.EnableVisualStyles(); OfficeIcon.UseForWindows();
        // Installed before any window exists: any fault anywhere closes every window at once.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate { Crash(); };
        AppDomain.CurrentDomain.UnhandledException += delegate { Crash(); };
        string sw = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        RealShell shell = new RealShell();
        if (sw == "/forget") {
            App.Forget(shell.SettingsDir);
            MessageBox.Show("The Book of Remembrance and the Department's settings have been shredded. Your files were not touched.", "Recycle Bin Grief Counseling"); shell.Dispose(); return;
        }
        bool mine; Mutex one = new Mutex(true, @"Local\GriefCounseling", out mine);
        if (!mine) { shell.Dispose(); MessageBox.Show("The Department of Bereavement is already open.", "Recycle Bin Grief Counseling"); return; }
        app = new App(shell, delegate { return DateTime.Now; });
        if (!app.Start()) {
            shell.Dispose();
            MessageBox.Show("Ctrl+Alt+Q is in use by another program. Recycle Bin Grief Counseling will not start without a way out.", "Recycle Bin Grief Counseling");
            return;
        }
        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 100;
        t.Tick += delegate { if (app.Ended) { t.Stop(); Application.ExitThread(); return; } try { app.Tick(); } catch (Exception) { app.End(); } };
        t.Start();
        if (sw == "/sample") app.Sample(false);
        else if (sw == "/demo") app.RunDemo();
        Application.Run();
        GC.KeepAlive(one);
    }
}
