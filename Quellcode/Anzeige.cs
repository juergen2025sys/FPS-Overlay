// FPS-Overlay: zeichnet die Anzeige und das durchsichtige Fenster ueber dem Spiel
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

static class Farb {
    static readonly Dictionary<string, SolidColorBrush> lager = new Dictionary<string, SolidColorBrush>();
    public static SolidColorBrush Pinsel(string f, double deck = 1) {
        string k = f + "|" + deck.ToString("F2", CultureInfo.InvariantCulture); SolidColorBrush b; if (lager.TryGetValue(k, out b)) return b; Color c; try { c = (Color)ColorConverter.ConvertFromString(f); } catch (FormatException) { c = Colors.White; }
        c.A = (byte)Math.Round(255 * deck); b = new SolidColorBrush(c); b.Freeze(); if (lager.Count > 2000) lager.Clear(); lager[k] = b; return b;
    }
}

// Zeichnet ein Profil; dieselbe Klasse dient als Vorschau im Einstellungsfenster
class Bild : FrameworkElement {
    public Profil P; public Lage L; public bool Rahmen; public double Skala = 1;
    Typeface satz; string satzVon = ""; const double PT = 14; const string GELB = "#FFB020", ROT = "#FF4D4F";
    static CultureInfo De => Spr.Kultur;

    FormattedText T(string t, double pt, string farbe, bool fett) { t = Spr.T(t);
        string v = P.Schrift + fett; if (satzVon != v) { satzVon = v; satz = new Typeface(new FontFamily(P.Schrift + ", Segoe UI"), FontStyles.Normal, fett ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal); }
        return new FormattedText(t, De, FlowDirection.LeftToRight, satz, pt, Farb.Pinsel(Lesbar(farbe)), null, TextFormattingMode.Ideal, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
    // ohne deckenden Hintergrund: dunkle Schrift aufhellen und einen Umriss geben, damit sie ueberall im Spiel lesbar bleibt
    bool Frei => P.Deckkraft < 50 && !(Rahmen && P.Deckkraft >= 35);
    string Lesbar(string f) { if (P.Deckkraft >= 50) return f; Color c = Farb.Pinsel(f).Color; double h = c.R * .3 + c.G * .59 + c.B * .11; if (h >= 125) return f; if (h < 45) return "#FFFFFF"; double a = .5; return "#" + ((int)(c.R + (255 - c.R) * a)).ToString("X2") + ((int)(c.G + (255 - c.G) * a)).ToString("X2") + ((int)(c.B + (255 - c.B) * a)).ToString("X2"); }
    void Schreib(DrawingContext d, FormattedText t, double x, double y) {
        if (d == null) return; if (P.Kontur || Frei) { Geometry g = t.BuildGeometry(new Point(x, y)); d.DrawGeometry(null, new Pen(Farb.Pinsel("#000000", .85), Math.Max(.5, t.Height * .14)) { LineJoin = PenLineJoin.Round }, g); } d.DrawText(t, new Point(x, y));
    }
    double F => P.Groesse / 100.0 * Skala;
    string Gr(string t) => P.Gross ? Spr.T(t).ToUpper(De) : t;
    static string Oder(string a, string b) => string.IsNullOrEmpty(a) ? b : a;
    string Warnfarbe(Zeile z, double? v) => v.HasValue && z.Rot > 0 && v >= z.Rot ? ROT : v.HasValue && z.Warn > 0 && v >= z.Warn ? GELB : Oder(z.WertFarbe, P.WertFarbe);

    public bool Fern, Nah, Eng; public event Action Neuer;       // Fern: freie Designs zeichnen ihre eigenen Fenster
    protected override Size MeasureOverride(Size s) => P == null ? new Size() : P.Form == "frei" ? Fern ? new Size(1, 1) : Eng ? new Size(960, 960 * global::Frei.Eng(P).Height / global::Frei.Eng(P).Width) : new Size(960, 540) : Male(null);
    protected override void OnRender(DrawingContext d) {
        if (P == null) return; if (P.Form == "frei") { if (!Fern) { Rect a = Eng ? global::Frei.Eng(P) : Nah ? global::Frei.Nah(P) : new Rect(0, 0, 1920, 1080); double k = 960 / a.Width; global::Frei.Alles(d, L, P, P.Teile, k, -a.X * k, -a.Y * k, VisualTreeHelper.GetDpi(this).PixelsPerDip, false); } return; } Size s = Male(null); double deck = Rahmen ? Math.Max(.35, P.Deckkraft / 100.0) : P.Deckkraft / 100.0; Rect r = new Rect(s);
        if (deck > 0) {
            Pen st = Rahmen ? new Pen(Farb.Pinsel("#3B82F6"), 2) : P.Linie != "" ? new Pen(Farb.Pinsel(P.Linie, Frei ? .22 : .7), 1.2 * F) : null; if (st != null) r.Inflate(-st.Thickness / 2, -st.Thickness / 2);
            Color gc = Farb.Pinsel(P.Grund).Color; bool hell = Frei && gc.R + gc.G + gc.B > 380; Brush b = hell || P.Grund2 == "" ? Farb.Pinsel(hell ? "#000000" : P.Grund, deck) : (Brush)new LinearGradientBrush(Farb.Pinsel(P.Grund, deck).Color, Farb.Pinsel(P.Grund2, deck).Color, 55); d.DrawRoundedRectangle(b, st, r, P.Ecken * F, P.Ecken * F);
        }
        Male(d);
    }
    // zarte Flaeche, die auf dunklem und hellem Grund zu sehen ist
    SolidColorBrush Hauch(double a) { if (Frei) return Farb.Pinsel("#000000", a * 1.6); Color c = Farb.Pinsel(P.Grund).Color; return Farb.Pinsel(P.Deckkraft > 30 && c.R * .3 + c.G * .59 + c.B * .11 > 140 ? "#000000" : "#FFFFFF", a); }
    // Dashboard mit Kacheln
    Size Kacheln(DrawingContext d) {
        double f = F, pt = PT * f, rand = 10 * f, luft = (5 + P.Abstand) * f, breit = P.Breite * f, y = rand; int sp = P.Spalten, i = 0; double b = (breit - luft * (sp - 1)) / sp, h = pt * 2.85 + (P.Balken ? 21 : 14) * f; bool etwas = false;
        Action um = () => { if (i > 0) { y += h + luft; i = 0; } };
        foreach (Zeile z in P.Zeilen.Where(q => q.An)) {
            string farbe = Oder(z.Farbe, P.Farbe), t, e; double? v; if (z.Art == "leer") { um(); y += 4 * f; continue; }
            if (z.Art == "titel") { t = z.Name; if (t == "" && !L.Hole(z.Quelle, -1, out t, out e, out v)) continue; um(); FormattedText k = T(Gr(t), pt * 1.1, farbe, true); k.MaxTextWidth = breit; k.MaxLineCount = 1; k.Trimming = TextTrimming.CharacterEllipsis; Schreib(d, k, rand + 2 * f, y); y += k.Height + 4 * f; etwas = true; continue; }
            if (z.Art == "graf") { um(); Graf(d, z, new Rect(rand, y, breit, z.Hoehe * f), farbe); y += z.Hoehe * f + luft; etwas = true; continue; }
            if (z.Art == "kerne") { um(); if (z.KBalken) y = Kernbalken(d, z, rand, y, breit, farbe) + luft; else y = Kerntext(d, z, rand, y, breit, pt, farbe) + 4 * f; etwas = true; continue; }
            if (!L.Hole(z.Quelle, z.Stellen, out t, out e, out v)) continue; etwas = true; double x = rand + i * (b + luft), innen = b - 16 * f; if (d != null) d.DrawRoundedRectangle(Hauch(.09), null, new Rect(x, y, b, h), P.Ecken * .6 * f, P.Ecken * .6 * f);
            FormattedText n = T(Gr(z.Name == "" ? L.NameVon(z.Quelle) : z.Name), pt * .8, farbe, P.Fett), w = T(t, pt * 1.3, Warnfarbe(z, v), P.Fett), u = T(e == "" ? "" : " " + e, pt * .75, Warnfarbe(z, v), false); if (innen < 20) innen = 20; n.MaxTextWidth = innen; n.MaxLineCount = 1; n.Trimming = TextTrimming.CharacterEllipsis; w.MaxTextWidth = innen; w.MaxLineCount = 1; w.Trimming = TextTrimming.CharacterEllipsis;
            Schreib(d, n, x + 8 * f, y + 6 * f); double yw = y + 6 * f + pt * 1.08; Schreib(d, w, x + 8 * f, yw); if (e != "" && w.Width + u.Width <= innen + 4 * f) Schreib(d, u, x + 8 * f + w.Width, yw + w.Baseline - u.Baseline);
            if (P.Balken && e == "%" && v.HasValue) Strich(d, new Rect(x + 8 * f, y + h - 9 * f, innen, 3.5 * f), v.Value, farbe); if (++i == sp) um();
        }
        um(); return etwas ? new Size(breit + 2 * rand, y - luft + rand) : new Size(breit, 40 * f);
    }
    // Tabelle: je Bauteil eine Zeile, die Werte nebeneinander, Einheit klein und hochgestellt
    class Feld { public Zeile Z; public string Text, Einheit; public double? Wert; public FormattedText W, U; }
    class Reihe { public string Art = "reihe", Name, Farbe; public Zeile Z; public List<Feld> Felder = new List<Feld>(); }
    static string Gruppe(string q) => q == "spiel" || q == "frame.bremse" ? q : q.StartsWith("fps") || q.StartsWith("frame") ? "fps" : q.StartsWith("gpu.vram") ? "vram" : q.StartsWith("gpu.") ? "gpu" : q.StartsWith("cpu.") && q != "cpu.kerne" ? "cpu" : q.StartsWith("ram.") ? "ram" : q.StartsWith("m2.") ? "m2@" + Katalog.Wo(q) : q.StartsWith("netz.") || q.StartsWith("ping") ? "netz" : q;
    static string Zusatz(string q) { switch (Katalog.Ohne(q)) { case "fps.1": return "1 %"; case "fps.01": return "0,1 %"; case "fps.avg": return "AVG"; case "fps.min": return "MIN"; case "fps.max": return "MAX"; case "m2.lesen": return "MB/s Lesen"; case "m2.schreiben": return "MB/s Schreiben"; case "gpu.hotspot": return "°C Hotspot"; case "gpu.vramtemp": return "°C"; case "cpu.kernmax": return "% Kern"; case "cpu.taktmax": return "MHz Max"; case "cpu.takteff": return "MHz genutzt"; case "ram.frei": return "GB frei"; case "netz.mbit.runter": return "Mbit/s ↓"; case "netz.mbit.hoch": return "Mbit/s ↑"; case "ping": return "ms Ping"; case "ping.verlust": return "% Verlust"; case "netz.runter": return "MB/s ↓"; case "netz.hoch": return "MB/s ↑"; case "frame.gpu": return "ms GPU"; default: return null; } }
    Size Tabelle(DrawingContext d) {
        double f = F, pt = PT * f, rand = 10 * f, y = 7 * f, luft = 16 * f; List<Reihe> r = new List<Reihe>(); Dictionary<string, Reihe> nach = new Dictionary<string, Reihe>(); string t, e; double? v;
        foreach (Zeile z in P.Zeilen.Where(q => q.An)) {
            string farbe = Oder(z.Farbe, P.Farbe);
            if (z.Art != "wert") { t = z.Name; if (z.Art == "titel" && t == "" && !L.Hole(z.Quelle, -1, out t, out e, out v)) continue; r.Add(new Reihe { Art = z.Art, Z = z, Name = t, Farbe = farbe }); continue; }
            if (!L.Hole(z.Quelle, z.Stellen, out t, out e, out v)) continue; string g = Gruppe(z.Quelle); Reihe k;
            if (!nach.TryGetValue(g, out k)) { string wo = Katalog.Wo(z.Quelle), n = L.NameVon(z.Quelle); nach[g] = k = new Reihe { Farbe = farbe, Name = z.Name != "" ? z.Name : g == "vram" ? "VRAM" : g == "gpu" ? "GPU" : g == "cpu" ? "CPU" : g == "ram" ? "RAM" : g == "fps" ? "FPS" : g == "netz" ? "Netz" : g.StartsWith("m2@") ? wo == "" ? "M.2" : "M.2 " + n.Substring(n.LastIndexOf(' ') + 1) : n }; r.Add(k); }
            else if (z.Name != "") e = (e + " " + z.Name).Trim(); if (z.Name == "") e = Zusatz(z.Quelle) ?? e; k.Felder.Add(new Feld { Z = z, Text = t, Einheit = e, Wert = v });
        }
        if (r.All(x => x.Art == "leer")) { FormattedText l = T("Keine Werte gewählt", pt, "#A3AEBD", false); Schreib(d, l, rand, y); return new Size(l.Width + 2 * rand, l.Height + 14 * f); }
        double links = 0; List<double> zahl = new List<double>(), einh = new List<double>();
        foreach (Reihe k in r.Where(x => x.Art == "reihe")) {
            links = Math.Max(links, T(Gr(k.Name), pt, k.Farbe, P.Fett).Width);
            for (int i = 0; i < k.Felder.Count; i++) { Feld a = k.Felder[i]; string wf = Warnfarbe(a.Z, a.Wert); a.W = T(a.Text, pt, wf, P.Fett); a.U = T(a.Einheit, pt * .6, wf, P.Fett); if (zahl.Count <= i) { zahl.Add(0); einh.Add(0); } zahl[i] = Math.Max(zahl[i], Math.Max(a.W.Width, a.Wert.HasValue ? T(new string('0', Math.Max(a.Text.Length, 3)), pt, "#FFFFFF", P.Fett).Width : 0)); einh[i] = Math.Max(einh[i], a.U.Width); }
        }
        double breit = links; for (int i = 0; i < zahl.Count; i++) breit += luft + zahl[i] + 2 * f + einh[i]; if (zahl.Count == 0 || r.Any(x => x.Art == "kerne" || x.Art == "graf")) breit = Math.Max(breit, P.Breite * f);
        foreach (Reihe k in r) {
            if (k.Art == "leer") { y += 8 * f; continue; }
            if (k.Art == "titel") { FormattedText n = T(Gr(k.Name), pt * 1.1, k.Farbe, true); n.MaxTextWidth = Math.Max(10, breit); n.MaxLineCount = 1; n.Trimming = TextTrimming.CharacterEllipsis; Schreib(d, n, P.TitelMitte ? rand + Math.Max(0, (breit - n.Width) / 2) : rand, y); y += n.Height + P.Abstand * f; continue; }
            if (k.Art == "graf") { Graf(d, k.Z, new Rect(rand, y + 2 * f, breit, k.Z.Hoehe * f), k.Farbe); y += (k.Z.Hoehe + 4 + P.Abstand) * f; continue; }
            if (k.Art == "kerne") { y = k.Z.KBalken ? Kernbalken(d, k.Z, rand, y + 2 * f, breit, k.Farbe) + (4 + P.Abstand) * f : Kerntext(d, k.Z, rand, y, breit, pt, k.Farbe); continue; }
            Schreib(d, T(Gr(k.Name), pt, k.Farbe, P.Fett), rand, y); double x = rand + links;
            for (int i = 0; i < k.Felder.Count; i++) { Feld a = k.Felder[i]; x += luft + zahl[i]; Schreib(d, a.W, x - a.W.Width, y); Schreib(d, a.U, x + 2 * f, y + pt * .12); x += 2 * f + einh[i]; }
            y += pt * 1.33 + P.Abstand * f;
        }
        return new Size(breit + 2 * rand, y - P.Abstand * f + 7 * f);
    }
    void Strich(DrawingContext d, Rect r, double prozent, string farbe) { if (d == null) return; double k = r.Height / 2; d.DrawRoundedRectangle(Hauch(.18), null, r, k, k); double w = r.Width * Math.Max(0, Math.Min(100, prozent)) / 100; if (w >= 1) d.DrawRoundedRectangle(Farb.Pinsel(Lesbar(farbe)), null, new Rect(r.X, r.Y, Math.Max(w, r.Height), r.Height), k, k); }
    // d = null: nur Groesse ausrechnen
    Size Male(DrawingContext d) {
        if (P.Form == "kacheln") return Kacheln(d); if (P.Form == "tabelle") return Tabelle(d);
        double f = F, pt = PT * f, rand = 10 * f, x = rand, y = 7 * f, breit = P.Breite * f, hoch = 0; bool etwas = false;
        List<Zeile> zeilen = P.Zeilen.Where(z => z.An).ToList();
        foreach (Zeile z in zeilen) {
            string farbe = Oder(z.Farbe, P.Farbe), t, e; double? v;
            if (z.Art == "leer") { if (P.Leiste) x += 14 * f; else if (etwas) y += 9 * f; continue; }
            if (z.Art == "titel") {
                t = z.Name; if (t == "" && !L.Hole(z.Quelle, -1, out t, out e, out v)) continue; FormattedText k = T(Gr(t), pt * (P.Leiste ? 1 : P.TitelMitte ? 1.5 : 1.22), farbe, true);
                if (P.Leiste) { Schreib(d, k, x, y); x += k.WidthIncludingTrailingWhitespace + 14 * f; hoch = Math.Max(hoch, k.Height); } else { if (k.Width > breit) k.MaxTextWidth = breit; k.MaxLineCount = 1; k.Trimming = TextTrimming.CharacterEllipsis; Schreib(d, k, P.TitelMitte ? x + Math.Max(0, (breit - k.Width) / 2) : x, y); y += k.Height + P.Abstand * f; } etwas = true; continue;
            }
            if (z.Art == "graf") { double b = P.Leiste ? 120 * f : breit, h = P.Leiste ? pt * 1.3 : z.Hoehe * f; Graf(d, z, new Rect(x, y + (P.Leiste ? 0 : 2 * f), b, h), farbe); if (P.Leiste) x += b + 14 * f; else y += h + (4 + P.Abstand) * f; etwas = true; continue; }
            if (z.Art == "kerne") { if (P.Leiste && z.KBalken) { List<Kern> ke = Einheiten(z); double b = Math.Max(60, ke.Count * 6) * f; Balken(d, ke, new Rect(x, y, b, pt * 1.3), farbe); x += b + 14 * f; } else if (P.Leiste) x = Kernzeile(d, z, x, y, pt, farbe); else if (z.KBalken) y = Kernbalken(d, z, x, y + 2 * f, breit, farbe) + (4 + P.Abstand) * f; else y = Kerntext(d, z, x, y, breit, pt, farbe); etwas = true; continue; }
            if (!L.Hole(z.Quelle, z.Stellen, out t, out e, out v)) continue; etwas = true;
            FormattedText n = T(Gr(z.Name == "" ? L.NameVon(z.Quelle) : z.Name), pt, farbe, P.Fett), w = T(P.Punkt && !P.Leiste ? ":" + t : t, pt, Warnfarbe(z, v), P.Fett), u = T(e == "" ? "" : " " + e, pt * .78, Warnfarbe(z, v), false);
            double wb = w.WidthIncludingTrailingWhitespace, ub = e == "" ? 0 : u.WidthIncludingTrailingWhitespace;
            if (P.Leiste) {
                double platz = e == "" ? wb : Math.Max(wb, T(new string('0', t.Length), pt, "#FFFFFF", P.Fett).Width); Schreib(d, n, x, y); x += n.WidthIncludingTrailingWhitespace + 6 * f; Schreib(d, w, x + platz - wb, y); if (ub > 0) Schreib(d, u, x + platz, y + w.Baseline - u.Baseline); x += platz + ub + 14 * f; hoch = Math.Max(hoch, w.Height);
            } else {
                double frei = breit - wb - ub - 6 * f; if (n.Width > frei) { n.MaxTextWidth = Math.Max(10, frei); n.MaxLineCount = 1; n.Trimming = TextTrimming.CharacterEllipsis; }
                Schreib(d, n, x, y); Schreib(d, w, x + breit - ub - wb, y); if (ub > 0) Schreib(d, u, x + breit - ub, y + w.Baseline - u.Baseline); y += w.Height + P.Abstand * f; if (P.Balken && e == "%" && v.HasValue) { Strich(d, new Rect(x, y - P.Abstand * f + 1 * f, breit, 3 * f), v.Value, farbe); y += 6 * f; }
            }
        }
        if (!etwas) { FormattedText l = T("Keine Werte gewählt", pt, "#A3AEBD", false); Schreib(d, l, x, y); return new Size(l.Width + 2 * rand, l.Height + 14 * f); }
        return P.Leiste ? new Size(Math.Max(20, x - 14 * f + rand), Math.Max(hoch, pt * 1.33) + 14 * f) : new Size(breit + 2 * rand, y - P.Abstand * f + 7 * f);
    }
    double Kerntext(DrawingContext d, Zeile z, double x, double y, double breit, double pt, string farbe) {
        List<Kern> k = Einheiten(z); int sp = Math.Max(1, z.KSpalten), jeSp = (k.Count + sp - 1) / sp; double lueck = 12 * F, b = (breit - lueck * (sp - 1)) / sp, p = pt * .88, hoch = 0;
        bool takt = MitTakt(z), temp = MitTemp(z);
        for (int i = 0; i < k.Count; i++) {
            double x0 = x + (i / jeSp) * (b + lueck), y0 = y + (i % jeSp) * (p * 1.33 + P.Abstand * F); string wf = Oder(z.WertFarbe, P.WertFarbe);
            double r = x0 + b;
            List<string> teile = new List<string>(); if (z.KLast) teile.Add(Math.Round(k[i].Last) + " %"); if (takt) teile.Add(Mhz(z, k[i]) + " MHz"); if (temp) teile.Add(Rund(L.KernTemp[k[i].Index]) + " °C");
            double[] platz = new double[teile.Count]; for (int j = 0; j < teile.Count; j++) platz[j] = T(teile[j].EndsWith("MHz") ? "0000 MHz" : teile[j].EndsWith("C") ? "000 °C" : "100 %", p, "#FFFFFF", P.Fett).Width + 8 * F;
            string stern = L.Kerne.Gemischt && k[i].Gut ? "★" : ""; FormattedText n = T(stern + Gr(Einzeln(z) ? "Thread " : "Kern ") + (i + 1), p, farbe, P.Fett); if (n.Width > b - platz.Sum()) n = T(stern + Spr.T(Einzeln(z) ? "T" : "K") + (i + 1), p, farbe, P.Fett); Schreib(d, n, x0, y0);       // wenig Platz: kurze Nummer
            for (int j = teile.Count - 1; j >= 0; j--) { FormattedText w = T(teile[j], p, j == 0 && z.KLast && k[i].Last >= 95 ? GELB : wf, P.Fett); Schreib(d, w, r - w.Width, y0); r -= platz[j]; }
            hoch = Math.Max(hoch, y0 + p * 1.33 + P.Abstand * F);
        }
        return hoch;
    }
    public bool Einzeln(Zeile z) => z.KFaeden && L.Kerne.Doppelt; public List<Kern> Einheiten(Zeile z) => Einzeln(z) ? L.Kerne.Threads() : L.Kerne.Alle;
    List<Sensor> Takte(Zeile z) => z.KEcht && L.KernEcht.Count > 0 ? L.KernEcht : L.KernTakt;       // genutzter oder eingestellter Takt
    // Der Sensor mittelt ueber beide Threads eines Kerns: nach deren Last aufteilen, hoechstens der eingestellte Takt
    public string Mhz(Zeile z, Kern k) {
        List<Sensor> l = Takte(z); Sensor s = l[k.Index]; if (l != L.KernEcht || !s.Wert.HasValue) return Rund(s);
        double[] f = L.Kerne.Alle[k.Index].Einzeln; double summe = f.Sum(), v = s.Wert.Value; if (f.Length > 1 && summe >= 1) v = v * f.Length * k.Last / summe;
        if (L.KernTakt.Count == l.Count && L.KernTakt[k.Index].Wert > 0) v = Math.Min(v, L.KernTakt[k.Index].Wert.Value); return Math.Round(v).ToString();
    }
    // Schnitt genau der Zahlen, die je Kern dastehen; null, wenn der Prozessor den genutzten Takt nicht meldet
    public double? GenutztSchnitt(Zeile z) { if (Takte(z) != L.KernEcht || !MitTakt(z)) return null; double x; List<double> w = Einheiten(z).Select(k => Mhz(z, k)).Where(s => double.TryParse(s, out x)).Select(s => double.Parse(s)).ToList(); return w.Count == 0 ? (double?)null : w.Average(); }
    public bool MitTakt(Zeile z) => z.KTakt && Takte(z).Count == L.Kerne.Alle.Count; bool MitTemp(Zeile z) => z.KTemp && L.KernTemp.Count == L.Kerne.Alle.Count;
    static string Rund(Sensor s) => s.Wert.HasValue ? Math.Round(s.Wert.Value).ToString() : "–";
    // jeder Kern nebeneinander in einer Zeile: Nummer, Auslastung, Takt, Temperatur
    double Kernzeile(DrawingContext d, Zeile z, double x, double y, double pt, string farbe) {
        List<Kern> alle = Einheiten(z); for (int i = 0; i < alle.Count; i++) {
            Kern k = alle[i]; FormattedText n = T((L.Kerne.Gemischt && k.Gut ? "★" : "") + Spr.T(Einzeln(z) ? "T" : "K") + (i + 1), pt, farbe, P.Fett); Schreib(d, n, x, y); x += n.Width + 4 * F;
            string t = (z.KLast ? Math.Round(k.Last) + " %" : "") + (MitTakt(z) ? "  " + Mhz(z, k) + " MHz" : "") + (MitTemp(z) ? "  " + Rund(L.KernTemp[k.Index]) + " °C" : ""), m = (z.KLast ? "100 %" : "") + (MitTakt(z) ? "  0000 MHz" : "") + (MitTemp(z) ? "  000 °C" : "");
            Schreib(d, T(t.Trim(), pt, Oder(z.WertFarbe, P.WertFarbe), P.Fett), x, y); x += T(m.Trim(), pt, "#FFFFFF", P.Fett).Width + 12 * F;
        }
        return x + 2 * F;
    }
    // Balken je Kern mit Nummer, Prozent, MHz und Temperatur; hoechstens 8 nebeneinander
    double Kernbalken(DrawingContext d, Zeile z, double x, double y, double breit, string farbe) {
        List<Kern> k = Einheiten(z); int sp = Math.Min(8, k.Count); double b = breit / sp, l = 3 * F, h = z.Hoehe * F, p = 12 * F, wb = T("0000", p, "#FFFFFF", P.Fett).Width; if (wb > b - 2 * F) p *= (b - 2 * F) / wb; double zh = p * 1.3; string wf = Oder(z.WertFarbe, P.WertFarbe);
        for (int i = 0; i < k.Count; i++) {
            double x0 = x + i % sp * b, y0 = y; Action<string, string, double> mitte = (t, f, g) => { FormattedText w = T(t, p * g, f, P.Fett); Schreib(d, w, x0 + (b - l - w.Width) / 2, y0); y0 += zh * g; };
            mitte((L.Kerne.Gemischt && k[i].Gut ? "★" : Einzeln(z) ? "T" : "K") + (i + 1), farbe, 1); if (z.KLast) mitte(Math.Round(k[i].Last) + "%", k[i].Last >= 95 ? GELB : wf, 1); y0 += 1 * F;
            if (d != null) { Rect g = new Rect(x0, y0, b - l, h); d.DrawRectangle(Hauch(.13), null, g); double v = h * k[i].Last / 100; d.DrawRectangle(Farb.Pinsel(k[i].Last >= 95 ? GELB : Lesbar(farbe), L.Kerne.Gemischt && !k[i].Gut ? .55 : 1), null, new Rect(g.X, g.Bottom - v, g.Width, v)); }
            y0 += h + 1 * F; if (MitTakt(z)) { mitte(Mhz(z, k[i]), wf, 1); mitte("MHz", wf, .8); } if (MitTemp(z)) mitte(Rund(L.KernTemp[k[i].Index]) + "°", wf, 1); if (i % sp == sp - 1 || i == k.Count - 1) y = y0 + (i < k.Count - 1 ? 4 * F : 0);
        }
        return y;
    }
    void Balken(DrawingContext d, List<Kern> k, Rect r, string farbe) {
        if (d == null) return; double b = r.Width / k.Count, l = Math.Min(3 * F, b * .25);
        for (int i = 0; i < k.Count; i++) { Rect g = new Rect(r.X + i * b, r.Y, Math.Max(1, b - l), r.Height); d.DrawRectangle(Hauch(.13), null, g); double h = r.Height * k[i].Last / 100; string f = k[i].Last >= 95 ? GELB : Lesbar(farbe); d.DrawRectangle(Farb.Pinsel(f, L.Kerne.Gemischt && !k[i].Gut ? .55 : 1), null, new Rect(g.X, g.Bottom - h, g.Width, h)); }
    }
    public static readonly float[] probe = Enumerable.Range(0, 240).Select(i => (float)(7 + .7 * Math.Sin(i * .21) + .5 * Math.Sin(i * .57) + (i % 83 == 40 ? 6 : 0))).ToArray();
    void Graf(DrawingContext d, Zeile z, Rect r, string farbe) {
        if (d == null) return; d.DrawRoundedRectangle(Hauch(.07), null, r, 3 * F, 3 * F); float[] w = L.Bilder.Laeuft ? L.Bilder.Letzte(240) : L.Beispiel ? probe : new float[0]; if (w.Length < 3) return;
        double max = Math.Max(10, w.OrderBy(v => v).ElementAt((int)(w.Length * .97)) * 1.6), dx = r.Width / 239; StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open()) for (int i = 0; i < w.Length; i++) { Point p = new Point(r.Right - (w.Length - 1 - i) * dx, r.Bottom - Math.Min(1, w[i] / max) * r.Height); if (i == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true); }
        g.Freeze(); d.PushClip(new RectangleGeometry(r)); d.DrawGeometry(null, new Pen(Farb.Pinsel(Lesbar(farbe)), 1.5 * F), g); d.Pop(); FormattedText t = T(Math.Round(max) + " ms", 9 * F, P.WertFarbe, false); d.DrawText(t, new Point(r.X + 3 * F, r.Y + 1 * F));
    }
    public void Neu() { InvalidateMeasure(); InvalidateVisual(); Neuer?.Invoke(); }
}

// durchsichtiges Fenster: Maus und Tastatur gehen hindurch, ausser beim Verschieben
class Ueber : Window {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int w);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h, IntPtr nach, int x, int y, int b, int o, int f);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h, out Fenster32.R r);
    public readonly Bild Bild = new Bild(); IntPtr griff; bool schieben; Fenster32.R schirm; public event Action Verschoben;
    public Ueber(Lage l) {
        Title = "FPS-Overlay Anzeige"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; Focusable = false; IsHitTestVisible = true; Left = Top = 0; Bild.L = l; Bild.Fern = true; Content = Bild; Bild.Neuer += Verteile; IsVisibleChanged += (s, e) => Verteile(); Closed += (s, e) => { foreach (Teilfenster t in teile) t.Close(); teile.Clear(); };
        SourceInitialized += (s, e) => { griff = new WindowInteropHelper(this).Handle; Durch(true); }; SizeChanged += (s, e) => Setze(); MouseLeftButtonDown += (s, e) => { if (schieben) { try { DragMove(); } catch (InvalidOperationException) { } Merke(); } };
    }
    void Durch(bool an) => Durch(griff, an);
    internal static void Durch(IntPtr griff, bool an) { int s = GetWindowLong(griff, -20) | 0x80 | 0x08000000 | 0x80000; SetWindowLong(griff, -20, an ? s | 0x20 : s & ~0x20); }     // Werkzeugfenster, nie aktiv, durchklickbar
    public bool Schieben { get => schieben; set { schieben = value; Bild.Rahmen = value; if (griff != IntPtr.Zero) Durch(!value); Cursor = value ? Cursors.SizeAll : Cursors.Arrow; Bild.Neu(); } }
    public void Auf(Fenster32.R r) { bool neu = r.L != schirm.L || r.O != schirm.O || r.Re != schirm.Re || r.U != schirm.U; schirm = r; Setze(); if (neu) Verteile(); }
    public void Setze() {
        if (griff == IntPtr.Zero || Bild.P == null || schieben && Mouse.LeftButton == MouseButtonState.Pressed) return; Fenster32.R f; if (!GetWindowRect(griff, out f)) return; int b = f.Re - f.L, h = f.U - f.O, rand = Bild.P.Rand;
        int x = schirm.L + rand + (int)Math.Round((schirm.Re - schirm.L - 2 * rand - b) * Bild.P.X), y = schirm.O + rand + (int)Math.Round((schirm.U - schirm.O - 2 * rand - h) * Bild.P.Y); SetWindowPos(griff, new IntPtr(-1), x, y, 0, 0, 0x1 | 0x10 | 0x200);
    }
    // freies Design: je Gruppe ein kleines Fenster statt eines grossen ueber dem ganzen Bild
    internal readonly List<Teilfenster> teile = new List<Teilfenster>();
    void Verteile() {
        List<global::Frei.Gruppe> l = IsVisible && Bild.P != null && Bild.P.Form == "frei" && schirm.Re > schirm.L ? global::Frei.Gruppen(Bild.P) : null; int n = l == null ? 0 : l.Count; if (schieben && Mouse.LeftButton == MouseButtonState.Pressed && n > 0) return;
        while (teile.Count < n) { Teilfenster t = new Teilfenster(Bild.L); t.Verschoben += () => Verschoben?.Invoke(); teile.Add(t); } for (int i = 0; i < teile.Count; i++) if (i < n) teile[i].Zeig(Bild.P, l[i], schirm, schieben); else if (teile[i].IsVisible) teile[i].Hide();
    }
    void Merke() {
        Fenster32.R f; if (!GetWindowRect(griff, out f)) return; int rand = Bild.P.Rand; double fb = schirm.Re - schirm.L - 2 * rand - (f.Re - f.L), fh = schirm.U - schirm.O - 2 * rand - (f.U - f.O);
        Bild.P.X = fb > 0 ? Math.Max(0, Math.Min(1, (f.L - schirm.L - rand) / fb)) : 0; Bild.P.Y = fh > 0 ? Math.Max(0, Math.Min(1, (f.O - schirm.O - rand) / fh)) : 0; Setze(); Verschoben?.Invoke();
    }
}

// welches Fenster vorne ist; es werden nur Fenstergroesse und Programmname gelesen
static class Fenster32 {
    [StructLayout(LayoutKind.Sequential)] public struct R { public int L, O, Re, U; }
    [StructLayout(LayoutKind.Sequential)] struct MI { public int G; public R Ganz, Arbeit; public int F; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PE { public int G; public int a; public int Pid; public IntPtr b; public int c, d, e, f, g; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int f);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MI i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(int f, int p);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Erster(IntPtr s, ref PE e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Naechster(IntPtr s, ref PE e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
    public static string Titel() { System.Text.StringBuilder s = new System.Text.StringBuilder(200); GetWindowText(GetForegroundWindow(), s, 200); return s.ToString(); }
    static int altPid; static string altName = "";
    static string NameVon(int pid) {
        if (pid == altPid) return altName; string n = ""; IntPtr s = CreateToolhelp32Snapshot(2, 0); if (s == new IntPtr(-1)) return ""; try { PE e = new PE(); e.G = Marshal.SizeOf(typeof(PE)); if (Erster(s, ref e)) do if (e.Pid == pid) { n = e.Exe; break; } while (Naechster(s, ref e)); } finally { CloseHandle(s); } altPid = pid; altName = n; return n;
    }
    // Laufwerk, auf dem ein Programm liegt; Windows nennt den Pfad, das Programm selbst wird dafuer nicht geoeffnet
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int k, IntPtr b, int n, IntPtr ist);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int QueryDosDevice(string n, System.Text.StringBuilder s, int g);
    public static string Laufwerk(int pid) {
        IntPtr b = Marshal.AllocHGlobal(24), t = Marshal.AllocHGlobal(4096);
        try {
            Marshal.WriteInt64(b, 0, pid); Marshal.WriteInt64(b, 8, 0); Marshal.WriteInt16(b, 10, 4096); Marshal.WriteIntPtr(b, 16, t); if (NtQuerySystemInformation(88, b, 24, IntPtr.Zero) != 0) return "";
            string p = Marshal.PtrToStringUni(t, (ushort)Marshal.ReadInt16(b, 8) / 2); System.Text.StringBuilder s = new System.Text.StringBuilder(1024);
            for (char c = 'A'; c <= 'Z'; c++) if (QueryDosDevice(c + ":", s, 1024) > 0 && p.StartsWith(s + "\\", StringComparison.OrdinalIgnoreCase)) return c + ":"; return "";
        } finally { Marshal.FreeHGlobal(b); Marshal.FreeHGlobal(t); }
    }
    public static bool Vorne(out int pid, out string exe, out bool voll, out R schirm) {
        pid = 0; exe = ""; voll = false; schirm = Haupt(); IntPtr h = GetForegroundWindow(); if (h == IntPtr.Zero) return false; GetWindowThreadProcessId(h, out pid); if (pid == 0) return false; exe = NameVon(pid).ToLowerInvariant();
        R r; MI m = new MI(); m.G = Marshal.SizeOf(typeof(MI)); if (!GetWindowRect(h, out r) || !GetMonitorInfo(MonitorFromWindow(h, 2), ref m)) return false; schirm = m.Ganz; System.Text.StringBuilder k = new System.Text.StringBuilder(100); GetClassName(h, k, 100); string kl = k.ToString();
        voll = r.L <= schirm.L && r.O <= schirm.O && r.Re >= schirm.Re && r.U >= schirm.U && kl != "Progman" && kl != "WorkerW"; return true;
    }
    public static R Haupt() { MI m = new MI(); m.G = Marshal.SizeOf(typeof(MI)); GetMonitorInfo(MonitorFromWindow(IntPtr.Zero, 1), ref m); return m.Ganz; }
}
