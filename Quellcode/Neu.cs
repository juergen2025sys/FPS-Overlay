// FPS-Overlay: neuere Designs mit Verlaufssaeulen, Umlaufbahn, Senderskala und Zeichenpapier
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

static partial class Frei {
    // Zeichenpapier: feines und grobes Raster, doppelter Rahmen
    static void Raster(DrawingContext d, Teil t, Rect r, double k) {
        Color f = Fa(t.Farbe); d.DrawRectangle(Merk("ra" + t.Farbe, () => new LinearGradientBrush(Zu(f, Colors.White, .07), Zu(f, Colors.Black, .3), 70)), null, r); double je = 14 * k; Pen fein = new Pen(Farb.Pinsel("#FFFFFF", .06), .8 * k), grob = new Pen(Farb.Pinsel("#FFFFFF", .13), .8 * k);
        int i = 0; for (double x = r.X + je; x < r.Right - 1; x += je) d.DrawLine(++i % 5 == 0 ? grob : fein, new Point(x, r.Y), new Point(x, r.Bottom)); i = 0; for (double y = r.Y + je; y < r.Bottom - 1; y += je) d.DrawLine(++i % 5 == 0 ? grob : fein, new Point(r.X, y), new Point(r.Right, y));
        d.DrawRectangle(null, new Pen(Farb.Pinsel("#DDF1FF", .8), 1.6 * k), Rect.Inflate(r, -5 * k, -5 * k)); d.DrawRectangle(null, new Pen(Farb.Pinsel("#DDF1FF", .35), .8 * k), Rect.Inflate(r, -9 * k, -9 * k));
    }
    // true = gezeichnet
    static bool NeuArt(DrawingContext d, Lage L, Profil p, Teil t, Rect r, double k, double dpi, string name, string text, string einheit, double? v, bool warn, string wf, string zf, string f1, string f2, double a) {
        Point m = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); double g = Math.Min(r.Width, r.Height), R0 = g / 2;
        if (t.Aussehen == "eq") {
            double kopf = r.Height * .36; EPaar(d, name, text, einheit, new Rect(r.X, r.Y, r.Width, kopf), "#C3CAD5", zf, p, t, dpi); Rect f = new Rect(r.X, r.Y + kopf * 1.12, r.Width, r.Height - kopf * 1.12);
            List<double> w = Verlauf(t.Quelle, v); if (w.Count < 12 && L.Beispiel && v.HasValue) w = Enumerable.Range(0, 120).Select(i => v.Value * (.72 + .2 * Math.Sin(i * .19) + .1 * Math.Sin(i * .53))).ToList(); if (w.Count == 0) return true;
            int sp = Math.Max(8, (int)(r.Width / k / 11)), re = Math.Max(4, (int)(f.Height / k / 6)); double max = einheit == "%" || einheit == "°C" ? 100 : Math.Max(1e-6, w.Max() * 1.15), b = f.Width / sp, h = f.Height / re; Color x = Fa(f1), y = Fa(f2);
            for (int s = 0; s < sp; s++) { int bis = w.Count - (sp - 1 - s) * 3, von = Math.Max(0, bis - 3); double wert = bis > 0 ? w.Skip(von).Take(bis - von).DefaultIfEmpty(0).Average() : 0; int an = bis <= 0 ? 0 : Math.Max(1, (int)Math.Round(Z(wert / max, 0, 1) * re));
                for (int z = 0; z < re; z++) { double q = re == 1 ? 0 : z / (double)(re - 1); Color c = Zu(x, y, q); Brush pi = z >= an ? Farb.Pinsel("#FFFFFF", .07) : warn && s == sp - 1 ? Farb.Pinsel(wf) : Merk("eq" + c, () => new SolidColorBrush(c)); d.DrawRectangle(pi, null, new Rect(f.X + s * b, f.Bottom - (z + 1) * h, b * .78, h * .68)); } }
            return true;
        }
        if (t.Aussehen == "orbit") {
            double ra = R0 * .84; d.DrawEllipse(Merk("oh" + f1, () => new RadialGradientBrush(Al(Fa(f1), .2), Al(Fa(f1), 0))), null, m, R0 * .98, R0 * .98); Pen bahn = new Pen(Farb.Pinsel("#FFFFFF", .2), g * .007) { DashStyle = new DashStyle(new double[] { 2, 3 }, 0) }; d.DrawEllipse(null, bahn, m, ra, ra); d.DrawEllipse(null, new Pen(Farb.Pinsel("#FFFFFF", .07), g * .006), m, R0 * .66, R0 * .66);
            for (int i = 0; i < 9; i++) { double w = i * 137.5, s = R0 * (.5 + i * 7 % 5 * .1); d.DrawEllipse(Farb.Pinsel("#FFFFFF", .16 + i % 3 * .12), null, Auf(m, s, w), g * .005, g * .005); }
            double ort = -90 + 360 * Math.Min(a, .999), schweif = Math.Min(360 * a, 200); int n = Math.Max(1, (int)(schweif / 5)); string kopf2 = warn ? wf : f2; Color c1 = Fa(warn ? wf : f1); for (int i = 0; i < n; i++) { double q = (i + 1.0) / n; Stueck(d, m, ra, ort - schweif + i * schweif / n, schweif / n + .6, g * (.012 + .034 * q), Merk("os" + c1 + (int)(q * 20), () => new SolidColorBrush(Al(c1, .06 + .74 * q * q)))); }
            Point pl = Auf(m, ra, ort); double gr = g * .062; d.DrawEllipse(Merk("og" + kopf2, () => new RadialGradientBrush(Al(Fa(kopf2), .55), Al(Fa(kopf2), 0))), null, pl, gr * 2.1, gr * 2.1); d.DrawEllipse(Merk("op" + kopf2, () => new RadialGradientBrush(new GradientStopCollection { new GradientStop(Colors.White, 0), new GradientStop(Fa(kopf2), .45), new GradientStop(Zu(Fa(kopf2), Colors.Black, .55), 1) }) { GradientOrigin = new Point(.32, .3) }), null, pl, gr, gr);
            EZahl(d, text, einheit, new Rect(m.X - g * .29, m.Y - g * .2, g * .58, g * .3), zf, 300, p, t, dpi, "mitte", .42); EZeile(d, name, new Rect(m.X - g * .25, m.Y + g * .11, g * .5, g * .13), f2, 600, p, t, dpi, "mitte"); return true;
        }
        if (t.Aussehen == "radio") {
            double kopf = r.Height * .46; EPaar(d, name, text, einheit, new Rect(r.X, r.Y, r.Width, kopf), f1, zf, p, t, dpi); Rect f = new Rect(r.X, r.Y + kopf * 1.1, r.Width, r.Height - kopf * 1.1); double e = f.Height * .22;
            d.DrawRoundedRectangle(Merk("rd" + f1, () => new LinearGradientBrush(new GradientStopCollection { new GradientStop(Zu(Fa(f1), Colors.White, .45), 0), new GradientStop(Fa(f1), .55), new GradientStop(Zu(Fa(f1), Colors.Black, .35), 1) }, 90)), new Pen(Farb.Pinsel("#000000", .55), Math.Max(.8, k)), f, e, e);
            for (int i = 0; i <= 50; i++) { bool lang = i % 10 == 0; double x = f.X + f.Width * (.03 + .94 * i / 50); d.DrawLine(new Pen(Farb.Pinsel(i >= 43 ? "#9C1C12" : "#2A1608", lang ? .95 : .6), Math.Max(.7, (lang ? 1.6 : .9) * k)), new Point(x, f.Bottom - f.Height * .1), new Point(x, f.Bottom - f.Height * (lang ? .62 : i % 5 == 0 ? .46 : .34))); }
            double z = f.X + f.Width * (.03 + .94 * a), b = Math.Max(1.4, 2.6 * k); d.DrawRectangle(Farb.Pinsel("#000000", .3), null, new Rect(z - b / 2 + 1.5 * k, f.Y + 1.5 * k, b, f.Height - 2 * k)); d.DrawRectangle(Farb.Pinsel(warn ? wf : f2), null, new Rect(z - b / 2, f.Y + .5 * k, b, f.Height - k)); d.DrawRoundedRectangle(Farb.Pinsel("#FFFFFF", .16), null, new Rect(f.X + 2 * k, f.Y + k, f.Width - 4 * k, f.Height * .28), e, e); return true;
        }
        return false;
    }
    static List<Profil> NeuVorlagen() {
        const string GR = "#AEB6C2", GN = "#2CE5A7", GE = "#F9F871", BL = "#3BA7FF", LI = "#D06BFF", GO = "#FFC857", OR = "#FF7A45", PL = "#DDF1FF", WA = "#F0B45A", CR = "#F4DDB8", BA = "Bahnschrift", CO = "Consolas"; List<Profil> l = new List<Profil>();
        l.Add(N("Equalizer", Gl(12, 12, 520, 304, 90, 16, "#0E1116"), Ed("fps", "fein", 32, 18, 170, 88, "", GR), Ed("fps.1", "fein", 214, 30, 142, 26, "1 % Low", GR), Ed("fps.01", "fein", 214, 64, 142, 26, "0,1 % Low", GR), Ed("gpu.watt", "fein", 372, 30, 140, 26, "GPU", GR), Ed("cpu.takt", "fein", 372, 64, 140, 26, "CPU", GR), Li(32, 110, 480, 1.2), Ed("gpu.last", "eq", 32, 122, 232, 84, "GPU", GN, GE), Ed("cpu.last", "eq", 280, 122, 232, 84, "CPU", BL, LI), Ed("gpu.temp", "eq", 32, 218, 232, 84, "GPU Temp", GN, GE), Ed("cpu.temp", "eq", 280, 218, 232, 84, "CPU Temp", BL, LI)));
        List<Teil> b = new List<Teil> { Gl(330, 8, 1260, 72, 86, 16, "#0E1116"), Ed("fps", "fein", 346, 16, 140, 56, "", GR, "", "mitte") }; string[] q = { "gpu.last", "gpu.temp", "cpu.last", "cpu.temp" }, n = { "GPU", "GPU Temp", "CPU", "CPU Temp" }; for (int i = 0; i < 4; i++) b.Add(Ed(q[i], "eq", 500 + i * 232, 14, 214, 58, n[i], i < 2 ? GN : BL, i < 2 ? GE : LI)); b.Add(Ed("cpu.takt", "fein", 1430, 28, 144, 32, "CPU", GR)); l.Add(N("Equalizer-Leiste", b.ToArray()));
        l.Add(N("Umlaufbahn", Gl(12, 12, 604, 244, 88, 30, "#0A0A1F"), Ed("gpu.last", "orbit", 30, 34, 168, 168, "GPU", GN, "#B8F55C"), Ed("fps", "orbit", 208, 20, 212, 212, "FPS", OR, GO), Ed("cpu.last", "orbit", 430, 34, 168, 168, "CPU", BL, "#7DE8FF"), Ed("gpu.temp", "fein", 46, 212, 136, 30, "GPU", GR), Ed("cpu.temp", "fein", 446, 212, 136, 30, "CPU", GR)));
        List<Teil> r = new List<Teil> { Gl(12, 12, 460, 404, 94, 26, "#33200F"), Ed("fps", "fein", 36, 22, 190, 82, "", CR, CR, "links", BA), Ed("fps.1", "fein", 244, 26, 204, 24, "1 % Low", WA, CR, "links", BA), Ed("fps.01", "fein", 244, 52, 204, 24, "0,1 % Low", WA, CR, "links", BA), Ed("cpu.takt", "fein", 244, 78, 204, 24, "CPU Takt", WA, CR, "links", BA), Li(36, 110, 412, 1.4, WA, 80) }; string[] rq = { "gpu.last", "gpu.temp", "cpu.last", "cpu.temp", "ram.prozent" }, rn = { "GPU", "GPU Temp", "CPU", "CPU Temp", "RAM" }; for (int i = 0; i < 5; i++) r.Add(Ed(rq[i], "radio", 36, 118 + i * 57, 412, 50, rn[i], WA, "#D7261B", "links", BA)); l.Add(N("Röhrenradio", r.ToArray()));
        List<Teil> z = new List<Teil> { new Teil { Art = "flaeche", Aussehen = "raster", Farbe = "#0D4A86", X = 12, Y = 12, B = 574, H = 350, Deck = 94, Ecken = 0 }, Tx("BLAUPAUSE", 40, 28, 220, 24, PL, "links", CO), Ed("gpu.name", "fein", 310, 28, 248, 24, "", PL, "", "rechts", CO), Li(40, 56, 518, 1.4, PL, 80), Ed("fps", "fein", 40, 62, 210, 88, "", PL, "", "links", CO), Ed("frametime", "welle", 280, 66, 278, 82, "Frametime", PL, "#FFFFFF", "links", CO) }; string[] zq = { "gpu.temp", "cpu.temp", "gpu.last", "cpu.last", "gpu.watt", "ram.prozent" }, zn = { "GPU", "CPU", "GPU", "CPU", "GPU", "RAM" }; for (int i = 0; i < 6; i++) z.Add(Ed(zq[i], "skala", 40 + i % 2 * 278, 160 + i / 2 * 54, 240, 44, zn[i], PL, "", "links", CO)); z.Add(Ed("gpu.takt", "fein", 40, 322, 240, 26, "GPU Takt", PL, "", "links", CO)); z.Add(Ed("cpu.takt", "fein", 318, 322, 240, 26, "CPU Takt", PL, "", "links", CO)); l.Add(N("Blaupause", z.ToArray()));
        return l;
    }
}