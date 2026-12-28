// FPS-Overlay: schreibt nach jedem Spiel eine Textdatei mit den Werten (Schnitt, Min, Max und Verlauf je Minute)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

partial class Aufzeichnung {
    class Mass { public double Min = double.MaxValue, Max = double.MinValue, Summe; public int N; public void Nimm(double v) { Min = Math.Min(Min, v); Max = Math.Max(Max, v); Summe += v; N++; } public double Schnitt => N > 0 ? Summe / N : 0; }
    // jede Sekunde fuer sich, damit sich Laden und Menues am Ende herausrechnen lassen
    class Stueck { public List<float> T; public double? Gpu; public bool? Karte; public double Zeit, Fps, Lang; public DateTime Wann; public double?[] W; }      // Karte: true = die Grafikkarte bremst
    class Ruck { public DateTime Wann; public float Ms; public int Stueck; } readonly List<Ruck> rucke = new List<Ruck>(); List<float> mT = new List<float>(); public string Bildschirm = "", TuningVon = "", TuningBis = "";
    readonly List<Stueck> stuecke = new List<Stueck>(); List<float> offen = new List<float>();
    void Teile(double? gpu, bool? karte) { if (offen.Count == 0) return; double s = offen.Sum(x => (double)x); stuecke.Add(new Stueck { T = offen, Gpu = gpu, Karte = karte, Zeit = s, Fps = 1000 * offen.Count / s, Lang = offen.Max(), Wann = bis, W = Jetzt() }); offen = new List<float>(); }
    // true = Laden oder Menue. Massstab sind die Sekunden, in denen die Grafikkarte arbeitet; kurze Einbrueche und einzelne Ruckler im Spiel zaehlen weiter mit
    bool[] Laden() {
        int n = stuecke.Count; bool[] w = new bool[n]; List<double> last = stuecke.Where(x => x.Gpu.HasValue).Select(x => x.Gpu.Value).OrderBy(x => x).ToList(); if (last.Count < 30 || last.Count < n * .8) return w;
        double voll = last[(int)(last.Count * .9)]; List<double> f = stuecke.Where(x => x.Gpu >= voll * .7).Select(x => x.Fps).OrderBy(x => x).ToList(); if (voll < 15 || f.Count < 20) return w; double normal = f[f.Count / 2];
        Action<Func<int, bool>, int> lauf = (ist, laenge) => { for (int i = 0; i < n;) { if (!ist(i)) { i++; continue; } int j = i; while (j < n && ist(j)) j++; if (j - i >= laenge) for (int k = i; k < j; k++) w[k] = true; i = j; } };
        lauf(i => stuecke[i].Fps > normal * 2, 1); lauf(i => stuecke[i].Fps < normal * .6 && stuecke[i].Gpu < voll * .7, 5); if (voll >= 40) { lauf(i => stuecke[i].Gpu < voll * .25, 3);       // Ladebildschirm mit vollen FPS: die Grafikkarte hat fast nichts zu tun
            for (int i = 1, seit = 99; i < n; i++) { if (w[i]) seit = 0; else if (++seit <= 5 && w[i - 1] && (stuecke[i].Lang > 50 || i + 1 < n && !w[i + 1] && stuecke[i + 1].Lang > 50)) w[i] = true; } }       // Nachladen direkt danach gehoert dazu, hoechstens 5 Sekunden
        bool[] kern = (bool[])w.Clone(); for (int i = 0; i < n; i++) if (stuecke[i].Lang >= 250) for (int k = Math.Max(0, i - 10); k <= Math.Min(n - 1, i + 10); k++) if (kern[k]) { w[i] = true; break; }       // langes Haengen nur nahe am Laden weglassen
        for (int i = 0, zuletzt = -9; i < n; i++) if (w[i]) { if (i - zuletzt > 1 && i - zuletzt <= 4) for (int k = zuletzt + 1; k < i; k++) w[k] = true; zuletzt = i; }
        kern = (bool[])w.Clone(); for (int i = 0; i < n; i++) if (kern[i]) { if (i > 0) w[i - 1] = true; if (i < n - 1) w[i + 1] = true; } return w;
    }
    static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    static readonly string[] Quellen = { "gpu.last", "gpu.temp", "gpu.hotspot", "gpu.watt", "gpu.takt", "gpu.volt", "gpu.vram", "gpu.vramp", "gpu.vramtemp", "gpu.chipmax", "gpu.vramtakt", "gpu.luefter", "gpu.luefterp", "cpu.last", "cpu.kernmax", "cpu.temp", "cpu.watt", "cpu.takt", "cpu.takteff", "cpu.volt", "ram.belegt", "ram.temp", "m2.temp@spiel", "m2.lesen@spiel", "m2.schreiben@spiel", "m2.aktiv@spiel", "mb.temp", "mb.vrm", "kuehl.luefter", "kuehl.wasser", "kuehl.fluss", "netz.mbit.runter", "netz.mbit.hoch", "ping", "ping.verlust" };
    public static double Mindest = 60;               // kuerzere Sitzungen (Sekunden mit Bildern) werden nicht gespeichert
    public readonly string Name, Exe; public readonly DateTime Von = DateTime.Now; public string Datei, Fehler; readonly Lage L; readonly Daten D; DateTime bis = DateTime.Now; int minute = -1; string minuteText = "";
    // Bildzeiten: Faecher zu 0,01 ms bis 200 ms, das letzte sammelt alles darueber
    const int FACH = 20001; readonly int[] zahl = new int[FACH]; readonly double[] summe = new double[FACH]; long bilder; double zeit, laengstes, sekZeit; int sekZahl, ruckler; readonly Mass sek = new Mass(); Mass mSek = new Mass(); double mZeit; int mBilder;
    readonly Dictionary<string, Mass> werte = new Dictionary<string, Mass>(); Dictionary<string, Mass> mWerte = new Dictionary<string, Mass>(); readonly List<string> verlauf = new List<string>();

    public Aufzeichnung(Lage l, Daten d, string titel, string exe) {
        L = l; D = d; Exe = exe; string n = new string((titel ?? "").Where(c => c >= ' ' && c != '™' && c != '®' && c != '©').ToArray()); foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, ' ');
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\s+", " ").Trim(' ', '.'); if (n.Length > 50) n = n.Substring(0, 50).Trim(' ', '.'); Name = n == "" ? Path.GetFileNameWithoutExtension(exe) : n;
    }
    public double Sekunden => zeit / 1000;
    public void Bilder(List<float> t) { if (t.Count > 0) bis = DateTime.Now;
        offen.AddRange(t); mT.AddRange(t); double nach = t.Sum(x => (double)x); foreach (float x in t) { nach -= x;
            int f = Math.Min(FACH - 1, (int)(x * 100)); zahl[f]++; summe[f] += x; bilder++; zeit += x; mZeit += x; mBilder++; laengstes = Math.Max(laengstes, x); if (x > 50) { ruckler++; rucke.Add(new Ruck { Wann = bis.AddMilliseconds(-nach), Ms = x, Stueck = stuecke.Count }); }
            sekZeit += x; sekZahl++; if (sekZeit >= 1000) { double fps = 1000 * sekZahl / sekZeit; sek.Nimm(fps); mSek.Nimm(fps); sekZeit = 0; sekZahl = 0; }
        }
    }
    // einmal je Sekunde, nur waehrend gespielt wird
    public void Sekunde() {
        double? last = null; DateTime j = bis = DateTime.Now; int m = j.Hour * 60 + j.Minute; if (m != minute) { if (minute >= 0) { Zeile(); Schreibe(false); } minute = m; minuteText = j.ToString("HH:mm"); }
        foreach (string q in Quellen.Concat(L.Luefter.Select(s => "kuehl.luefter@" + s.Id))) { string t, e; double? v; if (!L.Hole(q, -1, out t, out e, out v) || !v.HasValue) continue; Dazu(werte, q, v.Value); Dazu(mWerte, q, v.Value); if (q == "gpu.last") last = v; } foreach (Sensor s in L.GpuRest) if (s.Wert.HasValue) Dazu(werte, "gt:" + Lage.GpuRestName(s.Name), s.Wert.Value); double? gz = L.Bilder.GpuZeit, fz = L.Bilder.Zeit; Teile(last, gz > 0 && fz > 0 ? gz / fz > .85 : (bool?)null);      // dieselbe Grenze wie bei "Was bremst gerade"
    }
    static void Dazu(Dictionary<string, Mass> d, string q, double v) { Mass m; if (!d.TryGetValue(q, out m)) d[q] = m = new Mass(); m.Nimm(v); }
    static readonly string[] Spalten = { "gpu.last", "gpu.temp", "gpu.watt", "cpu.last", "cpu.temp", "cpu.watt", "ram.belegt", "ram.temp", "m2.temp@spiel", "ping" };
    void Zeile() {
        if (mBilder > 0) { StringBuilder b = new StringBuilder("  " + minuteText + Rechts(Z(1000 * mBilder / mZeit, 0), 7) + Rechts(mSek.N > 0 ? Z(mSek.Min, 0) : "–", 7) + Rechts(Z(Langsam(mT, .01), 0), 7) + Rechts(mT.Count(x => x > 50).ToString(), 9)); foreach (string q in Spalten) { Mass m; b.Append(Rechts(mWerte.TryGetValue(q, out m) ? Z(m.Schnitt, q == "ram.belegt" ? 1 : 0) : "–", 8)); } verlauf.Add(b.ToString()); }
        mWerte = new Dictionary<string, Mass>(); mSek = new Mass(); mZeit = 0; mBilder = 0; mT = new List<float>();
    }
    static string Z(double v, int st) => v.ToString("F" + st, De); static string Rechts(string t, int n) => t.PadLeft(n);
    // Low wie MSI Afterburner (p = 0,01 fuer 1 % Low), siehe Statistik.Low. Bilder ueber 200 ms liegen alle im letzten Fach, darum kommen sie einzeln dazu
    static double Langsam(int[] zahl, double[] summe, IEnumerable<float> lange, double p) {
        double grenze = summe.Sum() * p, s = 0; foreach (float x in lange.OrderByDescending(x => x)) { s += x; if (s >= grenze) return 1000.0 / x; }
        for (int i = FACH - 2; i >= 0; i--) if (zahl[i] > 0) { s += summe[i]; if (s >= grenze) return 1000 * zahl[i] / summe[i]; } return 0;
    }
    static bool Lang(float x) => (int)(x * 100) >= FACH - 1;
    static double Langsam(List<float> t, double p) { float[] w = t.ToArray(); Array.Sort(w); return Statistik.Low(w, p); }
    static string Dauer(TimeSpan t) => t.TotalHours >= 1 ? (int)t.TotalHours + " Std. " + t.Minutes + " Min." : t.TotalMinutes >= 1 ? (int)t.TotalMinutes + " Min. " + t.Seconds + " Sek." : (int)t.TotalSeconds + " Sek.";

    public string Bericht(bool ende) {
        StringBuilder b = new StringBuilder(); Action<string> z = t => b.Append(t).Append("\r\n"); string gpu, cpu, e; double? v; L.Hole("gpu.name", -1, out gpu, out e, out v); L.Hole("cpu.name", -1, out cpu, out e, out v);
        z("WERTE VOM SPIELEN  -  " + Name); z(new string('=', 72)); z("Programm      " + Exe); z("Datum         " + Von.ToString("dddd, dd.MM.yyyy", De)); z("Uhrzeit       " + Von.ToString("HH:mm") + " bis " + bis.ToString("HH:mm") + " Uhr" + (ende ? "" : "  (Spiel läuft noch)")); z("Dauer         " + Dauer(TimeSpan.FromMilliseconds(Math.Max(zeit, (bis - Von).TotalMilliseconds))) + ", davon " + Dauer(TimeSpan.FromMilliseconds(zeit)) + " im Spiel gemessen"); z("PC            " + gpu + ", " + cpu); z("Laufwerk      " + L.PlattenText("spiel"));
        double? takt; L.Hole("ram.takt", -1, out e, out e, out takt); if (takt.HasValue) z("RAM           " + Z(takt.Value, 0) + " MT/s"); if (L.GpuTreiber != "") z("GPU-Treiber   " + L.GpuTreiber); if (Bildschirm != "") z("Bildschirm    " + Bildschirm); z("GPU-Tuning    " + (TuningVon == "" ? "nicht lesbar" : TuningVon) + (TuningBis != "" && TuningBis != TuningVon ? "  (am Ende: " + TuningBis + ")" : "")); z("");
        bool[] weg = Laden(); List<Stueck> gut = stuecke.Where((x, i) => !weg[i]).ToList(); double gutZeit = gut.Sum(x => x.Zeit), wegZeit = stuecke.Sum(x => x.Zeit) - gutZeit; bool zwei = wegZeit >= 1000 && gutZeit >= 20000; kZwei = zwei; kWeg = weg; kLaden = wegZeit;
        int[] gz = zahl; double[] gs = summe; long gb = bilder; double gt = zeit, gl2 = laengstes; int gr = ruckler; if (zwei) { gz = new int[FACH]; gs = new double[FACH]; gb = 0; gt = 0; gl2 = 0; gr = 0; foreach (Stueck x in gut) foreach (float y in x.T) { int i = Math.Min(FACH - 1, (int)(y * 100)); gz[i]++; gs[i] += y; gb++; gt += y; gl2 = Math.Max(gl2, y); if (y > 50) gr++; } }
        List<float> langAlle = rucke.Where(x => Lang(x.Ms)).Select(x => x.Ms).ToList(), langGut = zwei ? gut.SelectMany(x => x.T).Where(Lang).ToList() : langAlle; double low = Langsam(zahl, summe, langAlle, .01), low01 = Langsam(zahl, summe, langAlle, .001);
        kFps = 1000 * gb / gt; kLow = Langsam(gz, gs, langGut, .01); kLow01 = Langsam(gz, gs, langGut, .001); kLang = gl2; kRuck = gr;
        Action<string, string, string, string> zeile = (n, imSpiel, ganz, einheit) => z("  " + n.PadRight(22) + Rechts(zwei ? imSpiel : ganz, 7) + " " + einheit.PadRight(3) + (zwei ? Rechts(ganz, 12) + " " + einheit : ""));
        z("BILDER PRO SEKUNDE" + (zwei ? "      Im Spiel     Ganze Zeit" : "")); z(new string('-', 72)); zeile("Schnitt", Z(1000 * gb / gt, 0), Z(1000 * bilder / zeit, 0), "FPS"); zeile("1 % Low", Z(kLow, 0), Z(low, 0), "FPS"); zeile("0,1 % Low", Z(kLow01, 0), Z(low01, 0), "FPS");
        if (sek.N > 0) { zeile("Schlechteste Sekunde", zwei ? Z(gut.Min(x => x.Fps), 0) : "", Z(sek.Min, 0), "FPS"); zeile("Beste Sekunde", zwei ? Z(gut.Max(x => x.Fps), 0) : "", Z(sek.Max, 0), "FPS"); } zeile("Längstes Bild", Z(gl2, 0), Z(laengstes, 0), "ms"); zeile("Ruckler über 50 ms", gr.ToString(), ruckler.ToString(), ""); z(Sitzung.NEU);
        if (zwei) { z(""); z("  Im Spiel = ohne Laden und Menüs (" + Dauer(TimeSpan.FromMilliseconds(wegZeit)) + " weggelassen)."); z("  Das ist geschätzt: aus FPS und Auslastung der Grafikkarte."); } z("");
        List<Stueck> bremse = (zwei ? gut : stuecke).Where(x => x.Karte.HasValue).ToList(); double bz = bremse.Sum(x => x.Zeit), bk = bremse.Where(x => x.Karte.Value).Sum(x => x.Zeit); bool weiss = bz >= 10000; kWeiss = weiss; kKarte = weiss ? 100 * bk / bz : 0;
        Fest(gut); z("WAS HAT GEBREMST"); z(new string('-', 72)); if (kFest) { z("  FPS-Grenze            " + Rechts(Z(kFestAnteil, 0), 7) + " % der Zeit bei etwa " + Z(kFestFps, 0) + " FPS"); z("  Erkannt an den gleichbleibenden FPS (Limit, V-Sync oder G-Sync)."); } else if (weiss) { double pk = Math.Round(100 * bk / bz); z("  Grafikkarte           " + Rechts(Z(pk, 0), 7) + " % der Zeit"); z("  CPU oder FPS-Grenze   " + Rechts(Z(100 - pk, 0), 7) + " % der Zeit"); z("  Geschätzt aus der Rechenzeit der Grafikkarte je Bild."); } else z("  Für dieses Spiel gab es dazu keine Messwerte."); z("");
        double ka, kw, kj; if (Kuehl(out ka, out kw, out kj)) { z("KÜHLUNG DER GRAFIKKARTE (unter Last)"); z(new string('-', 72)); z("  Hotspot über Kern     " + Rechts(Z(ka, 1), 7) + " °C bei " + Z(kw, 0) + " W"); z("  Abstand je 100 W      " + Rechts(Z(kj, 2), 7) + " °C"); z(""); }
        z("HARDWARE (ganze Zeit)               Min    Schnitt        Max"); z(new string('-', 72)); List<string> warm = new List<string>();
        foreach (string q in Quellen.Concat(werte.Keys.Where(x => x.StartsWith("kuehl.luefter@")).ToList())) { Mass m; if (!werte.TryGetValue(q, out m) || !Zeigbar(q)) continue; Quelle k = Katalog.Finde(q); string n = (q.StartsWith("gpu.") ? "Grafikkarte " : q.StartsWith("cpu.") ? "Prozessor " : q.StartsWith("m2.") ? "M.2 " : "") + (q == "gpu.hotspot" ? "Hotspot" : q == "gpu.chipmax" ? "Speicherchip max" : q == "gpu.vramp" ? "Speicher belegt" : q == "gpu.vramtemp" ? "Speicher Temp." : q == "gpu.vramtakt" ? "Speicher Takt" : q == "gpu.luefterp" ? "Lüfter" : q == "cpu.kernmax" ? "stärkster Kern" : q == "cpu.takt" ? "Takt eingestellt" : q == "cpu.takteff" ? "Takt genutzt" : q.StartsWith("kuehl.luefter@") ? L.LuefterName(Katalog.Wo(q), true) : k.Name.Replace(" (wärmster Riegel)", "").Replace("Internet/", "").Replace(" (Mbit/s)", "")); z("  " + n.PadRight(28) + Rechts(Z(m.Min, k.Stellen), 9) + Rechts(Z(m.Schnitt, k.Stellen), 11) + Rechts(Z(m.Max, k.Stellen), 11) + "  " + k.Einheit); if (k.Einheit == "°C" && k.Warn > 0 && m.Max >= k.Warn) warm.Add("  " + n + ": bis " + Z(m.Max, 0) + " °C, das ist warm (Hinweis ab " + Z(k.Warn, 0) + " °C)"); }
        List<string> rest = werte.Keys.Where(x => x.StartsWith("gt:")).ToList(); if (rest.Count > 0) { z(""); z("WEITERE GPU-TEMPERATUREN            Min    Schnitt        Max"); z(new string('-', 72)); foreach (string q in rest) { Mass m = werte[q]; z("  " + q.Substring(3).PadRight(28) + Rechts(Z(m.Min, 0), 9) + Rechts(Z(m.Schnitt, 0), 11) + Rechts(Z(m.Max, 0), 11) + "  °C"); } }
        kWarm.Clear(); kWarm.AddRange(warm); Mass gw; if (werte.TryGetValue("gpu.watt", out gw) && gw.Max >= 150) { z(""); z("STROM AM GRAFIKKARTEN-KABEL (gerechnet, nicht gemessen)"); z(new string('-', 72)); z("  Höchstens " + Z(gw.Max, 0) + " W, bei 12 V rund " + Z(Ampere(gw.Max), 0) + " A, je Ader " + Z(Ampere(gw.Max) / 6, 1) + " A bei gleicher Verteilung."); z("  Ob eine einzelne Ader mehr trägt, kann diese Rechnung nicht zeigen."); }
        z(""); z("AUFFÄLLIG"); z(new string('-', 72)); foreach (string w in warm) z(w); if (warm.Count == 0) z("  Keine Temperatur war zu hoch."); if (PingTot) z("  Ping: Die Testadresse " + D.PingZiel + " hat nicht geantwortet. Über das Spiel sagt das nichts."); Mass gl; if (werte.TryGetValue("gpu.last", out gl)) { if (zwei) { Mass nur = new Mass(); foreach (Stueck x in gut) if (x.Gpu.HasValue) nur.Nimm(x.Gpu.Value); if (nur.N > 0) gl = nur; } z(weiss ? "  Die Grafikkarte war im Schnitt zu " + Z(gl.Schnitt, 0) + " % ausgelastet." : gl.Schnitt >= 92 ? "  Die Grafikkarte war voll ausgelastet, sie bestimmt die FPS." : "  Die Grafikkarte war im Schnitt zu " + Z(gl.Schnitt, 0) + " % ausgelastet. Gebremst hat eher eine FPS-Grenze, der Bildschirm (V-Sync) oder der Prozessor."); }
        List<Ruck> rl = rucke.Where(x => !zwei || x.Stueck < weg.Length && !weg[x.Stueck]).ToList(); kListe = rl; normal = Normal(); z(""); z("RUCKLER ÜBER 50 MS" + (zwei ? " (im Spiel)" : "")); z(new string('-', 72)); if (rl.Count == 0) z("  Keine."); else if (rl.Count > 20) z("  Die 20 längsten von " + rl.Count + ":"); foreach (Ruck x in rl.OrderByDescending(x => x.Ms).Take(20).OrderBy(x => x.Wann)) z("  " + x.Wann.ToString("HH:mm:ss") + Rechts(Z(x.Ms, 0), 8) + " ms   " + Ursache(x, normal)); if (rl.Count > 0) z("  Dahinter steht, was gleichzeitig auffiel (geschätzt).");
        z(""); z("VERLAUF JE MINUTE (Schnitt, ganze Zeit)"); z(new string('-', 112)); z("  Zeit     FPS    Min  1% Low  Ruckler  GPU %  GPU °C   GPU W   CPU %  CPU °C   CPU W  RAM GB  RAM °C  M.2 °C    Ping"); foreach (string t in verlauf) z(t); return b.ToString();
    }
    // der Bericht entsteht immer auf Deutsch; hier wird er Zeile fuer Zeile uebersetzt, die Spalten bleiben stehen. Unten kommt eine Zeile dazu, aus der das Programm die Werte wieder liest
    public static string Uebersetzt(string t) {
        if (Spr.Code == "de") return t; StringBuilder b = new StringBuilder(); string[] zeilen = t.Split(new[] { "\r\n" }, StringSplitOptions.None);
        foreach (string z in zeilen) {
            bool rechts = z.Contains("  Min") || z.Contains("  Im Spiel   "); int nr = 0; StringBuilder n = new StringBuilder();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(z, @"\S+(?: \S+)*")) {
                DateTime tag; string s = DateTime.TryParseExact(m.Value, "dddd, dd.MM.yyyy", De, DateTimeStyles.None, out tag) ? tag.ToString("D", Spr.Kultur) : Spr.Zahl(Spr.T(m.Value)); int an = rechts && nr > 0 ? m.Index + m.Length - s.Length : m.Index;
                n.Append(' ', Math.Max(nr == 0 ? 0 : 2, an - n.Length)); n.Append(s); nr++;
            }
            b.Append(n).Append("\r\n");
        }
        return b + "\r\n" + Sitzung.MARKE + string.Join("¦", zeilen.Take(100).Where(Sitzung.Wichtig)) + "\r\n";
    }
    void Schreibe(bool ende) {
        if (!D.Aufzeichnen || Sekunden < Mindest) return;
        try {
            string o = Ordner(D); Directory.CreateDirectory(o); if (Datei == null) { string s = Path.Combine(o, Name + " " + Von.ToString("yyyy-MM-dd HH-mm")), p = s + ".txt"; for (int i = 2; File.Exists(p); i++) p = s + " (" + i + ").txt"; Datei = p; }
            File.WriteAllText(Datei, Uebersetzt(Bericht(ende)), new UTF8Encoding(true)); if (ende) File.WriteAllText(SeiteZu(Datei), Seite(), new UTF8Encoding(true)); Fehler = null;
        } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException || x is ArgumentException || x is NotSupportedException) { Fehler = x.Message; }
    }
    // das Tuning am Ende kommt kurz nach dem Spielende vom Dienst
    public void Nachtrag(string tuning) { TuningBis = tuning; if (Datei != null && File.Exists(Datei) && TuningBis != "" && TuningBis != TuningVon) Schreibe(true); }
    // true = es gibt eine fertige Datei
    public bool Ende() { Zeile(); minute = -1; Schreibe(true); return Datei != null && Fehler == null; }

    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid g, uint f, IntPtr t, out IntPtr p);
    public static string Ordner(Daten d) {
        if (!string.IsNullOrEmpty(d.WerteOrdner)) return d.WerteOrdner; IntPtr p; string s = null; if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) == 0) s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p);
        return Path.Combine(s ?? Speicher.Ordner, "FPS-Overlay Werte");
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Auftrag { public IntPtr Fenster; public uint Was; public string Von, Nach; public ushort Art; [MarshalAs(UnmanagedType.Bool)] public bool Abgebrochen; public IntPtr Namen; public string Titel; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref Auftrag a);
    // verschiebt genau eine Datei in den Papierkorb
    public static bool Papierkorb(string datei) { if (!File.Exists(datei)) return true; Auftrag a = new Auftrag { Was = 3, Von = datei + "\0", Art = 0x40 | 0x10 | 0x4 | 0x400 }; return SHFileOperation(ref a) == 0 && !a.Abgebrochen && !File.Exists(datei); }
    // fragt nur die Programmliste von Windows, das Spiel selbst wird nicht geoeffnet
    public static bool Da(int pid) { try { using (System.Diagnostics.Process.GetProcessById(pid)) return true; } catch (ArgumentException) { return false; } }
}

// ---------- eine gespeicherte Aufzeichnung, aus der Textdatei gelesen ----------
class Sitzung {
    public string Spiel = "", Dauer = ""; public string Exe = "", Treiber = "", Tuning = ""; public double? Je100; public DateTime Zeit; public double? Fps, Low, LowAlt, Gpu, Cpu, Watt, Ping; public bool Gefiltert;
    public const string NEU = "  Low-Werte: Rechenweg wie MSI Afterburner";       // steht in jeder Datei ab 3.3.1; ohne diese Zeile ist es der alte Rechenweg, der Wert kommt dann nach LowAlt und wird nicht verglichen
    static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    static double? Zahl(string z, int nr) { string[] t = z.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); double v; return nr < t.Length && double.TryParse(t[nr], NumberStyles.Float, De, out v) ? v : (double?)null; }
    const string KOPF = "WERTE VOM SPIELEN  -  "; public const string MARKE = "#FPS-Overlay ¦";
    static readonly string[] wichtig = { KOPF, "Programm  ", "GPU-Treiber", "GPU-Tuning", "Datum", "Uhrzeit", "Dauer", "BILDER", "  Abstand je 100 W", "  Schnitt ", "  1 % Low", NEU, "  Grafikkarte Temperatur  ", "  Prozessor Temperatur  ", "  Grafikkarte Leistung", "  Ping ins Internet" };
    public static bool Wichtig(string z) => wichtig.Any(x => z.StartsWith(x, StringComparison.Ordinal));
    // Dateien in einer anderen Sprache tragen die deutschen Zeilen am Ende noch einmal
    static IEnumerable<string> Zeilen(string datei) { string e = File.ReadLines(datei).FirstOrDefault() ?? ""; if (e.StartsWith(KOPF)) return File.ReadLines(datei).Take(100); if (new FileInfo(datei).Length > 5000000) return new string[0]; string m = File.ReadLines(datei).LastOrDefault(x => x.StartsWith(MARKE, StringComparison.Ordinal)); return m == null ? new string[0] : m.Substring(MARKE.Length).Split('¦'); }
    static Sitzung Aus(string datei) {
        Sitzung s = new Sitzung(); string tag = "", uhr = "";
        foreach (string z in Zeilen(datei)) {
            if (z.StartsWith(KOPF)) s.Spiel = z.Substring(KOPF.Length).Trim(); else if (s.Spiel == "") return null;
            else if (z.StartsWith("Programm  ")) s.Exe = z.Substring(8).Trim(); else if (z.StartsWith("GPU-Treiber")) s.Treiber = z.Substring(11).Trim(); else if (z.StartsWith("GPU-Tuning")) { string x = z.Substring(10).Trim(); int i = x.IndexOf("  (am Ende: "); s.Tuning = i < 0 ? x : x.Substring(i + 12).TrimEnd(')'); if (s.Tuning == "nicht lesbar") s.Tuning = ""; } else if (z.StartsWith("  Abstand je 100 W")) s.Je100 = Zahl(z.Substring(18), 0);
            else if (z.StartsWith("Datum")) tag = z.Substring(z.LastIndexOf(' ') + 1); else if (z.StartsWith("Uhrzeit")) uhr = z.Substring(7).Trim().Split(' ')[0]; else if (z.StartsWith("Dauer")) s.Dauer = z.Substring(5).Split(',')[0].Trim().Replace(" Min.", "m").Replace(" Sek.", "s").Replace(" Std.", "h"); else if (z.StartsWith("BILDER")) s.Gefiltert = z.Contains("Im Spiel");
            else if (z.StartsWith("  Schnitt ")) s.Fps = Zahl(z.Substring(10), 0); else if (z.StartsWith("  1 % Low")) s.LowAlt = Zahl(z.Substring(9), 0); else if (z == NEU) { s.Low = s.LowAlt; s.LowAlt = null; }
            else if (z.StartsWith("  Grafikkarte Temperatur  ")) s.Gpu = Zahl(z.Substring(25), 2); else if (z.StartsWith("  Prozessor Temperatur  ")) s.Cpu = Zahl(z.Substring(23), 2); else if (z.StartsWith("  Grafikkarte Leistung")) s.Watt = Zahl(z.Substring(22), 1); else if (z.StartsWith("  Ping ins Internet")) s.Ping = Zahl(z.Substring(19), 1);
        }
        return s.Fps.HasValue && DateTime.TryParseExact(tag + " " + uhr, "dd.MM.yyyy HH:mm", De, DateTimeStyles.None, out s.Zeit) ? s : null;
    }
    // neueste zuerst
    public static List<Sitzung> Lies(string ordner) {
        List<Sitzung> l = new List<Sitzung>(); try { if (Directory.Exists(ordner)) foreach (FileInfo f in new DirectoryInfo(ordner).GetFiles("*.txt").OrderByDescending(x => x.LastWriteTime).Take(300)) try { Sitzung s = Aus(f.FullName); if (s != null) l.Add(s); } catch (IOException) { } catch (UnauthorizedAccessException) { } } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return l.OrderByDescending(x => x.Zeit).ToList();
    }
}
