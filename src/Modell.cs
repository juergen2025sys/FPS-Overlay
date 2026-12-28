// FPS-Overlay: Einstellungen, Vorlagen und Liste aller Werte
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

public class Zeile {
    public string Art = "wert";                 // wert, titel, leer, graf, kerne
    public string Quelle = "", Name = "", Farbe = "", WertFarbe = "";
    public bool An = true; public int Stellen = -1; public double Warn, Rot;     // 0 = keine Warnfarbe
    public bool KLast = true, KTakt = true, KEcht = true, KTemp = true, KFaeden = true, KBalken; public int KSpalten = 1; public int Hoehe = 46;
}
public class Profil {
    public string Name = "Mein Profil"; public List<string> Spiele = new List<string>(); public List<Zeile> Zeilen = new List<Zeile>(); public List<Teil> Teile = new List<Teil>();       // Teile: nur bei der Form "frei"
    public string Entwurf = "";       // aus welchem fertigen Design es kommt
    public double X, Y; public int Rand = 16, Groesse = 100, Breite = 230, Abstand = 2, Deckkraft = 20, Ecken = 10;
    public string Schrift = "Segoe UI", Grund = "#0B0E14", Farbe = "#76E04B", WertFarbe = "#FFFFFF"; public bool Fett = true, Kontur, Balken, Gross, Punkt, TitelMitte; public string Form = "liste", Grund2 = "", Linie = ""; public int Spalten = 2;      // Form: liste, leiste, kacheln
    [ScriptIgnore] public bool Leiste => Form == "leiste";
    public int Takt = 500, Fenster = 60;        // Anzeige alle x ms; Schnitt, Min, Max und 1 % ueber x Sekunden
}
public class Daten {
    public bool PingAn = true, HotspotAn = true;
    public int Version = 1, Stand; public List<Profil> Profile = new List<Profil>(); public string Aktiv = ""; public bool AutoProfil = true, NurImSpiel = true, Sichtbar = true, TastenAn = true, Meldungen = true, Aufzeichnen = true;
    public List<string> Immer = new List<string>(), Nie = new List<string>(); public int[] Tasten = VorgabeTasten(); public string Gpu = "", SpielPlatte = "", WerteOrdner = "", PingZiel = "1.1.1.1", Autostart = "", Farben = "auto", Sprache = "", Sensoren = "gpu,cpu";       // Sprache: "" = wie Windows, sonst ein Kuerzel aus Spr.Codes
    public static int[] VorgabeTasten() { int m = 0x20000 | 0x40000; return new int[] { m | 'O', m | 'N', m | 'R', m | 'V', m | 0x21, m | 0x22 }; }        // Strg+Alt + O, N, R, V, Bild auf, Bild ab
}

static class Speicher {
    public static string Ordner = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FPS-Overlay");
    public static string Datei => Path.Combine(Ordner, "einstellungen.json");
    static int Grenze(int x, int a, int b) => Math.Max(a, Math.Min(b, x));
    static double Grenze(double x, double a, double b) => double.IsNaN(x) ? a : Math.Max(a, Math.Min(b, x));
    static string Text(string t, int n) { t = (t ?? "").Trim(); return t.Length > n ? t.Substring(0, n) : t; }
    public static string Farbe(string f, string sonst) { f = (f ?? "").Trim(); return System.Text.RegularExpressions.Regex.IsMatch(f, "^#[0-9A-Fa-f]{6}$") ? f.ToUpperInvariant() : sonst; }

    // macht jede gelesene Datei gueltig; null = unbrauchbar
    public static Daten Pruefe(Daten d) {
        if (d == null || d.Version != 1) return null;
        d.Profile = (d.Profile ?? new List<Profil>()).Where(p => p != null).Take(30).ToList(); if (d.Profile.Count == 0) d.Profile = Vorlagen.Alle();
        HashSet<string> namen = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (Profil p in d.Profile) {
            string n = Text(p.Name, 30); if (n == "") n = "Profil"; string e = n; for (int i = 2; !namen.Add(e); i++) e = n + " " + i; p.Name = e;
            p.Spiele = (p.Spiele ?? new List<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => Text(s, 80).ToLowerInvariant()).Distinct().Take(50).ToList();
            p.Zeilen = (p.Zeilen ?? new List<Zeile>()).Where(z => z != null).Take(80).ToList();
            foreach (Zeile z in p.Zeilen) {
                if (Array.IndexOf(new[] { "wert", "titel", "leer", "graf", "kerne" }, z.Art) < 0) z.Art = "leer"; z.Quelle = Text(z.Quelle, 200); z.Name = Text(z.Name, 40); z.Farbe = Farbe(z.Farbe, ""); z.WertFarbe = Farbe(z.WertFarbe, "");
                z.Stellen = Grenze(z.Stellen, -1, 3); z.Warn = Grenze(z.Warn, 0, 1e6); z.Rot = Grenze(z.Rot, 0, 1e6); z.KSpalten = Grenze(z.KSpalten, 1, 4); z.Hoehe = Grenze(z.Hoehe, 16, 200);
            }
            p.X = Grenze(p.X, 0, 1); p.Y = Grenze(p.Y, 0, 1); p.Rand = Grenze(p.Rand, 0, 300); p.Groesse = Grenze(p.Groesse, 40, 400); p.Breite = Grenze(p.Breite, 80, 600); p.Abstand = Grenze(p.Abstand, 0, 20); p.Deckkraft = Grenze(p.Deckkraft, 0, 100); p.Ecken = Grenze(p.Ecken, 0, 40);
            p.Schrift = Text(p.Schrift, 60); if (p.Schrift == "") p.Schrift = "Segoe UI"; p.Grund = Farbe(p.Grund, "#0B0E14"); p.Grund2 = Farbe(p.Grund2, ""); p.Linie = Farbe(p.Linie, ""); p.Spalten = Grenze(p.Spalten, 1, 4); p.Entwurf = Text(p.Entwurf, 40); Frei.Pruefe(p); if (p.Form != "frei" && p.Form != "leiste" && p.Form != "kacheln" && p.Form != "tabelle") p.Form = "liste"; p.Farbe = Farbe(p.Farbe, "#76E04B"); p.WertFarbe = Farbe(p.WertFarbe, "#FFFFFF"); p.Takt = Grenze(p.Takt, 250, 5000); p.Fenster = Grenze(p.Fenster, 10, 600);
        }
        if (d.Stand < 1) { d.Stand = 1; foreach (Profil p in d.Profile) p.Deckkraft = Math.Min(p.Deckkraft, 20); }       // ab 1.1: im Spiel durchsichtig
        if (d.Stand < 2) { d.Stand = 2; foreach (Profil p in d.Profile) if (!p.Leiste) Vorlagen.Ergaenze(p); }       // ab 1.3: RAM- und M.2-Werte gehoeren dazu
        if (d.Stand < 3) { d.Stand = 3; foreach (Profil p in d.Profile) foreach (Zeile z in p.Zeilen) if (z.Quelle.StartsWith("m2.") && !z.Quelle.Contains("@")) z.Quelle += "@spiel"; }       // ab 1.4: Laufwerk waehlbar, Vorgabe ist das der Spiele
        if (!System.Text.RegularExpressions.Regex.IsMatch(d.SpielPlatte ?? "", "^[A-Z]:$")) d.SpielPlatte = "";
        if (!d.Profile.Any(p => p.Name == d.Aktiv)) d.Aktiv = d.Profile[0].Name;
        d.Immer = Liste(d.Immer); d.Nie = Liste(d.Nie); if (d.Tasten != null && d.Tasten.Length == 4) d.Tasten = d.Tasten.Concat(Daten.VorgabeTasten().Skip(4).Select(t => d.Tasten.Contains(t) ? 0 : t)).ToArray(); if (d.Tasten == null || d.Tasten.Length != 6) d.Tasten = Daten.VorgabeTasten(); d.WerteOrdner = Text(d.WerteOrdner, 240); d.Sensoren = Text(d.Sensoren, 60); d.PingZiel = Text(d.PingZiel, 80).Trim(); if (Uri.CheckHostName(d.PingZiel) == UriHostNameType.Unknown) d.PingZiel = "1.1.1.1"; d.Gpu = Text(d.Gpu, 200); if (Fensterdesign.Finde(d.Farben) == null) d.Farben = "auto"; if (!Spr.Codes.Contains(d.Sprache)) d.Sprache = ""; if (d.Autostart != "an" && d.Autostart != "aus") d.Autostart = "";
        return d;
    }
    static List<string> Liste(List<string> l) => (l ?? new List<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => Text(s, 80).ToLowerInvariant()).Distinct().Take(200).ToList();
    public static Daten Lies(string datei) {
        if (new FileInfo(datei).Length > 2000000) return null;
        try { return Pruefe(new JavaScriptSerializer().Deserialize<Daten>(File.ReadAllText(datei))); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } catch (FormatException) { return null; }
    }
    public static Daten Lade() {
        try { if (File.Exists(Datei)) { Daten d = Lies(Datei); if (d != null) return d; File.Copy(Datei, Datei + ".defekt", true); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return Pruefe(new Daten());
    }
    public static void Schreib(Daten d, string datei) { Directory.CreateDirectory(Path.GetDirectoryName(datei)); string q = datei + ".neu"; File.WriteAllText(q, new JavaScriptSerializer().Serialize(d), new UTF8Encoding(false)); if (File.Exists(datei)) File.Replace(q, datei, null); else File.Move(q, datei); }
    public static T Kopie<T>(T x) { JavaScriptSerializer j = new JavaScriptSerializer(); return j.Deserialize<T>(j.Serialize(x)); }
}

// ---------- alle fest bekannten Werte; dazu kommt jeder einzelne Sensor als "s:<Kennung>" ----------
public class Quelle { public string Id, Gruppe, Name, Kurz, Einheit; public int Stellen; public double Warn, Rot, Probe; }
static class Katalog {
    public static readonly List<Quelle> Alle = new List<Quelle>();
    static void Neu(string id, string gruppe, string name, string kurz, string einheit, int stellen, double probe, double warn = 0, double rot = 0) { Alle.Add(new Quelle { Id = id, Gruppe = gruppe, Name = name, Kurz = kurz, Einheit = einheit, Stellen = stellen, Probe = probe, Warn = warn, Rot = rot }); }
    static Katalog() {
        string g = "Bilder (FPS)";
        Neu("fps", g, "FPS (jetzt)", "FPS", "FPS", 0, 142); Neu("fps.avg", g, "FPS Schnitt", "FPS AVG", "FPS", 0, 138); Neu("fps.1", g, "FPS 1 % Low", "FPS 1 %", "FPS", 0, 104); Neu("fps.01", g, "FPS 0,1 % Low", "FPS 0,1 %", "FPS", 0, 81); Neu("fps.min", g, "FPS Min", "FPS Min", "FPS", 0, 97); Neu("fps.max", g, "FPS Max", "FPS Max", "FPS", 0, 165);
        Neu("frametime", g, "Frametime (Zeit je Bild)", "Frametime", "ms", 1, 7.0); Neu("frame.gpu", g, "Grafikkarte rechnet je Bild", "GPU-Zeit", "ms", 1, 6.6); Neu("frame.bremse", g, "Was bremst gerade (CPU oder GPU)", "Bremse", "", 0, 0); Neu("spiel", g, "Name des Spiels", "Spiel", "", 0, 0);
        g = "Grafikkarte";
        Neu("gpu.name", g, "Name", "GPU", "", 0, 0); Neu("gpu.last", g, "Auslastung", "GPU", "%", 0, 97); Neu("gpu.temp", g, "Temperatur", "GPU Temp", "°C", 0, 64, 80, 88); Neu("gpu.hotspot", g, "Temperatur Hotspot", "Hotspot", "°C", 0, 76, 95, 105); Neu("gpu.vramtemp", g, "Temperatur Speicher", "VRAM Temp", "°C", 0, 72, 95, 105);
        Neu("gpu.chipmax", g, "Temperatur wärmster Speicherchip", "VRAM Chip", "°C", 0, 74, 95, 105); Neu("gpu.takt", g, "Takt", "GPU Takt", "MHz", 0, 2745); Neu("gpu.vramtakt", g, "Takt Speicher", "VRAM Takt", "MHz", 0, 2200); Neu("gpu.watt", g, "Leistung", "GPU Watt", "W", 0, 412); Neu("gpu.volt", g, "Spannung", "GPU Volt", "V", 3, 0.95); Neu("gpu.vram", g, "Speicher belegt", "VRAM", "MB", 0, 11240); Neu("gpu.vramp", g, "Speicher belegt in Prozent", "VRAM", "%", 0, 35, 90, 97); Neu("gpu.luefter", g, "Lüfter Drehzahl", "GPU Lüfter", "U/min", 0, 1240); Neu("gpu.luefterp", g, "Lüfter in Prozent", "GPU Lüfter", "%", 0, 42); Neu("gpu.ctrl", g, "Auslastung Speicher-Controller", "VRAM Last", "%", 0, 31); Neu("gpu.video", g, "Auslastung Video-Einheit", "Video", "%", 0, 0); Neu("gpu.bus", g, "Auslastung PCIe-Bus", "PCIe", "%", 0, 4); Neu("gpu.geteilt", g, "Mitbenutzter Arbeitsspeicher", "GPU RAM", "MB", 0, 240);
        g = "Prozessor";
        Neu("cpu.name", g, "Name", "CPU", "", 0, 0); Neu("cpu.last", g, "Auslastung", "CPU", "%", 0, 48); Neu("cpu.kernmax", g, "Am stärksten belasteter Kern", "Kern Max", "%", 0, 91); Neu("cpu.temp", g, "Temperatur", "CPU Temp", "°C", 0, 67, 85, 93); Neu("cpu.takt", g, "Takt (Schnitt aller Kerne)", "CPU Takt", "MHz", 0, 5180); Neu("cpu.taktmax", g, "Takt (schnellster Kern)", "CPU Max", "MHz", 0, 5225); Neu("cpu.takteff", g, "Takt wirklich genutzt (Schnitt)", "CPU genutzt", "MHz", 0, 2480); Neu("cpu.watt", g, "Leistung", "CPU Watt", "W", 0, 88); Neu("cpu.volt", g, "Spannung", "CPU Volt", "V", 3, 1.11); Neu("cpu.kerne", g, "Läuft es auf den richtigen Kernen", "Kerne", "", 0, 0);
        g = "Arbeitsspeicher";
        Neu("ram.belegt", g, "RAM belegt", "RAM", "GB", 1, 14.2); Neu("ram.prozent", g, "RAM-Auslastung", "RAM", "%", 0, 46, 90, 96); Neu("ram.frei", g, "RAM frei", "RAM frei", "GB", 1, 17.1); Neu("ram.temp", g, "RAM Temperatur (wärmster Riegel)", "RAM Temp", "°C", 0, 41, 55, 65); Neu("ram.takt", g, "RAM Geschwindigkeit", "RAM Takt", "MT/s", 0, 6000);
        g = "Laufwerke (M.2, SSD, Festplatte)";
        Neu("m2.temp", g, "Temperatur", "M.2 Temp", "°C", 0, 55, 75, 79); Neu("m2.lesen", g, "Lesegeschwindigkeit", "Lesen", "MB/s", 1, 320); Neu("m2.schreiben", g, "Schreibgeschwindigkeit", "Schreiben", "MB/s", 1, 12); Neu("m2.aktiv", g, "Aktivität", "M.2 aktiv", "%", 0, 8);
        g = "Kühlung (Lüfter, Wasser)";
        Neu("kuehl.luefter", g, "Lüfter Drehzahl (Schnitt)", "Lüfter", "U/min", 0, 790); Neu("kuehl.wasser", g, "Wassertemperatur", "Wasser", "°C", 1, 33.5, 45, 55); Neu("kuehl.fluss", g, "Durchfluss", "Durchfluss", "l/h", 0, 120);
        g = "Sonstiges";
        Neu("mb.vrm", g, "Mainboard Spannungswandler", "VRM", "°C", 0, 52, 90, 105); Neu("mb.temp", g, "Mainboard Temperatur", "Board", "°C", 0, 44); Neu("netz.mbit.runter", g, "Internet/Netzwerk Empfang (Mbit/s)", "Netz ↓", "Mbit/s", 1, 24.5); Neu("netz.mbit.hoch", g, "Internet/Netzwerk Senden (Mbit/s)", "Netz ↑", "Mbit/s", 1, 3.2); Neu("ping", g, "Ping ins Internet", "Ping", "ms", 0, 21, 60, 120); Neu("ping.verlust", g, "Verlorene Pakete (letzte Minute)", "Verlust", "%", 0, 0, 5, 15); Neu("netz.runter", g, "Netzwerk Empfang", "Netz ↓", "MB/s", 1, 1.2); Neu("netz.hoch", g, "Netzwerk Senden", "Netz ↑", "MB/s", 1, 0.2); Neu("akku", g, "Akku", "Akku", "%", 0, 80); Neu("uhr", g, "Uhrzeit", "Uhr", "", 0, 0); Neu("datum", g, "Datum", "Datum", "", 0, 0); foreach (Quelle q in Alle) nach[q.Id] = q;
    }
    static readonly Dictionary<string, Quelle> nach = new Dictionary<string, Quelle>();
    // Laufwerkswerte tragen hinten das Laufwerk: m2.temp = alle, m2.temp@spiel = das der Spiele, m2.temp@E: = genau dieses
    public static string Ohne(string id) { int i = id != null && (id.StartsWith("m2.") || id.StartsWith("kuehl.luefter") || id.StartsWith("gpu.") || id.StartsWith("netz.")) ? id.IndexOf('@') : -1; return i < 0 ? id : id.Substring(0, i); }
    public static string Wo(string id) { int i = id != null && (id.StartsWith("m2.") || id.StartsWith("kuehl.luefter") || id.StartsWith("gpu.") || id.StartsWith("netz.")) ? id.IndexOf('@') : -1; return i < 0 ? "" : id.Substring(i + 1); }
    public static Quelle Finde(string id) { id = Ohne(id); Quelle q; return id != null && nach.TryGetValue(id, out q) ? q : null; }
}

static class Vorlagen {
    public const string Gruen = "#76E04B", Cyan = "#3ED3E6", Rot = "#FF5A5F", Gelb = "#FFD84D";
    public static Zeile W(string q, string farbe) { Quelle k = Katalog.Finde(q); return new Zeile { Quelle = q, Farbe = farbe, Warn = k.Warn, Rot = k.Rot }; }
    // haengt RAM-Temperatur und M.2-Werte hinter die letzte RAM-Zeile, wenn sie fehlen
    public static void Ergaenze(Profil p) {
        int i = p.Zeilen.FindLastIndex(z => z.Quelle.StartsWith("ram.")); if (i < 0) return; Zeile ram = p.Zeilen[i];
        foreach (string q in new[] { "ram.temp", "m2.temp@spiel", "m2.lesen@spiel", "m2.schreiben@spiel" }) if (p.Zeilen.Count < 80 && !p.Zeilen.Any(z => Katalog.Ohne(z.Quelle) == Katalog.Ohne(q))) { Zeile n = W(q, q == "ram.temp" ? ram.Farbe : "#B99CFF"); n.WertFarbe = ram.WertFarbe; p.Zeilen.Insert(++i, n); }
    }
    static Zeile T(string q, string farbe) => new Zeile { Art = "titel", Quelle = q, Farbe = farbe };
    static Zeile Leer() => new Zeile { Art = "leer" };
    static Profil P(string n, params Zeile[] z) => new Profil { Name = n, Zeilen = z.ToList() };
    public static List<Profil> Alle() {
        Profil voll = P("Voll", T("gpu.name", Gruen), W("gpu.last", Gruen), W("gpu.temp", Gruen), W("gpu.vram", Gruen), W("gpu.takt", Gruen), W("gpu.vramtakt", Gruen), W("gpu.watt", Gruen), Leer(),
            T("cpu.name", Cyan), W("cpu.last", Cyan), W("cpu.temp", Cyan), W("cpu.takt", Cyan), W("cpu.watt", Cyan), W("ram.belegt", Rot), Leer(), W("fps", Gelb), W("fps.avg", Gelb), W("fps.1", Gelb), W("frametime", Gelb), new Zeile { Art = "graf", Farbe = Gelb });
        Design.Alle()[0].Auf(voll); voll.Breite = 270;
        Profil kern = P("Alle Kerne", W("fps", Gelb), W("gpu.last", Gruen), W("gpu.temp", Gruen), Leer(), T("cpu.name", Cyan), W("cpu.last", Cyan), W("cpu.temp", Cyan), W("cpu.kerne", Cyan), new Zeile { Art = "kerne", Farbe = Cyan }, Leer(), W("ram.prozent", Rot), W("ram.belegt", Rot));
        Profil leiste = P("Leiste oben", W("fps", Gelb), W("fps.1", Gelb), W("gpu.last", Gruen), W("gpu.temp", Gruen), W("gpu.watt", Gruen), W("cpu.last", Cyan), W("cpu.temp", Cyan), W("ram.belegt", Rot)); leiste.Form = "leiste"; leiste.X = .5; leiste.Rand = 6;
        Profil nur = P("Nur FPS", W("fps", Gelb)); nur.Breite = 90; nur.Groesse = 130; nur.X = 1;
        Profil karten = P("Kacheln", T("gpu.name", Gruen), W("gpu.last", Gruen), W("gpu.temp", Gruen), W("gpu.watt", Gruen), W("gpu.vram", Gruen), T("cpu.name", Cyan), W("cpu.last", Cyan), W("cpu.temp", Cyan), W("ram.prozent", Rot), W("ram.temp", Rot), W("m2.temp@spiel", "#B99CFF"), W("m2.lesen@spiel", "#B99CFF"), W("fps", Gelb), W("fps.1", Gelb), new Zeile { Art = "graf", Farbe = Gelb }); karten.Form = "kacheln"; karten.Ecken = 14;
        Ergaenze(voll); Ergaenze(kern); Ergaenze(karten); return new List<Profil> { voll, kern, karten, leiste, nur };
    }
}

// ---------- fertige Anzeigen: Werte, Farben, Groesse und Position in einem ----------
class Fertig {
    public string Text; public Profil P;
    const string Lila = "#C79BFF", Orange = "#FF8A1F";
    static Zeile[] Z(string farbe, string wert, params string[] q) => q.Select(x => { Zeile z = Vorlagen.W(x, farbe); z.WertFarbe = wert; return z; }).ToArray();
    static Zeile Graf(string farbe) => new Zeile { Art = "graf", Farbe = farbe, Hoehe = 34 };
    static Zeile Titel(string q, string farbe) => new Zeile { Art = "titel", Quelle = q, Farbe = farbe };
    static readonly string[] Gpu = { "gpu.last", "gpu.temp", "gpu.watt", "gpu.takt", "gpu.volt" }, Vram = { "gpu.vram" }, Cpu = { "cpu.last", "cpu.temp", "cpu.watt", "cpu.takt", "cpu.volt" }, M2 = { "m2.temp@spiel", "m2.lesen@spiel", "m2.schreiben@spiel" };
    static Fertig N(string name, string text, string form, double x, double y, int groesse, params Zeile[][] z) => new Fertig { Text = text, P = new Profil { Name = name, Form = form, X = x, Y = y, Groesse = groesse, Rand = 12, Ecken = 6, Kontur = true, Deckkraft = 25, Grund = "#000000", Zeilen = z.SelectMany(a => a).ToList() } };
    public static List<Fertig> Alle() {
        string g = Vorlagen.Gruen, c = Vorlagen.Cyan, r = Vorlagen.Rot, y = Vorlagen.Gelb; List<Fertig> l = new List<Fertig>();
        Fertig v = N("4K gut lesbar", "Extra große Schrift, nur das Wichtigste", "tabelle", 0, 0, 150, Z(y, "", "fps", "fps.1"), Z(g, "", "gpu.last", "gpu.temp", "gpu.watt"), Z(c, "", "cpu.last", "cpu.temp", "cpu.watt", "cpu.takt"), Z(r, "", "ram.belegt", "ram.temp"), Z(Lila, "", "m2.temp@spiel")); v.P.Deckkraft = 30; l.Add(v);
        Fertig a = N("Afterburner", "Der Klassiker: je Bauteil eine Zeile, mit Volt", "tabelle", 0, 0, 125, Z("#1FE04B", Orange, Gpu), Z("#1FE04B", Orange, Vram), Z(Orange, Orange, Cpu), Z(Orange, Orange, "ram.belegt"), Z("#D98880", "#FFFFFF", "fps", "fps.1")); a.P.Schrift = "Arial"; a.P.Ecken = 0; l.Add(a);
        l.Add(N("Alles Wichtige", "Dazu RAM-Temperatur, M.2 der Spiele und Frametime", "tabelle", 0, 0, 115, Z(y, "", "fps", "fps.avg", "fps.1", "frametime"), Z(g, "", Gpu), Z(g, "", Vram), Z(c, "", Cpu), Z(r, "", "ram.belegt", "ram.temp", "ram.takt"), Z(Lila, "", M2), Z("#A3AEBD", "", "kuehl.luefter", "kuehl.wasser"), Z("#A3AEBD", "", "netz.mbit.runter", "netz.mbit.hoch", "ping"), new[] { Graf(y) }));
        Fertig k = N("Alle Kerne groß", "Tabelle und darunter alle Threads mit MHz", "tabelle", 0, 0, 115, Z(y, "", "fps", "fps.1"), Z(g, "", Gpu), Z(c, "", Cpu), Z(r, "", "ram.belegt", "ram.temp"), new[] { new Zeile { Art = "kerne", Farbe = c, KBalken = true, Hoehe = 26, KTemp = false } }); k.P.Breite = 300; l.Add(k);
        Fertig b = N("Wenig, oben rechts", "Nur FPS, GPU und CPU", "tabelle", 1, 0, 135, Z(y, "", "fps"), Z(g, "", "gpu.last", "gpu.temp"), Z(c, "", "cpu.last", "cpu.temp", "cpu.takt")); b.P.Deckkraft = 0; l.Add(b);
        string[] kurz = { "gpu.last", "gpu.temp" };
        Fertig o = N("Leiste oben links", "Eine schmale Zeile, der Kompass in Battlefield bleibt frei", "leiste", 0, 0, 105, Z(y, "", "fps", "fps.1"), Z(g, "", kurz), Z(c, "", "cpu.last", "cpu.temp", "cpu.takt"), Z(r, "", "ram.belegt"), Z(Lila, "", "m2.temp@spiel")); o.P.Rand = 4; l.Add(o);
        Fertig u = N("Leiste ganz unten", "Mit Volt, am unteren Rand", "leiste", .5, 1, 100, Z(y, "", "fps"), Z(g, "", "gpu.last", "gpu.temp", "gpu.takt", "gpu.volt"), Z(c, "", "cpu.last", "cpu.temp", "cpu.takt", "cpu.volt"), Z(r, "", "ram.temp")); u.P.Rand = 4; l.Add(u);
        l.Add(N("Temperaturen", "Alles, was warm wird, und der Verbrauch", "tabelle", 0, .55, 125, Z(g, "", "gpu.temp", "gpu.watt"), Z(c, "", "cpu.temp", "cpu.watt"), Z(r, "", "ram.temp"), Z(Lila, "", "m2.temp@spiel"), Z("#A3AEBD", "", "mb.vrm", "kuehl.luefter", "kuehl.wasser")));
        Fertig w = N("Neon City", "Lange Liste rechts, bunte Schrift", "liste", 1, .4, 95, new[] { Titel("gpu.name", g) }, Z(g, "", "gpu.last", "gpu.temp", "gpu.takt", "gpu.watt", "gpu.volt", "gpu.vram"), new[] { Titel("cpu.name", c) }, Z(c, "", "cpu.last", "cpu.temp", "cpu.takt", "cpu.watt", "cpu.volt"), Z(r, "", "ram.belegt", "ram.temp"), Z(Lila, "", "m2.temp@spiel"), Z(y, "", "fps", "fps.1", "frametime"), new[] { Graf(y) }); Design.Alle()[0].Auf(w.P); w.P.Breite = 240; l.Add(w);
        Fertig h = N("Kacheln klein", "Kleine Felder in drei Spalten", "kacheln", 0, 0, 100, Z(y, "", "fps", "fps.1", "frametime"), Z(g, "", "gpu.last", "gpu.temp", "gpu.volt"), Z(c, "", "cpu.last", "cpu.temp", "cpu.takt"), Z(r, "", "ram.belegt", "ram.temp"), Z(Lila, "", "m2.temp@spiel")); h.P.Spalten = 3; h.P.Breite = 330; h.P.Ecken = 12; l.Add(h);
        Fertig n = N("Nur FPS groß", "Eine große Zahl oben rechts", "tabelle", 1, 0, 230, Z(y, "", "fps")); n.P.Deckkraft = 0; l.Add(n);
        return l;
    }
}

// ---------- fertige Designs: aendern nur Farben, Schrift und Form, nicht die gewaehlten Werte ----------
class Design {
    public string Name, Grund, Grund2 = "", Linie = "", Wert = "#FFFFFF", Gpu, Cpu, Ram, Fps, Rest, Schrift = "Segoe UI", Form = "liste"; public int Deck = 60, Ecken = 12; public bool Fett = true, Kontur, Balken, Gross, Punkt, TitelMitte;
    static Design N(string name, string grund, int deck, string gpu, string cpu, string ram, string fps, string rest) => new Design { Name = name, Grund = grund, Deck = Math.Min(deck, 20), Gpu = gpu, Cpu = cpu, Ram = ram, Fps = fps, Rest = rest };
    public static List<Design> Alle() {
        Design o = N("Cyber", "#000000", 68, "#5BDB4C", "#27D3E2", "#E32626", "#F6E65A", "#C79BFF"); o.Schrift = "Consolas"; o.Gross = o.Punkt = o.TitelMitte = o.Kontur = true; o.Ecken = 2;
        Design a = N("Klassisch", "#000000", 0, "#76E04B", "#3ED3E6", "#FF5A5F", "#FFD84D", "#B99CFF"); a.Kontur = true;
        Design b = N("Glas", "#0F172A", 58, "#86EFAC", "#7DD3FC", "#FDA4AF", "#FDE68A", "#C4B5FD"); b.Grund2 = "#334155"; b.Linie = "#CBD5E1"; b.Ecken = 16;
        Design c = N("Karten", "#0B1220", 82, "#34D399", "#60A5FA", "#F472B6", "#FBBF24", "#A78BFA"); c.Form = "kacheln"; c.Ecken = 16; c.Balken = true;
        Design d = N("Neon", "#0A0118", 80, "#FF3DCB", "#22E6FF", "#B57BFF", "#F7F04A", "#5CFFB1"); d.Grund2 = "#2A0B52"; d.Linie = "#FF3DCB"; d.Ecken = 14; d.Balken = true;
        Design e = N("Hell, deckend", "#FFFFFF", 90, "#15803D", "#0369A1", "#BE123C", "#A16207", "#6D28D9"); e.Wert = "#111827"; e.Deck = 85; e.Form = "kacheln"; e.Linie = "#D1D5DB"; e.Ecken = 16; e.Balken = true;
        Design f = N("Minimal", "#000000", 0, "#FFFFFF", "#FFFFFF", "#FFFFFF", "#FFFFFF", "#FFFFFF"); f.Kontur = true; f.Fett = false;
        Design g = N("Terminal", "#03120A", 85, "#39FF7A", "#39FF7A", "#39FF7A", "#B6FF3D", "#39FF7A"); g.Wert = "#B9FFD0"; g.Schrift = "Consolas"; g.Fett = false; g.Ecken = 2; g.Linie = "#1F8F4A";
        Design h = N("Carbon", "#15171A", 88, "#FF9F43", "#E5E7EB", "#9CA3AF", "#FF9F43", "#9CA3AF"); h.Grund2 = "#26292E"; h.Ecken = 6; h.Balken = true;
        Design i = N("Ozean", "#0B3B66", 78, "#7CF5D6", "#9BE1FF", "#FFD1A8", "#FFF3A3", "#D5C8FF"); i.Grund2 = "#0B7A75"; i.Ecken = 18;
        Design j = N("Abendrot", "#3B1240", 80, "#FFD166", "#FFC4E1", "#FFE3D3", "#FFF1A8", "#E3C8FF"); j.Grund2 = "#A63A2B"; j.Ecken = 18;
        Design k = N("Rotlicht", "#120607", 82, "#FF6B72", "#FFB3B6", "#FF8F6B", "#FFFFFF", "#FFB3B6"); k.Linie = "#FF2D3B"; k.Ecken = 4; k.Balken = true;
        Design l = N("Nacht", "#05070C", 92, "#8FB3FF", "#8FB3FF", "#8FB3FF", "#C7D7FF", "#8FB3FF"); l.Wert = "#E8EEFF"; l.Ecken = 10;
        return new List<Design> { o, a, b, c, d, e, f, g, h, i, j, k, l };
    }
    public string FarbeFuer(Zeile z) { string q = z.Quelle ?? ""; return z.Art == "kerne" || q.StartsWith("cpu.") || q.StartsWith("s:/amdcpu") || q.StartsWith("s:/intelcpu") ? Cpu : z.Art == "graf" || q.StartsWith("f") || q == "spiel" ? Fps : q.StartsWith("gpu.") || q.StartsWith("s:/gpu") ? Gpu : q.StartsWith("ram.") ? Ram : Rest; }
    public void Auf(Profil p) {
        p.Grund = Grund; p.Grund2 = Grund2; p.Linie = Linie; p.Deckkraft = Deck; p.Ecken = Ecken; p.Schrift = Schrift; p.Fett = Fett; p.Kontur = Kontur; p.Balken = Balken; p.Gross = Gross; p.Punkt = Punkt; p.TitelMitte = TitelMitte; p.WertFarbe = Wert; p.Farbe = Gpu; if (!p.Leiste && p.Form != "tabelle") p.Form = Form;
        foreach (Zeile z in p.Zeilen) { z.Farbe = FarbeFuer(z); z.WertFarbe = ""; }
    }
}

// ---------- Farbwelten des Programmfensters; "a>b" ist ein Verlauf ----------
class Fensterdesign {
    public string Id, Name; public bool Dunkel; public string[] Farben, Leiste;       // Leiste: eigene Farben in den Seitenleisten, null = wie im Fenster
    public static readonly string[] Namen = { "Grund", "Leiste", "Karte", "Rand", "Text", "Leise", "Rille", "Knopf", "Feld", "Akzent", "Voll", "Griff", "Verlauf" };       // Voll: Schalter und Regler, Griff: Punkt im Schalter, Verlauf: wichtige Knoepfe
    static Fensterdesign N(string id, string name, bool dunkel, params string[] f) => new Fensterdesign { Id = id, Name = name, Dunkel = dunkel, Farben = f };
    public static readonly Fensterdesign[] Alle = {
        new Fensterdesign { Id = "auto", Name = "Wie Windows" },
        N("hell", "Hell", false, "#F4F6FA", "#E8ECF3", "#FFFFFF", "#D5DBE5", "#111827", "#55606F", "#C3CBD8", "#E6EAF1", "#FFFFFF", "#2563EB", "#2563EB", "#FFFFFF", "#2563EB>#7C3AED"),
        N("dunkel", "Dunkel", true, "#14171D", "#0F1217", "#1E232B", "#313945", "#F1F5F9", "#A3AEBD", "#3B4554", "#2A313C", "#171B22", "#7AA8FF", "#2563EB", "#FFFFFF", "#2563EB>#7C3AED"),
        N("mitternacht", "Mitternacht", true, "#12152B>#0D1020", "#2A1F5C>#111A3E", "#1B2040", "#30376A", "#F3F4FF", "#A9B0D6", "#414A80", "#2A315C", "#141833", "#A78BFA", "#8B5CF6", "#FFFFFF", "#6D4AFF>#2370DB"),
        N("gold", "Noir Gold", true, "#121110", "#1C1916>#0B0A09", "#1D1A17", "#3A3229", "#F7F1E6", "#B3A791", "#4B4236", "#2D2822", "#151310", "#DDBE82", "#B8924A", "#FFFFFF", "#6F521F>#946D30"),
        N("gelb", "Schwarz-Gelb", true, "#111112", "#000000", "#1B1B1D", "#343437", "#FFFFFF", "#A9ABAF", "#47474B", "#2A2A2D", "#141415", "#F4E61A", "#F4E61A", "#111112", "#5A5300>#7A7100"),
        new Fensterdesign { Id = "ozean", Name = "Ozean", Farben = new[] { "#F1F8FA", "#0B4A5E>#0C6B76", "#FFFFFF", "#CFE3E8", "#0C2530", "#4C6570", "#B7D0D6", "#E1EFF2", "#FFFFFF", "#0E7C86", "#0E7C86", "#FFFFFF", "#0B4A5E>#0C7F86" }, Leiste = new[] { "Text", "#F4FCFD", "Leise", "#D3EDF0", "Karte", "#126674", "Knopf", "#0F5B69", "Feld", "#0F5B69", "Rand", "#5FA9B3", "Akzent", "#7FF0E4" } },
        N("rose", "Rosé", false, "#FCF6F6", "#F6DDE1>#EBCFDC", "#FFFFFF", "#EBD5DA", "#33191F", "#6E4B55", "#DDBFC7", "#F6E6EA", "#FFFFFF", "#B8325E", "#B8325E", "#FFFFFF", "#B8325E>#8E3B8A"),
        N("salbei", "Salbei", false, "#F7F7F1", "#DDE6D5>#C9D8C4", "#FFFFFF", "#D8DECF", "#1D2A20", "#4A594E", "#BFCBB8", "#E9EEE2", "#FFFFFF", "#2F6B47", "#2F6B47", "#FFFFFF", "#2F6B47>#4C7A30") };
    public static Fensterdesign Finde(string id) => Alle.FirstOrDefault(x => x.Id == id);
}