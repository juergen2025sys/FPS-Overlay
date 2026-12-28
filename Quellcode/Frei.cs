// FPS-Overlay: freie Designs. Jedes Teil hat seinen eigenen Platz auf einer gedachten Flaeche von 1920 x 1080.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class Teil {
    public string Art = "wert";                 // wert, text, flaeche, kerne
    public string Aussehen = "zahl";            // zahl, balken, ring, verlauf
    public string Quelle = "", Name = "", Farbe = "#76E04B", WertFarbe = "", Schrift = "", Seite = "links";       // Seite: links, mitte, rechts
    public double X, Y, B = 200, H = 40, Warn, Rot; public int Deck = 100, Ecken = 10; public bool OhneName; public Teil Mit(string q) { Teil t = (Teil)MemberwiseClone(); t.Quelle = q; return t; }
}

static partial class Frei {
    public const double BB = 1920, BH = 1080; public const int Hoechst = 100;
    static readonly string[] MehrArten = Mehr(); static string[] Mehr() { List<string> l = new List<string>(); MehrArtenDazu(l); return l.ToArray(); }       // eine weitere Datei kann eigene Bilder und Designs mitbringen
    static partial void MehrArtenDazu(List<string> l); static partial void MehrMalen(DrawingContext d, Lage L, Teil t, Rect r); static partial void MehrVorlagen(List<Profil> l);
    static readonly string[] Arten = { "wert", "text", "flaeche", "kerne" }, Bilder = new[] { "zahl", "balken", "ring", "tacho", "bogen", "nadel", "punkte", "verlauf", "halb", "tank", "kugel", "radar", "saeule", "wabe", "raute", "voll", "thermo", "akku", "schraeg", "fein", "chrono", "strom", "welle", "strich", "skala", "kranz", "glas", "linie", "eq", "orbit", "radio", "raster" }.Concat(MehrArten).ToArray(), Neu = { "halb", "tank", "kugel", "radar", "saeule", "wabe", "raute", "voll", "thermo", "akku", "schraeg" }, Rund = { "ring", "tacho", "bogen", "nadel", "punkte" }, Seiten = { "links", "mitte", "rechts" };
    static double Z(double x, double a, double b) => double.IsNaN(x) || double.IsInfinity(x) ? a : Math.Max(a, Math.Min(b, x));
    static string Kurz(string t, int n) { t = (t ?? "").Trim(); return t.Length > n ? t.Substring(0, n) : t; }
    public static void Pruefe(Profil p) {
        p.Teile = (p.Teile ?? new List<Teil>()).Where(t => t != null).Take(Hoechst).ToList();
        foreach (Teil t in p.Teile) {
            if (!Arten.Contains(t.Art)) t.Art = "text"; if (!Bilder.Contains(t.Aussehen)) t.Aussehen = "zahl"; if (!Seiten.Contains(t.Seite)) t.Seite = "links"; t.Quelle = Kurz(t.Quelle, 200); t.Name = Kurz(t.Name, 60); t.Schrift = Kurz(t.Schrift, 60); t.Farbe = Speicher.Farbe(t.Farbe, "#76E04B"); t.WertFarbe = Speicher.Farbe(t.WertFarbe, "");
            bool haar = t.Aussehen == "linie"; t.B = Z(t.B, haar ? 1 : 12, BB); t.H = Z(t.H, haar ? 1 : 10, BH); t.X = Z(t.X, 0, BB - t.B); t.Y = Z(t.Y, 0, BH - t.H); t.Warn = Z(t.Warn, 0, 1e6); t.Rot = Z(t.Rot, 0, 1e6); t.Deck = (int)Z(t.Deck, 5, 100); t.Ecken = (int)Z(t.Ecken, 0, 120);
        }
    }

    // ---------- Zeichnen ----------
    static CultureInfo De => Spr.Kultur; const string GELB = "#FFB020", ROT = "#FF4D4F";
    static readonly Dictionary<string, Typeface> saetze = new Dictionary<string, Typeface>();
    // fertig gesetzte Texte und ihre Umrisse aufheben, das spart beim Zeichnen die meiste Zeit
    static readonly Dictionary<(string, double, string, string, double), FormattedText> texte = new Dictionary<(string, double, string, string, double), FormattedText>(); static readonly Dictionary<FormattedText, Drawing> umrisse = new Dictionary<FormattedText, Drawing>();
    static FormattedText T(string t, double pt, string farbe, Profil p, Teil x, double dpi) { t = Spr.T(t);
        string s = x.Schrift != "" ? x.Schrift : p.Schrift; pt = Math.Max(1, Math.Round(pt, 2)); var schl = (t, pt, farbe, s, dpi); FormattedText fertig; if (texte.TryGetValue(schl, out fertig)) return fertig; if (texte.Count > 4000) { texte.Clear(); umrisse.Clear(); } Typeface f; if (!saetze.TryGetValue(s, out f)) saetze[s] = f = new Typeface(new FontFamily(s + ", Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        return texte[schl] = new FormattedText(t, De, FlowDirection.LeftToRight, f, pt, Farb.Pinsel(farbe), null, TextFormattingMode.Ideal, dpi);
    }
    // immer mit dunklem Umriss, damit es auch ohne Hintergrund lesbar bleibt
    static void Schreib(DrawingContext d, FormattedText t, double x, double y) { Drawing u; if (!umrisse.TryGetValue(t, out u)) { DrawingGroup g = new DrawingGroup(); using (DrawingContext c = g.Open()) { c.DrawGeometry(null, new Pen(Farb.Pinsel("#000000", .8), Math.Max(.6, Math.Min(6, t.Height * .1))) { LineJoin = PenLineJoin.Round }, t.BuildGeometry(new Point())); c.DrawText(t, new Point()); } g.Freeze(); umrisse[t] = u = g; } TranslateTransform v = new TranslateTransform(x, y); v.Freeze(); d.PushTransform(v); d.DrawDrawing(u); d.Pop(); }
    static double Platz(string seite, double x, double breit, double w) => seite == "rechts" ? x + breit - w : seite == "mitte" ? x + (breit - w) / 2 : x;
    static string Muster(string t) { string m = new string(t.Select(c => char.IsDigit(c) ? '0' : c).ToArray()); return m.All(char.IsDigit) && m.Length < 3 ? "000" : m; }
    public static string Titel(Lage L, Teil t) => t.Name != "" ? t.Name : L.NameVon(t.Quelle);
    // wie voll Balken und Ring sind
    static double Anteil(Lage L, string q, string einheit, double v) => Weich(q, Voller(L, q, einheit, v));
    // Fuellung gleitet zum neuen Wert, statt zu springen
    class Gleit { public double W; public int Zeit; }
    static readonly Dictionary<string, Gleit> gleiter = new Dictionary<string, Gleit>();
    static double Weich(string q, double ziel) { Gleit g; int j = Environment.TickCount; if (!gleiter.TryGetValue(q, out g)) { if (gleiter.Count > 300) gleiter.Clear(); gleiter[q] = g = new Gleit { W = ziel, Zeit = j }; return ziel; } int ms = j - g.Zeit; g.Zeit = j; g.W = ms < 0 || ms > 400 ? ziel : g.W + (ziel - g.W) * (1 - Math.Exp(-ms / 180.0)); return g.W; }
    static double Voller(Lage L, string q, string einheit, double v) {
        string t, e; double? w; if (q == "ram.belegt" && L.Hole("ram.prozent", -1, out t, out e, out w) || Katalog.Ohne(q) == "gpu.vram" && L.Hole("gpu.vramp" + q.Substring(8), -1, out t, out e, out w)) return Z((w ?? 0) / 100, 0, 1);
        double voll = Voll(q, einheit); return Z(v / voll, 0, 1);
    }
    static double Voll(string q, string e) { switch (e) { case "%": case "°C": return 100; case "FPS": return 200; case "MHz": return 6000; case "MT/s": return 8000; case "W": return q.StartsWith("gpu") ? 600 : 200; case "V": return 1.5; case "ms": return q == "ping" ? 100 : 33; case "U/min": return 3000; case "MB/s": return 7000; case "Mbit/s": return 1000; case "GB": return 64; case "MB": return 24000; case "l/h": return 300; default: return 100; } }
    class Spur { public readonly List<double> W = new List<double>(); public int Zuletzt = Environment.TickCount - 10000; }
    static readonly Dictionary<string, Spur> spuren = new Dictionary<string, Spur>();
    static List<double> Verlauf(string q, double? v) { Spur s; if (!spuren.TryGetValue(q, out s)) { if (spuren.Count > 200) spuren.Clear(); spuren[q] = s = new Spur(); } int j = Environment.TickCount; if (v.HasValue && j - s.Zuletzt >= 400) { if (j - s.Zuletzt > 30000) s.W.Clear(); s.Zuletzt = j; s.W.Add(v.Value); if (s.W.Count > 120) s.W.RemoveAt(0); } return s.W; }

    // Regler "Durchsichtig": 80 % (Deckkraft 20) = wie entworfen, darunter und darueber werden nur die dunklen Hintergruende schwaecher oder kraeftiger
    static double Deck(Profil p, Teil t) { double x = t.Deck; if (t.Art == "flaeche" && (t.Farbe == "#0B0E14" || t.Aussehen == "glas")) x = p.Deckkraft <= 20 ? x * p.Deckkraft / 20 : x + (100 - x) * (p.Deckkraft - 20) / 80; return x / 100; }
    public static double Dauer;       // Millisekunden seit dem letzten Nullstellen
    public static void Alles(DrawingContext d, Lage L, Profil p, IEnumerable<Teil> teile, double k, double ox, double oy, double dpi, bool bearb) { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); foreach (Teil t in teile) { d.PushOpacity(Deck(p, t)); try { Male(d, L, p, t, k, new Rect(ox + t.X * k, oy + t.Y * k, t.B * k, t.H * k), dpi, bearb); } finally { d.Pop(); } } Dauer += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
    static void Male(DrawingContext d, Lage L, Profil p, Teil t, double k, Rect r, double dpi, bool bearb) {
        if (t.Art == "flaeche" && EdelFlaeche(d, t, r, k)) return; if (t.Art == "flaeche") { double e = Math.Min(t.Ecken * k, Math.Min(r.Width, r.Height) / 2); d.DrawRoundedRectangle(Farb.Pinsel(t.Farbe), null, r, e, e); return; }
        if (t.Art == "text" && t.Aussehen == "fein") { EZeile(d, t.Name == "" ? "Text" : t.Name, r, t.Farbe, 600, p, t, dpi, t.Seite); return; } if (t.Art == "text") { Zeile(d, t.Name == "" ? "Text" : t.Name, r, t.Farbe, p, t, dpi, t.Seite); return; }
        if (t.Art == "kerne") { Kerne(d, L, p, t, r, dpi); return; }
        if (MehrArten.Contains(t.Aussehen)) { MehrMalen(d, L, t, r); return; }
        if (t.Quelle == "cpu.takteff" && !L.Gibt("cpu.takteff") && L.Gibt("cpu.takt")) t = t.Mit("cpu.takt");       // nicht jeder Prozessor meldet den genutzten Takt
        if (t.Quelle == "cpu.takt" && t.Aussehen == "zahl" && r.Width >= r.Height * 9 && p.Teile.Any(x => x.Art == "kerne") && DoppelTakt(d, L, p, t, r, dpi)) return;
        string text, einheit; double? v; if (!L.Hole(t.Quelle, -1, out text, out einheit, out v)) { if (!bearb) return; text = "–"; einheit = ""; v = null; }
        string wf = v.HasValue && t.Rot > 0 && v >= t.Rot ? ROT : v.HasValue && t.Warn > 0 && v >= t.Warn ? GELB : t.WertFarbe != "" ? t.WertFarbe : "#FFFFFF", name = t.OhneName ? "" : Titel(L, t); if (Katalog.Ohne(t.Quelle).EndsWith(".name") || t.Quelle == "spiel") { if (t.Aussehen == "fein") EZeile(d, t.Name != "" ? t.Name : text, r, t.Farbe, 400, p, t, dpi, t.Seite); else Zeile(d, t.Name != "" ? t.Name : text, r, t.Farbe, p, t, dpi, t.Seite); return; }       // eigener Name
        if (einheit != "" && name.StartsWith(einheit)) einheit = ""; if (t.Quelle == "ram.belegt" && Lage.RamGesamt() > 0) einheit = "/ " + Math.Round(Lage.RamGesamt()) + " GB"; if (t.Quelle == "cpu.takt" && v.HasValue && (t.Aussehen == "zahl" || t.Aussehen == "fein")) text = "Ø " + text;       // gemessener Takt, Schnitt aller Kerne
        if (EdelArt.Contains(t.Aussehen)) { Edel(d, L, p, t, r, k, dpi, name, text, einheit, v, wf); return; }
        if (Neu.Contains(t.Aussehen)) { double an = v.HasValue ? Anteil(L, t.Quelle, einheit == "" && name.StartsWith("FPS") ? "FPS" : einheit, v.Value) : 0; Besonders(d, p, t, r, dpi, name, text, einheit, an, wf); return; }
        if (Rund.Contains(t.Aussehen)) Ring(d, L, p, t, r, dpi, name, text, einheit, v, wf);
        else if (t.Aussehen == "balken") { double h = Math.Max(2 * k, r.Height * .2); Paar(d, p, t, new Rect(r.X, r.Y, r.Width, r.Height - h * 1.25), dpi, name, text, einheit, wf); Rect b = new Rect(r.X, r.Bottom - h, r.Width, h); d.DrawRoundedRectangle(Farb.Pinsel("#000000", .55), null, b, h / 2, h / 2); double w = r.Width * (v.HasValue ? Anteil(L, t.Quelle, einheit == "" && name.StartsWith("FPS") ? "FPS" : einheit, v.Value) : 0); if (w > 0) d.DrawRoundedRectangle(Farb.Pinsel(t.Farbe), null, new Rect(b.X, b.Y, Math.Max(h, w), h), h / 2, h / 2); }
        else if (t.Aussehen == "verlauf") Kurve(d, L, p, t, r, k, dpi, name, text, einheit, v, wf);
        else if (r.Width >= r.Height * 2.9 || name == "") Paar(d, p, t, r, dpi, name, text, einheit, wf);
        else { Zeile(d, name, new Rect(r.X, r.Y, r.Width, r.Height * .28), t.Farbe, p, t, dpi, t.Seite); Paar(d, p, t, new Rect(r.X, r.Y + r.Height * .26, r.Width, r.Height * .74), dpi, "", text, einheit, wf); }
    }
    // Design mit Kernliste: links der laufende Takt, rechts der Schnitt der genutzten Werte aus der Liste
    static bool DoppelTakt(DrawingContext d, Lage L, Profil p, Teil t, Rect r, double dpi) {
        string text, einheit; double? v; rechner.L = L; double? g = rechner.GenutztSchnitt(kernzeile); if (!g.HasValue || !L.Hole("cpu.takt", -1, out text, out einheit, out v) || !v.HasValue) return false;
        string wf = t.WertFarbe != "" ? t.WertFarbe : "#FFFFFF"; double l = r.Width * .47, b = r.Width * .5; Paar(d, p, t, new Rect(r.X, r.Y, l, r.Height), dpi, t.Name == "" ? "Takt" : t.Name, text, einheit, wf); Paar(d, p, t, new Rect(r.Right - b, r.Y, b, r.Height), dpi, "Genutzt", "Ø " + Math.Round(g.Value).ToString().PadLeft(4, (char)0x2007), einheit, wf); return true;
    }
    static void Zeile(DrawingContext d, string s, Rect r, string farbe, Profil p, Teil t, double dpi, string seite) { if (s == "") return; double pt = r.Height * .74; FormattedText f = T(s, pt, farbe, p, t, dpi); if (f.Width > r.Width) f = T(s, pt * r.Width / f.Width, farbe, p, t, dpi); Schreib(d, f, Platz(seite, r.X, r.Width, f.Width), r.Y + (r.Height - f.Height) / 2); }
    // Name links, Zahl rechts; ohne Namen die Zahl allein. Die Schriftgroesse haengt nicht an den Ziffern, damit nichts springt
    static void Paar(DrawingContext d, Profil p, Teil t, Rect r, double dpi, string name, string text, string einheit, string wf) {
        double pt = r.Height * .74; string u = einheit == "" ? "" : " " + einheit; double nb = name == "" ? 0 : T(name + "  ", pt, t.Farbe, p, t, dpi).WidthIncludingTrailingWhitespace, wb = T(Muster(text), pt, wf, p, t, dpi).Width, ub = u == "" ? 0 : T(u, pt * .62, wf, p, t, dpi).WidthIncludingTrailingWhitespace, ges = nb + wb + ub; if (ges > r.Width) pt *= r.Width / ges;
        FormattedText w = T(text, pt, wf, p, t, dpi), e = u == "" ? null : T(u, pt * .62, wf, p, t, dpi); double breit = w.Width + (e == null ? 0 : e.WidthIncludingTrailingWhitespace), y = r.Y + (r.Height - w.Height) / 2, x = name != "" ? r.Right - breit : Platz(t.Seite, r.X, r.Width, breit);
        if (name != "") { FormattedText n = T(name, pt, t.Farbe, p, t, dpi); Schreib(d, n, r.X, y); } Schreib(d, w, x, y); if (e != null) Schreib(d, e, x + w.Width, y + w.Baseline - e.Baseline);
    }
    static void Ring(DrawingContext d, Lage L, Profil p, Teil t, Rect r, double dpi, string name, string text, string einheit, double? v, string wf) {
        double g = Math.Min(r.Width, r.Height), dick = g * .1, rad = (g - dick) / 2; Point m = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); bool tacho = t.Aussehen == "tacho", punkte = t.Aussehen == "punkte", nadel = t.Aussehen == "nadel"; if (!tacho && !punkte && !nadel) Bogen(d, m, rad, 1, dick * 1.25, Farb.Pinsel("#000000", .55)); double a = v.HasValue ? Anteil(L, t.Quelle, einheit == "" && name.StartsWith("FPS") ? "FPS" : einheit, v.Value) : 0; if (nadel) { Zeiger(d, m, g / 2, a, t.Farbe); Paar(d, p, new Teil { Seite = "mitte", Schrift = t.Schrift, Farbe = t.Farbe }, new Rect(m.X - g * .25, m.Y + g * .12, g * .5, g * .22), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(m.X - g * .25, m.Y + g * .33, g * .5, g * .13), t.Farbe, p, t, dpi, "mitte"); return; }
        if (punkte) Lichter(d, m, rad, a, g, t.Farbe); else if (tacho) Stufen(d, m, rad, a, dick * 1.15, t.Farbe); else if (a > .004) Bogen(d, m, rad, a, dick, Farb.Pinsel(t.Farbe)); if (t.Aussehen == "bogen") return;
        Paar(d, p, new Teil { Seite = "mitte", Schrift = t.Schrift, Farbe = t.Farbe }, new Rect(m.X - g * .33, m.Y - g * .23, g * .66, g * .4), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(m.X - g * .34, m.Y + g * .24, g * .68, g * .2), tacho ? "#FFFFFF" : t.Farbe, p, t, dpi, "mitte");
    }
    // mischt ueber den Farbkreis (Tuerkis, Gruen, Gelb, Rot), damit die Mitte nicht grau wird
    static Color Misch(Color a, Color b, double q) {
        Func<Color, double[]> hsv = c => { double r = c.R / 255.0, g = c.G / 255.0, l = c.B / 255.0, x = Math.Max(r, Math.Max(g, l)), n = Math.Min(r, Math.Min(g, l)), d = x - n; return new[] { d == 0 ? -1 : x == r ? ((g - l) / d * 60 + 360) % 360 : x == g ? (l - r) / d * 60 + 120 : (r - g) / d * 60 + 240, x == 0 ? 0 : d / x, x }; };
        double[] u = hsv(a), w = hsv(b); if (u[0] < 0) u[0] = w[0]; double dh = w[0] - u[0]; if (dh > 180) dh -= 360; if (dh < -180) dh += 360; double h = (u[0] + dh * q + 360) % 360, s = u[1] + (w[1] - u[1]) * q, v = u[2] + (w[2] - u[2]) * q; Func<int, byte> k = n => { double m = (n + h / 60) % 6; return (byte)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(1, Math.Min(m, 4 - m))))); }; return Color.FromRgb(k(5), k(3), k(1));
    }
    static Point Auf(Point m, double r, double grad) => new Point(m.X + r * Math.Cos(grad * Math.PI / 180), m.Y + r * Math.Sin(grad * Math.PI / 180));
    // Rundinstrument mit Strichen und Zeiger, die letzten zwei Zehntel sind rot
    static void Zeiger(DrawingContext d, Point m, double r, double a, string farbe) {
        Brush f = Farb.Pinsel(farbe), rot = Farb.Pinsel("#FF3B30"); for (int i = 0; i <= 40; i++) { bool lang = i % 4 == 0; double w = 135 + i * 6.75; d.DrawLine(new Pen(i >= 32 ? rot : lang ? Brushes.White : Farb.Pinsel("#FFFFFF", .5), r * (lang ? .035 : .018)), Auf(m, r * .96, w), Auf(m, r * (lang ? .8 : .87), w)); }
        if (a > .004) Bogen(d, m, r * .72, a, r * .045, a >= .8 ? rot : f); double z = 135 + 270 * a; Point s = Auf(m, r * .84, z), l = Auf(m, r * .07, z + 90), k = Auf(m, r * .07, z - 90); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(s, true, true); c.LineTo(l, true, false); c.LineTo(k, true, false); } g.Freeze();
        d.DrawGeometry(f, new Pen(Farb.Pinsel("#000000", .6), Math.Max(.6, r * .02)), g); d.DrawEllipse(Farb.Pinsel("#11151C"), new Pen(f, r * .03), m, r * .11, r * .11);
    }
    static void Stueck(DrawingContext d, Point m, double r, double von, double weit, double dick, Brush b) { if (weit <= .5) return; StreamGeometry s = new StreamGeometry(); using (StreamGeometryContext c = s.Open()) { c.BeginFigure(Auf(m, r, von), false, false); c.ArcTo(Auf(m, r, von + weit), new Size(r, r), 0, weit > 180, SweepDirection.Clockwise, true, false); } s.Freeze(); d.DrawGeometry(null, new Pen(b, dick), s); }
    // Halbkreis, Tankuhr, gefuellte Kugel, Radar, Pegelsaeule
    static void Besonders(DrawingContext d, Profil p, Teil t, Rect r, double dpi, string name, string text, string einheit, double a, string wf) {
        Teil mi = new Teil { Seite = "mitte", Schrift = t.Schrift, Farbe = t.Farbe }; Brush f = Farb.Pinsel(t.Farbe), rot = Farb.Pinsel("#FF3B30"), weiss = Farb.Pinsel("#FFFFFF", .85); double mx = r.X + r.Width / 2;
        if (t.Aussehen == "halb") {
            double R0 = Math.Min(r.Width / 2, r.Height / 1.16), dick = R0 * .2, q = R0 - dick * .6; Point m = new Point(mx, r.Y + R0); Stueck(d, m, q, 180, 180, dick * 1.2, Farb.Pinsel("#000000", .55)); Stueck(d, m, q, 180, 180 * a, dick, f);
            Paar(d, p, mi, new Rect(mx - R0 * .62, m.Y - R0 * .58, R0 * 1.24, R0 * .46), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(mx - R0 * .62, m.Y - R0 * .13, R0 * 1.24, R0 * .27), t.Farbe, p, t, dpi, "mitte"); return;
        }
        if (t.Aussehen == "tank") {
            double R0 = Math.Min(r.Width / 2, r.Height / 1.52); Point m = new Point(mx, r.Y + R0); Stueck(d, m, R0 * .93, 180, 180, R0 * .05, weiss); Stueck(d, m, R0 * .93, 333, 27, R0 * .07, rot);
            for (int i = 0; i <= 8; i++) { double w = 180 + i * 22.5; bool lang = i % 4 == 0; d.DrawLine(new Pen(i > 6 ? rot : weiss, R0 * (lang ? .045 : .025)), Auf(m, R0 * .92, w), Auf(m, R0 * (lang ? .74 : .82), w)); }
            Zeile(d, "E", new Rect(m.X - R0 * .72, m.Y - R0 * .26, R0 * .2, R0 * .25), "#FFFFFF", p, t, dpi, "mitte"); Zeile(d, "F", new Rect(m.X + R0 * .52, m.Y - R0 * .26, R0 * .2, R0 * .25), "#FF3B30", p, t, dpi, "mitte");
            double z = 180 + 180 * a; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(Auf(m, R0 * .86, z), true, true); c.LineTo(Auf(m, R0 * .055, z + 90), true, false); c.LineTo(Auf(m, R0 * .055, z - 90), true, false); } g.Freeze(); d.DrawGeometry(f, new Pen(Farb.Pinsel("#000000", .6), Math.Max(.6, R0 * .015)), g); d.DrawEllipse(Farb.Pinsel("#11151C"), new Pen(f, R0 * .03), m, R0 * .1, R0 * .1);
            Paar(d, p, mi, new Rect(mx - R0 * .6, m.Y + R0 * .1, R0 * 1.2, R0 * .26), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(mx - R0 * .6, m.Y + R0 * .33, R0 * 1.2, R0 * .2), t.Farbe, p, t, dpi, "mitte"); return;
        }
        if (t.Aussehen == "saeule") {
            double z = Math.Min(r.Width * .46, r.Height * .13), hoch = r.Height - 2 * z - r.Height * .02, je = hoch / 14, b = r.Width * .62; int an = a <= .004 ? 0 : Math.Max(1, (int)Math.Round(a * 14)); Brush gelb = Farb.Pinsel(GELB), aus = Farb.Pinsel("#FFFFFF", .13);
            for (int i = 0; i < 14; i++) { Rect s = new Rect(mx - b / 2, r.Y + hoch - (i + 1) * je + je * .12, b, je * .76); d.DrawRoundedRectangle(i >= an ? aus : i >= 12 ? rot : i >= 9 ? gelb : f, new Pen(Farb.Pinsel("#000000", .5), je * .08), s, je * .15, je * .15); }
            Paar(d, p, mi, new Rect(r.X, r.Bottom - 2 * z, r.Width, z), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(r.X, r.Bottom - z, r.Width, z), t.Farbe, p, t, dpi, "mitte"); return;
        }
        // Wabe und Raute, von unten gefuellt
        if (t.Aussehen == "wabe" || t.Aussehen == "raute") {
            bool wabe = t.Aussehen == "wabe"; int n = wabe ? 6 : 4; double R0 = (wabe ? Math.Min(r.Height / 2, r.Width / 1.732) : Math.Min(r.Width, r.Height) / 2) * .96; Point m = new Point(mx, r.Y + r.Height / 2); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(Auf(m, R0, -90), true, true); for (int i = 1; i < n; i++) c.LineTo(Auf(m, R0, -90 + i * 360.0 / n), true, true); } g.Freeze();
            d.DrawGeometry(Farb.Pinsel("#0B0E14", .66), null, g); if (a > .004) { double y = m.Y + R0 - 2 * R0 * a; d.PushClip(g); d.DrawRectangle(Farb.Pinsel(t.Farbe, .5), null, new Rect(m.X - R0, y, 2 * R0, 2 * R0 * a)); d.DrawRectangle(f, null, new Rect(m.X - R0, y, 2 * R0, R0 * .035)); d.Pop(); } d.DrawGeometry(null, new Pen(f, R0 * .05) { LineJoin = PenLineJoin.Round }, g);
            double b = R0 * (wabe ? 1.4 : 1.12); Paar(d, p, mi, new Rect(m.X - b / 2, m.Y - R0 * .4, b, R0 * .56), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(m.X - b * .43, m.Y + R0 * .15, b * .86, R0 * .32), "#FFFFFF", p, t, dpi, "mitte"); return;
        }
        // ganzer Kreis mit Lichtschein
        if (t.Aussehen == "voll") {
            double g = Math.Min(r.Width, r.Height), R0 = g * .43; Point m = new Point(mx, r.Y + r.Height / 2); d.DrawEllipse(Farb.Pinsel("#0B0E14", .6), new Pen(Farb.Pinsel("#FFFFFF", .13), g * .05), m, R0, R0); double w = Math.Min(359.9, 360 * a); Stueck(d, m, R0, -90, w, g * .12, Farb.Pinsel(t.Farbe, .25)); Stueck(d, m, R0, -90, w, g * .055, f); if (w > 1) d.DrawEllipse(weiss, null, Auf(m, R0, -90 + w), g * .038, g * .038);
            Paar(d, p, mi, new Rect(m.X - g * .32, m.Y - g * .23, g * .64, g * .36), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(m.X - g * .3, m.Y + g * .11, g * .6, g * .19), t.Farbe, p, t, dpi, "mitte"); return;
        }
        // Thermometer
        if (t.Aussehen == "thermo") {
            double z = Math.Min(r.Width * .36, r.Height * .15), hoch = r.Height - 2 * z - r.Height * .02, rb = Math.Min(r.Width * .2, hoch * .16), w = rb * .55; Point m = new Point(mx, r.Y + hoch - rb); double oben = r.Y + w, unten = m.Y - rb * .7; Pen rand = new Pen(weiss, Math.Max(.6, rb * .13)); Geometry glas = Geometry.Combine(new RectangleGeometry(new Rect(mx - w, r.Y, 2 * w, m.Y - r.Y), w, w), new EllipseGeometry(m, rb, rb), GeometryCombineMode.Union, null); glas.Freeze();
            d.DrawGeometry(Farb.Pinsel("#0B0E14", .7), rand, glas); d.DrawEllipse(f, null, m, rb * .74, rb * .74); double y = unten - (unten - oben) * a; d.DrawRoundedRectangle(f, null, new Rect(mx - w * .5, y, w, m.Y - y), w * .5, w * .5);
            for (int i = 0; i <= 10; i++) { double s = unten - (unten - oben) * i / 10; d.DrawLine(new Pen(i >= 8 ? rot : weiss, Math.Max(.6, rb * .1)), new Point(mx + w * 1.5, s), new Point(mx + w * (i % 5 == 0 ? 2.8 : 2.2), s)); }
            Paar(d, p, mi, new Rect(r.X, r.Bottom - 2 * z, r.Width, z), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(r.X, r.Bottom - z, r.Width, z), t.Farbe, p, t, dpi, "mitte"); return;
        }
        // Batterie und schraege Streifen: oben Name und Zahl, darunter die Zellen
        if (t.Aussehen == "akku" || t.Aussehen == "schraeg") {
            bool akku = t.Aussehen == "akku"; double kopf = r.Height * .54; Paar(d, p, t, new Rect(r.X, r.Y, r.Width, kopf), dpi, name, text, einheit, wf); Rect b = new Rect(r.X, r.Y + kopf + r.Height * .04, r.Width, r.Height * .4); int n = akku ? 10 : 18, an = a <= .004 ? 0 : Math.Max(1, (int)Math.Round(a * n)); Brush gelb = Farb.Pinsel(GELB), aus = Farb.Pinsel("#FFFFFF", .13); double rd = 0;
            if (akku) { double nase = b.Height * .22; b.Width -= nase; d.DrawRoundedRectangle(weiss, null, new Rect(b.Right, b.Y + b.Height * .28, nase, b.Height * .44), nase * .3, nase * .3); rd = b.Height * .13; d.DrawRoundedRectangle(Farb.Pinsel("#0B0E14", .6), new Pen(weiss, b.Height * .08), b, b.Height * .22, b.Height * .22); b.Inflate(-rd, -rd); }
            double kipp = akku ? 0 : b.Height * .45, je = (b.Width - kipp) / n;
            for (int i = 0; i < n; i++) { Brush c1 = i >= an ? aus : i >= n * .89 ? rot : i >= n * .75 ? gelb : f; double x = b.X + i * je + je * .1, w = je * .8; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(x + kipp, b.Y), true, true); c.LineTo(new Point(x + kipp + w, b.Y), true, false); c.LineTo(new Point(x + w, b.Bottom), true, false); c.LineTo(new Point(x, b.Bottom), true, false); } g.Freeze(); d.DrawGeometry(c1, akku ? null : new Pen(Farb.Pinsel("#000000", .5), b.Height * .04), g); }
            return;
        }
        double gr = Math.Min(r.Width, r.Height), ra = gr / 2 * .95; Point o = new Point(mx, r.Y + r.Height / 2);
        if (t.Aussehen == "radar") {
            d.DrawEllipse(Farb.Pinsel("#04140A", .72), new Pen(f, gr * .018), o, ra, ra); Pen duenn = new Pen(Farb.Pinsel(t.Farbe, .32), gr * .008); foreach (double x in new[] { .33, .66 }) d.DrawEllipse(null, duenn, o, ra * x, ra * x); d.DrawLine(duenn, new Point(o.X - ra, o.Y), new Point(o.X + ra, o.Y)); d.DrawLine(duenn, new Point(o.X, o.Y - ra), new Point(o.X, o.Y + ra));
            double w = 360 * Math.Min(a, .9999); if (w > .5) { StreamGeometry s = new StreamGeometry(); using (StreamGeometryContext c = s.Open()) { c.BeginFigure(o, true, true); c.LineTo(Auf(o, ra, -90), true, false); c.ArcTo(Auf(o, ra, -90 + w), new Size(ra, ra), 0, w > 180, SweepDirection.Clockwise, true, false); } s.Freeze(); d.DrawGeometry(Farb.Pinsel(t.Farbe, .26), null, s); } d.DrawLine(new Pen(f, gr * .018), o, Auf(o, ra, -90 + w));
        } else {
            // Kugel, von unten gefuellt, mit kleiner Welle
            d.DrawEllipse(Farb.Pinsel("#0B0E14", .62), null, o, ra, ra); if (a > .004) { double y = o.Y + ra - 2 * ra * a, ph = Environment.TickCount % 6283 / 1000.0, hub = ra * .05 * Math.Min(1, Math.Min(a, 1 - a) * 8); for (int e = 0; e < 2; e++) { StreamGeometry s = new StreamGeometry(); using (StreamGeometryContext c = s.Open()) { c.BeginFigure(new Point(o.X - ra, o.Y + ra), true, true); for (int i = 0; i <= 24; i++) c.LineTo(new Point(o.X - ra + 2 * ra * i / 24, y + hub * Math.Sin(i * .52 + ph + e * 2.4)), true, true); c.LineTo(new Point(o.X + ra, o.Y + ra), true, false); } s.Freeze(); d.PushClip(new EllipseGeometry(o, ra * .97, ra * .97)); d.DrawGeometry(Farb.Pinsel(t.Farbe, e == 0 ? .4 : .62), null, s); d.Pop(); } }
            d.DrawEllipse(null, new Pen(f, gr * .025), o, ra, ra); d.DrawEllipse(Farb.Pinsel("#FFFFFF", .2), null, new Point(o.X - ra * .36, o.Y - ra * .6), ra * .24, ra * .11);
        }
        Paar(d, p, mi, new Rect(o.X - gr * .36, o.Y - gr * .22, gr * .72, gr * .36), dpi, "", text, einheit, wf); if (name != "") Zeile(d, name, new Rect(o.X - gr * .3, o.Y + gr * .13, gr * .6, gr * .19), "#FFFFFF", p, t, dpi, "mitte");
    }
    // Ring aus 24 Leuchtpunkten
    static void Lichter(DrawingContext d, Point m, double r, double a, double g, string farbe) { int an = a <= .004 ? 0 : Math.Max(1, (int)Math.Round(a * 24)); Brush f = Farb.Pinsel(farbe), schein = Farb.Pinsel(farbe, .28), aus = Farb.Pinsel("#FFFFFF", .16); for (int i = 0; i < 24; i++) { Point p = Auf(m, r, 135 + i * 270 / 23.0); if (i < an) d.DrawEllipse(schein, null, p, g * .05, g * .05); d.DrawEllipse(i < an ? f : aus, i < an ? null : new Pen(Farb.Pinsel("#000000", .5), g * .008), p, g * .03, g * .03); } }
    // zehn Stufen, von der eigenen Farbe bis Rot
    static void Stufen(DrawingContext d, Point m, double r, double teil, double dick, string farbe) {
        Color a = ((SolidColorBrush)Farb.Pinsel(farbe)).Color, b = Color.FromRgb(0xC8, 0x28, 0x1E); int an = teil <= .004 ? 0 : Math.Max(1, (int)Math.Round(teil * 10)); Func<double, Point> o = g => new Point(m.X + r * Math.Cos(g * Math.PI / 180), m.Y + r * Math.Sin(g * Math.PI / 180));
        for (int i = 0; i < 10; i++) { StreamGeometry s = new StreamGeometry(); using (StreamGeometryContext c = s.Open()) { c.BeginFigure(o(135 + i * 27 + 2), false, false); c.ArcTo(o(135 + i * 27 + 25), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false); } s.Freeze(); d.DrawGeometry(null, new Pen(Farb.Pinsel("#000000", .5), dick * 1.25), s); double q = i / 9.0; Brush f = i < an ? new SolidColorBrush(Misch(a, b, q)) : Farb.Pinsel("#FFFFFF", .16); d.DrawGeometry(null, new Pen(f, dick), s); }
    }
    static void Bogen(DrawingContext d, Point m, double r, double teil, double dick, Brush b) {
        Func<double, Point> o = g => new Point(m.X + r * Math.Cos(g * Math.PI / 180), m.Y + r * Math.Sin(g * Math.PI / 180)); double weit = 270 * teil; StreamGeometry s = new StreamGeometry(); using (StreamGeometryContext c = s.Open()) { c.BeginFigure(o(135), false, false); c.ArcTo(o(135 + weit), new Size(r, r), 0, weit > 180, SweepDirection.Clockwise, true, false); } s.Freeze(); d.DrawGeometry(null, new Pen(b, dick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, s);
    }
    static void Kurve(DrawingContext d, Lage L, Profil p, Teil t, Rect r, double k, double dpi, string name, string text, string einheit, double? v, string wf) {
        double kopf = Math.Min(r.Height * .34, 30 * k); Rect f = new Rect(r.X, r.Y + kopf + 2 * k, r.Width, Math.Max(2, r.Height - kopf - 2 * k)); double[] w;
        if (r.Width >= r.Height * 3.2) { f.Width = r.Width * .7; if (name != "") Zeile(d, name, new Rect(r.X, r.Y, f.Width, kopf), t.Farbe, p, t, dpi, "links"); else { f.Height += f.Y - r.Y; f.Y = r.Y; } Paar(d, p, new Teil { Seite = "rechts", Schrift = t.Schrift, Farbe = t.Farbe }, new Rect(f.Right + 6 * k, r.Y + r.Height * .3, r.Width * .3 - 6 * k, r.Height * .46), dpi, "", text, einheit, wf); }       // breit: Name oben, Linie links, Zahl rechts
        else { Paar(d, p, t, new Rect(r.X, r.Y, r.Width, kopf), dpi, name, text, einheit, wf); d.DrawRoundedRectangle(Farb.Pinsel("#000000", .35), null, f, 3 * k, 3 * k); } double max; int voll;
        if (t.Quelle == "frametime") { float[] z = L.Bilder.Laeuft ? L.Bilder.Letzte(240) : L.Beispiel ? Bild.probe : new float[0]; w = z.Select(x => (double)x).ToArray(); if (w.Length < 3) return; max = Math.Max(10, w.OrderBy(x => x).ElementAt((int)(w.Length * .97)) * 1.6); voll = 240; }
        else { w = Verlauf(t.Quelle, v).ToArray(); if (w.Length < 12 && L.Beispiel && v.HasValue) w = Enumerable.Range(0, 120).Select(i => v.Value * (1 + .06 * Math.Sin(i * .3) + .04 * Math.Sin(i * .83))).ToArray(); if (w.Length < 2) return; max = einheit == "%" || einheit == "°C" ? 100 : Math.Max(1e-6, w.Max() * 1.25); voll = 120; }
        double dx = f.Width / (voll - 1); StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) for (int i = 0; i < w.Length; i++) { Point q = new Point(f.Right - (w.Length - 1 - i) * dx, f.Bottom - Z(w[i] / max, 0, 1) * f.Height); if (i == 0) c.BeginFigure(q, false, false); else c.LineTo(q, true, true); }
        g.Freeze(); d.PushClip(new RectangleGeometry(f)); d.DrawGeometry(null, new Pen(Farb.Pinsel("#000000", .55), Math.Max(2, 4 * k)) { LineJoin = PenLineJoin.Round }, g); d.DrawGeometry(null, new Pen(Farb.Pinsel(t.Farbe), Math.Max(1, 1.8 * k)) { LineJoin = PenLineJoin.Round }, g); d.Pop();
    }
    static readonly Bild rechner = new Bild { P = new Profil() }; static readonly Zeile kernzeile = new Zeile { Art = "kerne" };
    static void Kerne(DrawingContext d, Lage L, Profil p, Teil t, Rect r, double dpi) {
        rechner.L = L; List<Kern> k = rechner.Einheiten(kernzeile); if (k.Count == 0) return; bool takt = rechner.MitTakt(kernzeile), einzeln = rechner.Einzeln(kernzeile); double em = takt ? 9.6 : 5.6; int sp = 1; double pt = 0;
        for (int s = 1; s <= k.Count; s++) { double q = Math.Min(r.Height / ((k.Count + s - 1) / s) / 1.34, r.Width / s / em); if (q > pt * 1.02) { pt = q; sp = s; } } int je = (k.Count + sp - 1) / sp; double b = r.Width / sp, h = r.Height / je; string wf = t.WertFarbe != "" ? t.WertFarbe : "#FFFFFF";
        for (int i = 0; i < k.Count; i++) { double x = r.X + i / je * b, y = r.Y + i % je * h, breit = b - (sp > 1 ? pt * .9 : 0); Schreib(d, T((L.Kerne.Gemischt && k[i].Gut ? "★" : "") + Spr.T(einzeln ? "T" : "K") + (i + 1), pt, t.Farbe, p, t, dpi), x, y); double re = x + breit; if (takt) { FormattedText m = T(rechner.Mhz(kernzeile, k[i]) + " MHz", pt, wf, p, t, dpi); Schreib(d, m, re - m.Width, y); re -= pt * 5; } FormattedText a = T(Math.Round(k[i].Last) + " %", pt, k[i].Last >= 95 ? GELB : wf, p, t, dpi); Schreib(d, a, re - a.Width, y); }
    }

    // ---------- Gruppen: was beieinander steht, teilt sich ein kleines Fenster ----------
    public class Gruppe { public List<Teil> Teile = new List<Teil>(); public Rect R = Rect.Empty; }
    public static Rect Nah(Profil p) { if (p.Teile.Count == 0) return new Rect(0, 0, BB, BH); Rect r = Rect.Empty; foreach (Teil t in p.Teile) r.Union(Kasten(t)); r.Inflate(16, 16); double h = Math.Min(BH, Math.Max(Math.Max(r.Height, r.Width * 9 / 16), 230)), b = h * 16 / 9; return new Rect(Math.Max(0, Math.Min(BB - b, r.X + r.Width / 2 - b / 2)), Math.Max(0, Math.Min(BH - h, r.Y + r.Height / 2 - h / 2)), b, h); }
    public static Rect Eng(Profil p) { Rect r = Rect.Empty; foreach (Teil t in p.Teile) r.Union(Kasten(t)); if (r.IsEmpty) return new Rect(0, 0, BB, BH); r.Inflate(8, 8); return r; }
    public static Rect Kasten(Teil t) => new Rect(t.X, t.Y, t.B, t.H);
    public static List<Gruppe> Gruppen(Profil p) {
        List<Gruppe> l = new List<Gruppe>();
        foreach (Teil t in p.Teile) { Rect r = Kasten(t); Gruppe n = new Gruppe(); n.Teile.Add(t); n.R = r; while (true) { Rect gross = Rect.Inflate(n.R, 14, 14); Gruppe a = l.FirstOrDefault(g => g.R.IntersectsWith(gross)); if (a == null) break; l.Remove(a); n.Teile.AddRange(a.Teile); n.R.Union(a.R); } l.Add(n); }
        while (l.Count > 8) { double best = double.MaxValue; Gruppe x = null, y = null; for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { Rect u = Rect.Union(l[i].R, l[j].R); double z = u.Width * u.Height - l[i].R.Width * l[i].R.Height - l[j].R.Width * l[j].R.Height; if (z < best) { best = z; x = l[i]; y = l[j]; } } x.Teile.AddRange(y.Teile); x.R.Union(y.R); l.Remove(y); }
        foreach (Gruppe g in l) g.Teile = g.Teile.OrderBy(t => p.Teile.IndexOf(t)).ToList(); return l;
    }
    // Platz auf dem echten Bildschirm in Bildpunkten: Gruppen am Rand bleiben am Rand, auch bei anderer Groesse oder anderem Seitenverhaeltnis
    // wer nah am Rand steht, bleibt dort, egal wie gross die Anzeige ist; sonst zaehlt die Mitte
    static double Seitlich(double a, double b, double voll) => a <= 100 ? 0 : voll - b <= 100 ? voll : (a + b) / 2;
    public static Rect Ort(Rect r, double sb, double sh, int groesse, out double k) {
        k = sh / BH * groesse / 100; double w = r.Width * k, h = r.Height * k, mx = Seitlich(r.X, r.Right, BB), my = Seitlich(r.Y, r.Bottom, BH);
        double x = mx < BB / 3 ? r.X * k : mx > BB * 2 / 3 ? sb - (BB - r.X) * k : sb / 2 + (r.X - BB / 2) * k, y = my < BH / 3 ? r.Y * k : my > BH * 2 / 3 ? sh - (BH - r.Y) * k : sh / 2 + (r.Y - BH / 2) * k; return new Rect(Math.Max(0, Math.Min(sb - w, x)), Math.Max(0, Math.Min(sh - h, y)), w, h);
    }

    // ---------- eigene Werte in fertigen Designs ----------
    static readonly string[] nurText = { "gpu.name", "cpu.name", "spiel", "frame.bremse", "cpu.kerne", "uhr", "datum" };
    public static bool NurText(string q) => nurText.Contains(Katalog.Ohne(q));
    static bool Flach(string a) => a == "zahl" || a == "balken" || a == "verlauf" || a == "akku" || a == "schraeg" || a == "fein" || a == "strich" || a == "skala" || a == "welle" || a == "eq" || a == "radio";
    static bool Scheibe(Teil t) => t.Art == "flaeche" && Math.Abs(t.B - t.H) < 1 && t.Ecken >= t.B * .4;
    static bool Strich(Teil t) => t.Art == "flaeche" && Math.Min(t.B, t.H) <= 12;
    static Point Mitte(Teil t) => new Point(t.X + t.B / 2, t.Y + t.H / 2);
    static bool Drin(Rect r, Teil t) => r.Contains(Mitte(t));
    static Teil ScheibeVon(Profil p, Teil t) => p.Teile.FirstOrDefault(s => Scheibe(s) && s.B >= t.B - 1 && s.B <= t.B * 1.35 && (Mitte(s) - Mitte(t)).Length < 4);
    static Teil GrundVon(Profil p, Teil t) => p.Teile.Where(s => s.Art == "flaeche" && !Scheibe(s) && !Strich(s) && Drin(Kasten(s), t)).OrderBy(s => s.B * s.H).FirstOrDefault();
    static double[] Luft(Profil p, Teil grund) { Rect g = Kasten(grund), u = Rect.Empty; foreach (Teil t in p.Teile) if (t.Art != "flaeche" && Drin(g, t)) u.Union(Kasten(t)); return u.IsEmpty ? null : new[] { u.X - g.X, u.Y - g.Y, g.Right - u.Right, g.Bottom - u.Bottom }; }
    // Hintergrund auf neue Masse bringen, schmale Zierstriche am Rand gehen mit
    static void Grund(Profil p, Teil g, Rect n) { Rect a = Kasten(g); foreach (Teil s in p.Teile.Where(Strich)) { if (s.B > s.H) { if (s.B < a.Width * .8 || s.X < a.X - 6 || s.X > a.Right) continue; if (Math.Abs(s.Y - a.Y) <= 6) s.Y += n.Y - a.Y; else if (Math.Abs(s.Y + s.H - a.Bottom) <= 6) s.Y += n.Bottom - a.Bottom; else continue; s.X += n.X - a.X; s.B += n.Width - a.Width; } else { if (s.H < a.Height * .6 || s.Y < a.Y - 6 || s.Y > a.Bottom) continue; if (Math.Abs(s.X - a.X) <= 6) s.X += n.X - a.X; else if (Math.Abs(s.X + s.B - a.Right) <= 6) s.X += n.Right - a.Right; else continue; s.Y += n.Y - a.Y; s.H += n.Height - a.Height; } } g.X = n.X; g.Y = n.Y; g.B = n.Width; g.H = n.Height; }
    static bool Stoss(Teil a, Rect ra, Teil b) {
        if (a.Aussehen == b.Aussehen && b.Art == "wert" && (a.Aussehen == "wabe" || a.Aussehen == "raute")) return (Mitte(a) - Mitte(b)).Length < (a.B + b.B) / 2 * (a.Aussehen == "wabe" ? .98 : .69);
        Rect x = ra, y = Kasten(b); return x.X < y.Right - .5 && y.X < x.Right - .5 && x.Y < y.Bottom - .5 && y.Y < x.Bottom - .5;
    }
    // sucht im Stil des Designs einen freien Platz; null = kein Platz mehr
    public static Teil Dazu(Profil p, string q) {
        if (p.Teile.Count >= Hoechst - 1) return null; bool text = NurText(q); Quelle k = Katalog.Finde(q);
        List<List<Teil>> arten = p.Teile.Where(t => t.Art == "wert" && !NurText(t.Quelle) && t.Aussehen != "bogen" && !MehrArten.Contains(t.Aussehen) && t.Aussehen != "verlauf" && t.Aussehen != "welle" && t.Aussehen != "eq" && !((t.Aussehen == "zahl" || t.Aussehen == "fein") && t.OhneName) && (!text || t.Aussehen == "zahl" || t.Aussehen == "fein")).GroupBy(t => t.Aussehen + "|" + Math.Round(t.B / 4) + "|" + Math.Round(t.H / 4)).OrderByDescending(g => g.Count()).ThenBy(g => g.First().B * g.First().H).Select(g => g.ToList()).ToList();
        Teil vor = p.Teile.LastOrDefault(t => t.Art == "wert" || t.Art == "text"); if (vor != null) { bool edel = p.Teile.Any(t => EdelArt.Contains(t.Aussehen)); Teil e = W(q, edel ? "fein" : "zahl", vor.X, vor.Y, edel ? 170 : 220, 30); e.Schrift = vor.Schrift; arten.Add(new List<Teil> { e }); }
        else { Teil e = W(q, "zahl", 20, 16, 220, 30); p.Teile.Add(e); return e; }
        List<Gruppe> alle = Gruppen(p);
        foreach (List<Teil> art in arten) {
            Teil m = art[0]; bool fremd = !p.Teile.Contains(m); List<Vector> weg = new List<Vector> { new Vector(Math.Max(m.B, ScheibeVon(p, m)?.B ?? 0) + (Flach(m.Aussehen) ? 12 : 6), 0), new Vector(0, Math.Max(m.H, ScheibeVon(p, m)?.H ?? 0) + (Flach(m.Aussehen) ? 2 : 6)) }; foreach (Teil a in art) foreach (Teil b in art) if (a != b) { Vector v = new Vector(a.X - b.X, a.Y - b.Y); if (!weg.Contains(v)) weg.Add(v); }
            Teil best = null, bGrund = null, bScheibe = null; Rect bRand = Rect.Empty; double kosten = double.MaxValue;
            foreach (Teil basis in fremd ? p.Teile.Where(t => t.Art != "flaeche").ToList() : art) {
                Teil grund = GrundVon(p, basis), scheibe = fremd ? null : ScheibeVon(p, basis); double[] luft = grund == null ? null : Luft(p, grund); Gruppe gr = alle.First(g => g.Teile.Contains(basis)); List<Point> orte = new List<Point>();
                if (fremd) { orte.Add(new Point(basis.X, basis.Y + basis.H + 4)); orte.Add(new Point(basis.X + basis.B + 12, basis.Y)); orte.Add(new Point(basis.X, basis.Y - m.H - 10)); orte.Add(new Point(basis.X - m.B - 12, basis.Y)); } else foreach (Vector v in weg) { orte.Add(new Point(basis.X + v.X, basis.Y + v.Y)); orte.Add(new Point(basis.X - v.X, basis.Y - v.Y)); }
                double tief = p.Teile.Where(t => t.Art != "flaeche" && (grund == null ? gr.Teile.Contains(t) : Drin(Kasten(grund), t))).Max(t => t.Y + t.H); orte.Add(new Point(basis.X, tief + (Flach(m.Aussehen) ? 4 : 6)));
                foreach (Point o in orte) {
                    if (o.X < 0 || o.Y < 0 || o.X + m.B > BB || o.Y + m.H > BH) continue; Teil n = basis.Mit(q); n.B = m.B; n.H = m.H; n.X = o.X; n.Y = o.Y; n.Aussehen = m.Aussehen; Rect r = Kasten(n), sr = Rect.Empty;
                    if (scheibe != null) { sr = new Rect(scheibe.X + o.X - basis.X, scheibe.Y + o.Y - basis.Y, scheibe.B, scheibe.H); r.Union(sr); if (r.X < 0 || r.Y < 0 || r.Right > BB || r.Bottom > BH) continue; }
                    if (p.Teile.Any(t => (t.Art != "flaeche" || Scheibe(t)) && Stoss(n, r, t))) continue; Rect ext = r;
                    if (grund != null) {
                        Rect g = Kasten(grund); Rect mit = r; double[] l = luft == null ? new double[] { 8, 8, 8, 8 } : luft.Select(z => Z(z, 3, 16)).ToArray(); mit = Rect.Union(r, new Rect(new Point(Math.Max(0, n.X - l[0]), Math.Max(0, n.Y - l[1])), new Point(Math.Min(BB, n.X + n.B + l[2]), Math.Min(BH, n.Y + n.H + l[3])))); ext = Rect.Union(g, mit);
                        if (ext != g && p.Teile.Any(t => t != grund && !Strich(t) && !Drin(g, t) && !g.IntersectsWith(Kasten(t)) && ext.IntersectsWith(Kasten(t)))) continue;
                    } else if (p.Teile.Any(t => t.Art == "flaeche" && !Scheibe(t) && !Strich(t) && Kasten(t).IntersectsWith(r))) continue;
                    Rect u = Rect.Union(gr.R, ext); double c = u.Width * u.Height - gr.R.Width * gr.R.Height + (new Vector(o.X - basis.X, o.Y - basis.Y)).Length * .5; if (u.Width > 1000 && u.Width > gr.R.Width + 1) c += (u.Width - Math.Max(1000, gr.R.Width)) * 300; if (alle.Any(g => g != gr && g.R.IntersectsWith(Rect.Inflate(ext, 14, 14)))) c += 1e6; if (!gr.R.IntersectsWith(Rect.Inflate(ext, 14, 14))) c += 5e5; if (o.Y < basis.Y - 1) c += 60; if (o.X < basis.X - 1) c += 40;
                    if (c < kosten - .01) { kosten = c; best = n; bGrund = grund; bRand = ext; bScheibe = null; if (scheibe != null) { bScheibe = scheibe.Mit(""); bScheibe.X = sr.X; bScheibe.Y = sr.Y; } }
                }
            }
            if (best == null) continue;
            string farbe = FarbeFuer(q); bool eigen = art.Count > 1 && art.All(t => t.Farbe == art[0].Farbe) || !fremd && art[0].WertFarbe != "" && art[0].WertFarbe != art[0].Farbe; if (!eigen) { if (best.WertFarbe != "" && best.WertFarbe == best.Farbe) best.WertFarbe = farbe; best.Farbe = farbe; }
            best.Art = "wert"; best.Warn = k?.Warn ?? 0; best.Rot = k?.Rot ?? 0; best.OhneName = false; best.Name = KurzName(best, q); if (best.Aussehen == "zahl" && best.Seite == "rechts" && best.B < 180) best.Seite = "links";
            if (bGrund != null) Grund(p, bGrund, bRand); if (bScheibe != null) p.Teile.Insert(bGrund != null ? p.Teile.IndexOf(bGrund) + 1 : 0, bScheibe); p.Teile.Add(best); Pruefe(p); return best;
        }
        return null;
    }
    public static void Weg(Profil p, Teil t) {
        Teil grund = GrundVon(p, t), scheibe = t.Art == "wert" ? ScheibeVon(p, t) : null; double[] vor = grund == null ? null : Luft(p, grund); p.Teile.Remove(t); if (scheibe != null && !p.Teile.Any(x => x.Art != "flaeche" && Drin(Kasten(scheibe), x))) p.Teile.Remove(scheibe);
        if (grund == null) return; double[] nach = Luft(p, grund); if (nach == null) { Rect weg = Rect.Inflate(Kasten(grund), 6, 6); p.Teile.RemoveAll(x => x == grund || x.Art == "flaeche" && weg.Contains(Kasten(x))); return; }
        if (vor == null) return; Rect a = Kasten(grund); double[] d = Enumerable.Range(0, 4).Select(i => grund.B >= BB - 1 && i % 2 == 0 ? 0 : Math.Max(0, nach[i] - Math.Max(vor[i], 0))).ToArray(); if (d.All(x => x < .5)) return; Grund(p, grund, new Rect(a.X + d[0], a.Y + d[1], Math.Max(12, a.Width - d[0] - d[2]), Math.Max(10, a.Height - d[1] - d[3])));
    }
    public static void Tausche(Teil t, string q) { Quelle k = Katalog.Finde(q); bool eigen = t.Farbe == FarbeFuer(t.Quelle); if (eigen) { if (t.WertFarbe == t.Farbe) t.WertFarbe = FarbeFuer(q); t.Farbe = FarbeFuer(q); } t.Quelle = q; t.Warn = k?.Warn ?? 0; t.Rot = k?.Rot ?? 0; t.Name = KurzName(t, q); }
    // in runden Formen ist wenig Platz: "M.2" statt "M.2 Temp", die Einheit steht ja dabei
    public static string KurzName(Teil t, string q) { Quelle k = Katalog.Finde(q); if (k == null || t.OhneName || Flach(t.Aussehen) || k.Einheit == "") return ""; string wo = Katalog.Wo(q); if (wo != "" && wo != "spiel" && wo.Length != 2) return ""; string n = k.Kurz; foreach (string w in new[] { " Temp", " Watt", " Volt", " Takt" }) if (n.EndsWith(w)) n = n.Substring(0, n.Length - w.Length); return wo.Length == 2 ? n + " " + wo : n; }
    public static Profil Original(Profil p) { List<Profil> l = Vorlagen(); return l.FirstOrDefault(x => x.Name == p.Entwurf) ?? l.FirstOrDefault(x => x.Name == p.Name) ?? l.FirstOrDefault(x => x.Name == System.Text.RegularExpressions.Regex.Replace(p.Name, " [0-9]+$", "")); }

    // ---------- Vorlagen ----------
    const string G = "#76E04B", C = "#3ED3E6", R = "#FF5A5F", Y = "#FFD84D", V = "#B99CFF", A = "#C5CEDB";
    public static string FarbeFuer(string q) => q.StartsWith("gpu.") ? G : q.StartsWith("cpu.") ? C : q.StartsWith("ram.") ? R : q.StartsWith("m2.") ? V : q.StartsWith("fps") || q.StartsWith("frame") ? Y : A;
    public static Teil W(string q, string aus, double x, double y, double b, double h, string name = "", string seite = "links") { Quelle k = Katalog.Finde(q); return new Teil { Quelle = q, Aussehen = aus, X = x, Y = y, B = b, H = h, Name = name, Farbe = FarbeFuer(q), Seite = seite, Warn = k?.Warn ?? 0, Rot = k?.Rot ?? 0 }; }
    static Teil F(double x, double y, double b, double h, int deck = 45, int ecken = 12) => new Teil { Art = "flaeche", Farbe = "#0B0E14", X = x, Y = y, B = b, H = h, Deck = deck, Ecken = ecken };
    static Profil N(string name, params Teil[] t) { Profil p = new Profil { Name = name, Entwurf = name, Form = "frei", Teile = t.ToList() }; Pruefe(p); return p; }
    public static List<Profil> Vorlagen() {
        List<Profil> l = new List<Profil>();
        l.Add(N("Schlicht", W("fps", "zahl", 20, 16, 190, 34), W("gpu.last", "zahl", 20, 54, 190, 30), W("gpu.temp", "zahl", 20, 86, 190, 30), W("cpu.last", "zahl", 20, 118, 190, 30), W("cpu.temp", "zahl", 20, 150, 190, 30)));
        l.Add(N("Ringe", F(12, 12, 616, 132), W("fps", "ring", 24, 22, 112, 112), W("gpu.last", "ring", 144, 22, 112, 112), W("gpu.temp", "ring", 264, 22, 112, 112, "GPU"), W("cpu.last", "ring", 384, 22, 112, 112), W("cpu.temp", "ring", 504, 22, 112, 112, "CPU")));
        l.Add(N("Balken", F(12, 12, 330, 326), W("fps", "zahl", 28, 20, 298, 44), W("gpu.last", "balken", 28, 72, 298, 38), W("gpu.temp", "balken", 28, 116, 298, 38), W("gpu.vramp", "balken", 28, 160, 298, 38), W("cpu.last", "balken", 28, 204, 298, 38), W("cpu.temp", "balken", 28, 248, 298, 38), W("ram.prozent", "balken", 28, 292, 298, 38)));
        string[] q = { "fps", "fps.1", "gpu.last", "gpu.temp", "cpu.last", "cpu.temp", "ram.belegt", "ping" }; List<Teil> o = new List<Teil> { F(300, 0, 1320, 38, 50, 0) }; for (int i = 0; i < q.Length; i++) o.Add(W(q[i], "zahl", 314 + i * 163, 5, 150, 28)); l.Add(N("Infoleiste oben", o.ToArray()));
        l.Add(N("Ecken", W("fps", "zahl", 20, 16, 200, 84), W("frametime", "verlauf", 20, 106, 240, 76), W("gpu.last", "ring", 1668, 16, 112, 112), W("gpu.temp", "ring", 1788, 16, 112, 112, "Temp"), W("cpu.last", "ring", 20, 952, 112, 112), W("cpu.temp", "ring", 140, 952, 112, 112, "Temp"), W("ram.belegt", "zahl", 1690, 962, 210, 32), W("m2.temp@spiel", "zahl", 1690, 996, 210, 32), W("ping", "zahl", 1690, 1030, 210, 32)));
        l.Add(N("Große FPS", W("fps", "zahl", 1640, 16, 260, 150, "", "rechts"), W("fps.1", "zahl", 1690, 172, 210, 32), W("frametime", "verlauf", 1640, 210, 260, 80)));
        Teil ft = W("frametime", "verlauf", 20, 60, 380, 92); ft.Farbe = ft.WertFarbe = "#FF2A1F"; ft.Schrift = "Consolas"; Teil ff = W("fps", "zahl", 20, 16, 200, 38); ff.Farbe = ff.WertFarbe = "#FF2A1F"; ff.Schrift = "Consolas"; l.Add(N("Frametime", ff, ft));
        const string OR = "#FF9A2E"; Func<Teil, string, string, Teil> f2 = (x, n, w) => { x.Farbe = n; x.WertFarbe = w; return x; }; Func<string, double, Teil> z1 = (x, y) => f2(W(x, "zahl", 196, y, 270, 30), "#FFFFFF", OR);
        l.Add(N("Tachos", F(12, 12, 470, 700, 60, 4), f2(W("gpu.last", "tacho", 28, 26, 150, 150), OR, ""), f2(W("gpu.name", "zahl", 28, 176, 150, 32, "", "mitte"), G, ""), z1("gpu.takt", 36), z1("gpu.vram", 68), z1("gpu.temp", 100), f2(W("gpu.watt", "zahl", 196, 176, 270, 32), G, ""),
            f2(W("cpu.last", "tacho", 28, 234, 150, 150), OR, ""), f2(W("cpu.name", "zahl", 28, 384, 150, 32, "", "mitte"), C, ""), z1("cpu.takt", 244), z1("kuehl.luefter", 276), z1("cpu.temp", 308), f2(W("cpu.watt", "zahl", 196, 384, 270, 32), C, ""),
            f2(W("ram.prozent", "tacho", 28, 442, 150, 150), OR, ""), new Teil { Art = "text", Name = "Speicher", Farbe = OR, X = 28, Y = 592, B = 150, H = 32, Seite = "mitte" }, z1("ram.belegt", 452), f2(z1("fps.01", 484), "#FFFFFF", G), f2(z1("fps.1", 516), "#FFFFFF", G), f2(W("frametime", "verlauf", 196, 560, 270, 60), G, OR), f2(W("fps", "zahl", 28, 640, 150, 50), G, ""), f2(W("fps.avg", "zahl", 196, 650, 270, 34), "#FFFFFF", G)));
        // wie das bekannte Overlay: Name vorne, Werte in Spalten, unten zwei Kurven
        const string GR = "#19FF4B", RO = "#FF2020", BL = "#2E9BE6", RS = "#D79292", CO = "Consolas"; List<Teil> kl = new List<Teil>(); Action<double, string, string, string, string[]> reihe = (y, q, name, farbe, werte) => { kl.Add(q != "" ? W(q, "zahl", 20, y, 270, 40) : new Teil { Art = "text", Name = name, X = 20, Y = y, B = 270, H = 40 }); kl[kl.Count - 1].Farbe = farbe; for (int i = 0; i < werte.Length; i++) { Teil x = W(werte[i], "zahl", 296 + i * 152 + (i == 2 ? 12 : 0), y, i == 2 ? 184 : 146, 40, "", "rechts"); x.OhneName = true; x.Farbe = x.WertFarbe = "#FF8A1E"; kl.Add(x); } };
        reihe(16, "gpu.name", "", GR, new[] { "gpu.temp", "gpu.last", "gpu.takt" }); reihe(58, "", "GPU-Speicher", GR, new[] { "gpu.vram", "gpu.vramtakt" }); reihe(100, "cpu.name", "", RO, new[] { "cpu.temp", "cpu.last", "cpu.takt" }); reihe(142, "", "RAM", BL, new[] { "ram.belegt", "ram.takt" });
        string[] fq = { "fps.max", "fps.avg", "fps.1", "fps.01", "fps" }, fn = { "Höchste FPS", "Schnitt", "Low 1 %", "Low 0,1 %", "FPS" }; for (int i = 0; i < 5; i++) kl.Add(f2(W(fq[i], "zahl", 20, 184 + i * 42, 422, 40, fn[i]), RS, "")); kl.Add(f2(W("fps", "verlauf", 20, 400, 726, 84, "Bildrate"), "#FFFFFF", "")); kl.Add(f2(W("frametime", "verlauf", 20, 492, 726, 84), "#FFFFFF", "")); foreach (Teil x in kl) x.Schrift = CO; l.Add(N("Klassisch", kl.ToArray()));
        // eigene Entwuerfe
        Func<double, double, double, double, string, Teil> strich = (x, y, b, h, c) => new Teil { Art = "flaeche", Farbe = c, X = x, Y = y, B = b, H = h, Ecken = 2 }; Func<Teil, Teil> stumm = x => { x.OhneName = true; return x; };
        l.Add(N("Cockpit", F(690, 34, 540, 94, 55, 47), F(885, 8, 150, 150, 60, 60), f2(W("fps", "tacho", 890, 12, 140, 140), "#3EE6C1", ""), W("gpu.last", "ring", 704, 41, 80, 80), W("gpu.temp", "ring", 794, 41, 80, 80, "Temp"), W("cpu.last", "ring", 1046, 41, 80, 80), W("cpu.temp", "ring", 1136, 41, 80, 80, "Temp")));
        List<Teil> kt = new List<Teil>(); Action<double, string, string, string, string, string> karte = (y, c, kopf, a1, a2, kurve) => { kt.Add(F(1620, y, 284, 126, 55, 10)); kt.Add(strich(1620, y + 12, 5, 102, c)); kt.Add(W(kopf, "zahl", 1640, y + 8, 250, 28)); kt.Add(f2(W(a1, "zahl", 1640, y + 38, 118, 28), "#AEB8C6", "")); kt.Add(f2(W(a2, "zahl", 1772, y + 38, 118, 28), "#AEB8C6", "")); kt.Add(stumm(W(kurve, "verlauf", 1640, y + 70, 250, 46))); for (int i = kt.Count - 4; i < kt.Count; i += i == kt.Count - 4 ? 3 : 9) kt[i].Farbe = c; };
        karte(16, Y, "fps", "fps.1", "fps.avg", "frametime"); karte(150, G, "gpu.name", "gpu.last", "gpu.temp", "gpu.watt"); karte(284, C, "cpu.name", "cpu.last", "cpu.temp", "cpu.watt"); l.Add(N("Karten", kt.ToArray()));
        List<Teil> sa = new List<Teil> { F(1822, 200, 90, 680, 50, 45) }; string[] sq = { "fps", "gpu.last", "gpu.temp", "cpu.last", "cpu.temp", "ram.prozent", "gpu.vramp", "ping" }, sn = { "", "GPU", "GPU Temp", "CPU", "CPU Temp", "RAM", "VRAM", "Ping" }; for (int i = 0; i < 8; i++) sa.Add(W(sq[i], "ring", 1830, 210 + i * 83, 74, 74, sn[i])); l.Add(N("Säule rechts", sa.ToArray()));
        List<Teil> st = new List<Teil> { F(0, 1040, 1920, 40, 60, 0), strich(0, 1038, 1920, 3, "#3EE6C1") }; string[] uq = { "gpu.name", "gpu.last", "gpu.temp", "gpu.watt", "fps", "fps.1", "cpu.name", "cpu.last", "cpu.temp", "cpu.takt", "ram.belegt" }; for (int i = 0; i < 11; i++) { Teil x = W(uq[i], "zahl", 14 + i * 173, 1046, 160, 28, uq[i] == "cpu.takt" ? "Takt" : ""); if (uq[i] == "fps") { x.Farbe = x.WertFarbe = "#3EE6C1"; } st.Add(x); } l.Add(N("Infoleiste unten", st.ToArray()));
        l.Add(N("Alles drin", F(12, 12, 392, 1030, 50), W("fps", "zahl", 28, 20, 170, 84), W("fps.1", "zahl", 214, 28, 174, 34), W("fps.avg", "zahl", 214, 66, 174, 34), W("frametime", "verlauf", 28, 110, 360, 74),
            W("gpu.name", "zahl", 28, 192, 360, 32), W("gpu.last", "ring", 28, 228, 112, 112), W("gpu.temp", "ring", 152, 228, 112, 112, "Temp"), W("gpu.watt", "ring", 276, 228, 112, 112, "Watt"), W("gpu.vram", "balken", 28, 346, 360, 36),
            W("cpu.name", "zahl", 28, 392, 360, 32), W("cpu.last", "ring", 28, 428, 112, 112), W("cpu.temp", "ring", 152, 428, 112, 112, "Temp"), W("cpu.watt", "ring", 276, 428, 112, 112, "Watt"), new Teil { Art = "kerne", Farbe = C, X = 28, Y = 578, B = 360, H = 164 }, W("cpu.takt", "zahl", 28, 546, 360, 28),
            W("ram.belegt", "balken", 28, 750, 360, 36), W("ram.temp", "zahl", 28, 792, 360, 28), W("m2.temp@spiel", "zahl", 28, 824, 360, 28), W("m2.lesen@spiel", "zahl", 28, 854, 360, 28), W("m2.schreiben@spiel", "zahl", 28, 884, 360, 28), W("kuehl.luefter", "zahl", 28, 914, 360, 28), W("netz.mbit.runter", "zahl", 28, 944, 360, 28), W("netz.mbit.hoch", "zahl", 28, 974, 360, 28), W("ping", "zahl", 28, 1004, 360, 28)));
        // runde Entwuerfe, stehen vorne
        List<Profil> r = new List<Profil>(); Func<double, double, double, int, Teil> kreis = (x, y, g, deck) => F(x, y, g, g, deck, (int)(g / 2)); Func<string, string, double, double, double, string, string, Teil> rund = (q0, aus, x, y, g, farbe, name) => { Teil z = W(q0, aus, x, y, g, g, name); if (farbe != "") z.Farbe = farbe; return z; };
        // aussen Last, innen Temperatur
        Action<List<Teil>, string, string, double, double, string, string> doppel = (o2, last, temp, x, y, aussen, innen) => { o2.Add(rund(last, "bogen", x, y, 140, aussen, "")); o2.Add(stumm(rund(temp, "ring", x + 19, y + 19, 102, innen, ""))); };
        r.Add(N("Rennwagen", kreis(685, 830, 240, 60), kreis(995, 830, 240, 60), rund("fps", "nadel", 690, 835, 230, "#FF6A3D", ""), rund("gpu.last", "nadel", 1000, 835, 230, "#3ED3E6", ""), rund("gpu.temp", "ring", 919, 852, 82, "", "GPU"), rund("cpu.temp", "ring", 919, 946, 82, "", "CPU")));
        List<Teil> dr = new List<Teil> { F(12, 12, 482, 196, 50, 16) }; doppel(dr, "gpu.last", "gpu.temp", 26, 22, G, "#D6F96B"); doppel(dr, "cpu.last", "cpu.temp", 183, 22, C, "#7AA8FF"); doppel(dr, "ram.prozent", "ram.temp", 340, 22, R, "#FF9F43"); dr.Add(W("gpu.last", "zahl", 32, 170, 128, 28)); dr.Add(W("cpu.last", "zahl", 189, 170, 128, 28)); dr.Add(W("ram.prozent", "zahl", 346, 170, 128, 28)); r.Add(N("Doppelringe", dr.ToArray()));
        r.Add(N("LED-Ringe", F(12, 12, 604, 152, 55, 20), rund("fps", "punkte", 20, 20, 136, "#FFD84D", ""), rund("gpu.last", "punkte", 168, 20, 136, "#39FF88", ""), rund("cpu.last", "punkte", 316, 20, 136, "#22E6FF", ""), rund("ram.prozent", "punkte", 464, 20, 136, "#FF4FD8", "")));
        List<Teil> pl = new List<Teil> { kreis(1696, 16, 198, 55), rund("fps", "tacho", 1702, 22, 186, "#3EE6C1", "") }; string[] pq = { "ram.prozent", "cpu.temp", "cpu.last", "gpu.temp", "gpu.last" }, pn = { "RAM", "°C CPU", "CPU", "°C GPU", "GPU" }; for (int i = 0; i < 5; i++) { double w = (58 + i * 33) * Math.PI / 180, x = Math.Round(1795 + 152 * Math.Cos(w) - 39), y = Math.Round(115 + 152 * Math.Sin(w) - 39); pl.Add(kreis(x, y, 78, 50)); pl.Add(rund(pq[i], "ring", x + 3, y + 3, 72, "", pn[i])); } r.Add(N("Planeten", pl.ToArray()));
        string[] nq = { "fps", "gpu.last", "gpu.temp", "ping", "cpu.last", "cpu.temp" }, nn = { "", "GPU", "Temp", "Ping", "CPU", "Temp" }, nf = { "#FFE600", "#39FF88", "#B6FF3C", "#A66BFF", "#22E6FF", "#FF4FD8" }; r.Add(N("Neonringe", nq.Select((x, i) => { Teil z = rund(x, "ring", 20 + i % 3 * 122, 16 + i / 3 * 122, 112, nf[i], nn[i]); z.WertFarbe = nf[i]; return z; }).ToArray()));
        List<Teil> re = new List<Teil> { rund("fps", "punkte", 20, 16, 150, "#FFD84D", "") }; doppel(re, "gpu.last", "gpu.temp", 1760, 16, G, "#D6F96B"); doppel(re, "cpu.last", "cpu.temp", 20, 924, C, "#7AA8FF"); re.Add(rund("ram.prozent", "punkte", 1764, 928, 136, "#FF5A5F", "")); r.Add(N("Rund in den Ecken", re.ToArray()));
        r.Add(N("Nur Tacho", kreis(16, 12, 188, 50), rund("fps", "tacho", 20, 16, 180, "#3EE6C1", ""), f2(stumm(W("frametime", "verlauf", 20, 206, 180, 50)), "#3EE6C1", "")));
        // zweite Reihe runder Entwuerfe
        List<Profil> n2 = new List<Profil>(); Func<string, string, double, double, double, double, string, string, Teil> form = (q0, aus, x, y, b, h, farbe, name) => { Teil z = W(q0, aus, x, y, b, h, name); if (farbe != "") z.Farbe = farbe; return z; };
        n2.Add(N("Kugeln", rund("fps", "kugel", 20, 16, 120, "#3EE6C1", ""), rund("gpu.last", "kugel", 146, 16, 120, G, "GPU"), rund("gpu.temp", "kugel", 272, 16, 120, "#FF9F43", "GPU"), rund("cpu.last", "kugel", 398, 16, 120, C, "CPU"), rund("cpu.temp", "kugel", 524, 16, 120, "#FF7A5C", "CPU"), rund("ram.prozent", "kugel", 650, 16, 120, "#C77DFF", "RAM")));
        string[] iq = { "fps", "gpu.last", "gpu.temp", "ram.prozent", "cpu.last", "cpu.temp" }, iname = { "", "GPU", "GPU Temp", "RAM", "CPU", "CPU Temp" }; List<Teil> fl = new List<Teil> { F(12, 12, 502, 340, 66, 18) }; for (int i = 0; i < 6; i++) { double x = 22 + i % 3 * 162, y = 22 + i / 3 * 162; fl.Add(kreis(x, y, 158, 75)); fl.Add(rund(iq[i], "nadel", x + 5, y + 5, 148, "#FFC24B", iname[i])); } n2.Add(N("Flugzeug", fl.ToArray()));
        n2.Add(N("Radar", rund("fps", "radar", 20, 16, 190, "#39FF88", ""), rund("gpu.last", "radar", 218, 16, 120, "#39FF88", "GPU"), rund("cpu.last", "radar", 346, 16, 120, "#39FF88", "CPU"), rund("gpu.temp", "radar", 218, 142, 96, "#39FF88", "GPU"), rund("cpu.temp", "radar", 322, 142, 96, "#39FF88", "CPU")));
        n2.Add(N("Tankuhren", F(12, 12, 572, 200, 62, 18), form("gpu.vramp", "tank", 24, 56, 170, 130, "#FFC24B", "VRAM"), rund("fps", "nadel", 208, 20, 180, "#FF6A3D", ""), form("ram.prozent", "tank", 402, 56, 170, 130, "#FFC24B", "RAM")));
        n2.Add(N("Halbkreise", form("gpu.last", "halb", 456, 976, 160, 94, G, "GPU"), form("gpu.temp", "halb", 626, 976, 160, 94, "#FF9F43", "GPU Temp"), form("fps", "halb", 806, 892, 308, 180, "#3EE6C1", ""), form("cpu.last", "halb", 1134, 976, 160, 94, C, "CPU"), form("cpu.temp", "halb", 1304, 976, 160, 94, "#FF9F43", "CPU Temp")));
        Teil am = W("fps", "zahl", 92, 90, 64, 42, "", "mitte"); am.OhneName = true; Func<string, double, string, string, Teil> az = (q0, y, farbe, name) => form(q0, "zahl", 244, y, 150, 34, farbe, name); n2.Add(N("Zielscheibe", F(12, 12, 396, 212, 55, 20), rund("gpu.last", "bogen", 26, 18, 196, "#FF3B6B", ""), rund("cpu.last", "bogen", 50, 42, 148, "#A4FF3C", ""), rund("ram.prozent", "bogen", 69, 61, 110, "#22E6FF", ""), am, az("gpu.last", 50, "#FF3B6B", "GPU"), az("cpu.last", 96, "#A4FF3C", "CPU"), az("ram.prozent", 142, "#22E6FF", "RAM")));
        string[] vq = { "gpu.last", "gpu.temp", "gpu.vramp", "cpu.last", "cpu.temp", "ram.prozent" }, vn = { "GPU", "Temp", "VRAM", "CPU", "Temp", "RAM" }; List<Teil> pg = new List<Teil> { F(12, 12, 356, 258, 60, 12) }; for (int i = 0; i < 6; i++) pg.Add(form(vq[i], "saeule", 20 + i * 57, 22, 54, 240, i < 3 ? G : i < 5 ? C : "#C77DFF", vn[i])); n2.Add(N("Pegel", pg.ToArray()));
        string[] kq = { "gpu.last", "gpu.temp", "cpu.last", "cpu.temp", "ram.prozent" }, kn = { "GPU", "GPU Temp", "CPU", "CPU Temp", "RAM" }; List<Teil> pk = new List<Teil> { rund("fps", "punkte", 14, 200, 124, "#FFD84D", "") }; for (int i = 0; i < 5; i++) pk.Add(rund(kq[i], "punkte", 30, 330 + i * 98, 92, i < 2 ? "#39FF88" : i < 4 ? "#22E6FF" : "#FF4FD8", kn[i])); n2.Add(N("Perlenkette", pk.ToArray()));
        List<Teil> dg = new List<Teil> { F(12, 12, 300, 222, 78, 6), W("fps", "zahl", 26, 18, 272, 84, "", "mitte") }; dg[1].OhneName = true; string[] gq = { "gpu.last", "gpu.temp", "cpu.last", "cpu.temp" }, gn = { "GPU", "GPU TEMP", "CPU", "CPU TEMP" }; for (int i = 0; i < 4; i++) dg.Add(W(gq[i], "zahl", 26, 106 + i * 30, 272, 29, gn[i])); foreach (Teil x in dg.Skip(1)) { x.Schrift = "Consolas"; x.Farbe = x.WertFarbe = "#39FF5A"; } n2.Add(N("Digitaluhr", dg.ToArray()));
        n2.Add(N("Mini-Ring", rund("fps", "ring", 20, 16, 88, "#3EE6C1", "")));
        r.InsertRange(0, n2);
        r.AddRange(l.OrderBy(x => x.Name == "Cockpit" ? 0 : x.Name == "Tachos" ? 1 : x.Name == "Ringe" ? 2 : x.Name == "Säule rechts" ? 3 : 4));
        // CPU-Takt in jedes Design mit CPU-Werten: Platz suchen, Hintergrund bei Bedarf verlaengern
        Action<string, double, double, double, double, string, double> takt = (name, x, y, b, h, titel, mehr) => { Profil p = r.First(z => z.Name == name); Teil c = p.Teile.First(z => z.Quelle.StartsWith("cpu.")), n = W("cpu.takt", "zahl", x, y, b, h, titel, titel == "" || b < h * 2.9 ? "mitte" : "links"); n.OhneName = titel == ""; n.Farbe = c.Farbe; n.WertFarbe = c.WertFarbe; n.Schrift = c.Schrift; if (mehr > 0) p.Teile.Where(z => z.Art == "flaeche").OrderBy(z => z.Y + z.H).Last().H += mehr; p.Teile.Add(n); };
        takt("Kugeln", 398, 142, 246, 30, "CPU Takt", 0); takt("Flugzeug", 140, 347, 246, 30, "CPU Takt", 34); takt("Radar", 20, 210, 190, 28, "CPU", 0); takt("Halbkreise", 1176, 940, 246, 30, "CPU Takt", 0); takt("Zielscheibe", 244, 184, 150, 28, "Takt", 0); takt("Pegel", 58, 266, 264, 28, "CPU Takt", 34); takt("Perlenkette", 14, 818, 130, 50, "CPU Takt", 0); takt("Digitaluhr", 26, 226, 272, 29, "CPU TAKT", 30);
        takt("Rennwagen", 900, 1034, 120, 30, "", 0); takt("Doppelringe", 189, 198, 128, 26, "", 24); takt("LED-Ringe", 316, 156, 136, 26, "", 26); takt("Planeten", 1700, 312, 194, 28, "CPU", 0); takt("Neonringe", 142, 254, 234, 28, "CPU Takt", 0); takt("Rund in den Ecken", 166, 1014, 150, 54, "CPU Takt", 0); takt("Cockpit", 1046, 132, 170, 26, "CPU", 0); takt("Ringe", 384, 136, 232, 28, "CPU Takt", 28); takt("Säule rechts", 1828, 872, 78, 46, "CPU Takt", 46);
        takt("Schlicht", 20, 182, 190, 30, "Takt", 0); takt("Balken", 28, 334, 298, 32, "CPU Takt", 36); takt("Ecken", 20, 916, 232, 30, "CPU Takt", 0); takt("Karten", 1640, 410, 250, 28, "Takt", 32);
        Profil ob = r.First(z => z.Name == "Infoleiste oben"); foreach (Teil z in ob.Teile) z.X -= 82; ob.Teile[0].B = 1484; takt("Infoleiste oben", 1536, 5, 150, 28, "Takt", 0);
        // dritte Reihe (2.7), fast alle mit M.2-Temperatur
        List<Profil> n3 = new List<Profil>(); const string MT = "m2.temp@spiel", OG = "#FF9F43", LI = "#C77DFF"; Func<string, double, double, double, double, string, string, Teil> za = (q0, x, y, b, h, farbe, name) => form(q0, "zahl", x, y, b, h, farbe, name);
        n3.Add(N("Bienenwaben", form("gpu.last", "wabe", 80, 16, 116, 132, G, "GPU"), form("gpu.temp", "wabe", 200, 16, 116, 132, OG, "GPU"), form("ram.prozent", "wabe", 20, 120, 116, 132, LI, "RAM"), form("fps", "wabe", 140, 120, 116, 132, "#FFD84D", ""), form(MT, "wabe", 260, 120, 116, 132, V, "M.2"), form("cpu.last", "wabe", 80, 224, 116, 132, C, "CPU"), form("cpu.temp", "wabe", 200, 224, 116, 132, "#FF7A5C", "CPU"), za("cpu.takt", 80, 360, 236, 30, C, "CPU Takt")));
        string[] tq = { "gpu.temp", "cpu.temp", "ram.temp", MT }, tn = { "GPU", "CPU", "RAM", "M.2" }, tf = { G, C, R, V }; List<Teil> th = new List<Teil> { F(12, 12, 392, 256, 60, 16) }; for (int i = 0; i < 4; i++) th.Add(form(tq[i], "thermo", 24 + i * 94, 22, 84, 200, tf[i], tn[i])); th.Add(za("fps", 28, 228, 150, 32, Y, "")); th.Add(za("cpu.takt", 194, 228, 194, 32, C, "CPU Takt")); n3.Add(N("Thermometer", th.ToArray()));
        string[] bq = { "gpu.last", "gpu.vramp", "cpu.last", "ram.prozent" }; List<Teil> ba = new List<Teil> { F(12, 12, 316, 366, 60, 14), za("fps", 28, 20, 284, 44, Y, "") }; for (int i = 0; i < 4; i++) ba.Add(W(bq[i], "akku", 28, 72 + i * 58, 284, 50)); ba.Add(za(MT, 28, 306, 284, 30, V, "")); ba.Add(za("cpu.takt", 28, 338, 284, 30, C, "CPU Takt")); n3.Add(N("Batterien", ba.ToArray()));
        n3.Add(N("Turbo", F(636, 958, 648, 112, 60, 18), form("gpu.last", "schraeg", 652, 966, 200, 46, G, "GPU"), form("gpu.temp", "schraeg", 652, 1016, 200, 46, OG, "GPU Temp"), form("cpu.last", "schraeg", 1068, 966, 200, 46, C, "CPU"), form("cpu.temp", "schraeg", 1068, 1016, 200, 46, "#FF7A5C", "CPU Temp"), stumm(W("fps", "zahl", 868, 962, 184, 68, "", "mitte")), W("cpu.takt", "zahl", 868, 1032, 184, 28, "CPU Takt")));
        string[] dq = { "gpu.last", "gpu.temp", "cpu.last", "fps", "cpu.temp", "ram.prozent", MT }, dn = { "GPU", "GPU", "CPU", "", "CPU", "RAM", "M.2" }, df = { G, OG, C, Y, "#FF7A5C", LI, V }; List<Teil> di = new List<Teil>(); for (int i = 0; i < 7; i++) di.Add(form(dq[i], "raute", 20 + i * 69, i % 2 == 0 ? 16 : 85, 130, 130, df[i], dn[i])); di.Add(za("cpu.takt", 172, 220, 246, 30, C, "CPU Takt")); n3.Add(N("Diamanten", di.ToArray()));
        string[] lq = { "gpu.last", "gpu.temp", "fps", "cpu.last", "cpu.temp", MT }, ln = { "GPU", "GPU", "", "CPU", "CPU", "M.2" }, lf = { G, "#D6F96B", "#FFFFFF", C, "#7AA8FF", V }; List<Teil> li = new List<Teil>(); for (int i = 0; i < 6; i++) li.Add(form(lq[i], "voll", 1548 + i % 3 * 122, 16 + i / 3 * 122, 114, 114, lf[i], ln[i])); li.Add(za("cpu.takt", 1610, 256, 236, 30, C, "CPU Takt")); n3.Add(N("Lichtkreise", li.ToArray()));
        string[] xq = { "fps", "gpu.last", "gpu.temp", "gpu.vramp", "gpu.watt", "ram.prozent", "cpu.last", "cpu.temp", "ram.temp", MT }, xn = { "", "GPU", "GPU", "VRAM", "Watt", "RAM", "CPU", "CPU", "RAM", "M.2" }, xf = { "#3EE6C1", G, OG, "#D6F96B", "#FFD84D", LI, C, "#FF7A5C", R, V }; List<Teil> xl = new List<Teil>(); for (int i = 0; i < 10; i++) xl.Add(rund(xq[i], "kugel", 20 + i % 5 * 126, 16 + i / 5 * 126, 120, xf[i], xn[i])); xl.Add(za("cpu.takt", 146, 268, 246, 30, C, "CPU Takt")); n3.Add(N("Kugeln XL", xl.ToArray()));
        n3.Add(N("Laufwerk", F(12, 12, 340, 144, 60, 16), form(MT, "voll", 22, 24, 120, 120, V, "M.2"), W("fps", "zahl", 156, 20, 184, 30), W("m2.lesen@spiel", "zahl", 156, 52, 184, 30, "Lesen"), W("m2.schreiben@spiel", "zahl", 156, 84, 184, 30, "Schreiben"), W("m2.aktiv@spiel", "zahl", 156, 116, 184, 30, "Aktiv")));
        string[] eq = { "fps", "gpu.temp", "gpu.vramtemp", "cpu.temp", "cpu.takt", "ram.temp", MT, "mb.vrm" }, en = { "", "GPU", "VRAM", "CPU", "Takt", "RAM", "M.2", "VRM" }; List<Teil> tl = new List<Teil> { F(300, 0, 1320, 38, 55, 0) }; for (int i = 0; i < 8; i++) tl.Add(W(eq[i], "zahl", 314 + i * 163, 5, 150, 28, en[i])); n3.Add(N("Temperaturleiste", tl.ToArray()));
        string[] mq = { "fps", "gpu.temp", "cpu.temp", MT }, mn = { "", "GPU", "CPU", "M.2" }, mf = { "#3EE6C1", G, C, V }; List<Teil> mk = new List<Teil>(); for (int i = 0; i < 4; i++) mk.Add(form(mq[i], "voll", 20 + i * 94, 16, 88, 88, mf[i], mn[i])); mk.Add(za("cpu.takt", 114, 106, 182, 26, C, "Takt")); n3.Add(N("Mini-Kreise", mk.ToArray()));
        // neuere Designs zuerst, dann die uebrigen
        List<Profil> mehr = new List<Profil>(); MehrVorlagen(mehr); n3.InsertRange(0, NeuVorlagen().Concat(mehr).Concat(EdelVorlagen())); r.InsertRange(0, n3); return r;
    }
}

// ---------- kleiner Bildschirm: freies Design in der Groesse und am Platz wie im Spiel ----------
class Schirmbild : FrameworkElement {
    public Lage L; public Profil P; public double Breit, Hoch, M;       // Bildschirm in Bildpunkten, Massstab
    public static double Anteil(Profil p, double b, double h) { double k, a = 0; foreach (Frei.Gruppe g in Frei.Gruppen(p)) { Rect o = Frei.Ort(g.R, b, h, p.Groesse, out k); a += Math.Min(o.Width, b) * Math.Min(o.Height, h); } return Math.Min(1, a / (b * h)); }
    protected override void OnRender(DrawingContext d) { if (P == null || P.Form != "frei") return; double k, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; foreach (Frei.Gruppe g in Frei.Gruppen(P)) { Rect o = Frei.Ort(g.R, Breit, Hoch, P.Groesse, out k); Frei.Alles(d, L, P, g.Teile, k * M, o.X * M - g.R.X * k * M, o.Y * M - g.R.Y * k * M, dpi, false); } }
}

// ---------- kleines durchsichtiges Fenster fuer eine Gruppe ----------
class Teilfenster : Window {
    class Flaeche : FrameworkElement { public Teilfenster F; protected override void OnRender(DrawingContext d) { if (F.g == null || F.p == null) return; double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX, k = F.k / dpi, r = Rand / dpi; if (F.schieben) d.DrawRectangle(Farb.Pinsel("#000000", .35), new Pen(Farb.Pinsel("#3B82F6"), 2), new Rect(1, 1, Math.Max(1, ActualWidth - 2), Math.Max(1, ActualHeight - 2))); Frei.Alles(d, F.L, F.p, F.g.Teile, k, r - F.g.R.X * k, r - F.g.R.Y * k, dpi, false); } }
    const int Rand = 6; readonly Flaeche f = new Flaeche(); readonly Lage L; Frei.Gruppe g; Profil p; double k; Rect soll; bool schieben; IntPtr griff; public event Action Verschoben;
    public Teilfenster(Lage l) {
        L = l; f.F = this; Title = "FPS-Overlay Teil"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; Focusable = false; Left = Top = 0; Content = f;
        SourceInitialized += (s, e) => { griff = new WindowInteropHelper(this).Handle; Ueber.Durch(griff, !schieben); };
        MouseLeftButtonDown += (s, e) => { if (!schieben || g == null) return; try { DragMove(); } catch (InvalidOperationException) { } Fenster32.R r; if (!Ueber.GetWindowRect(griff, out r)) return; double dx = (r.L - soll.X) / k, dy = (r.O - soll.Y) / k; dx = Math.Max(-g.R.X, Math.Min(Frei.BB - g.R.Right, dx)); dy = Math.Max(-g.R.Y, Math.Min(Frei.BH - g.R.Bottom, dy)); foreach (Teil t in g.Teile) { t.X = Math.Round(t.X + dx); t.Y = Math.Round(t.Y + dy); } Frei.Pruefe(p); Verschoben?.Invoke(); };
    }
    public void Zeig(Profil q, Frei.Gruppe n, Fenster32.R s, bool verschiebbar) {
        if (IsVisible && schieben && Mouse.LeftButton == MouseButtonState.Pressed) return; g = n; p = q; if (schieben != verschiebbar) { schieben = verschiebbar; Cursor = schieben ? Cursors.SizeAll : Cursors.Arrow; if (griff != IntPtr.Zero) Ueber.Durch(griff, !schieben); }
        Rect o = Frei.Ort(n.R, s.Re - s.L, s.U - s.O, q.Groesse, out k); soll = new Rect(Math.Round(s.L + o.X - Rand), Math.Round(s.O + o.Y - Rand), Math.Ceiling(o.Width) + 2 * Rand, Math.Ceiling(o.Height) + 2 * Rand); double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX, b = soll.Width / dpi, h = soll.Height / dpi; if (Math.Abs(b - (double.IsNaN(Width) ? 0 : Width)) > .01) Width = b; if (Math.Abs(h - (double.IsNaN(Height) ? 0 : Height)) > .01) Height = h;
        if (!IsVisible) Show(); Ueber.SetWindowPos(griff, new IntPtr(-1), (int)soll.X, (int)soll.Y, 0, 0, 0x1 | 0x10 | 0x200); f.InvalidateVisual();
    }
}
