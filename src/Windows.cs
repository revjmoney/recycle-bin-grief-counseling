using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Where windows go. Pure arithmetic, so tests can check it for Rev's two monitors.
public static class Layout {
    // Bottom-right of the monitor, 16 px in from the side and 56 px up, so an auto-hidden taskbar that pops up does not cover the buttons.
    public static Rectangle NoticeAt(Monitor m, Size s) {
        int x = m.Bounds.Right - s.Width - (int)(16 * m.Scale), y = m.Bounds.Bottom - s.Height - (int)(56 * m.Scale);
        return Clamp(new Rectangle(x, y, s.Width, s.Height), m.Bounds);
    }
    public static Rectangle CenterIn(Monitor m, Size s) {
        int w = Math.Min(s.Width, m.Bounds.Width), h = Math.Min(s.Height, m.Bounds.Height);
        return new Rectangle(m.Bounds.X + (m.Bounds.Width - w) / 2, m.Bounds.Y + (m.Bounds.Height - h) / 2, w, h);
    }
    public static Rectangle Clamp(Rectangle r, Rectangle b) {
        int w = Math.Min(r.Width, b.Width), h = Math.Min(r.Height, b.Height);
        return new Rectangle(Math.Max(b.X, Math.Min(r.X, b.Right - w)), Math.Max(b.Y, Math.Min(r.Y, b.Bottom - h)), w, h);
    }
    public static Monitor Under(List<Monitor> ms, Point p) {
        foreach (Monitor m in ms) if (m.Bounds.Contains(p)) return m;
        foreach (Monitor m in ms) if (m.Bounds.Contains(0, 0)) return m;
        return ms.Count > 0 ? ms[0] : new Monitor(new Rectangle(0, 0, 1024, 768), 1f);
    }
}

public static class Ink {
    public static readonly Color Card = Color.FromArgb(250, 248, 242), Black = Color.FromArgb(28, 26, 26), Gray = Color.FromArgb(110, 106, 100),
        Stone = Color.FromArgb(150, 150, 146), StoneDark = Color.FromArgb(108, 108, 104), Lily = Color.FromArgb(252, 252, 246), Leaf = Color.FromArgb(70, 110, 60),
        Button = Color.FromArgb(236, 232, 222), Plum = Color.FromArgb(70, 40, 60);
    public static Font Serif(float px, float scale, FontStyle st) { return new Font("Georgia", px * scale, st, GraphicsUnit.Pixel); }
    public static Font Sans(float px, float scale) { return new Font("Segoe UI", px * scale, FontStyle.Regular, GraphicsUnit.Pixel); }
    public static void Smooth(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; }
}

// The small black-edged notice. Never takes focus; only its own buttons respond.
public class NoticeWindow : Form {
    readonly string title, bodyText; string body; readonly bool buttons; readonly float sc;
    Rectangle attendR, flowersR, closeR; RectangleF bodyR; float bodyNeed; bool wreath; int hover = -1;
    public Action Attend, Flowers, Dismissed;
    public bool HasButtons { get { return buttons; } }
    public string Title { get { return title; } }
    public string Body { get { return body; } }
    public bool TextFits { get { return bodyNeed <= bodyR.Height + 1; } }
    public bool Wreath { get { return wreath; } }
    public DateTime Dies;
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get { CreateParams c = base.CreateParams; c.ExStyle |= 0x8 | 0x80 | 0x08000000; return c; }   // topmost, tool window, never activated
    }
    public NoticeWindow(string title, string text, bool withButtons, float scale) {
        this.title = title; bodyText = text; body = text; buttons = withButtons; sc = scale;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true; BackColor = Ink.Card; TopMost = true;
        Measure();
    }
    public void SetBody(string text) { body = text; Measure(); Invalidate(); }
    void Measure() {
        int w = (int)(340 * sc), pad = (int)(14 * sc), left = (int)(64 * sc);
        using (Font f = Ink.Serif(13.5f, sc, FontStyle.Regular)) using (Bitmap t = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(t))
            bodyNeed = g.MeasureString(body, f, w - left - pad).Height;
        int top = (int)(34 * sc), bh = buttons ? (int)(30 * sc) : 0;
        int h = Math.Max((int)(110 * sc), top + (int)Math.Ceiling(bodyNeed) + pad + bh + (buttons ? pad : 0));
        h = Math.Min(h, (int)(260 * sc));
        bodyR = new RectangleF(left, top, w - left - pad, h - top - pad - bh - (buttons ? pad : 0));
        int by = h - pad - bh, bw = (int)(96 * sc);
        attendR = new Rectangle(w - pad - bw * 2 - (int)(8 * sc) - (int)(14 * sc), by, bw, bh);
        flowersR = new Rectangle(w - pad - bw - (int)(14 * sc) + (int)(6 * sc), by, bw + (int)(8 * sc), bh);
        attendR.X = flowersR.X - bw - (int)(8 * sc);
        closeR = new Rectangle(w - (int)(24 * sc), (int)(6 * sc), (int)(18 * sc), (int)(18 * sc));
        Size sz = new Size(w, h);
        if (ClientSize != sz) ClientSize = sz;
    }
    public void ShowWreath() { wreath = true; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; Ink.Smooth(g); int w = ClientSize.Width, h = ClientSize.Height;
        g.Clear(Ink.Card);
        using (Pen p = new Pen(Ink.Black, Math.Max(1, 2 * sc))) g.DrawRectangle(p, 1, 1, w - 2, h - 2);
        // The mourning band across the top-left corner.
        using (SolidBrush b = new SolidBrush(Ink.Black)) {
            float s = 30 * sc; g.FillPolygon(b, new[] { new PointF(0, s), new PointF(s, 0), new PointF(s + 12 * sc, 0), new PointF(0, s + 12 * sc) });
        }
        Pictures.Lily(g, new RectangleF(14 * sc, 30 * sc, 40 * sc, 64 * sc));
        if (wreath) Pictures.Wreath(g, new RectangleF(8 * sc, 28 * sc, 52 * sc, 52 * sc));
        using (Font tf = Ink.Serif(12f, sc, FontStyle.Bold | FontStyle.Italic)) using (SolidBrush k = new SolidBrush(Ink.Plum))
            g.DrawString(title, tf, k, new RectangleF(48 * sc, 10 * sc, w - 80 * sc, 20 * sc), new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter });
        using (Font bf = Ink.Serif(13.5f, sc, FontStyle.Regular)) using (SolidBrush k = new SolidBrush(Ink.Black)) {
            StringFormat f = new StringFormat(); f.Trimming = StringTrimming.EllipsisWord;
            g.DrawString(body, bf, k, bodyR, f);
        }
        using (Pen p = new Pen(hover == 2 ? Ink.Black : Ink.Gray, Math.Max(1, 1.5f * sc))) {
            g.DrawLine(p, closeR.X + 4 * sc, closeR.Y + 4 * sc, closeR.Right - 4 * sc, closeR.Bottom - 4 * sc);
            g.DrawLine(p, closeR.Right - 4 * sc, closeR.Y + 4 * sc, closeR.X + 4 * sc, closeR.Bottom - 4 * sc);
        }
        if (buttons && !wreath) { Btn(g, attendR, "Attend", hover == 0); Btn(g, flowersR, "Send flowers", hover == 1); }
    }
    void Btn(Graphics g, Rectangle r, string t, bool hot) {
        using (SolidBrush b = new SolidBrush(hot ? Color.FromArgb(220, 214, 200) : Ink.Button)) g.FillRectangle(b, r);
        using (Pen p = new Pen(Ink.Black, Math.Max(1, sc))) g.DrawRectangle(p, r);
        using (Font f = Ink.Sans(13f, sc)) using (SolidBrush k = new SolidBrush(Ink.Black)) {
            StringFormat c = new StringFormat(); c.Alignment = StringAlignment.Center; c.LineAlignment = StringAlignment.Center;
            g.DrawString(t, f, k, r, c);
        }
    }
    int Hit(Point p) { if (buttons && !wreath && attendR.Contains(p)) return 0; if (buttons && !wreath && flowersR.Contains(p)) return 1; if (closeR.Contains(p)) return 2; return -1; }
    protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { if (hover != -1) { hover = -1; Invalidate(); } }
    protected override void OnMouseClick(MouseEventArgs e) { Press(Hit(e.Location)); }
    // 0 Attend, 1 Send flowers, 2 close. Tests press the same way.
    public void Press(int which) {
        Action a = which == 0 ? Attend : which == 1 ? Flowers : which == 2 ? Dismissed : null;
        if (a != null) a();
    }
    public Rectangle AttendRect { get { return attendR; } }
}

// The service itself: headstone, eulogy, guestbook. A state funeral adds the flag and the procession.
public class FuneralWindow : Form {
    public readonly Service Svc; readonly float sc; readonly bool quietOpen; readonly Timer anim = new Timer();
    readonly TextBox sign = new TextBox(); readonly Button signBtn = new Button(), closeBtn = new Button(), beginBtn = new Button();
    readonly List<string> guests = new List<string>();
    float flag, scroll; Rectangle stoneR, eulogyR, guestR, procR, flagR; float eulogyPx = 15f;
    public Action BeginService; public Action<string> Signed;
    bool waiting;
    public bool Waiting { get { return waiting; } }
    protected override bool ShowWithoutActivation { get { return quietOpen; } }

    public FuneralWindow(Service s, float scale, bool openQuietly, bool waitForOrgan) {
        Svc = s; sc = scale; quietOpen = openQuietly;
        bool state = s.Kind == ServiceKind.State;
        Text = state ? "A State Funeral" : "In Loving Memory";
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; MinimizeBox = true; StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; BackColor = Ink.Card; KeyPreview = true; ShowIcon = false;
        int w = (int)(560 * sc), pad = (int)(20 * sc);
        stoneR = new Rectangle(w / 2 - (int)(120 * sc), (int)(70 * sc), (int)(240 * sc), (int)(170 * sc));
        flagR = new Rectangle(pad, (int)(64 * sc), (int)(90 * sc), (int)(180 * sc));
        int y = stoneR.Bottom + (int)(12 * sc);
        if (state) { procR = new Rectangle(0, y, w, (int)(34 * sc)); y = procR.Bottom + (int)(8 * sc); }
        eulogyR = new Rectangle(pad, y, w - pad * 2, (int)(170 * sc)); y = eulogyR.Bottom + (int)(10 * sc);
        guestR = new Rectangle(pad, y, w - pad * 2, (int)(116 * sc)); y = guestR.Bottom + (int)(8 * sc);
        int bh = (int)(30 * sc);
        Font ui = Ink.Sans(13f, sc);
        sign.Font = ui; sign.MaxLength = Book.GuestMax; sign.Bounds = new Rectangle(pad, y, w - pad * 2 - (int)(96 * sc), bh);
        signBtn.Font = ui; signBtn.Text = "Sign"; signBtn.Bounds = new Rectangle(w - pad - (int)(88 * sc), y, (int)(88 * sc), bh);
        y += bh + (int)(12 * sc);
        closeBtn.Font = ui; closeBtn.Text = "Close"; closeBtn.Bounds = new Rectangle(w - pad - (int)(110 * sc), y, (int)(110 * sc), bh);
        beginBtn.Font = ui; beginBtn.Text = "Begin the service"; beginBtn.Bounds = new Rectangle(pad, y, (int)(170 * sc), bh); beginBtn.Visible = waitForOrgan; waiting = waitForOrgan;
        ClientSize = new Size(w, y + bh + pad);
        foreach (Button b in new[] { signBtn, closeBtn, beginBtn }) { b.FlatStyle = FlatStyle.System; b.UseVisualStyleBackColor = true; }
        Controls.Add(sign); Controls.Add(signBtn); Controls.Add(closeBtn); Controls.Add(beginBtn);
        AcceptButton = signBtn; CancelButton = closeBtn;
        signBtn.Click += delegate { DoSign(); };
        closeBtn.Click += delegate { Close(); };
        beginBtn.Click += delegate { Begin(); };
        guests.AddRange(s.Record.Guests);
        FitEulogy();
        if (state) { anim.Interval = 40; anim.Tick += delegate { Step(0.04f); }; anim.Start(); }
        Activated += delegate { if (sign.CanFocus) sign.Focus(); };
    }
    public void Begin() { if (!waiting) return; waiting = false; beginBtn.Visible = false; if (BeginService != null) BeginService(); }
    public void DoSign() { string t = sign.Text; if (Signed != null) Signed(t); sign.Text = ""; }
    public void AddGuest(string line) { guests.Add(line); Invalidate(guestR); }
    public string Typed { get { return sign.Text; } set { sign.Text = value; } }
    public int GuestLines { get { return guests.Count; } }
    public float EulogyPx { get { return eulogyPx; } }
    // The procession and the flag, a frame at a time.
    public void Step(float secs) {
        if (flag < 1) { flag = Math.Min(1, flag + secs / 4f); Invalidate(flagR); }
        scroll += secs * 60 * sc; Invalidate(procR);
    }
    // The service grew (a big delete still arriving): measure again and repaint.
    public void Refit() { FitEulogy(); Invalidate(); }
    void FitEulogy() {
        using (Bitmap t = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(t))
            for (eulogyPx = 15f; eulogyPx > 10f; eulogyPx -= 0.5f)
                using (Font f = Ink.Serif(eulogyPx, sc, FontStyle.Regular)) if (g.MeasureString(Svc.Eulogy, f, eulogyR.Width).Height <= eulogyR.Height) break;
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape) { Close(); return true; } return base.ProcessCmdKey(ref m, k); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; Ink.Smooth(g); int w = ClientSize.Width; bool state = Svc.Kind == ServiceKind.State;
        StringFormat c = new StringFormat(); c.Alignment = StringAlignment.Center; c.Trimming = StringTrimming.EllipsisCharacter;
        using (Font f = Ink.Serif(26f, sc, FontStyle.Italic)) using (SolidBrush k = new SolidBrush(Ink.Black)) g.DrawString(state ? "A State Funeral" : "In Loving Memory", f, k, new RectangleF(0, 12 * sc, w, 36 * sc), c);
        using (Font f = Ink.Sans(11.5f, sc)) using (SolidBrush k = new SolidBrush(Ink.Gray)) g.DrawString("Department of Bereavement, Service No. " + Svc.Number.ToString("0000"), f, k, new RectangleF(0, 46 * sc, w, 18 * sc), c);
        Pictures.Headstone(g, stoneR, Svc.Headline, Svc.Subline, Svc.Dates, sc);
        Pictures.Lily(g, new RectangleF(stoneR.Right + 24 * sc, stoneR.Bottom - 110 * sc, 60 * sc, 100 * sc));
        if (state) Pictures.Flag(g, flagR, flag, sc);
        else Pictures.Lily(g, new RectangleF(stoneR.X - 84 * sc, stoneR.Bottom - 110 * sc, 60 * sc, 100 * sc));
        if (state) {
            using (SolidBrush b = new SolidBrush(Ink.Black)) g.FillRectangle(b, procR);
            g.SetClip(procR);
            using (Font f = Ink.Serif(14f, sc, FontStyle.Italic)) using (SolidBrush k = new SolidBrush(Color.FromArgb(235, 230, 215))) {
                string line = "In procession:   " + string.Join("   †   ", Svc.Procession.ToArray()) + "        ";
                float lw = g.MeasureString(line, f).Width, x = w - (scroll % (lw + w));
                g.DrawString(line, f, k, x, procR.Y + (procR.Height - f.Height) / 2f);
            }
            g.ResetClip();
        }
        using (Font f = Ink.Serif(eulogyPx, sc, FontStyle.Regular)) using (SolidBrush k = new SolidBrush(Ink.Black)) {
            StringFormat j = new StringFormat(); j.Trimming = StringTrimming.EllipsisWord;
            g.DrawString(Svc.Eulogy, f, k, eulogyR, j);
        }
        using (Pen p = new Pen(Ink.Stone, Math.Max(1, sc))) g.DrawLine(p, guestR.X, guestR.Y, guestR.Right, guestR.Y);
        using (Font h = Ink.Serif(13f, sc, FontStyle.Bold | FontStyle.Italic)) using (SolidBrush k = new SolidBrush(Ink.Plum)) g.DrawString("Guestbook", h, k, guestR.X, guestR.Y + 4 * sc);
        using (Font f = Ink.Sans(12.5f, sc)) using (SolidBrush k = new SolidBrush(Ink.Black)) {
            StringFormat one = new StringFormat(StringFormatFlags.NoWrap); one.Trimming = StringTrimming.EllipsisCharacter;
            float lh = 18 * sc, y0 = guestR.Y + 26 * sc; int fit = (int)((guestR.Bottom - y0) / lh), first = Math.Max(0, guests.Count - fit);
            for (int i = first; i < guests.Count; i++) g.DrawString(guests[i], f, k, new RectangleF(guestR.X, y0 + (i - first) * lh, guestR.Width, lh), one);
        }
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { anim.Stop(); anim.Dispose(); base.OnFormClosed(e); }
    [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr h, bool invert);
    public void Flash() { try { FlashWindow(Handle, true); } catch (Exception) { } }
}

// The Book of Remembrance, read only, newest first.
public class BookWindow : Form {
    readonly TextBox text = new TextBox(); readonly Button clear = new Button(), close = new Button();
    public Action ClearAsked;
    public BookWindow(Book b, float sc) {
        Text = "Book of Remembrance"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None; ShowIcon = false; BackColor = Ink.Card; KeyPreview = true;
        int w = (int)(520 * sc), h = (int)(520 * sc), pad = (int)(14 * sc), bh = (int)(30 * sc);
        ClientSize = new Size(w, h);
        text.Multiline = true; text.ReadOnly = true; text.ScrollBars = ScrollBars.Vertical; text.BackColor = Color.White;
        text.Font = Ink.Serif(13f, sc, FontStyle.Regular); text.Bounds = new Rectangle(pad, pad, w - pad * 2, h - pad * 3 - bh);
        clear.Text = "Clear the Book"; close.Text = "Close";
        foreach (Button x in new[] { clear, close }) { x.Font = Ink.Sans(13f, sc); x.FlatStyle = FlatStyle.System; }
        clear.Bounds = new Rectangle(pad, h - pad - bh, (int)(140 * sc), bh); close.Bounds = new Rectangle(w - pad - (int)(110 * sc), h - pad - bh, (int)(110 * sc), bh);
        Controls.Add(text); Controls.Add(clear); Controls.Add(close); CancelButton = close;
        clear.Click += delegate { if (ClearAsked != null) ClearAsked(); };
        close.Click += delegate { Close(); };
        Fill(b);
    }
    public void Fill(Book b) {
        List<string> l = new List<string>();
        if (b.Records.Count == 0) l.Add("No services have been held. The Department is ready when you are.");
        for (int i = b.Records.Count - 1; i >= 0; i--) {
            Record r = b.Records[i];
            l.Add(r.When.ToString("d MMMM yyyy, h:mm tt") + ": " + r.Kind);
            int shown = 0; foreach (string n in r.Names) { if (shown++ == 12) { l.Add("    and " + (r.Names.Count - 12) + " others"); break; } l.Add("    " + n); }
            if (r.Closing.Length > 0) l.Add("    \"" + r.Closing + "\"");
            if (r.Flowers != null) l.Add("    Flowers sent by " + r.Flowers);
            foreach (string g in r.Guests) l.Add("    " + g);
            l.Add("");
        }
        text.Text = string.Join("\r\n", l.ToArray()); text.SelectionStart = 0;
    }
    public string ShownText { get { return text.Text; } }
}

public static class Pictures {
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    // A small gray headstone.
    public static Icon TrayIcon() {
        using (Bitmap b = new Bitmap(16, 16)) {
            using (Graphics g = Graphics.FromImage(b)) {
                g.Clear(Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath p = Tomb(new RectangleF(3, 1, 10, 13))) { g.FillPath(Brushes.Gainsboro, p); g.DrawPath(Pens.DimGray, p); }
                g.FillRectangle(Brushes.DimGray, 7, 4, 2, 6); g.FillRectangle(Brushes.DimGray, 5, 6, 6, 2);
                g.FillRectangle(Brushes.DarkOliveGreen, 1, 14, 14, 2);
            }
            IntPtr h = b.GetHicon();
            try { using (Icon i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); }
        }
    }
    static GraphicsPath Tomb(RectangleF r) {
        GraphicsPath p = new GraphicsPath(); float d = r.Width;
        p.AddArc(r.X, r.Y, d, d, 180, 180); p.AddLine(r.Right, r.Y + d / 2, r.Right, r.Bottom); p.AddLine(r.Right, r.Bottom, r.X, r.Bottom); p.CloseFigure();
        return p;
    }
    public static void Headstone(Graphics g, Rectangle r, string name, string sub, string dates, float sc) {
        using (GraphicsPath p = Tomb(r)) {
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(178, 178, 172), Ink.StoneDark, 90f)) g.FillPath(b, p);
            using (Pen pen = new Pen(Color.FromArgb(80, 80, 76), Math.Max(1, 2 * sc))) g.DrawPath(pen, p);
        }
        using (SolidBrush grass = new SolidBrush(Ink.Leaf)) g.FillRectangle(grass, r.X - 30 * sc, r.Bottom - 4 * sc, r.Width + 60 * sc, 8 * sc);
        StringFormat c = new StringFormat(StringFormatFlags.NoWrap); c.Alignment = StringAlignment.Center; c.Trimming = StringTrimming.EllipsisCharacter;
        using (SolidBrush k = new SolidBrush(Color.FromArgb(40, 40, 38))) {
            float cx = r.X + r.Width * 0.1f, cw = r.Width * 0.8f;
            using (Font f = Ink.Serif(13f, sc, FontStyle.Italic)) g.DrawString("Here lies", f, k, new RectangleF(cx, r.Y + r.Height * 0.30f, cw, 18 * sc), c);
            using (Font f = Ink.Serif(16f, sc, FontStyle.Bold)) g.DrawString(name, f, k, new RectangleF(cx, r.Y + r.Height * 0.44f, cw, 22 * sc), c);
            using (Font f = Ink.Serif(12f, sc, FontStyle.Regular)) {
                g.DrawString(sub, f, k, new RectangleF(cx, r.Y + r.Height * 0.62f, cw, 18 * sc), c);
                g.DrawString(dates, f, k, new RectangleF(cx, r.Y + r.Height * 0.76f, cw, 18 * sc), c);
            }
        }
    }
    // A white lily on a green stem.
    public static void Lily(Graphics g, RectangleF r) {
        float cx = r.X + r.Width / 2, top = r.Y + r.Height * 0.12f, s = r.Width;
        using (Pen stem = new Pen(Ink.Leaf, Math.Max(1, s * 0.05f))) g.DrawBezier(stem, cx, r.Bottom, cx - s * 0.1f, r.Bottom - r.Height * 0.4f, cx + s * 0.08f, top + r.Height * 0.4f, cx, top + s * 0.35f);
        using (SolidBrush leaf = new SolidBrush(Ink.Leaf)) g.FillEllipse(leaf, cx - s * 0.32f, r.Bottom - r.Height * 0.38f, s * 0.3f, s * 0.12f);
        using (SolidBrush pet = new SolidBrush(Ink.Lily)) using (Pen edge = new Pen(Color.FromArgb(160, 160, 150), Math.Max(1, s * 0.02f))) {
            for (int i = 0; i < 5; i++) {
                double a = -Math.PI / 2 + (i - 2) * 0.55;
                using (GraphicsPath p = new GraphicsPath()) {
                    float px = cx + (float)Math.Cos(a) * s * 0.42f, py = top + s * 0.3f + (float)Math.Sin(a) * s * 0.42f;
                    p.AddBezier(cx, top + s * 0.35f, cx + (float)Math.Cos(a - 0.5) * s * 0.3f, top + s * 0.3f + (float)Math.Sin(a - 0.5) * s * 0.3f, px, py, px, py);
                    p.AddBezier(px, py, px, py, cx + (float)Math.Cos(a + 0.5) * s * 0.3f, top + s * 0.3f + (float)Math.Sin(a + 0.5) * s * 0.3f, cx, top + s * 0.35f);
                    g.FillPath(pet, p); g.DrawPath(edge, p);
                }
            }
        }
        using (SolidBrush y = new SolidBrush(Color.FromArgb(214, 170, 60))) g.FillEllipse(y, cx - s * 0.05f, top + s * 0.25f, s * 0.1f, s * 0.1f);
    }
    public static void Wreath(Graphics g, RectangleF r) {
        using (Pen p = new Pen(Ink.Leaf, r.Width * 0.16f)) g.DrawEllipse(p, r.X + r.Width * 0.12f, r.Y + r.Height * 0.12f, r.Width * 0.76f, r.Height * 0.76f);
        using (SolidBrush red = new SolidBrush(Color.FromArgb(170, 30, 40)))
            for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; g.FillEllipse(red, r.X + r.Width / 2 + (float)Math.Cos(a) * r.Width * 0.38f - r.Width * 0.06f, r.Y + r.Height / 2 + (float)Math.Sin(a) * r.Height * 0.38f - r.Height * 0.06f, r.Width * 0.12f, r.Height * 0.12f); }
    }
    // The flag goes from the top of the pole to half mast as lowered goes from 0 to 1.
    public static void Flag(Graphics g, Rectangle r, float lowered, float sc) {
        float poleX = r.X + 10 * sc, top = r.Y + 6 * sc, bottom = r.Bottom, half = top + (bottom - top) * 0.45f, y = top + (half - top) * lowered;
        using (SolidBrush pole = new SolidBrush(Color.FromArgb(90, 80, 70))) g.FillRectangle(pole, poleX, top, 4 * sc, bottom - top);
        using (SolidBrush ball = new SolidBrush(Color.FromArgb(190, 160, 70))) g.FillEllipse(ball, poleX - 3 * sc, top - 8 * sc, 10 * sc, 10 * sc);
        RectangleF f = new RectangleF(poleX + 4 * sc, y, 64 * sc, 40 * sc);
        using (SolidBrush cloth = new SolidBrush(Ink.Black)) g.FillRectangle(cloth, f);
        using (SolidBrush band = new SolidBrush(Color.FromArgb(240, 236, 224))) g.FillRectangle(band, f.X, f.Y + f.Height * 0.42f, f.Width, f.Height * 0.16f);
    }
}
