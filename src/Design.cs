// FPS-Overlay-Setup, Design: Farben, Logo und eigene Bedienelemente. Nur fuer das Setup.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

static class Stil {
    public static bool Dunkel = true;
    public static Color Grund, Leiste, Karte, Rand, Text, Leise, Rille, Knopf, KnopfHell, Rot = Color.FromArgb(220, 60, 60);
    public static readonly Color Blau = Color.FromArgb(37, 99, 235), Tuerkis = Color.FromArgb(13, 184, 166);
    public static Color Akzent { get { return Dunkel ? Color.FromArgb(96, 165, 250) : Blau; } }
    static float faktor;
    public static float Faktor { get { if (faktor == 0) using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) faktor = g.DpiX / 96f; return faktor; } }
    public static int P(double x) { return (int)Math.Round(x * Faktor); }
    public static Font Schrift(float pt, bool fett) { return new Font(fett ? "Segoe UI Semibold" : "Segoe UI", pt); }
    public static readonly Font Normal = Schrift(10, false), Fett = Schrift(10, true), Klein = Schrift(9, false), Titel = Schrift(18, true), Gross = Schrift(24, true);

    public static void Waehle(string art) {
        if (SystemInformation.HighContrast) art = "hell";
        if (art == "auto") { object o = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1); Dunkel = o is int && (int)o == 0; }
        else Dunkel = art == "dunkel";
        if (Dunkel) { Grund = H(0x15181E); Leiste = H(0x101318); Karte = H(0x1F242C); Rand = H(0x323A46); Text = H(0xF1F5F9); Leise = H(0xA3AEBD); Rille = H(0x3B4554); Knopf = H(0x2D3541); KnopfHell = H(0x3A4453); }
        else { Grund = H(0xF4F6FA); Leiste = H(0xE8ECF3); Karte = H(0xFFFFFF); Rand = H(0xD5DBE5); Text = H(0x111827); Leise = H(0x55606F); Rille = H(0xC3CBD8); Knopf = H(0xE6EAF1); KnopfHell = H(0xD8DEE8); }
    }
    static Color H(int x) { return Color.FromArgb(255, x >> 16 & 255, x >> 8 & 255, x & 255); }

    public static GraphicsPath Rund(RectangleF r, float radius) {
        GraphicsPath p = new GraphicsPath(); float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height)); if (d < 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    public static void Fuelle(Graphics g, RectangleF r, float radius, Color c) { using (GraphicsPath p = Rund(r, radius)) using (Brush b = new SolidBrush(c)) g.FillPath(b, p); }
    public static void Linie(Graphics g, RectangleF r, float radius, Color c, float dicke) { using (GraphicsPath p = Rund(r, radius)) using (Pen s = new Pen(c, dicke)) g.DrawPath(s, p); }
    public static void Schreib(Graphics g, string t, Font f, Color c, Rectangle r, TextFormatFlags w) { TextRenderer.DrawText(g, t, f, r, c, w | TextFormatFlags.NoPrefix); }
    public static void Fein(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBicubic; }

    static Stream Datei(string n) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(n); }
    static Image logo; public static Image Logo { get { if (logo == null) logo = Image.FromStream(Datei("logo.png")); return logo; } }
    public static Icon Symbol(Size s) { using (Stream d = Datei("logo.ico")) return new Icon(d, s); }
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    public static Icon SymbolGrau(Size s) {
        using (Icon i = Symbol(s)) using (Bitmap a = i.ToBitmap()) using (Bitmap b = new Bitmap(a.Width, a.Height)) {
            using (Graphics g = Graphics.FromImage(b)) using (ImageAttributes x = new ImageAttributes()) {
                x.SetColorMatrix(new ColorMatrix(new float[][] { new float[] { .3f, .3f, .3f, 0, 0 }, new float[] { .59f, .59f, .59f, 0, 0 }, new float[] { .11f, .11f, .11f, 0, 0 }, new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }));
                g.DrawImage(a, new Rectangle(0, 0, b.Width, b.Height), 0, 0, a.Width, a.Height, GraphicsUnit.Pixel, x);
            }
            IntPtr h = b.GetHicon(); try { using (Icon n = Icon.FromHandle(h)) return (Icon)n.Clone(); } finally { DestroyIcon(h); }
        }
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int w, int g);
    public static void Rahmen(IntPtr h) { int d = Dunkel ? 1 : 0, r = 2, f = Leiste.R | Leiste.G << 8 | Leiste.B << 16; try { DwmSetWindowAttribute(h, 20, ref d, 4); DwmSetWindowAttribute(h, 33, ref r, 4); DwmSetWindowAttribute(h, 35, ref f, 4); } catch (DllNotFoundException) { } }
}

// Grundlage aller eigenen Bedienelemente: flimmerfrei, mit Maus und Tastatur
abstract class Teil : Control {
    protected bool Drauf, Gedrueckt;
    protected Teil() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true); BackColor = Color.Transparent; Font = Stil.Normal; TabStop = true; }
    protected override void OnMouseEnter(EventArgs e) { Drauf = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Drauf = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Gedrueckt = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Gedrueckt = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Gedrueckt = false; Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { AccessibleName = Text; Invalidate(); base.OnTextChanged(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { e.Handled = true; OnClick(EventArgs.Empty); } base.OnKeyDown(e); }
    protected void Fokus(Graphics g, float radius) { if (Focused && ShowFocusCues) Stil.Linie(g, new RectangleF(1, 1, Width - 3, Height - 3), radius, Stil.Akzent, Stil.P(2)); }
    protected Color Matt(Color c) { return Enabled ? c : Color.FromArgb(110, c); }
}

class Knopf : Teil {
    public int Art;                             // 0 normal, 1 Hauptknopf, 2 Gefahr
    public bool An, Pfeil;
    public Knopf(string t, int art) { t = Spr.T(t); Art = art; Text = t; AccessibleRole = AccessibleRole.PushButton; Cursor = Cursors.Hand; Size = new Size(TextRenderer.MeasureText(t, Stil.Normal).Width + Stil.P(30), Stil.P(36)); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; Stil.Fein(g); RectangleF r = new RectangleF(0, 0, Width, Height); float rad = Stil.P(9); Color s = Stil.Text;
        if (Art == 1 && Enabled || An) {
            using (GraphicsPath p = Stil.Rund(r, rad)) using (Brush b = new LinearGradientBrush(new RectangleF(-1, 0, Width + 2, Height), Drauf ? ControlPaint.Light(Stil.Blau, .3f) : Stil.Blau, Color.FromArgb(14, 116, 144), 0f)) g.FillPath(b, p);
            s = Color.White;
        } else if (Art == 2 && Enabled) { Stil.Fuelle(g, r, rad, Drauf ? ControlPaint.Light(Stil.Rot, .2f) : Stil.Rot); s = Color.White; }
        else Stil.Fuelle(g, r, rad, Gedrueckt || Drauf && Enabled ? Stil.KnopfHell : Stil.Knopf);
        Rectangle t = new Rectangle(Stil.P(Pfeil ? 14 : 4), 0, Width - Stil.P(Pfeil ? 42 : 8), Height);
        Stil.Schreib(g, Text, Font, Enabled ? s : Stil.Leise, t, (Pfeil ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        if (Pfeil) using (Pen q = new Pen(Stil.Leise, Stil.P(2))) { float x = Width - Stil.P(22), y = Height / 2f - Stil.P(2), w = Stil.P(5); g.DrawLines(q, new PointF[] { new PointF(x - w, y), new PointF(x, y + w), new PointF(x + w, y) }); }
        Fokus(g, rad);
    }
}

class NavKnopf : Teil {
    public bool An; readonly string zeichen; static readonly Font bild = new Font("Segoe MDL2 Assets", 12);
    public NavKnopf(string t, string z) { zeichen = z; Text = t; AccessibleRole = AccessibleRole.PageTab; Cursor = Cursors.Hand; }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; Stil.Fein(g); if (An || Drauf) Stil.Fuelle(g, new RectangleF(0, 0, Width, Height), Stil.P(9), An ? Stil.Karte : Stil.Knopf);
        if (An) Stil.Fuelle(g, new RectangleF(0, Height * .25f, Stil.P(4), Height * .5f), Stil.P(2), Stil.Akzent);
        Stil.Schreib(g, zeichen, bild, An ? Stil.Akzent : Stil.Leise, new Rectangle(Stil.P(12), 0, Stil.P(26), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        Stil.Schreib(g, Text, An ? Stil.Fett : Stil.Normal, Stil.Text, new Rectangle(Stil.P(46), 0, Width - Stil.P(50), Height), TextFormatFlags.VerticalCenter); Fokus(g, Stil.P(9));
    }
}

// Zeile mit Text, Erklaerung und Ein/Aus-Schalter
class Schalter : Teil {
    readonly string hinweis; bool an; public event Action Umgelegt;
    public bool An { get { return an; } set { an = value; Invalidate(); } }
    public Schalter(string t, string h) { t = Spr.T(t); h = Spr.T(h); hinweis = h; Text = t; AccessibleRole = AccessibleRole.CheckButton; AccessibleDescription = h; Cursor = Cursors.Hand; Height = Stil.P(h == "" ? 40 : 54); }
    protected override void OnClick(EventArgs e) { an = !an; Invalidate(); if (Umgelegt != null) Umgelegt(); base.OnClick(e); }
    protected override AccessibleObject CreateAccessibilityInstance() { return new Zugang(this); }
    class Zugang : ControlAccessibleObject {
        readonly Schalter s; public Zugang(Schalter x) : base(x) { s = x; }
        public override AccessibleStates State { get { return base.State | (s.an ? AccessibleStates.Checked : AccessibleStates.None); } }
        public override void DoDefaultAction() { s.OnClick(EventArgs.Empty); }
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; Stil.Fein(g); int w = Stil.P(44), h = Stil.P(24), x = Width - w - Stil.P(4), y = (Height - h) / 2, k = Stil.P(18), a = Stil.P(3);
        Stil.Schreib(g, Text, Stil.Normal, Enabled ? Stil.Text : Stil.Leise, new Rectangle(Stil.P(2), hinweis == "" ? 0 : Stil.P(5), x - Stil.P(12), hinweis == "" ? Height : Stil.P(23)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (hinweis != "") Stil.Schreib(g, hinweis, Stil.Klein, Stil.Leise, new Rectangle(Stil.P(2), Stil.P(27), x - Stil.P(12), Stil.P(22)), TextFormatFlags.EndEllipsis);
        Stil.Fuelle(g, new RectangleF(x, y, w, h), h / 2f, Matt(an ? Stil.Blau : Stil.Rille)); using (Brush b = new SolidBrush(Enabled ? Color.White : Stil.Dunkel ? Stil.Leise : Color.FromArgb(240, 242, 246))) g.FillEllipse(b, an ? x + w - k - a : x + a, y + a, k, k);
        Fokus(g, Stil.P(8));
    }
}

// Schieberegler; mit Mitte = Fuellung geht von der Mitte aus
class Schieber : Teil {
    public readonly double Min, Max, Schritt; public readonly bool Mitte; double wert; public event Action<double> Bewegt; public Func<double, string> Anzeige;
    public double Wert { get { return wert; } set { double w = Math.Max(Min, Math.Min(Max, value)); if (Math.Abs(w - wert) > 1e-9) { wert = w; Invalidate(); AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1); } } }
    public bool Zieht { get { return Gedrueckt; } }
    public Schieber(string name, double min, double max, double schritt, bool mitte) { Min = min; Max = max; Schritt = schritt; Mitte = mitte; Text = name; AccessibleRole = AccessibleRole.Slider; Cursor = Cursors.Hand; Height = Stil.P(38); wert = mitte ? 0 : min; }
    float Luft { get { return Stil.P(13); } }
    float X(double w) { return Luft + (float)((w - Min) / (Max - Min)) * (Width - 2 * Luft); }
    void Setze(double w) { w = Math.Max(Min, Math.Min(Max, Math.Round(w / Schritt) * Schritt)); if (Mitte && Math.Abs(w) < (Max - Min) * .012) w = 0; if (Math.Abs(w - wert) < 1e-9) return; Wert = w; if (Bewegt != null) Bewegt(wert); }
    void Maus(MouseEventArgs e) { if (Gedrueckt) Setze(Min + (e.X - Luft) / (Width - 2 * Luft) * (Max - Min)); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Maus(e); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Maus(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { if (Focused) { Setze(wert + Math.Sign(e.Delta) * Schritt * 2); ((HandledMouseEventArgs)e).Handled = true; } base.OnMouseWheel(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        double s = e.KeyCode == Keys.Left || e.KeyCode == Keys.Down ? -Schritt : e.KeyCode == Keys.Right || e.KeyCode == Keys.Up ? Schritt : e.KeyCode == Keys.PageUp ? 10 * Schritt : e.KeyCode == Keys.PageDown ? -10 * Schritt : 0;
        if (s != 0) { e.Handled = true; Setze(wert + s); } else base.OnKeyDown(e);
    }
    protected override AccessibleObject CreateAccessibilityInstance() { return new Zugang(this); }
    class Zugang : ControlAccessibleObject { readonly Schieber s; public Zugang(Schieber x) : base(x) { s = x; } public override string Value { get { double w = s.Wert; return s.Anzeige != null ? s.Anzeige(w) : w.ToString("0.#"); } set { } } }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; Stil.Fein(g); float m = Height / 2f, d = Stil.P(6), x = X(wert), v = Mitte ? X(0) : X(Min), k = Stil.P(Drauf || Gedrueckt ? 11 : 10);
        Stil.Fuelle(g, new RectangleF(Luft, m - d / 2, Width - 2 * Luft, d), d / 2, Matt(Stil.Rille));
        if (Mitte) Stil.Fuelle(g, new RectangleF(v - Stil.P(1), m - Stil.P(11), Stil.P(2), Stil.P(22)), 0, Stil.Leise);
        if (Math.Abs(x - v) > 1) { RectangleF r = new RectangleF(Math.Min(x, v), m - d / 2, Math.Abs(x - v), d); using (GraphicsPath p = Stil.Rund(r, d / 2)) using (Brush b = new LinearGradientBrush(new RectangleF(Luft - 1, 0, Width, Height), Matt(Stil.Blau), Matt(Stil.Tuerkis), 0f)) g.FillPath(b, p); }
        using (Brush b = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) g.FillEllipse(b, x - k, m - k + Stil.P(2), 2 * k, 2 * k);
        using (Brush b = new SolidBrush(Enabled ? Color.White : Stil.Dunkel ? Stil.Leise : Color.FromArgb(240, 242, 246))) g.FillEllipse(b, x - k, m - k, 2 * k, 2 * k); float i = Stil.P(5); if (Enabled) using (Brush b = new SolidBrush(Stil.Blau)) g.FillEllipse(b, x - i, m - i, 2 * i, 2 * i);
        Fokus(g, Stil.P(8));
    }
}

// Feld fuer ein Tastenkuerzel: anklicken, dann Tasten druecken
class TastenFeld : Teil {
    public int Taste; public event Action Geaendert; public bool Belegt;
    public TastenFeld(string name, int t) { Taste = t; Text = name; AccessibleRole = AccessibleRole.HotkeyField; Cursor = Cursors.Hand; Size = new Size(Stil.P(210), Stil.P(34)); }
    public static string Satz(int t) {
        if (t == 0) return "keine"; Keys k = (Keys)t, c = k & Keys.KeyCode; string s = "";
        if ((k & Keys.Control) != 0) s += "Strg + "; if ((k & Keys.Alt) != 0) s += "Alt + "; if ((k & Keys.Shift) != 0) s += "Umschalt + ";
        string n = c == Keys.Left ? "Pfeil links" : c == Keys.Right ? "Pfeil rechts" : c == Keys.Up ? "Pfeil hoch" : c == Keys.Down ? "Pfeil runter" : c >= Keys.D0 && c <= Keys.D9 ? ((char)('0' + (c - Keys.D0))).ToString() : c.ToString(); return s + n;
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (!Focused || (k & Keys.KeyCode) == Keys.Tab) return base.ProcessCmdKey(ref m, k);
        Keys c = k & Keys.KeyCode; if (c == Keys.Delete || c == Keys.Back) { Taste = 0; Fertig(); return true; }
        if (c == Keys.Escape) { Parent.Focus(); return true; }
        if (c == Keys.ControlKey || c == Keys.ShiftKey || c == Keys.Menu || c == Keys.LWin || c == Keys.RWin) return true;
        bool f = c >= Keys.F1 && c <= Keys.F24; if ((k & (Keys.Control | Keys.Alt)) == 0 && !f) { System.Media.SystemSounds.Beep.Play(); return true; }   // ohne Strg oder Alt wuerde die Taste ueberall fehlen
        Taste = (int)k; Fertig(); return true;
    }
    void Fertig() { Invalidate(); if (Geaendert != null) Geaendert(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; Stil.Fein(g); RectangleF r = new RectangleF(1, 1, Width - 3, Height - 3); Stil.Fuelle(g, r, Stil.P(8), Drauf ? Stil.KnopfHell : Stil.Knopf); if (Focused || Belegt) Stil.Linie(g, r, Stil.P(8), Belegt ? Stil.Rot : Stil.Akzent, Stil.P(2));
        Stil.Schreib(g, Satz(Taste) + (Belegt ? "  (belegt)" : ""), Stil.Normal, Enabled ? Stil.Text : Stil.Leise, ClientRectangle, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

// Karte: Kasten mit runden Ecken und Ueberschrift
class Karte : Panel {
    readonly string titel;
    public Karte(string t) { titel = t; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Stil.Karte; }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Stil.Grund); Stil.Fein(g); RectangleF r = new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f); Stil.Fuelle(g, r, Stil.P(12), Stil.Karte); Stil.Linie(g, r, Stil.P(12), Stil.Rand, 1);
        if (titel != "") Stil.Schreib(g, titel, Stil.Fett, Stil.Text, new Rectangle(Stil.P(18), Stil.P(13), Width - Stil.P(36), Stil.P(24)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
class Schild : Label { public Schild(string t, Font f, Color c) { t = Spr.T(t); Text = t; Font = f; ForeColor = c; BackColor = Color.Transparent; UseMnemonic = false; AutoSize = false; Height = Stil.P(24); TextAlign = ContentAlignment.MiddleLeft; } }

class MenueFarben : ProfessionalColorTable {
    public override Color ToolStripDropDownBackground { get { return Stil.Karte; } } public override Color ImageMarginGradientBegin { get { return Stil.Karte; } } public override Color ImageMarginGradientMiddle { get { return Stil.Karte; } } public override Color ImageMarginGradientEnd { get { return Stil.Karte; } }
    public override Color MenuBorder { get { return Stil.Rand; } } public override Color MenuItemBorder { get { return Stil.KnopfHell; } } public override Color MenuItemSelected { get { return Stil.KnopfHell; } } public override Color MenuItemSelectedGradientBegin { get { return Stil.KnopfHell; } } public override Color MenuItemSelectedGradientEnd { get { return Stil.KnopfHell; } }
    public override Color SeparatorDark { get { return Stil.Rand; } } public override Color SeparatorLight { get { return Stil.Karte; } } public override Color CheckBackground { get { return Stil.Knopf; } } public override Color CheckSelectedBackground { get { return Stil.Knopf; } } public override Color ButtonSelectedBorder { get { return Stil.Rand; } }
}
class MenueMaler : ToolStripProfessionalRenderer {
    public MenueMaler() : base(new MenueFarben()) { RoundedEdges = false; }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Stil.Text : Stil.Leise; base.OnRenderItemText(e); }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
        Rectangle r = e.ImageRectangle; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (Pen p = new Pen(Stil.Akzent, Stil.P(2))) e.Graphics.DrawLines(p, new PointF[] { new PointF(r.X + r.Width * .2f, r.Y + r.Height * .5f), new PointF(r.X + r.Width * .42f, r.Y + r.Height * .72f), new PointF(r.X + r.Width * .8f, r.Y + r.Height * .28f) });
    }
}
