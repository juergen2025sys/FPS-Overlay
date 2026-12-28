// GPU-Tuning im Overlay: Verbindung zum Dienst, Stand fuer die Seite und die Automatik
using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Verbindung zum Dienst. Bricht sie ab, stellt der Dienst nicht bestaetigte Werte selbst zurueck.
class TuningZugang : ITuning, IWache {
    readonly object schloss = new object(); NamedPipeClientStream p; public string Name = "", KurveFehlt = ""; public uint Bus; public int WattMin, WattMax, WattNormal;
    public bool Offen { get { lock (schloss) return p != null; } }
    string Lies() {
        byte[] b = new byte[512]; MemoryStream m = new MemoryStream();
        while (true) { Task<int> t = p.ReadAsync(b, 0, b.Length); if (!t.Wait(9000)) throw new IOException("Der Messdienst antwortet nicht."); if (t.Result == 0) throw new IOException("Die Verbindung zum Messdienst ist weg."); m.Write(b, 0, t.Result); if (b[t.Result - 1] == 10) return Encoding.UTF8.GetString(m.ToArray()).Trim(); }
    }
    string Frag(string z) {
        lock (schloss) {
            string a;
            try {
                if (p == null) { NamedPipeClientStream n = new NamedPipeClientStream(".", "FPS-Overlay-Tuning", PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous); try { n.Connect(1500); } catch (Exception) { n.Dispose(); throw new IOException("Der Messdienst antwortet nicht."); } p = n; }
                byte[] b = Encoding.ASCII.GetBytes(z + "\n"); p.Write(b, 0, b.Length); a = Lies();
            } catch (Exception f) { Zu(); AggregateException g = f as AggregateException; throw new IOException(g != null ? g.InnerException.Message : f.Message); }
            if (a.StartsWith("ok;", StringComparison.Ordinal)) return a.Substring(3); throw new InvalidOperationException(a.Length > 2 ? a.Substring(2) : "Unbekannter Fehler.");
        }
    }
    static string T(int n) { return n.ToString(CultureInfo.InvariantCulture); }
    public void Zu() { lock (schloss) { if (p != null) p.Dispose(); p = null; } }
    public void Kenne() { string[] t = Frag("I").Split(';'); Name = t[0]; Bus = uint.Parse(t[1]); WattMin = int.Parse(t[2]); WattMax = int.Parse(t[3]); WattNormal = int.Parse(t[4]); KurveFehlt = t.Length > 5 ? t[5] : ""; }
    public int[][] Kurve() { return Frag("K").Split(',').Select(x => x.Split(':').Select(y => int.Parse(y, CultureInfo.InvariantCulture)).ToArray()).ToArray(); }
    public Messung Miss(out Einstellung jetzt, out int rest) {
        int[] w = Frag("M").Split(';').Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray(); jetzt = new Einstellung(w[5], w[6], w[7], w[10], w[11]); rest = w[8];
        return new Messung { Kern = (uint)w[0], Speicher = (uint)w[1], Temp = (uint)w[2], Watt = w[3], Last = (uint)w[4], Volt = w[9] };
    }
    public Messung Miss() { Einstellung e; int r; return Miss(out e, out r); }
    public Einstellung Normal { get { return new Einstellung(0, 0, WattNormal); } }
    public void Setze(Einstellung e) { Frag("S " + T(e.Kern) + " " + T(e.Speicher) + " " + T(e.Watt) + (e.Volt > 0 ? " " + T(e.Volt) + " " + T(e.Plus) : "")); }
    public void Zurueck() { Frag("N frist"); }          // eine laufende Frist bleibt scharf, die Automatik macht damit weiter
    public void Alles() { Frag("N"); }
    public void Scharf(int s) { Frag("F " + T(s)); }
    public void Ruhig() { try { Frag("B"); } catch (InvalidOperationException) { } }        // Frist schon abgelaufen: der Dienst hat zurueckgestellt
    public void Behalte() { Frag("B"); }
    public int[] BeimStart(string was) { return Frag("A" + was).Split(';').Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray(); }
}

// Stand fuer die Seite. Lebt unabhaengig vom Fenster, damit beim Umblaettern nichts verloren geht.
class Tuning {
    readonly TuningZugang z = new TuningZugang(); volatile bool offen, arbeitet, stopp; int beschaeftigt; bool fragte;
    public bool Da, Fragt; public int Art;      // Art der laufenden Suche: 0 uebertakten, 1 Undervolting, 2 mehr Takt beim Undervolting
    public string Fehler = "", Meldung = "", AutoText = ""; public double Anteil; public int Rest = -1; public Messung Werte = new Messung(); public Einstellung Jetzt, Wahl, Probe; public int Nr;
    public string Name { get { return z.Name; } } public string KurveFehlt { get { return z.KurveFehlt; } } public int WattMin { get { return z.WattMin; } } public int WattMax { get { return z.WattMax; } } public Einstellung Normal { get { return z.Normal; } }
    public bool Arbeitet { get { return arbeitet; } } public bool Offen { set { offen = value; } } public bool Beschaeftigt { get { return beschaeftigt != 0; } }
    public int[][] Punkte = new int[0][];      // Spannung und normaler Takt je Punkt der Kurve
    public bool StartAn; public Einstellung StartWerte;      // beim Windows-Start wieder einschalten
    void NimmStart(int[] w) { StartAn = w[0] == 1; StartWerte = new Einstellung(w[1], w[2], w[3], w[4], w[5]); }
    public void BeimStart(bool an) { Mach(() => { try { NimmStart(z.BeimStart(an ? " 1" : " 0")); Meldung = an ? "Gespeichert. Die Werte werden bei jedem Windows-Start wieder eingeschaltet." : "Nach dem nächsten Windows-Start läuft die Karte wieder normal."; } catch (InvalidOperationException f) { Meldung = f.Message; } }); }
    public string Kurz { get { Messung m = Werte; return m.Kern + " MHz   ·   Speicher " + m.Speicher + " MHz   ·   " + m.Temp + " °C   ·   " + m.Watt.ToString("0") + " W   ·   " + (m.Volt > 0 ? m.Volt + " mV   ·   " : "") + m.Last + " %"; } }
    public void Sage(string t) { if (t != "") Meldung = t; Nr++; }
    // fuer den Bericht nach dem Spiel: einmal lesen, was gerade gilt. Leer = nicht lesbar. Die Antwort kommt aus einem anderen Faden
    readonly System.Collections.Concurrent.ConcurrentQueue<Action<string>> fragen = new System.Collections.Concurrent.ConcurrentQueue<Action<string>>(); public void Lies(Action<string> fertig) { fragen.Enqueue(fertig); }
    void Antworte(string t) { Action<string> f; while (fragen.TryDequeue(out f)) f(t); }
    string Text(Einstellung e) { return e.Volt == 0 && e.Kern == 0 && e.Speicher == 0 && (e.Watt == 0 || e.Watt == z.WattNormal) ? "Normalwerte" : Fenster.Satz(e); }
    void Nachsehen() { string t = ""; try { if (!Da) z.Kenne(); Einstellung e; int r; z.Miss(out e, out r); t = Text(e); } catch (Exception) { } Antworte(t); }
    public void Start() { new Thread(Lauf) { IsBackground = true, Name = "Tuning" }.Start(); }

    void Lauf() {
        while (true) {
            Thread.Sleep(400);
            try {
                if (!offen && !arbeitet && !Fragt && beschaeftigt == 0) { if (!fragen.IsEmpty) Nachsehen(); if (z.Offen) z.Zu(); continue; }
                if (!Da) { z.Kenne(); try { if (z.KurveFehlt == "") Punkte = z.Kurve().Where(x => x[0] <= 1100).OrderBy(x => x[0]).ToArray(); } catch (InvalidOperationException) { } Einstellung a; int b; z.Miss(out a, out b); Jetzt = Wahl = a; int[] ab = TuningAblage.Absturz(true); if (ab != null) Meldung = "Beim letzten Undervolting-Test ist der PC oder das Programm bei " + ab[0] + " mV und +" + ab[1] + " MHz" + (ab.Length > 2 && ab[2] > 0 ? ", Speicher +" + ab[2] + " MHz," : "") + " ausgestiegen. Die nächste Suche hält davon Abstand."; ab = TuningAblage.Absturz(false); if (ab != null) Meldung = "Beim letzten automatischen Test ist der PC oder das Programm bei Kern +" + ab[0] + " und Speicher +" + ab[1] + " ausgestiegen. Die Automatik bleibt beim nächsten Mal darunter."; int[] st = z.BeimStart(""); NimmStart(st); if (st[0] == 2) Meldung = "Der PC ist mit deinen gespeicherten Werten abgestürzt oder hart ausgeschaltet worden. Zur Sicherheit läuft die Karte normal und der Windows-Start ist ausgeschaltet. Lief alles gut, probiere die Werte neu und schalte ihn wieder ein."; Da = true; Fehler = ""; Nr++; }
                Einstellung e; int r; Messung m = z.Miss(out e, out r); Werte = m; Jetzt = e; Rest = r; Antworte(Text(e)); if (Fehler != "") { Fehler = ""; Nr++; }
                bool weg = Fragt && r < 0 && beschaeftigt == 0 && !arbeitet, sicher = weg && fragte; fragte = weg;      // erst beim zweiten Mal glauben, der Messwert kann aelter sein als die Frist
                if (sicher) { Fragt = false; Wahl = z.Normal; Meldung = "Zeit abgelaufen, alles steht wieder auf Normal."; Nr++; }
            } catch (Exception f) { if (Fehler != f.Message) { Fehler = f.Message; Nr++; } if (Fragt && !arbeitet) { Fragt = false; Wahl = z.Normal; Nr++; } Thread.Sleep(1200); }
        }
    }
    void Mach(Action a) {
        if (Interlocked.Exchange(ref beschaeftigt, 1) != 0) return; Nr++;
        Task.Run(() => { try { a(); } catch (Exception f) { Fragt = false; Wahl = z.Normal; Meldung = f.Message + " Es gelten wieder die Normalwerte."; try { z.Alles(); } catch (Exception) { Meldung = f.Message + " Zur Sicherheit den PC neu starten."; } } finally { beschaeftigt = 0; Nr++; } });
    }
    public void Probiere(Einstellung e, int sek) { Mach(() => { z.Scharf(sek); z.Setze(e); Probe = Wahl = e; Rest = sek; Fragt = true; Meldung = "Ob es wirklich stabil ist, zeigt erst ein Spiel über längere Zeit."; }); }
    public void Behalte() { Mach(() => { z.Behalte(); Fragt = false; try { TuningAblage.Sichere(Probe); } catch (Exception) { } Meldung = "Die Werte bleiben bis zum nächsten PC-Neustart. Danach holst du sie mit „Mein Profil“ zurück."; if (Probe.Volt > 0) Meldung = Meldung.Replace("Mein Profil", "Undervolting"); NimmStart(z.BeimStart("")); Meldung = StartAn ? "Behalten. Diese Werte gelten jetzt auch nach jedem Windows-Start." : Meldung + " Oder schalte unten „Beim Windows-Start wieder einschalten“ ein."; }); }
    public void AufNormal() { if (arbeitet) { Abbruch(); return; } bool probe = Fragt; Mach(() => { z.Alles(); if (StartAn && !probe) NimmStart(z.BeimStart(" 0")); Fragt = false; Wahl = z.Normal; Meldung = "Alles steht wieder auf Normal." + (StartAn ? " Beim nächsten Windows-Start gelten wieder deine gespeicherten Werte." : ""); }); }
    public void Abbruch() { stopp = true; if (arbeitet) AutoText = "Wird abgebrochen …"; }

    public void Automatisch(bool spielt, int art, bool war3d) {
        if (arbeitet || Fragt || beschaeftigt != 0) return; if (spielt || Werte.Last > 40 && !war3d) { Meldung = "Die Grafikkarte ist gerade beschäftigt. Bitte erst das Spiel oder andere Grafik-Programme schließen."; Nr++; return; }
        Einstellung? profil = TuningAblage.Lade(true); if (art == 2 && profil == null) return; Art = art; arbeitet = true; stopp = false; Meldung = ""; AutoText = "Startet …"; Anteil = 0; Nr++; int watt = Wahl.Watt;
        new Thread(() => {
            string bericht = ""; Einstellung? e = null; if (war3d) Thread.Sleep(2000);
            try {
                Action<string, double> sag = (t, a) => { if (!stopp) AutoText = t; Anteil = a; }; Func<ITest> test = () => new Rechentest(z.Bus);
                e = art == 2 ? new Untervolt(z, test, z, () => stopp, sag, 10).Hoch(profil.Value, TuningAblage.Absturz(true), out bericht) : art == 1 ? new Untervolt(z, test, z, () => stopp, sag, 10).Suche(watt, TuningAblage.Absturz(true), out bericht) : new Automatik(z, test, z, () => stopp, sag, 12).Suche(watt, TuningAblage.Absturz(false), out bericht);
                if (e != null) { z.Scharf(60); Probe = Wahl = e.Value; Rest = 60; Fragt = true; } }
            catch (Exception f) { bericht = "Automatik beendet: " + f.Message; e = null; try { z.Alles(); } catch (Exception) { } }
            if (e == null) Wahl = z.Normal; Meldung = stopp ? "Abgebrochen, alles steht wieder auf Normal." : bericht + (e != null ? " Teste es danach in deinem Spiel." : ""); arbeitet = false; Nr++;
        }) { IsBackground = true, Name = "Automatik" }.Start();
    }
}

static class TuningAblage {
    static string Pfad(string n) { return Path.Combine(Speicher.Ordner, n); }
    static string Marke(bool uv) { return Pfad(uv ? "tuning-uv-test.txt" : "tuning-test.txt"); }
    static string Profil(bool uv) { return Pfad(uv ? "tuning-undervolting.txt" : "tuning-profil.txt"); }
    // Marke liegt auf der Platte, solange getestet wird: bleibt sie liegen, ist der PC bei diesen Werten ausgestiegen
    public static void Merke(Einstellung e) { if (e.Volt == 0 && e.Kern == 0 && e.Speicher == 0) return; Directory.CreateDirectory(Speicher.Ordner); using (FileStream f = new FileStream(Marke(e.Volt > 0), FileMode.Create)) { byte[] b = Encoding.ASCII.GetBytes(e.Volt > 0 ? e.Volt + ";" + e.Plus + ";" + e.Speicher : e.Kern + ";" + e.Speicher); f.Write(b, 0, b.Length); f.Flush(true); } }
    public static void Fertig(bool uv) { try { File.Delete(Marke(uv)); } catch (Exception) { } }
    public static int[] Absturz(bool uv) { int[] z = (uv ? Zahlen(Marke(uv), 3) : null) ?? Zahlen(Marke(uv), 2); if (z != null && z[0] == 0 && z[1] == 0) { Fertig(uv); return null; } return z; }
    public static void Sichere(Einstellung e) { Directory.CreateDirectory(Speicher.Ordner); File.WriteAllText(Profil(e.Volt > 0), e.Volt > 0 ? e.Volt + ";" + e.Plus + ";" + e.Speicher + ";" + e.Watt : e.Kern + ";" + e.Speicher + ";" + e.Watt); }
    public static Einstellung? Lade(bool uv) { int[] z = Zahlen(Profil(uv), uv ? 4 : 3); return z == null ? (Einstellung?)null : uv ? new Einstellung(0, z[2], z[3], z[0], z[1]) : new Einstellung(z[0], z[1], z[2]); }
    static int[] Zahlen(string datei, int n) {
        try { string[] t = File.ReadAllText(datei).Trim().Split(';'); if (t.Length != n) return null; int[] z = new int[n]; for (int i = 0; i < n; i++) z[i] = int.Parse(t[i]); return z; } catch (Exception) { return null; }
    }
}

interface ITuning { Einstellung Normal { get; } void Setze(Einstellung e); void Zurueck(); Messung Miss(); int[][] Kurve(); }
interface ITest : IDisposable { Testergebnis Lauf(double sekunden, Func<bool> abbruch); }
interface IWache { void Scharf(int sekunden); void Ruhig(); }

// Eine Stufe setzen, belasten, auf Fehler pruefen und dabei messen
class Pruefstand {
    public const int TempMax = 85;
    protected readonly ITuning karte; protected readonly Func<ITest> neuerTest; protected readonly IWache wache; protected readonly Func<bool> abbruch; protected readonly Action<string, double> sag; protected readonly double sek;
    protected Pruefstand(ITuning k, Func<ITest> t, IWache w, Func<bool> ab, Action<string, double> s, double sekundenJeStufe) { karte = k; neuerTest = t; wache = w; abbruch = ab; sag = s; sek = sekundenJeStufe; }

    protected class Stufe { public bool Gut; public string Grund; public double Kern, Speicher, GBs, Rate, Volt, Watt, Temp; public int[][] Kurve; }

    protected Stufe Teste(ref ITest test, Einstellung e, double dauer) {
        Stufe s = new Stufe(); double k = 0, m = 0, v = 0, w = 0; int n = 0; bool heiss = false, fertig = false; Thread t = null;
        try {
            wache.Scharf((int)dauer + 30); TuningAblage.Merke(e); karte.Setze(e);
            if (test == null) test = neuerTest();
            t = new Thread(() => { Thread.Sleep(Math.Min(1500, (int)(dauer * 300))); while (!fertig) { try { Messung x = karte.Miss(); k += x.Kern; m += x.Speicher; v += x.Volt; w += x.Watt; n++; s.Temp = x.Temp; if (e.Volt == 0 && e.Kern == 0) s.Kurve = karte.Kurve(); if (x.Temp >= TempMax) heiss = true; } catch (Exception) { } Thread.Sleep(250); } }) { IsBackground = true }; t.Start();
            Testergebnis r = test.Lauf(dauer, () => abbruch() || heiss);
            s.GBs = r.GBs; s.Rate = r.Rate; s.Gut = r.Fehler == 0 && !heiss && r.Runden > 0; s.Grund = heiss ? "Karte wurde " + TempMax + " °C heiß" : r.Fehler > 0 ? "Rechenfehler" : "";
        } catch (Exception x) {
            s.Grund = x.Message; if (test != null) { test.Dispose(); test = null; }
        } finally { fertig = true; if (t != null) t.Join(); }
        if (n > 0) { s.Kern = k / n; s.Speicher = m / n; s.Volt = v / n; s.Watt = w / n; }
        if (!s.Gut) { karte.Zurueck(); if (test == null) Thread.Sleep(3000); }
        return s;
    }
}

// Uebertakten: tastet sich in kleinen Schritten hoch und nimmt danach einen Sicherheitsabstand
class Automatik : Pruefstand {
    public const int KernSchritt = 25, KernAbstand = 50, SpeicherSchritt = 200, SpeicherAbstand = 200;
    public Automatik(ITuning k, Func<ITest> t, IWache w, Func<bool> ab, Action<string, double> s, double sekundenJeStufe) : base(k, t, w, ab, s, sekundenJeStufe) { }

    // Ergebnis: gefundene Werte, bereits gesetzt und mit scharfer Wache. null = abgebrochen oder nichts gefunden (Normalwerte sind gesetzt)
    public Einstellung? Suche(int watt, int[] absturz, out string bericht) {
        ITest test = null; bericht = ""; Einstellung n = karte.Normal; int kern = 0, speicher = 0; bool ok = false;
        int kernEnde = Grenze.KernAuto, speicherEnde = Grenze.SpeicherAuto;
        if (absturz != null) { if (absturz[1] > 0) speicherEnde = Math.Min(speicherEnde, absturz[1] - SpeicherSchritt); else kernEnde = Math.Min(kernEnde, absturz[0] - KernSchritt); }
        try {
            wache.Scharf(60); karte.Zurueck();
            sag("Prüfe die Karte mit Normalwerten …", 0);
            Stufe basis = Teste(ref test, new Einstellung(0, 0, watt), sek);
            if (abbruch()) return null;
            if (!basis.Gut) { bericht = "Schon mit Normalwerten gab es ein Problem: " + basis.Grund + ". Deshalb wird nicht übertaktet."; return null; }

            string wk = "obere Grenze erreicht"; bool messbar = true;
            for (int v = KernSchritt; v <= kernEnde; v += KernSchritt) {
                sag("Kerntakt +" + v + " MHz wird getestet …", .05 + .5 * v / Grenze.KernAuto);
                Stufe s = Teste(ref test, new Einstellung(v, 0, watt), sek); if (abbruch()) return null;
                if (!s.Gut) { wk = "Schluss bei +" + v + ": " + s.Grund; break; }
                if (v >= 75 && s.Kern - basis.Kern < v * .3) { wk = "Takt stieg im Test nicht mit (Leistungs- oder Spannungsgrenze)"; messbar = kern >= 75; break; }
                kern = v;
            }
            kern = messbar ? Math.Max(0, kern - KernAbstand) : 0;

            string ws = "obere Grenze erreicht"; double best = basis.GBs;
            for (int v = SpeicherSchritt; v <= speicherEnde; v += SpeicherSchritt) {
                sag("Speicher +" + v + " MHz wird getestet …", .55 + .3 * v / Grenze.SpeicherAuto);
                Stufe s = Teste(ref test, new Einstellung(0, v, watt), sek); if (abbruch()) return null;
                if (!s.Gut) { ws = "Schluss bei +" + v + ": " + s.Grund; break; }
                if (s.Speicher - basis.Speicher < v * .3) { ws = "Takt stieg im Test nicht mit, deshalb nicht prüfbar"; speicher = 0; break; }
                if (s.GBs < best * .985) { ws = "Schluss bei +" + v + ": Speicher wurde langsamer (Fehlerkorrektur)"; break; }
                best = Math.Max(best, s.GBs); speicher = v;
            }
            speicher = Math.Max(0, speicher - SpeicherAbstand);
            string warum = "Kern: " + wk + ". Speicher: " + ws + ".";
            if (kern == 0 && speicher == 0) { bericht = "Es wurde nichts Sicheres zum Übertakten gefunden. " + warum; return null; }

            Einstellung e = new Einstellung(kern, speicher, watt);
            sag("Dauertest mit Kern +" + kern + " und Speicher +" + speicher + " …", .87);
            Stufe d = Teste(ref test, e, sek * 5); if (abbruch()) return null;
            if (!d.Gut) { bericht = "Im Dauertest gab es ein Problem (" + d.Grund + "). Alles steht wieder auf Normal."; return null; }
            ok = true; bericht = "Gefunden: Kern +" + kern + " MHz, Speicher +" + speicher + " MHz. " + warum; return e;
        } finally {
            if (test != null) test.Dispose();
            if (!ok) { karte.Zurueck(); wache.Ruhig(); }
            TuningAblage.Fertig(false);
        }
    }
}

// Undervolting: haelt den normalen Takt und senkt dafuer die Spannung, bis Fehler kommen oder die Rechenleistung nachlaesst. Danach Sicherheitsabstand.
class Untervolt : Pruefstand {
    public const int Schritt = 12, Abstand = 25, Reserve = 45; public const double Mindest = .99;
    public Untervolt(ITuning k, Func<ITest> t, IWache w, Func<bool> ab, Action<string, double> s, double sekundenJeStufe) : base(k, t, w, ab, s, sekundenJeStufe) { }
    static int Plus(double ziel, int[] punkt) { return (int)Math.Ceiling((ziel - punkt[1]) / 15 - .01) * 15; }
    static string Z(double x) { return Math.Round(x).ToString("0"); }

    static string Bericht(Stufe b, Stufe d, string warum) { return "Gefunden, im Test gemessen:\nSpannung " + Z(d.Volt) + " statt " + Z(b.Volt) + " mV\nVerbrauch " + Z(d.Watt) + " statt " + Z(b.Watt) + " W\nTemperatur " + Z(d.Temp) + " statt " + Z(b.Temp) + " °C\nTakt " + Z(d.Kern) + " statt " + Z(b.Kern) + " MHz\nRechenleistung " + (d.Rate / b.Rate * 100).ToString("0.0") + " % von Normal\nDie Suche endete: " + warum + "."; }

    // Spannung bleibt wie im Profil, der Takt steigt in Schritten bis zum ersten Fehler; danach Abstand
    public Einstellung? Hoch(Einstellung start, int[] absturz, out string bericht) {
        ITest test = null; bericht = ""; bool ok = false;
        try {
            wache.Scharf(60); karte.Zurueck(); sag("Messe die Karte mit Normalwerten …", 0);
            Stufe b = Teste(ref test, new Einstellung(0, 0, start.Watt), sek * 2); if (abbruch()) return null;
            if (!b.Gut || b.Rate <= 0) { bericht = "Schon mit Normalwerten gab es ein Problem: " + b.Grund + ". Deshalb wird nichts verstellt."; return null; }
            bool vomSpeicher = absturz != null && absturz.Length > 2 && absturz[2] > 0; int speicherEnde = vomSpeicher ? Math.Min(Grenze.SpeicherAuto, absturz[2] - 200) : Grenze.SpeicherAuto;
            int gut = -1, ende = absturz != null && !vomSpeicher && absturz[0] <= start.Volt ? Math.Min(Grenze.PlusMax, absturz[1] - 30) : Grenze.PlusMax; double erste = 0, best = 0; string warum = "obere Grenze erreicht";
            for (int v = start.Plus; v <= ende; v += 30) {
                sag(start.Volt + " mV mit +" + v + " MHz wird getestet …", .1 + .45 * (v - start.Plus) / Math.Max(30, Grenze.PlusMax - start.Plus));
                Stufe s = Teste(ref test, new Einstellung(0, 0, start.Watt, start.Volt, v), sek); if (abbruch()) return null;
                if (!s.Gut) { warum = "Schluss bei +" + v + " MHz: " + s.Grund; break; }
                if (gut < 0) erste = s.Rate; else if (v - start.Plus >= 90 && s.Rate < erste * 1.005) { warum = "mehr Takt machte die Karte nicht schneller"; break; }
                gut = v; best = Math.Max(best, s.GBs);
            }
            if (gut < 0) { bericht = "Schon dein Undervolting-Profil machte im Test Probleme (" + warum + "). Alles steht auf Normal. Suche das Undervolting am besten neu."; return null; }
            int fest = Math.Max(start.Plus, gut - Reserve), speicher = 0; string ws = "obere Grenze erreicht"; bool nochmal = true;
            for (int v = 200; v <= speicherEnde; v += 200) {
                sag("Grafikspeicher +" + v + " MHz wird getestet …", .57 + .2 * v / Grenze.SpeicherAuto);
                Stufe s = Teste(ref test, new Einstellung(0, v, start.Watt, start.Volt, fest), sek); if (abbruch()) return null;
                if (!s.Gut) { ws = "Schluss bei +" + v + " MHz: " + s.Grund; break; }
                if (s.Speicher - b.Speicher < v * .3) { ws = "Takt stieg im Test nicht mit"; speicher = 0; break; }
                if (s.GBs < best * .985) { if (nochmal) { nochmal = false; v -= 200; continue; } ws = "Schluss bei +" + v + " MHz: wurde langsamer (Fehlerkorrektur)"; break; }
                best = Math.Max(best, s.GBs); speicher = v; nochmal = true;
            }
            speicher = Math.Max(0, speicher - 200); warum = "Kern: " + warum + ". Speicher: " + ws;
            if (fest == start.Plus && speicher <= start.Speicher) { bericht = "Mehr als dein Profil ist nicht sicher drin (" + warum + "). Alles steht auf Normal, dein Profil ist weiter gespeichert."; return null; }
            while (true) {
                Einstellung e = new Einstellung(0, speicher, start.Watt, start.Volt, fest); sag("Dauertest mit " + start.Volt + " mV, +" + fest + " MHz und Speicher +" + speicher + " MHz …", .8);
                Stufe d = Teste(ref test, e, sek * 5); if (abbruch()) return null;
                if (d.Gut) { ok = true; bericht = Bericht(b, d, warum).Replace("\nDie Suche", "\nGrafikspeicher +" + speicher + " MHz, Durchsatz " + (b.GBs > 0 ? d.GBs / b.GBs * 100 : 100).ToString("0.0") + " % von Normal\nDie Suche"); try { TuningAblage.Sichere(e); } catch (Exception) { } return e; }
                if (speicher > 0 && fest > start.Plus) { warum += ". Der Speicher fiel im Dauertest durch"; speicher = 0; continue; }
                bericht = "Im Dauertest gab es ein Problem (" + d.Grund + "). Alles steht wieder auf Normal, dein Profil ist weiter gespeichert."; return null;
            }
        } finally {
            if (test != null) test.Dispose();
            if (!ok) { karte.Zurueck(); wache.Ruhig(); }
            TuningAblage.Fertig(true);
        }
    }

    public Einstellung? Suche(int watt, int[] absturz, out string bericht) {
        ITest test = null; bericht = ""; bool ok = false; if (absturz != null && absturz.Length > 2 && absturz[2] > 0) absturz = null;      // lag am Speicher, nicht an der Spannung
        try {
            wache.Scharf(60); karte.Zurueck(); karte.Kurve(); sag("Messe die Karte mit Normalwerten …", 0);
            Stufe b = Teste(ref test, new Einstellung(0, 0, watt), sek * 2); if (abbruch()) return null;
            if (!b.Gut) { bericht = "Schon mit Normalwerten gab es ein Problem: " + b.Grund + ". Deshalb wird nichts verstellt."; return null; }
            if (b.Kurve == null || b.Volt < Grenze.VoltMin || b.Rate <= 0) { bericht = "Die Spannung ließ sich unter Last nicht messen. Es wird nichts verstellt."; return null; }

            // Kurve und Takt stammen von der warmen Karte: kalt laege die Kurve hoeher, warm wuerde sie sonst zu langsam
            int[][] kurve = b.Kurve.OrderByDescending(x => x[0]).ToArray(); double ziel = b.Kern; int unten = Math.Max(Grenze.VoltMin, absturz == null ? 0 : absturz[0] + Schritt), zuletzt = (int)b.Volt, mehr = 0, extra = 0; int[] gut = null; string warum = "Untergrenze erreicht"; bool grenze = true;
            foreach (int[] p in kurve) {
                if (p[0] > zuletzt - (zuletzt > 980 ? 2 * Schritt : Schritt)) continue; if (p[0] < unten) break; int plus = Plus(ziel, p) + mehr; if (plus < 15) { zuletzt = p[0]; continue; } if (plus > Grenze.PlusMax) { warum = "mehr als +" + Grenze.PlusMax + " MHz sind nicht erlaubt"; break; }
                sag(p[0] + " mV wird getestet (normal " + Z(b.Volt) + " mV) …", Math.Min(.75, .1 + .65 * plus / Grenze.PlusMax)); Stufe s; bool nochmal = true;
                while (true) { s = Teste(ref test, new Einstellung(0, 0, watt, p[0], plus), sek); if (abbruch()) return null; if (!s.Gut || s.Rate >= b.Rate * Mindest || mehr >= 45 || plus + 15 > Grenze.PlusMax) break; if (nochmal) { nochmal = false; continue; } mehr += 15; plus += 15; }
                if (!s.Gut) { grenze = false; warum = "Schluss bei " + p[0] + " mV: " + s.Grund; break; } if (s.Rate < b.Rate * Mindest) { grenze = false; warum = "bei " + p[0] + " mV wurde die Karte langsamer"; break; }
                gut = p; extra = mehr; zuletzt = p[0];
            }
            int[] fest = gut == null ? null : kurve.Where(x => x[0] >= gut[0] + Abstand).LastOrDefault();
            // Endete die Suche nur an der erlaubten Grenze, reicht als Sicherheit auch: derselbe Punkt schafft noch mehr Takt
            if (fest != null && grenze) foreach (int[] p in kurve.Reverse().Where(x => x[0] >= gut[0] && x[0] < fest[0])) {
                int plus = Plus(ziel, p) + extra; if (plus + Reserve > Grenze.PlusMax) continue; sag("Reserve bei " + p[0] + " mV wird geprüft …", .77);
                Stufe s = Teste(ref test, new Einstellung(0, 0, watt, p[0], plus + Reserve), sek); if (abbruch()) return null; if (s.Gut) { fest = p; break; }
            }
            if (fest == null || fest[0] > b.Volt - Schritt || Plus(ziel, fest) + extra < 15) { bericht = "Es wurde keine sichere niedrigere Spannung gefunden (" + warum + "). Alles steht auf Normal."; return null; }
            Einstellung e = new Einstellung(0, 0, watt, fest[0], Plus(ziel, fest) + extra); sag("Dauertest mit " + fest[0] + " mV …", .8);
            Stufe d = Teste(ref test, e, sek * 5); if (abbruch()) return null;
            if (!d.Gut || d.Rate < b.Rate * Mindest) { bericht = "Im Dauertest " + (d.Gut ? "war die Karte langsamer als normal" : "gab es ein Problem (" + d.Grund + ")") + ". Alles steht wieder auf Normal."; return null; }
            ok = true; bericht = Bericht(b, d, warum); try { TuningAblage.Sichere(e); } catch (Exception) { } return e;
        } finally {
            if (test != null) test.Dispose();
            if (!ok) { karte.Zurueck(); wache.Ruhig(); }
            TuningAblage.Fertig(true);
        }
    }
}
