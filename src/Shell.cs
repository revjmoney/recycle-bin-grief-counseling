using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public class Monitor {
    public Rectangle Bounds; public float Scale = 1f;
    public Monitor(Rectangle b, float s) { Bounds = b; Scale = s; }
}

// Everything that touches the real PC. Tests use a fake. Nothing here changes a file in the Bin or a Windows setting.
public interface IShell : IDisposable {
    List<Monitor> Monitors();
    Point Cursor { get; }
    Point Offset { get; }                 // tests move every window far off-screen
    bool MayActivate { get; }             // tests never take focus from the person at the PC
    bool FullScreen(Monitor m);
    bool RegisterQuit(IntPtr h);
    void UnregisterQuit(IntPtr h);
    bool OfficeHolds();
    void HoldOffice();
    void BroadcastLeave();
    bool OfficeQuiet();                   // the Department of Quiet Hours (Office No. 7)
    int LeaveMessage { get; }
    void Play(byte[] wav);
    void StopSound();
    void ShowTray(ContextMenuStrip menu, Icon icon, string tip);
    void TrayTip(string tip);
    string SettingsDir { get; }
    string UserName { get; }
    IBinSource Bin { get; }
    void Watch(Action changed);           // start (or refresh, once a minute) the Bin watchers; changed may be called on any thread
    bool Ask(string question, string title);
    void Open(string url);
}

public class RealShell : IShell {
    public const string OfficeMutex = "Local\\OfficeOfUselessSoftware.QuitKey", OfficeLeave = "OfficeOfUselessSoftware.Leave";
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);

    NotifyIcon tray; SoundPlayer player; MemoryStream wav; Mutex office; readonly int leave;
    readonly RealBin bin = new RealBin(); BinWatchers watchers;

    public RealShell() { leave = RegisterWindowMessage(OfficeLeave); }
    public List<Monitor> Monitors() {
        List<Monitor> l = new List<Monitor>();
        foreach (Screen s in Screen.AllScreens) {
            float scale = 1f;
            try { uint dx, dy; if (GetDpiForMonitor(MonitorFromPoint(new Point(s.Bounds.X + s.Bounds.Width / 2, s.Bounds.Y + s.Bounds.Height / 2), 2), 0, out dx, out dy) == 0) scale = dx / 96f; } catch (Exception) { }
            l.Add(new Monitor(s.Bounds, scale));
        }
        return l;
    }
    public Point Cursor { get { return System.Windows.Forms.Cursor.Position; } }
    public Point Offset { get { return Point.Empty; } }
    public bool MayActivate { get { return true; } }
    // A real full-screen app on this monitor. Maximized windows fill the monitor when the taskbar auto-hides, so they never count.
    public bool FullScreen(Monitor m) {
        IntPtr h = GetForegroundWindow(); RECT r;
        if (h == IntPtr.Zero || IsZoomed(h) || !GetWindowRect(h, out r)) return false;
        StringBuilder c = new StringBuilder(64); GetClassName(h, c, 64); string n = c.ToString();
        if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n == "Shell_SecondaryTrayWnd" || n.StartsWith("XamlExplorerHost")) return false;
        Rectangle w = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
        return w.Contains(m.Bounds);
    }
    public bool RegisterQuit(IntPtr h) { return RegisterHotKey(h, 95, 0x4003, 0x51); }
    public void UnregisterQuit(IntPtr h) { UnregisterHotKey(h, 95); }
    public bool OfficeHolds() { Mutex m; if (Mutex.TryOpenExisting(OfficeMutex, out m)) { m.Dispose(); return true; } return false; }
    public void HoldOffice() { if (office == null) office = new Mutex(false, OfficeMutex); }
    public void BroadcastLeave() { PostMessage((IntPtr)0xFFFF, leave, IntPtr.Zero, IntPtr.Zero); }
    public int LeaveMessage { get { return leave; } }
    // Quiet Hours protocol v1 (see the catalog's docs/quiet-protocol.md): is the Department of Quiet Hours asking us to keep quiet?
    // Never keeps a handle and never creates one; any trouble means "not quiet".
    public bool OfficeQuiet() { return QuietName(@"Local\OfficeOfUselessSoftware.Quiet") || QuietName(@"Local\OfficeOfUselessSoftware.Quiet.GriefCounseling"); }
    static bool QuietName(string name) {
        System.Threading.Mutex m = null;
        try { return System.Threading.Mutex.TryOpenExisting(name, System.Security.AccessControl.MutexRights.Synchronize, out m); }
        catch (Exception) { return false; }
        finally { if (m != null) m.Dispose(); }
    }
    public void Play(byte[] d) {
        try { StopSound(); wav = new MemoryStream(d); player = new SoundPlayer(wav); player.Play(); } catch (Exception) { }
    }
    public void StopSound() { try { if (player != null) { player.Stop(); player.Dispose(); player = null; } } catch (Exception) { } }
    public void ShowTray(ContextMenuStrip menu, Icon icon, string tip) {
        if (tray == null) tray = new NotifyIcon();
        tray.Icon = icon; tray.Text = tip; tray.ContextMenuStrip = menu; tray.Visible = true;
    }
    public void TrayTip(string tip) { try { if (tray != null) tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip; } catch (Exception) { } }
    public string SettingsDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GriefCounseling"); } }
    public string UserName { get { try { return Environment.UserName; } catch (Exception) { return "a friend"; } } }
    public IBinSource Bin { get { return bin; } }
    public void Watch(Action changed) { if (watchers == null) watchers = new BinWatchers(bin, changed); watchers.Refresh(); }
    public bool Ask(string q, string title) { return MessageBox.Show(q, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; }
    public void Open(string url) { try { Process.Start(url); } catch (Exception) { } }
    public void Dispose() {
        StopSound();
        if (watchers != null) { watchers.Dispose(); watchers = null; }
        if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
        if (office != null) { office.Dispose(); office = null; }
    }
}
