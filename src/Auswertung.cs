// FPS-Overlay: Auswertung nach dem Spiel als Seite mit Diagrammen (Auswertung.html ist die Vorlage, hier entstehen Daten und Urteil)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

partial class Aufzeichnung {
    // diese Werte werden je Sekunde behalten; Reihenfolge = Spalten in der Seite
    static readonly string[] Reihen = { "gpu.temp", "gpu.hotspot", "gpu.vramtemp", "cpu.temp", "gpu.watt", "cpu.watt", "gpu.last", "cpu.last", "cpu.kernmax", "gpu.takt", "gpu.vramp", "ram.prozent", "m2.lesen@spiel" };
    static int Nr(string q) => Array.IndexOf(Reihen, q);
    double?[] Jetzt() { double?[] w = new double?[Reihen.Length]; for (int i = 0; i < w.Length; i++) { string t, e; double? v; if (L.Hole(Reihen[i], -1, out t, out e, out v) && v.HasValue) w[i] = Math.Round(v.Value, 1); } return w; }
    static double? Mitte(IEnumerable<double?> l) { List<double> s = l.Where(x => x.HasValue).Select(x => x.Value).OrderBy(x => x).ToList(); return s.Count == 0 ? (double?)null : s[s.Count / 2]; }
    // Zahlen aus dem Textbericht, damit Seite und Text immer dasselbe sagen
    double kFps, kLow, kLow01, kLang; int kRuck; bool kZwei, kWeiss; double kKarte, kLaden; bool[] kWeg = new bool[0]; List<Ruck> kListe = new List<Ruck>(); readonly List<string> kWarm = new List<string>();
    List<Stueck> Gut() => stuecke.Where((x, i) => !kZwei || i >= kWeg.Length || !kWeg[i]).ToList();

    // was in der Sekunde des Rucklers (und der davor und danach) auffaellig war. Die Sensoren melden nur etwa einmal je Sekunde, darum eine Schaetzung
    string Ursache(Ruck r, double?[] normal) {
        List<double?[]> um = new List<double?[]>(); for (int i = r.Stueck - 1; i <= r.Stueck + 1; i++) if (i >= 0 && i < stuecke.Count && stuecke[i].W != null) um.Add(stuecke[i].W); if (um.Count == 0) return "keine Messwerte";
        Func<string, double?> hoch = q => um.Max(w => w[Nr(q)]), tief = q => um.Min(w => w[Nr(q)]); double? n;
        if (hoch("gpu.vramp") >= 95) return "Grafikspeicher fast voll"; if (hoch("ram.prozent") >= 93) return "RAM fast voll"; if (hoch("m2.lesen@spiel") >= 200) return "Spiel lädt von der M.2 nach"; if (hoch("cpu.kernmax") >= 97) return "ein Prozessorkern voll ausgelastet";
        n = normal[Nr("gpu.takt")]; if (n > 0 && tief("gpu.takt") < n * .8) return "Takt der Grafikkarte eingebrochen"; n = normal[Nr("gpu.last")]; if (n >= 20 && tief("gpu.last") < n * .6) return "Grafikkarte musste warten"; return "nicht erkennbar";
    }
    double?[] Normal() { List<Stueck> g = Gut(); return Reihen.Select((q, i) => Mitte(g.Where(x => x.W != null).Select(x => x.W[i]))).ToArray(); }

    // Abstand Hotspot zu Kern unter Last, umgerechnet auf 100 W, damit Runden mit anderer Leistung vergleichbar sind
    bool Kuehl(out double abstand, out double watt, out double je100) {
        abstand = watt = je100 = 0; int k = Nr("gpu.temp"), h = Nr("gpu.hotspot"), p = Nr("gpu.watt"); List<double?[]> l = stuecke.Where(x => x.W != null && x.W[k].HasValue && x.W[h].HasValue && x.W[p].HasValue).Select(x => x.W).ToList(); if (l.Count == 0) return false;
        double ab = Math.Max(100, l.Max(w => w[p].Value) * .6); l = l.Where(w => w[p] >= ab).ToList(); if (l.Count < 30) return false; abstand = l.Average(w => w[h].Value - w[k].Value); watt = l.Average(w => w[p].Value); je100 = abstand / watt * 100; return true;
    }
    // stehen die FPS fast immer auf demselben Wert und ist die Grafikkarte nicht voll, dann haelt eine Grenze sie fest. Die Rechenzeit je Bild taeuscht dabei, sie zieht sich mit in die Laenge
    bool kFest; double kFestFps, kFestAnteil;
    void Fest(List<Stueck> gut) {
        List<double> f = gut.Select(x => x.Fps).OrderBy(x => x).ToList(), g = gut.Where(x => x.Gpu.HasValue).Select(x => x.Gpu.Value).ToList(); double m = kFestFps = f.Count > 0 ? f[f.Count / 2] : 0; kFestAnteil = f.Count > 0 ? 100.0 * f.Count(x => Math.Abs(x - m) <= m * .015) / f.Count : 0;
        kFest = f.Count >= 30 && (g.Count == 0 || g.Average() < 95) && kFestAnteil >= (kWeiss && kKarte >= 60 ? 70 : 40);
    }
    static double Ampere(double watt) => watt / 12;

    class Satz { public string art, titel, text; }        // art: gut, info, warn, rot
    List<Satz> Urteil(List<Sitzung> frueher) {
        List<Satz> u = new List<Satz>(); Action<string, string, string> s = (a, t, x) => u.Add(new Satz { art = a, titel = Spr.T(t), text = Spr.Zahl(Spr.T(x)) }); List<Stueck> gut = Gut(); double min = gut.Sum(x => x.Zeit) / 60000, je10 = min > 0 ? kRuck / min * 10 : 0, ruhe = kFps > 0 ? kLow / kFps : 0;
        string fl = Z(kFps, 0) + " FPS im Schnitt, 1 % Low " + Z(kLow, 0) + ", " + kRuck + (kRuck == 1 ? " Ruckler" : " Ruckler") + " über 50 ms (" + Z(je10, 1) + " je 10 Minuten)."; if (ruhe >= .6 && je10 <= 3) s("gut", "Läuft flüssig", fl); else if (ruhe < .4 || je10 > 15) s("rot", "Ruckelt spürbar", fl + " Die langsamsten Bilder liegen weit unter dem Schnitt."); else s("warn", "Meist flüssig, mit Rucklern", fl);
        if (kFest) s("info", "FPS stehen fest bei etwa " + Z(kFestFps, 0), Z(kFestAnteil, 0) + " % der Zeit. Das sieht nach einer FPS-Grenze oder dem Bildschirm (V-Sync, G-Sync) aus. Deine Hardware hat noch Luft, mehr FPS gibt es nur mit einer höheren Grenze.");
        else if (kWeiss && kKarte >= 70) s("info", "Die Grafikkarte bestimmt die FPS", "Sie war " + Z(kKarte, 0) + " % der Zeit der Engpass. Mehr FPS bringen niedrigere Details, DLSS oder FSR."); else if (kWeiss && kKarte <= 30) s("info", "CPU oder FPS-Grenze bremst", "Die Grafikkarte war nur " + Z(kKarte, 0) + " % der Zeit der Engpass. Weniger Auflösung bringt hier kaum etwas."); else if (kWeiss) s("info", "Mal Grafikkarte, mal CPU", "Die Grafikkarte war " + Z(kKarte, 0) + " % der Zeit der Engpass.");
        var gr = kListe.Select(x => Ursache(x, normal)).GroupBy(x => x).Where(x => x.Key != "nicht erkennbar" && x.Key != "keine Messwerte").OrderByDescending(x => x.Count()).FirstOrDefault(); if (gr != null && kRuck >= 3 && gr.Count() >= kRuck * .3) s("info", "Häufigste Auffälligkeit bei Rucklern", gr.Key + " (" + gr.Count() + " von " + kRuck + "). Geschätzt, die Sensoren melden nur etwa einmal je Sekunde.");
        if (kWarm.Count == 0) s("gut", "Temperaturen in Ordnung", "Kein Wert lag über seiner Warngrenze."); else s("warn", "Zu warm geworden", string.Join(" ", kWarm.Select(x => Spr.T(x.Trim()) + ".")));
        Mass v; if (werte.TryGetValue("gpu.vramp", out v) && v.Max >= 95) s("warn", "Grafikspeicher war fast voll", "Bis " + Z(v.Max, 0) + " % belegt. Niedrigere Texturen helfen gegen Ruckler."); if (werte.TryGetValue("ram.prozent", out v) && v.Max >= 93) s("warn", "RAM war fast voll", "Bis " + Z(v.Max, 0) + " % belegt. Andere Programme vor dem Spielen schließen.");
        double a, w0, j; if (Kuehl(out a, out w0, out j)) {
            List<double> alt = frueher.Where(x => x.Je100.HasValue && x.Zeit < Von.AddMinutes(-1)).OrderBy(x => x.Zeit).Select(x => x.Je100.Value).Take(5).ToList(); string t = "Der Hotspot lag unter Last " + Z(a, 1) + " °C über dem Kern, bei " + Z(w0, 0) + " W. Das sind " + Z(j, 1) + " °C je 100 W.";
            if (alt.Count < 5) s("info", "Kühlungs-Check sammelt noch", t + " Ab der sechsten Runde gibt es einen Vergleich mit deinen ersten fünf (bisher " + alt.Count + ")."); else { double b = alt.Average(); if (j > b * 1.25 && j - b > .8) s("warn", "Hotspot-Abstand ist gewachsen", t + " In den ersten fünf Runden waren es " + Z(b, 1) + ". Bleibt das so, leitet die Wärmeleitpaste vielleicht schlechter."); else s("gut", "Kühlung unverändert", t + " In den ersten fünf Runden waren es " + Z(b, 1) + "."); }
        }
        if (werte.TryGetValue("gpu.watt", out v) && v.Max >= 150) s("info", "Strom am Grafikkarten-Kabel (gerechnet)", "Höchstens " + Z(v.Max, 0) + " W, das sind bei 12 V rund " + Z(Ampere(v.Max), 0) + " A oder " + Z(Ampere(v.Max) / 6, 1) + " A je Ader, wenn sich alles gleich verteilt. Ein kleiner Teil kommt über den Steckplatz. Ob eine einzelne Ader mehr trägt, wurde nicht gemessen.");
        if (PingTot) s("info", "Ping nicht messbar", "Die Testadresse " + D.PingZiel + " hat nicht geantwortet. Über das Spiel sagt das nichts. Eine andere Adresse geht unter Allgemein.");
        return u;
    }
    double?[] normal = new double?[0];

    public static string SeiteZu(string txt) => string.IsNullOrEmpty(txt) ? "" : Path.ChangeExtension(txt, ".html");
    public static string Beste(string txt) { string h = SeiteZu(txt); return h != "" && File.Exists(h) ? h : txt; }
    static string Vorlage() { using (Stream q = Assembly.GetExecutingAssembly().GetManifestResourceStream("auswertung.html")) using (StreamReader r = new StreamReader(q, Encoding.UTF8)) return r.ReadToEnd(); }
    // nach Bericht(true) aufrufen, der die Zahlen dafuer setzt
    string Seite() {
        List<Sitzung> alle = Sitzung.Lies(Path.GetDirectoryName(Datei)); normal = Normal(); DateTime null0 = stuecke.Count > 0 ? stuecke[0].Wann : Von; string gpu, cpu, e; double? v; L.Hole("gpu.name", -1, out gpu, out e, out v); L.Hole("cpu.name", -1, out cpu, out e, out v);
        List<Sitzung> spiel = alle.Where(x => x.Exe != "" && x.Exe == Exe).OrderByDescending(x => x.Zeit).Take(30).OrderBy(x => x.Zeit).ToList();
        object d = new {
            name = Name, sprache = Spr.Kultur.Name, tag = Spr.Code == "de" ? Von.ToString("dddd, d. MMMM yyyy", De) : Von.ToString("D", Spr.Kultur), von = Von.ToString("HH:mm"), bis = bis.ToString("HH:mm"), dauer = Spr.T(Dauer(TimeSpan.FromMilliseconds(zeit))), laden = kZwei ? Spr.T(Dauer(TimeSpan.FromMilliseconds(kLaden))) : "", pc = gpu + ", " + cpu, treiber = L.GpuTreiber, bild = Bildschirm, tuning = Spr.T(TuningBis != "" ? TuningBis : TuningVon),
            start = null0.TimeOfDay.TotalSeconds, fps = Math.Round(kFps), low = Math.Round(kLow), low01 = Math.Round(kLow01), lang = Math.Round(kLang), ruck = kRuck, ruckweg = Math.Max(0, ruckler - kRuck),
            urteil = Urteil(alle), reihen = Reihen,
            p = stuecke.Select((x, i) => new object[] { Math.Round((x.Wann - null0).TotalSeconds, 1), Math.Round(x.Fps, 1), Math.Round(x.Lang, 1), kZwei && i < kWeg.Length && kWeg[i] ? 1 : 0 }.Concat((x.W ?? new double?[Reihen.Length]).Select(y => (object)y)).ToArray()),
            r = kListe.OrderBy(x => x.Wann).Take(2000).Select(x => new object[] { Math.Round((x.Wann - null0).TotalSeconds, 1), Math.Round(x.Ms), Spr.T(Ursache(x, normal)) }),
            runden = spiel.Select(x => new { t = Spr.Kurz(x.Zeit), dauer = x.Dauer, fps = x.Fps, low = x.Low, lowalt = x.LowAlt, gpu = x.Gpu, cpu = x.Cpu, watt = x.Watt, treiber = x.Treiber, tuning = Spr.T(x.Tuning), ganz = !x.Gefiltert, ich = Math.Abs((x.Zeit - Von).TotalMinutes) < 1 }),
            kuehl = alle.Where(x => x.Je100.HasValue).OrderBy(x => x.Zeit).Select(x => new object[] { Spr.Kurz(x.Zeit), x.Je100, x.Spiel }),
            hw = werte.Where(x => !x.Key.StartsWith("gt:") && Zeigbar(x.Key)).Select(x => new { q = x.Key, k = Katalog.Finde(x.Key) }).Where(x => x.k != null).Select(x => new object[] { x.q.StartsWith("kuehl.luefter@") ? L.LuefterName(Katalog.Wo(x.q), true) : Spr.T(Gruppe(x.q) + x.k.Name), Spr.Zahl(Z(werte[x.q].Min, x.k.Stellen)), Spr.Zahl(Z(werte[x.q].Schnitt, x.k.Stellen)), Spr.Zahl(Z(werte[x.q].Max, x.k.Stellen)), Spr.T(x.k.Einheit) }).Concat(werte.Where(x => x.Key.StartsWith("gt:")).Select(x => new object[] { Spr.T("Grafikkarte " + x.Key.Substring(3)), Z(x.Value.Min, 0), Z(x.Value.Schnitt, 0), Z(x.Value.Max, 0), "°C" }))
        };
        JavaScriptSerializer js = new JavaScriptSerializer(); string v0 = Vorlage(); Func<string, bool> drin = x => v0.Contains(x.Replace("\n", "\\n"));
        Dictionary<string, string> worte = Spr.Genau.Where(x => drin(x.Key)).ToDictionary(x => x.Key, x => x.Value); List<string[]> muster = Spr.Alle.Where(x => System.Text.RegularExpressions.Regex.Split(x.Von, @"\{\d\}").Any(y => y.Trim().Length > 2 && drin(y.Trim()))).Select(x => new[] { x.Von, x.Nach }).ToList();
        if (Spr.Code != "de") v0 = v0.Replace("<html lang=\"de\">", "<html lang=\"" + Spr.Code + "\">").Replace("/*WORTE*/{}", js.Serialize(worte).Replace("<", "\\u003c")).Replace("/*MUSTER*/[]", js.Serialize(muster).Replace("<", "\\u003c"));
        return v0.Replace("/*DATEN*/null", new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(d).Replace("<", "\\u003c"));
    }
    // nichts zeigen, was offensichtlich nicht stimmt: Drehzahl 0, obwohl der Luefter laeuft; 100 % Verlust, weil die Testadresse nie antwortet
    bool PingTot { get { Mass m; return !werte.ContainsKey("ping") && werte.TryGetValue("ping.verlust", out m) && m.N >= 10 && m.Min >= 100; } }
    bool Zeigbar(string q) { Mass m, p; if (q == "gpu.luefter") return !(werte.TryGetValue(q, out m) && m.Max == 0 && werte.TryGetValue("gpu.luefterp", out p) && p.Max >= 20); return q != "ping.verlust" || !PingTot; }
    static string Gruppe(string q) => q.StartsWith("gpu.") ? "Grafikkarte " : q.StartsWith("cpu.") ? "Prozessor " : q.StartsWith("m2.") ? "M.2 " : "";
}
