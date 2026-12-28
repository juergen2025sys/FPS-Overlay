// FPS-Overlay: Seiten Sensoren, Grafikkarte und Prozessor mit laufenden Kurven
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using TextBlock = SprText;

// Verlauf eines Wertes: die letzten 5 Minuten fuer die Kurve, Min, Schnitt und Max seit dem Zuruecksetzen
class Verlauf {
    public const int N = 300; public readonly string Quelle; readonly double[] w = new double[N]; readonly int[] wann = new int[N]; long zahl; double summe; public long Gezaehlt; public double Min, Max; public string Einheit = ""; public int Stellen;
    public Verlauf(string q) { Quelle = q; }
    public int Laenge => (int)Math.Min(zahl, N); int Platz(int i) => (int)((zahl - Laenge + i) % N);
    public double this[int i] => w[Platz(i)]; public int Wann(int i) => wann[Platz(i)]; public double Schnitt => Gezaehlt > 0 ? summe / Gezaehlt : 0;
    public void Nimm(double? x, int jetzt) { int p = (int)(zahl++ % N); w[p] = x ?? double.NaN; wann[p] = jetzt; if (!x.HasValue) return; Min = Gezaehlt == 0 ? x.Value : Math.Min(Min, x.Value); Max = Gezaehlt == 0 ? x.Value : Math.Max(Max, x.Value); summe += x.Value; Gezaehlt++; }
    public void Neu() { zahl = Gezaehlt = 0; summe = Min = Max = 0; }
}

// eine Linie mit heller Flaeche, von links nach rechts 5 Minuten; unten ist immer 0
class Kurve : FrameworkElement {
    public static readonly DependencyProperty FarbeProperty = DependencyProperty.Register("Farbe", typeof(Brush), typeof(Kurve), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender)), RilleProperty = DependencyProperty.Register("Rille", typeof(Brush), typeof(Kurve), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));
    public Verlauf V; public double Maus = -1; public Kurve() { SetResourceReference(FarbeProperty, "Akzent"); SetResourceReference(RilleProperty, "Rille"); SnapsToDevicePixels = true; }
    public int Unter(double x) { int n = V.Laenge, i = n - 1 - (int)Math.Round((ActualWidth - 4 - x) / Schritt); return i >= 0 && i < n ? i : -1; } double Schritt => (ActualWidth - 4) / (Verlauf.N - 1);
    double Oben() { if (V.Einheit == "%" || V.Einheit == "°C") return Math.Max(100, V.Max); double m = 0; for (int i = 0; i < V.Laenge; i++) if (V[i] > m) m = V[i]; return m > 0 ? m * 1.12 : 1; }
    protected override void OnRender(DrawingContext d) {
        double b = ActualWidth, h = ActualHeight; if (b < 10 || h < 6) return; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, b, h)); Brush f = (Brush)GetValue(FarbeProperty); d.DrawRectangle((Brush)GetValue(RilleProperty), null, new Rect(0, h - 1, b, 1)); int n = V.Laenge; if (n == 0) return; double oben = Oben(), s = Schritt; Func<int, Point> p = i => new Point(b - 4 - (n - 1 - i) * s, h - 1.5 - Math.Min(1, Math.Max(0, V[i] / oben)) * (h - 4));
        StreamGeometry linie = new StreamGeometry(), flaeche = new StreamGeometry(); using (StreamGeometryContext l = linie.Open()) using (StreamGeometryContext u = flaeche.Open()) { bool auf = false; Point z = new Point(); for (int i = 0; i < n; i++) { if (double.IsNaN(V[i])) { if (auf) u.LineTo(new Point(z.X, h - 1), false, false); auf = false; continue; } Point q = p(i); if (!auf) { l.BeginFigure(q, false, false); u.BeginFigure(new Point(q.X, h - 1), true, true); } else l.LineTo(q, true, true); u.LineTo(q, false, false); z = q; auf = true; } if (auf) u.LineTo(new Point(z.X, h - 1), false, false); }
        d.PushOpacity(.16); d.DrawGeometry(f, null, flaeche); d.Pop(); d.DrawGeometry(null, new Pen(f, 1.6) { LineJoin = PenLineJoin.Round }, linie); if (!double.IsNaN(V[n - 1])) d.DrawEllipse(f, null, p(n - 1), 2.4, 2.4);
        int m = Maus < 0 ? -1 : Unter(Maus); if (m >= 0 && !double.IsNaN(V[m])) { Point q = p(m); d.DrawRectangle((Brush)GetValue(RilleProperty), null, new Rect(q.X - .5, 0, 1, h)); d.DrawEllipse(f, null, q, 3.6, 3.6); }
    }
}

partial class Fenster {
    // ---------- Sammeln: jede Sekunde ein Wert, solange das Fenster offen ist ----------
    readonly Dictionary<string, Verlauf> verlauf = new Dictionary<string, Verlauf>(); int gesammelt = Environment.TickCount - 100000; StreamWriter mitschrift; List<string> mitQuellen; string mitDatei = ""; Karteninfo karteWahl;
    Verlauf VonQuelle(string q) { Verlauf v; if (!verlauf.TryGetValue(q, out v)) { Quelle k = Katalog.Finde(q); verlauf[q] = v = new Verlauf(q) { Einheit = k.Einheit, Stellen = k.Stellen }; } return v; }
    internal void Sammle() {
        int t = Environment.TickCount; if (t - gesammelt < 950) return; gesammelt = t; List<string> alle = verlauf.Keys.ToList(); foreach (string q in alle) { string a, b; double? x; L.Hole(q, -1, out a, out b, out x); verlauf[q].Nimm(x, t); }
        if (mitschrift == null) return; StringBuilder z = new StringBuilder(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)); foreach (string q in mitQuellen) { string a, b; double? x; z.Append(Trenner); if (L.Hole(q, -1, out a, out b, out x) && x.HasValue) z.Append(a); }
        try { mitschrift.WriteLine(z); } catch (IOException x) { MitschriftEnde(); Sage("Speichern ging nicht: " + x.Message); if (seite == "sensoren") Seite(); }
    }
    static string Trenner => Spr.Kultur.NumberFormat.NumberDecimalSeparator == "," ? ";" : ",";
    void MitschriftEnde() { StreamWriter w = mitschrift; mitschrift = null; try { w?.Dispose(); } catch (IOException) { } }

    static readonly string[][] Gruppen = { new[] { "gpu", "Grafikkarte" }, new[] { "cpu", "Prozessor" }, new[] { "ram", "Arbeitsspeicher" }, new[] { "kuehl", "Kühlung" } };
    List<string> Quellen(string g) {
        List<string> l = new List<string>(); if (g == "gpu") l.AddRange(new[] { "gpu.takt", "gpu.vramtakt", "gpu.temp", "gpu.hotspot", "gpu.vramtemp", "gpu.chipmax", "gpu.luefter", "gpu.luefterp", "gpu.last", "gpu.ctrl", "gpu.video", "gpu.bus", "gpu.vram", "gpu.geteilt", "gpu.watt", "gpu.volt" }); else if (g == "cpu") l.AddRange(new[] { "cpu.takt", "cpu.taktmax", "cpu.temp", "cpu.last", "cpu.kernmax", "cpu.watt", "cpu.volt" }); else if (g == "ram") l.AddRange(new[] { "ram.belegt", "ram.prozent", "ram.temp" }); else { l.AddRange(new[] { "kuehl.wasser", "kuehl.fluss" }); l.AddRange(L.Luefter.Select(s => "kuehl.luefter@" + s.Id)); }
        return l.Where(q => L.Gibt(q)).ToList();
    }
    string Kurzform(string q) => q.StartsWith("kuehl.luefter@") ? L.LuefterName(Katalog.Wo(q), true) : Katalog.Finde(q).Name;

    // eine Zeile: Name, Zahl, Kurve; beim Draufzeigen Min, Schnitt, Max und der Wert unter der Maus
    Grid Sensorzeile(string q) {
        Verlauf v = VonQuelle(q); Grid g = new Grid { Height = 36, Background = Brushes.Transparent }; foreach (GridLength w in new[] { new GridLength(1, GridUnitType.Star), new GridLength(104), new GridLength(330) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); TextBlock n = Tx(Kurzform(q)), z = Tx("", 14, true), tip = new TextBlock(); z.TextAlignment = TextAlignment.Right; z.TextWrapping = TextWrapping.NoWrap; z.Margin = new Thickness(0, 0, 14, 0); Kurve k = new Kurve { V = v, Margin = new Thickness(0, 4, 0, 4) }; Grid.SetColumn(z, 1); Grid.SetColumn(k, 2); g.Children.Add(n); g.Children.Add(z); g.Children.Add(k); Nenne(k, Kurzform(q));
        ToolTip tt = new ToolTip { Content = tip }; g.ToolTip = tt; ToolTipService.SetInitialShowDelay(g, 120); ToolTipService.SetShowDuration(g, 600000); Func<double, string> zahl = x => x.ToString("F" + v.Stellen, Spr.Kultur) + (v.Einheit == "" ? "" : " " + v.Einheit); long gemalt = -1;
        Action sag = () => { if (v.Gezaehlt == 0) { tip.Text = "Noch keine Werte"; return; } int i = k.Maus < 0 ? -1 : k.Unter(k.Maus); tip.Text = "Min: " + zahl(v.Min) + "\nSchnitt: " + zahl(v.Schnitt) + "\nMax: " + zahl(v.Max) + (i >= 0 && !double.IsNaN(v[i]) ? "\nvor " + Math.Max(0, (Environment.TickCount - v.Wann(i)) / 1000) + " Sekunden: " + zahl(v[i]) : ""); };
        Action mal = () => { string a, b; double? x; z.Text = L.Hole(q, -1, out a, out b, out x) && x.HasValue ? a + (b == "" ? "" : " " + b) : "–"; if (tt.IsOpen) sag(); if (gemalt != gesammelt && WindowState != WindowState.Minimized && InSicht(g)) { gemalt = gesammelt; k.InvalidateVisual(); } }; mal(); leben.Add(mal);
        g.ToolTipOpening += (s, e) => sag(); k.MouseMove += (s, e) => { k.Maus = e.GetPosition(k).X; k.InvalidateVisual(); sag(); }; k.MouseLeave += (s, e) => { k.Maus = -1; k.InvalidateVisual(); sag(); }; return g;
    }
    bool Liest(Panel p) { if (L.Sensorliste().Count > 0) return false; p.Children.Add(Karte(null, Tx(L.Leitung.Verbunden ? "Die Geräte werden gerade gelesen …" : "Der Messdienst antwortet nicht. Installiere das Programm mit dem Setup neu, falls das so bleibt."))); leben.Add(() => { if (L.Sensorliste().Count > 0) Seite(); }); return true; }

    void SSensoren(Panel p) {
        if (Liest(p)) return; StackPanel tafel = new StackPanel(); WrapPanel w = new WrapPanel(); List<string> an = D.Sensoren.Split(',').ToList();
        foreach (string[] g in Gruppen) { string id = g[0]; if (Quellen(id).Count == 0) continue; CheckBox c = Sch(g[1], an.Contains(id), x => { List<string> l = D.Sensoren.Split(',').Where(y => y != "" && y != id).ToList(); if (x) l.Add(id); D.Sensoren = string.Join(",", l); H.Merke(); Seite(); }); c.Margin = new Thickness(0, 0, 8, 0); StackPanel q = Quer(c, Tx(g[1])); q.Margin = new Thickness(0, 0, 24, 8); w.Children.Add(q); }
        Button neu = Kn("Zurücksetzen", () => { foreach (Verlauf v in verlauf.Values) v.Neu(); gesammelt = Environment.TickCount - 100000; Seite(); }, null, "Kurven, Min, Schnitt und Max neu beginnen"), datei = Kn(mitschrift == null ? "In Datei schreiben …" : "Schreiben beenden", Mitschrift, mitschrift == null ? null : "Haupt"), bild = Kn("Bild speichern …", () => BildVon(tafel, "Sensoren")); datei.Margin = bild.Margin = new Thickness(8, 0, 0, 0); StackPanel kn = Quer(neu, datei, bild); kn.HorizontalAlignment = HorizontalAlignment.Left; kn.Margin = new Thickness(0, 4, 0, 0); TextBlock h = Tx(mitschrift == null ? "Die Kurven zeigen die letzten 5 Minuten. Zeig auf eine Zeile für Min, Schnitt und Max." : "Schreibt jede Sekunde in " + Path.GetFileName(mitDatei) + ", solange dieses Fenster offen ist. Minimieren geht.", 12, false, "Leise"); h.Margin = new Thickness(0, 10, 0, 0); p.Children.Add(Karte(null, w, kn, h));
        string stand = Stand(); foreach (string[] g in Gruppen) { if (!an.Contains(g[0])) continue; List<string> l = Quellen(g[0]); if (l.Count == 0) continue; List<UIElement> z = l.Select(q => (UIElement)Sensorzeile(q)).ToList(); if (g[0] == "gpu") { Grid grund = Grundzeile(); if (grund != null) z.Add(grund); } tafel.Children.Add(Karte(g[0] == "gpu" ? L.KartenName : g[0] == "cpu" ? L.CpuName : g[1], z.ToArray())); }
        if (tafel.Children.Count == 0) tafel.Children.Add(Karte(null, Tx("Schalte oben ein, was du sehen willst.", 13.5, false, "Leise"))); p.Children.Add(tafel); leben.Add(() => { if (Stand() != stand) Seite(); });
    }
    string Stand() => string.Join("|", Gruppen.SelectMany(g => Quellen(g[0]))) + "|" + L.KartenName + "|" + (Geraete.Da != null);
    Karteninfo Haupt_() { Rechner r = Geraete.Da; string[] k = L.Karten.FirstOrDefault(x => x[0] == L.KarteStamm); return r == null || k == null ? null : r.Karten.FirstOrDefault(x => string.Equals(x.Name, k[1], StringComparison.OrdinalIgnoreCase)); }
    Grid Grundzeile() { Karteninfo k = Haupt_(); if (k == null || k.Nr < 0) return null; TextBlock t = Tx("", 14, true); Action a = () => { Kartenlage j = Geraete.Jetzt(k); t.Text = j == null || j.Grund == "" ? "–" : j.Grund; }; a(); leben.Add(a); Grid g = Reihe("Was den Takt gerade begrenzt", null, t); g.ToolTip = Spr.T("Meldet der NVIDIA-Treiber. Eine Grenze ist normal, die Karte taktet immer so hoch, wie es geht."); return g; }
    void Mitschrift() {
        if (mitschrift != null) { MitschriftEnde(); H.Oeffne(Path.GetDirectoryName(mitDatei)); Seite(); return; } string an = "," + D.Sensoren + ","; List<string> q = Gruppen.Where(g => an.Contains("," + g[0] + ",")).SelectMany(g => Quellen(g[0])).ToList(); if (q.Count == 0) { Sage("Schalte oben ein, was du sehen willst."); return; }
        SaveFileDialog f = new SaveFileDialog { FileName = Spr.T("Sensoren") + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm", CultureInfo.InvariantCulture) + ".csv", Filter = Spr.T("Tabelle") + "|*.csv" }; if (f.ShowDialog(this) != true) return; SchreibIn(f.FileName, q); Seite();
    }
    internal void SchreibIn(string datei, List<string> q) {
        try { mitschrift = new StreamWriter(new FileStream(datei, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(true)) { AutoFlush = true }; mitDatei = datei; mitQuellen = q; mitschrift.WriteLine(Spr.T("Zeit") + string.Concat(q.Select(x => Trenner + "\"" + (x.StartsWith("kuehl.") ? "" : Spr.T(Katalog.Finde(x).Gruppe) + ": ") + Spr.T(Kurzform(x)) + " (" + Spr.T(Katalog.Finde(x).Einheit) + ")\""))); }
        catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { MitschriftEnde(); Sage("Speichern ging nicht: " + x.Message); }
    }
    void BildVon(FrameworkElement e, string name) { SaveFileDialog f = new SaveFileDialog { FileName = Spr.T(name) + ".png", Filter = Spr.T("Bild") + "|*.png" }; if (f.ShowDialog(this) == true) BildIn(e, f.FileName); }
    internal void BildIn(FrameworkElement e, string datei) {
        Vector o = VisualTreeHelper.GetOffset(e); double b = e.ActualWidth + 32, h = e.ActualHeight + 18; DrawingVisual v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) { d.DrawRectangle((Brush)FindResource("Grund"), null, new Rect(0, 0, b, h)); d.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(o.X, o.Y, e.ActualWidth, e.ActualHeight) }, null, new Rect(16, 16, e.ActualWidth, e.ActualHeight)); }
        RenderTargetBitmap r = new RenderTargetBitmap((int)(b * 1.5), (int)(h * 1.5), 144, 144, PixelFormats.Pbgra32); r.Render(v); PngBitmapEncoder p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); try { using (FileStream f = File.Create(datei)) p.Save(f); } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { Sage("Speichern ging nicht: " + x.Message); }
    }

    // ---------- Angaben als Liste: Name links, Wert rechts; leere fallen weg ----------
    Border Angaben(string titel, StringBuilder text, params string[] x) {
        Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) }); g.ColumnDefinitions.Add(new ColumnDefinition()); if (text.Length > 0) text.AppendLine(); text.AppendLine(Spr.T(titel)); int z = 0;
        for (int i = 0; i + 1 < x.Length; i += 2) { if (string.IsNullOrEmpty(x[i + 1])) continue; g.RowDefinitions.Add(new RowDefinition { MinHeight = 27 }); TextBlock n = Tx(x[i], 13, false, "Leise"), w = Tx(x[i + 1], 13.5, true); Grid.SetRow(n, z); Grid.SetRow(w, z++); Grid.SetColumn(w, 1); g.Children.Add(n); g.Children.Add(w); text.AppendLine("  " + Spr.T(x[i]) + ": " + Spr.T(x[i + 1])); }
        return z == 0 ? null : Karte(titel, g);
    }
    static string Gb(double g) => g <= 0 ? "" : g < 1 ? Math.Round(g * 1024) + " MB" : (Math.Abs(g - Math.Round(g)) < g * .02 ? Math.Round(g) : Math.Round(g, 1)).ToString("0.#", Spr.Kultur) + " GB"; static string Kb(int k) => k <= 0 ? "" : k >= 1024 ? (k / 1024.0).ToString("0.#", Spr.Kultur) + " MB" : k + " KB"; static string Mhz(int m) => m > 0 ? m + " MHz" : "";
    StackPanel Knoepfe(StringBuilder text, FrameworkElement tafel, string name) { Button k = Kn("Als Text kopieren", null), b = Kn("Bild speichern …", () => BildVon(tafel, name)); k.Click += (s, e) => { try { Clipboard.SetText(text.ToString()); k.Content = Spr.T("Kopiert"); } catch (System.Runtime.InteropServices.COMException) { } }; b.Margin = new Thickness(8, 0, 0, 0); StackPanel q = Quer(k, b); q.Margin = new Thickness(0, 0, 0, 14); return q; }
    Border Kurven(string titel, IEnumerable<string> q) { UIElement[] z = q.Where(x => L.Gibt(x)).Select(x => (UIElement)Sensorzeile(x)).ToArray(); return z.Length == 0 ? null : Karte(titel, z); }
    static void Dran(Panel p, UIElement e) { if (e != null) p.Children.Add(e); }
    bool WirdGelesen(Panel p) { if (Geraete.Da != null) return false; p.Children.Add(Karte(null, Tx("Die Geräte werden gerade gelesen …"))); leben.Add(() => { if (Geraete.Da != null) Seite(); }); return true; }

    void SKarte(Panel p) {
        if (WirdGelesen(p)) return; List<Karteninfo> l = Geraete.Da.Karten; if (l.Count == 0) { p.Children.Add(Karte(null, Tx("Windows meldet keine Grafikkarte."))); return; } if (karteWahl == null || !l.Contains(karteWahl)) karteWahl = Haupt_() ?? l.OrderByDescending(x => x.Speicher).First(); Karteninfo k = karteWahl;
        if (l.Count > 1) { ComboBox c = Wahl(l.Select(x => x.Name), l.IndexOf(k), 300, i => { karteWahl = l[i]; Seite(); }); Nenne(c, "Grafikkarte"); p.Children.Add(Karte(null, Reihe("Grafikkarte", null, c))); }
        StringBuilder t = new StringBuilder(); StackPanel tafel = new StackPanel(); StackPanel kn = Knoepfe(t, tafel, "Grafikkarte"); p.Children.Add(kn); p.Children.Add(tafel);
        Dran(tafel, Angaben("Karte", t, "Name", k.Name, "Hersteller der Karte", k.Marke, "Grafikchip", k.Chip, "Bauart", k.Bauart, "Recheneinheiten", k.Kerne > 0 ? k.Kerne.ToString("N0", Spr.Kultur) + " (CUDA)" : "", "Höchster Takt", Mhz(k.TaktMax), "Leistungsgrenze ab Werk", k.WattNormal > 0 ? Math.Round(k.WattNormal) + " W" : "", "Bremst ab Temperatur", k.TempBremse > 0 ? k.TempBremse + " °C" : "", "Kennung", k.Kennung, "Bildschirm", k.Bild));
        // Speichertakt von NVML mal 2 = Daten je Leitung; mal Breite geteilt durch 8 = Durchsatz
        Dran(tafel, Angaben("Speicher", t, "Größe", Gb(k.Speicher), "Breite der Anbindung", k.Bus > 0 ? k.Bus + " Bit" : "", "Höchster Speichertakt", Mhz(k.SpeicherMax), "Durchsatz (gerechnet)", k.Bus > 0 && k.SpeicherMax > 0 ? Math.Round(k.SpeicherMax * 2.0 * k.Bus / 8000).ToString("N0", Spr.Kultur) + " GB/s" : ""));
        Dran(tafel, Angaben("Anschluss und Treiber", t, "Anbindung höchstens", k.Pcie, "Resizable BAR", k.Bar, "BIOS-Version", k.Bios, "Treiber", k.Treiber, "Treiber vom", k.TreiberDatum));
        TextBlock pc = Tx("", 14, true), st = Tx("", 14, true), gr = Tx("", 14, true), wg = Tx("", 14, true); bool nv = k.Nr >= 0; Action a = () => { Kartenlage j = Geraete.Jetzt(k); Func<string, string> s = x => string.IsNullOrEmpty(x) ? "–" : x; pc.Text = s(j?.Pcie); st.Text = s(j?.Stufe); gr.Text = s(j?.Grund); wg.Text = j != null && j.Grenze > 0 ? Math.Round(j.Grenze) + " W" : "–"; }; a(); leben.Add(a);
        List<UIElement> z = new List<UIElement> { Reihe("Anbindung gerade", (k.Pcie == "" ? "" : "Möglich: " + k.Pcie + ". ") + "Im Leerlauf schaltet die Karte herunter, unter Last wieder hoch.", pc) }; if (nv) { z.Add(Reihe("Leistungsstufe", "P0 = volle Leistung, P8 = Leerlauf", st)); z.Add(Reihe("Was den Takt gerade begrenzt", null, gr)); z.Add(Reihe("Leistungsgrenze gerade", null, wg)); } tafel.Children.Add(Karte("Gerade jetzt", z.ToArray()));
        string[] mein = L.Karten.FirstOrDefault(x => string.Equals(x[1], k.Name, StringComparison.OrdinalIgnoreCase)); if (mein != null) Dran(tafel, Kurven("Kurven", new[] { "gpu.last", "gpu.takt", "gpu.temp", "gpu.watt", "gpu.vram" }.Select(x => x + "@" + mein[0]))); else { int n = L.Karten.Count; leben.Add(() => { L.Sensorliste(); if (L.Karten.Count != n) Seite(); }); }
    }
    void SProzessor(Panel p) {
        if (WirdGelesen(p)) return; Rechner r = Geraete.Da; StringBuilder t = new StringBuilder(); StackPanel tafel = new StackPanel(); p.Children.Add(Knoepfe(t, tafel, "Prozessor")); p.Children.Add(tafel);
        Dran(tafel, Angaben("Prozessor", t, "Name", r.Cpu, "Codename", r.Code, "Fertigung", r.Fertigung, "Sockel", r.Sockel, "Kerne und Threads", r.Kerne > 0 ? r.Kerne + " Kerne, " + r.Threads + " Threads" : "", "Grundtakt", Mhz(r.Grundtakt), "Zwischenspeicher L1", Kb(r.L1), "Zwischenspeicher L2", Kb(r.L2), "Zwischenspeicher L3", Kb(r.L3), "Familie / Modell / Stepping", r.Familie, "Mikrocode", r.Mikrocode, "Befehlssätze", r.Befehle, "Virtualisierung", r.Virtuell));
        Dran(tafel, Angaben("Mainboard", t, "Name", r.Brett, "BIOS-Version", r.Bios));
        List<string> ram = new List<string> { "Gesamt", Gb(r.Ram.Sum(x => x.Gb)) }; foreach (Riegel x in r.Ram) { ram.Add(x.Platz == "" ? "Riegel" : x.Platz); ram.Add(string.Join(", ", new[] { Gb(x.Gb) + (x.Art == "" ? "" : " " + x.Art), x.Tempo > 0 ? x.Tempo + " MT/s" : "", x.Volt > 0 ? x.Volt.ToString("0.0#", Spr.Kultur) + " V" : "", x.Name }.Where(y => y != ""))); } Dran(tafel, Angaben("Arbeitsspeicher", t, ram.ToArray()));
        Dran(tafel, Kurven("Kurven", new[] { "cpu.last", "cpu.takt", "cpu.temp", "cpu.watt", "cpu.volt" }));
        System.Windows.Controls.Primitives.UniformGrid u = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 }; foreach (Kern c in L.Kerne.Alle) {
            Kern q = c; int nr = c.Index; TextBlock takt = Tx("", 13.5, true), last = Tx("", 12, false, "Leise"); Border voll = new Border { HorizontalAlignment = HorizontalAlignment.Left, Height = 4, CornerRadius = new CornerRadius(2) }, rille = new Border { Child = voll, Height = 4, Width = 140, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 0) }; voll.SetResourceReference(Border.BackgroundProperty, "Akzent"); rille.SetResourceReference(Border.BackgroundProperty, "Rille"); StackPanel s = new StackPanel { Margin = new Thickness(0, 6, 10, 8) }; s.Children.Add(Tx("Kern " + (nr + 1), 12, false, "Leise")); s.Children.Add(takt); s.Children.Add(last); s.Children.Add(rille); u.Children.Add(s);
            Action m = () => { double? f = L.KernTakt.Count == L.Kerne.Alle.Count ? L.KernTakt[nr].Wert : null; takt.Text = f > 0 ? Math.Round(f.Value) + " MHz" : "–"; last.Text = Math.Round(q.Last) + " %"; voll.Width = Math.Max(0, Math.Min(140, 1.4 * q.Last)); }; m(); leben.Add(m);
        }
        if (u.Children.Count > 0) tafel.Children.Add(Karte("Kerne gerade", u));
    }
}
