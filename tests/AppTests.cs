using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A pretend PC: Rev's two monitors, a pretend Bin, every window kept far off-screen, and no sound.
class FakeShell : IShell {
    public List<Monitor> Mons = new List<Monitor> { new Monitor(new Rectangle(0, 0, 1920, 1080), 1.25f), new Monitor(new Rectangle(-1360, 0, 1360, 768), 1f) };
    public FakeBin B = new FakeBin();
    public bool QuitFree = true, OfficeHeld, Disposed, Full, Answer = true, Quiet; public int QuietChecks;
    public bool OfficeQuiet() { QuietChecks++; return Quiet; }
    public int QuitHeld, Broadcasts, Held, Stops, WatchCalls, Asked; public List<byte[]> Played = new List<byte[]>();
    public string Dir, Tip = "", Opened; public ContextMenuStrip Menu; public Action Changed;
    public Point Cur = new Point(500, 400);
    public List<Monitor> Monitors() { return new List<Monitor>(Mons); }
    public Point Cursor { get { return Cur; } }
    public Point Offset { get { return new Point(-30000, -30000); } }
    public bool MayActivate { get { return false; } }
    public bool FullScreen(Monitor m) { return Full; }
    public bool RegisterQuit(IntPtr h) { if (QuitFree) QuitHeld++; return QuitFree; }
    public void UnregisterQuit(IntPtr h) { QuitHeld--; }
    public bool OfficeHolds() { return OfficeHeld; }
    public void HoldOffice() { Held++; }
    public void BroadcastLeave() { Broadcasts++; }
    public int LeaveMessage { get { return 0xC0DE; } }
    public void Play(byte[] w) { Played.Add(w); }
    public void StopSound() { Stops++; }
    public void ShowTray(ContextMenuStrip m, Icon i, string t) { Menu = m; }
    public void TrayTip(string t) { Tip = t; }
    public string SettingsDir { get { return Dir; } }
    public string UserName { get { return "rev"; } }
    public IBinSource Bin { get { return B; } }
    public void Watch(Action c) { Changed = c; WatchCalls++; }
    public bool Ask(string q, string t) { Asked++; return Answer; }
    public void Open(string u) { Opened = u; }
    public void Dispose() { Disposed = true; }
    public int Hymns { get { int n = 0; foreach (byte[] w in Played) if (w.Length > 200000) n++; return n; } }
    public int Chimes { get { int n = 0; foreach (byte[] w in Played) if (w.Length < 100000) n++; return n; } }
}

static partial class Tests {
    static int dirs;
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

    class Rig {
        public FakeShell S = new FakeShell(); public App A;
        public Rig() { S.Dir = Path.Combine(root, "app" + (++dirs)); }
        public Rig Go() { A = new App(S, delegate { return clock; }); Ok(A.Start(), "starts"); return this; }
        public void Run(double sec) { for (double i = 0; i < sec - 1e-9; i += 0.1) { clock = clock.AddSeconds(0.1); A.Tick(); Application.DoEvents(); } }
        // Something lands in the Bin, the watcher says so, and time passes.
        public string Die(string path, long size) { string k = S.B.Add("C:\\", path, size, clock, clock.AddYears(-3)); S.Changed(); return k; }
        public void DieMany(int n, string dir) { for (int i = 0; i < n; i++) S.B.Add("C:\\", dir + "f" + i + ".txt", 100, clock, clock.AddDays(-5)); S.Changed(); }
        public void Gone(string what) {
            Ok(A.Ended && S.QuitHeld == 0 && S.Disposed, what + ": ended, key released");
            Application.DoEvents(); Ok(Application.OpenForms.Count == 0, what + ": no window left (" + Application.OpenForms.Count + ")");
        }
        public void Close() { if (!A.Ended) A.End(); Application.DoEvents(); }
    }

    static void LayoutTests() {
        FakeShell f = new FakeShell();
        foreach (Monitor m in f.Mons) {
            Size s = new Size((int)(340 * m.Scale), (int)(150 * m.Scale));
            Rectangle r = Layout.NoticeAt(m, s);
            Ok(m.Bounds.Contains(r), "notice inside monitor " + m.Bounds);
            Ok(r.Right == m.Bounds.Right - (int)(16 * m.Scale) && r.Bottom == m.Bounds.Bottom - (int)(56 * m.Scale), "notice corner on " + m.Bounds + ": " + r);
            Rectangle c = Layout.CenterIn(m, new Size(700, 900)); Ok(m.Bounds.Contains(c), "big window clamped inside " + m.Bounds);
        }
        Ok(Layout.Under(f.Mons, new Point(-500, 300)).Scale == 1f && Layout.Under(f.Mons, new Point(800, 300)).Scale == 1.25f && Layout.Under(f.Mons, new Point(9999, 9999)).Scale == 1.25f, "monitor under the mouse");

        // The windows themselves, built at both scales.
        foreach (float sc in new[] { 1f, 1.25f }) {
            NoticeWindow n = new NoticeWindow(App.Dept, "The Department of Bereavement regrets to inform you of the passing of " + Eulogy.Short(new string('w', 260), 60) + " (Text file, 3 years old, 48 KB). Services are being held now.", true, sc);
            Ok(n.TextFits && n.Width <= 340 * sc + 2 && n.HasButtons, "long notice fits at " + sc);
            Ok(n.AttendRect.Right <= n.ClientSize.Width && n.AttendRect.Bottom <= n.ClientSize.Height && n.AttendRect.X > 0, "buttons inside the notice");
            Snap(n, "notice_" + sc);
            n.Dispose();
            List<BinEntry> one = App.SampleDead(clock, 1), many = App.SampleDead(clock, 300);
            Service s1 = new Service(); s1.Dead = one; s1.Build(clock);
            Service s2 = new Service(); s2.Dead = many; s2.Build(clock);
            Ok(s2.Kind == ServiceKind.State && s2.Procession.Count == 51 && s2.Procession[50] == "and 250 others" && s2.Record.Names.Count == 51, "state procession capped");
            foreach (Service s in new[] { s1, s2 }) {
                FuneralWindow w = new FuneralWindow(s, sc, true, s == s2);
                Ok(w.ClientSize.Height <= 700 * sc && w.EulogyPx >= 10f, "funeral window size " + w.ClientSize + " font " + w.EulogyPx);
                Ok(w.Waiting == (s == s2), "organ waits only when asked");
                Snap(w, "funeral_" + (s == s2 ? "state_" : "") + sc);
                w.Dispose();
            }
        }
    }
    // Pictures of the windows for a person to look at (kept only when GRIEF_SNAPS is set).
    static void Snap(Form f, string name) {
        string dir = Environment.GetEnvironmentVariable("GRIEF_SNAPS"); if (string.IsNullOrEmpty(dir)) return;
        f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-30000, -30000); f.Show(); Application.DoEvents();
        FuneralWindow fw = f as FuneralWindow; if (fw != null) fw.Step(3f);
        using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(dir, name + ".png"), ImageFormat.Png); }
        f.Hide();
    }

    static void AppTests() {
        // Starting quietly: what is already in the Bin is not mourned.
        Rig r = new Rig(); r.S.B.Add("C:\\", @"C:\old.txt", 5, clock.AddDays(-2), clock.AddDays(-9)); r.Go();
        r.Run(31); Ok(r.A.Notice == null && r.S.Played.Count == 0, "old Bin contents ignored");
        Ok(r.S.Held == 1 && r.S.QuitHeld == 1 && r.S.Menu != null, "holds the Office key, tray shown");

        // One death: a notice after the burst settles, with a chime.
        r.Die(@"C:\Users\rev\Downloads\budget_v2.xlsx", 49152);
        r.Run(1.0); Ok(r.A.Notice == null, "waits for the burst to settle");
        r.Run(0.7); Ok(r.A.Notice != null && r.A.Notice.HasButtons && r.S.Chimes == 1, "notice shown with a chime");
        Ok(r.A.LastNotice.Contains("budget_v2.xlsx (Excel workbook, 3 years old, 48 KB)"), "notice text: " + r.A.LastNotice);
        Ok(r.A.Notice.Left < -20000, "notice kept off-screen in tests");
        // Ignored: a quiet service, with Doris.
        r.Run(12.5); Ok(r.A.Notice == null, "notice fades after 12 s");
        Ok(r.A.Book.Records.Count == 1 && r.A.Book.Records[0].Kind == "Quiet service" && r.A.Book.Records[0].Guests[0] == Eulogy.Ignored && r.A.Book.Records[0].Names[0] == "budget_v2.xlsx", "ignored: quiet service recorded");
        Ok(r.S.Tip.Contains("1 service held"), "tray counts services");

        // Flowers.
        r.Die(@"C:\Users\rev\Desktop\cat.jpg", 3000); r.Run(2);
        r.A.Notice.Press(1); r.Run(0.2); Ok(r.A.Notice != null && r.A.Notice.Wreath, "wreath shown");
        r.Run(2); Ok(r.A.Notice == null && r.A.Book.Records[1].Flowers == "rev" && r.A.Book.Records[1].Kind.Contains("flowers"), "flowers recorded");
        Ok(r.A.Book.Records.Count == 2, "flowers recorded once");

        // Attend: the funeral, with the organ.
        r.Die(@"C:\Users\rev\Documents\final.doc", 20000); r.Run(2);
        r.A.Notice.Press(0); r.Run(0.3);
        Ok(r.A.Notice == null && r.A.Funeral != null && r.S.Hymns == 1 && !r.A.Funeral.Waiting, "attend: funeral with hymn");
        Ok(r.A.Book.Records.Count == 3 && r.A.Book.Records[2].Kind == "Funeral" && r.A.Book.Records[2].Guests.Count == 2, "attended funeral recorded with two mourners");
        r.A.Funeral.Typed = "Gone too soon."; r.A.Funeral.DoSign();
        Ok(r.A.Book.Records[2].Guests.Count == 3 && r.A.Book.Records[2].Guests[2] == "rev: Gone too soon." && r.A.Funeral.GuestLines == 3, "guestbook signed");
        Ok(Book.Load(r.S.Dir).Records[2].Guests.Count == 3, "signature saved");
        // A death while the hymn plays: the notice is silent.
        int chimes = r.S.Chimes; r.Die(@"C:\x\y.txt", 5); r.Run(2);
        Ok(r.A.Notice != null && r.S.Chimes == chimes, "no chime over the hymn");
        r.A.Notice.Press(2); r.Run(0.2); Ok(r.A.Notice == null && r.A.Book.Records.Count == 4, "closing the notice is ignoring it");
        int stops = r.S.Stops; r.A.Funeral.Close(); r.Run(0.3);
        Ok(r.A.Funeral == null && r.S.Stops > stops, "closing the funeral stops the organ");

        // A burst becomes a joint service; then more arrive and it merges.
        r.Die(@"C:\Users\rev\Downloads\a.zip", 10); r.Die(@"C:\Users\rev\Downloads\b.zip", 10); r.Run(2);
        Ok(r.A.Notice != null && r.A.LastNotice.Contains("2 files") && r.A.LastNotice.Contains("joint"), "joint service");
        r.Die(@"C:\Users\rev\Downloads\c.zip", 10); r.Run(2);
        Ok(r.A.Notice != null && r.A.LastNotice.Contains("3 files"), "a later death joins the joint service");
        // Then a flood: it crosses into a state funeral, which opens on its own with the organ waiting.
        r.DieMany(60, @"C:\Users\rev\Downloads\"); r.Run(2);
        Ok(r.A.Notice == null && r.A.Funeral != null && r.A.Funeral.Svc.Kind == ServiceKind.State && r.A.Funeral.Waiting, "state funeral opens, organ waits");
        int hy = r.S.Hymns; Ok(hy == 1, "no organ yet");
        Ok(r.A.Funeral.Svc.Dead.Count == 63, "joint service folded into the state funeral");
        // The rest of the big delete arrives over the next scans and joins it.
        r.DieMany(40, @"C:\Users\rev\Downloads\more\"); r.Run(2);
        Ok(r.A.Funeral.Svc.Dead.Count == 103 && r.A.Waiting.Count == 0 && r.A.Notice == null, "stragglers join the open state funeral");
        r.A.Funeral.Begin(); r.Run(0.2); Ok(r.S.Hymns == 2 && !r.A.Funeral.Waiting, "Begin the service plays the long hymn");
        Ok(r.S.Played[r.S.Played.Count - 1].Length > 1500000, "the state hymn is the long one");
        r.A.Funeral.Close(); r.Run(0.3);

        // Miracles and interments wait their turn behind a notice.
        string k = r.Die(@"C:\Users\rev\Documents\back.txt", 7); r.Run(2);
        Ok(r.A.Notice != null && r.A.Notice.HasButtons, "death notice up");
        r.S.B.D["C:\\"][k].ItemThere = false; r.S.B.Back.Add(@"C:\Users\rev\Documents\back.txt"); r.S.Changed(); r.Run(2);
        Ok(r.A.Notice.HasButtons && r.A.Infos.Count == 1, "miracle queued behind the notice");
        r.A.Notice.Press(2); r.Run(0.3);
        Ok(r.A.Notice != null && !r.A.Notice.HasButtons && r.A.LastNotice.StartsWith("A miracle has occurred. back.txt has returned to Documents."), "then the miracle: " + r.A.LastNotice);
        r.Run(6.5); Ok(r.A.Notice == null, "miracle notice lasts 6 s");
        // Emptying the Bin.
        foreach (string d in new List<string>(r.S.B.D.Keys)) r.S.B.D[d].Clear();
        r.S.Changed(); r.Run(2);
        Ok(r.A.Notice != null && r.A.LastNotice.StartsWith("Interment complete.") && !r.A.LastNotice.Contains(" 1 file"), "emptying: interment " + r.A.LastNotice);
        r.Run(7);

        // A big Bin emptied over three scans: one interment notice that adds up.
        for (int i = 0; i < 30; i++) r.S.B.Add("C:\\", @"C:\Users\rev\Downloads\e" + i + ".txt", 1, clock, clock.AddDays(-3));
        r.S.Changed(); r.Run(2); r.Run(13);   // their notice comes and goes
        List<string> ks = new List<string>(r.S.B.D["C:\\"].Keys);
        for (int part = 0; part < 3; part++) { for (int i = part * 10; i < part * 10 + 10; i++) r.S.B.Remove("C:\\", ks[i]); r.S.Changed(); r.Run(2); }
        Ok(r.A.Notice != null && r.A.LastNotice == Eulogy.Interment(30) && r.A.Infos.Count == 0, "one interment notice for 30: " + r.A.LastNotice);
        r.Run(7); Ok(r.A.Notice == null, "and it goes");

        // The poll finds deaths even if the watcher missed them.
        r.S.B.Add("C:\\", @"C:\Users\rev\Desktop\missed.txt", 5, clock, clock.AddDays(-1)); r.Run(31);
        Ok(r.A.LastNotice.Contains("missed.txt"), "the 30 s poll catches what the watcher missed");
        r.Run(13);

        // Leave: the Office broadcast ends it, every window goes.
        r.A.Sample(true); r.Run(0.3); Ok(r.A.Funeral != null && r.A.Funeral.Svc.Sample, "sample state funeral");
        int before = r.A.Book.Records.Count; r.A.Funeral.Close(); r.Run(0.2); Ok(r.A.Book.Records.Count == before, "samples are not recorded");
        r.A.Sample(false); r.Run(0.3); Ok(r.A.Funeral != null && r.S.Hymns >= 3, "sample funeral plays the organ");
        SendMessage(r.A.HostHandle, 0xC0DE, IntPtr.Zero, IntPtr.Zero); r.Run(0.1);
        r.Gone("leave message");
        Ok(r.S.Broadcasts == 0, "a listener does not broadcast");

        // Ctrl+Alt+Q from the holder broadcasts.
        r = new Rig().Go(); SendMessage(r.A.HostHandle, 0x312, (IntPtr)95, IntPtr.Zero); r.Gone("Ctrl+Alt+Q"); Ok(r.S.Broadcasts == 1, "holder broadcasts leave");

        // Another Office program holds the key: listen, and take it over when it is free.
        r = new Rig(); r.S.QuitFree = false; r.S.OfficeHeld = true; r.Go();
        Ok(!r.A.Holder && r.S.Held == 0, "listener while another Office program holds the key");
        r.S.QuitFree = true; r.Run(5.2); Ok(r.A.Holder && r.S.Held == 1, "takes over the key within 5 s");
        r.Close();
        // A stranger holds the key: refuse to start.
        r = new Rig(); r.S.QuitFree = false; r.A = new App(r.S, delegate { return clock; });
        Ok(!r.A.Start() && r.A.Ended, "refuses to start without a way out"); Application.DoEvents();

        // Settings win.
        r = new Rig().Go(); r.A.Set.Notices = false;
        r.Die(@"C:\a.txt", 1); r.Run(2); Ok(r.A.Notice == null && r.A.Book.Records.Count == 1 && r.A.Book.Records[0].Kind == "Quiet service" && r.S.Played.Count == 0, "Notices off: recorded quietly, silently");
        r.DieMany(80, @"C:\big\"); r.Run(2); Ok(r.A.Funeral == null && r.A.Waiting.Count == 0 && r.A.Book.Records[1].Kind.StartsWith("Quiet service (state"), "Notices off: even a state funeral is quiet");
        foreach (string d in new List<string>(r.S.B.D.Keys)) r.S.B.D[d].Clear(); r.S.Changed(); r.Run(2);
        Ok(r.A.Notice == null && r.A.Infos.Count == 0, "Notices off: no interment notice either");
        r.A.Set.Notices = true; r.A.Set.Quiet = true;
        r.Die(@"C:\b.txt", 1); r.Run(2); r.A.Notice.Press(0); r.Run(0.3);
        Ok(r.A.Funeral != null && r.S.Hymns == 0 && r.S.Chimes == 1, "Quiet services: chime, but no organ");
        r.A.Funeral.Close(); r.Run(0.2);
        r.DieMany(60, @"C:\big2\"); r.Run(2); Ok(r.A.Funeral != null && !r.A.Funeral.Waiting, "Quiet services: no Begin button when there will be no organ");
        r.A.Funeral.Close(); r.Run(0.2);
        r.A.Set.Quiet = false; r.A.Set.Mute = true;
        r.Die(@"C:\c.txt", 1); r.Run(2); r.A.Notice.Press(0); r.Run(0.3);
        Ok(r.S.Played.Count == 1, "Mute: no sound at all");
        r.A.Funeral.Close(); r.Run(0.2); r.A.Set.Mute = false;
        // A full-screen app: ordinary services are quiet, a state funeral waits.
        r.S.Full = true; int recs = r.A.Book.Records.Count;
        r.Die(@"C:\d.txt", 1); r.Run(2); Ok(r.A.Notice == null && r.A.Book.Records.Count == recs + 1, "full screen: held quietly");
        r.DieMany(55, @"C:\big3\"); r.Run(2); Ok(r.A.Funeral == null && r.A.Waiting.Count == 1, "full screen: state funeral waits");
        r.DieMany(5, @"C:\big3\more\"); r.Run(2); Ok(r.A.Waiting.Count == 1 && r.A.Waiting[0].Dead.Count == 60, "and later arrivals join it");
        r.S.Full = false; r.Run(0.3); Ok(r.A.Funeral != null && r.A.Funeral.Svc.Dead.Count == 60 && r.A.Funeral.Waiting, "opens when the film ends");
        // A second state funeral while one is open: it waits its turn (after two minutes the first stops taking new arrivals).
        r.Run(121); r.DieMany(70, @"C:\big4\"); r.Run(2);
        Ok(r.A.Waiting.Count == 1 && r.A.Funeral.Svc.Dead.Count == 60, "second state funeral queued");
        r.A.Funeral.Close(); r.Run(0.3); Ok(r.A.Funeral != null && r.A.Funeral.Svc.Dead.Count == 70, "then opens");
        r.Close(); r.Gone("end");

        // Quitting with a notice up, or a state funeral waiting: both are recorded.
        r = new Rig().Go(); r.S.Full = true; r.DieMany(60, @"C:\big5\"); r.Run(2); r.S.Full = false;
        Ok(r.A.Waiting.Count == 1 && r.A.Funeral == null, "state funeral waiting behind a film");
        // Meanwhile (the film still on for the test's purposes) Notices is turned off: it is held quietly instead.
        r.S.Full = true; r.A.Set.Notices = false; r.Run(0.3);
        Ok(r.A.Waiting.Count == 0 && r.A.Book.Records.Count == 1 && r.A.Book.Records[0].Kind.StartsWith("Quiet service (state"), "Notices off: a waiting state funeral is held quietly");
        r.A.Set.Notices = true; r.S.Full = false;
        r.Die(@"C:\Users\rev\Desktop\last.txt", 5); r.Run(2); Ok(r.A.Notice != null, "notice up");
        r.A.End(); Application.DoEvents();
        Ok(Book.Load(r.S.Dir).Records.Count == 2 && Book.Load(r.S.Dir).Records[1].Names[0] == "last.txt", "quitting records the pending service");
        // A death while flowers are on their way: the wreath notice is not reshown.
        r = new Rig().Go(); r.Die(@"C:\f1.txt", 1); r.Run(2); r.A.Notice.Press(1); r.Run(0.2);
        r.Die(@"C:\f2.txt", 1); r.Run(1.7);
        Ok(r.A.Notice != null && r.A.LastNotice.Contains("f2.txt") && !r.A.LastNotice.Contains("f1.txt") && r.A.Infos.Count == 0, "flowers notice simply goes");
        r.Run(13); Ok(r.A.Notice == null && r.A.Book.Records.Count == 2, "both recorded once");
        // No chime while a service is open.
        r.A.Sample(false); r.Run(0.3); int ch = r.S.Chimes; r.Die(@"C:\f3.txt", 1); r.Run(2);
        Ok(r.A.Notice != null && r.S.Chimes == ch, "no chime during a funeral");
        // The notice stays on its own monitor when it grows.
        Point mon2 = new Point(-600, 300); r.S.Cur = new Point(800, 300); r.A.Funeral.Close(); r.Run(13);
        r.Die(@"C:\g1.txt", 1); r.Run(2); int x1 = r.A.Notice.Left; r.S.Cur = mon2; r.Die(@"C:\g2.txt", 1); r.Run(2);
        Ok(r.A.LastNotice.Contains("2 files") && x1 + 30000 >= 0 && r.A.Notice.Left + 30000 >= 0, "merged notice stays on the primary monitor (x " + (r.A.Notice.Left + 30000) + ")");
        r.Run(13);
        // Real deaths during the demo are not swallowed by its samples.
        r.A.RunDemo(); r.Run(0.3); r.Die(@"C:\real.txt", 1); r.Run(2);
        Ok(r.A.Notice != null && r.A.LastNotice.Contains("real.txt") && !r.A.LastNotice.Contains("2 files"), "real death replaces the sample notice");
        r.Run(29); int recs2 = r.A.Book.Records.Count; r.DieMany(3, @"C:\during\"); r.Run(2);
        Ok(r.A.Funeral == null || !r.A.Funeral.Svc.Dead.Exists(delegate(BinEntry e) { return e.Path.StartsWith(@"C:\during\"); }), "real deaths never join a sample state funeral");
        r.Close();
        Ok(r.A.Book.Records.Count >= recs2 + 1 && r.A.Book.Records.Exists(delegate(Record x) { return x.Names.Contains("real.txt"); }), "the real death is in the Book");

        // Tray menu and Forget.
        r = new Rig().Go(); r.Die(@"C:\e.txt", 1); r.Run(15);
        Ok(File.Exists(Path.Combine(r.S.Dir, "book.txt")), "book written");
        ToolStripItem mute = null; foreach (ToolStripItem i in r.S.Menu.Items) if (i.Text == "Mute") mute = i;
        mute.PerformClick(); Ok(r.A.Set.Mute && Settings.Load(r.S.Dir).Mute, "Mute from the tray is saved");
        foreach (ToolStripItem i in r.S.Menu.Items) if (i.Text == "Book of Remembrance...") i.PerformClick();
        Ok(r.A.BookWin != null && r.A.BookWin.ShownText.Contains("e.txt"), "Book window lists the service");
        r.S.Answer = false; r.A.Forget(); Ok(File.Exists(Path.Combine(r.S.Dir, "book.txt")), "Forget asks first");
        r.S.Answer = true; r.A.Forget(); Ok(!Directory.Exists(r.S.Dir) && r.A.Book.Records.Count == 0 && !r.A.Set.Mute && r.A.BookWin.ShownText.StartsWith("No services"), "Forget shreds the Book and settings");
        foreach (ToolStripItem i in r.S.Menu.Items) if (i.Text == "About the Department...") i.PerformClick();
        Ok(r.S.Opened == App.Repo, "About offers the catalog");
        // The demo runs through everything.
        r.A.RunDemo(); r.Run(0.3); Ok(r.A.Notice != null && r.A.Notice.HasButtons, "demo: notice");
        r.Run(14); Ok(r.A.LastNotice.Contains("4 files"), "demo: joint service");
        r.Run(15); Ok(r.A.Funeral != null && r.A.Funeral.Svc.Kind == ServiceKind.State, "demo: state funeral");
        r.Run(15); Ok(r.A.LastNotice.StartsWith("Interment") || r.A.LastNotice.StartsWith("A miracle"), "demo: miracle and interment");
        Ok(r.A.Book.Records.Count == 0, "demo records nothing");
        r.Close(); r.Gone("end after demo");
    }
}
