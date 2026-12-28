// FPS-Overlay: Verbindung zum Dienst, Kern-Erkennung, FPS-Statistik und die Aufloesung "Wert -> passender Sensor"
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public class Sensor { public string Id, Name, Geraet, Art, Messart; public double? Wert; }

// ---------- Leitung zum Dienst ----------
class Leitung {
    public readonly object Schloss = new object(); public List<Sensor> Sensoren = new List<Sensor>(); public int ListeNr; public bool Verbunden, Treiber; volatile bool ende; public volatile bool Gewollt; volatile int pid; int gesendet = -1, gesendetH = -1; public volatile bool Hotspot;
    readonly List<float> zeiten = new List<float>(), gpu = new List<float>(); string art = "";
    public void Start() { new Thread(Lauf) { IsBackground = true, Name = "Leitung" }.Start(); }
    public void Stopp() { ende = true; }
    public int Pid { get => pid; set { if (pid != value) { pid = value; lock (Schloss) { zeiten.Clear(); gpu.Clear(); art = ""; } } } }
    public void Hole(List<float> t, List<float> g, out string m) { lock (Schloss) { t.AddRange(zeiten); g.AddRange(gpu); m = art; zeiten.Clear(); gpu.Clear(); } }

    void Lauf() {
        JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 8000000 };
        while (!ende) {
            if (!Gewollt) { Thread.Sleep(200); continue; }        // ohne Spiel und ohne offenes Fenster ruht der Dienst
            try {
                using (NamedPipeClientStream p = new NamedPipeClientStream(".", "FPS-Overlay", PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous)) {
                    p.Connect(1500); gesendet = gesendetH = -1; StreamReader r = new StreamReader(p, Encoding.UTF8); string z;
                    while (!ende && Gewollt && (z = r.ReadLine()) != null) {
                        int soll = pid; if (soll != gesendet) { byte[] b = Encoding.ASCII.GetBytes("P " + soll.ToString(CultureInfo.InvariantCulture) + "\n"); p.Write(b, 0, b.Length); gesendet = soll; } int hs = Hotspot ? 1 : 0; if (hs != gesendetH) { byte[] b = Encoding.ASCII.GetBytes("H " + hs + "\n"); p.Write(b, 0, b.Length); gesendetH = hs; }
                        if (z.Length > 4000000) continue; Dictionary<string, object> o = js.DeserializeObject(z) as Dictionary<string, object>; if (o == null || !o.ContainsKey("a")) continue;
                        lock (Schloss) { Verbunden = true; Nimm(o); }
                    }
                }
            } catch (TimeoutException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (InvalidCastException) { } catch (FormatException) { } catch (KeyNotFoundException) { }
            lock (Schloss) { Verbunden = false; foreach (Sensor s in Sensoren) s.Wert = null; } if (!ende) Thread.Sleep(1000);
        }
    }
    static double D(object x) => Convert.ToDouble(x, CultureInfo.InvariantCulture);
    void Nimm(Dictionary<string, object> o) {
        switch ((string)o["a"]) {
            case "L": List<Sensor> l = new List<Sensor>(); foreach (Dictionary<string, object> x in (IEnumerable)o["l"]) l.Add(new Sensor { Id = (string)x["i"], Name = (string)x["n"], Geraet = (string)x["h"], Art = (string)x["a"], Messart = (string)x["t"] }); Sensoren = l; ListeNr++; Treiber = (bool)o["treiber"]; break;
            case "W": int i = 0; foreach (object x in (IEnumerable)o["w"]) { if (i < Sensoren.Count) Sensoren[i].Wert = x == null ? (double?)null : D(x); i++; } break;
            case "B": if (Convert.ToInt32(o["p"]) != pid) break; foreach (object x in (IEnumerable)o["t"]) zeiten.Add((float)D(x)); foreach (object x in (IEnumerable)o["g"]) gpu.Add((float)D(x)); if ((string)o["m"] != "") art = (string)o["m"]; if (zeiten.Count > 20000) { zeiten.Clear(); gpu.Clear(); } break;
        }
    }
}

// ---------- Kerne: Auslastung je Kern und welche die schnellen sind ----------
class Kern { public List<int> Faeden = new List<int>(); public bool Gut; public byte Klasse; public double L3; public double Last; public int Index; public double[] Einzeln = new double[0]; }
class Kerne {
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformationEx(int art, IntPtr p, ref int n);
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int k, [Out] long[] b, int n, out int ist);
    public readonly List<Kern> Alle = new List<Kern>(); public string GutName = "", RestName = ""; public bool Gemischt; public double Gesamt, Max; long[] alt;
    public Kerne() {
        try { Lies(0, (p, art) => { Kern k = new Kern { Klasse = Marshal.ReadByte(p, 9) }; Faeden(p, 32, k.Faeden); if (k.Faeden.Count > 0) Alle.Add(k); }); Lies(2, (p, art) => { if (Marshal.ReadByte(p, 8) != 3) return; double mb = (uint)Marshal.ReadInt32(p, 12) / 1048576.0; List<int> f = new List<int>(); Faeden(p, 40, f); foreach (Kern k in Alle) if (k.Faeden.Any(f.Contains)) k.L3 = mb; }); } catch (Exception) { }
        if (Alle.Count == 0) for (int i = 0; i < Environment.ProcessorCount; i++) Alle.Add(new Kern { Faeden = { i } });
        Alle.Sort((a, b) => a.Faeden[0].CompareTo(b.Faeden[0])); for (int i = 0; i < Alle.Count; i++) Alle[i].Index = i; int kmax = Alle.Max(k => k.Klasse), kmin = Alle.Min(k => k.Klasse); double lmax = Alle.Max(k => k.L3), lmin = Alle.Min(k => k.L3);
        if (kmax != kmin) { Gemischt = true; GutName = "P-Kerne"; RestName = "E-Kerne"; foreach (Kern k in Alle) k.Gut = k.Klasse == kmax; }
        else if (lmin > 0 && lmax >= 1.5 * lmin) { Gemischt = true; GutName = "Cache-Kerne"; RestName = "andere"; foreach (Kern k in Alle) k.Gut = k.L3 == lmax; }
        else { foreach (Kern k in Alle) k.Gut = true; GutName = lmax >= 90 && Alle.Count <= 16 ? "3D-Cache" : ""; }
        Messe();
    }
    static void Lies(int art, Action<IntPtr, int> tu) {
        int n = 0; GetLogicalProcessorInformationEx(art, IntPtr.Zero, ref n); if (n <= 0) return; IntPtr b = Marshal.AllocHGlobal(n);
        try { if (!GetLogicalProcessorInformationEx(art, b, ref n)) return; for (int o = 0; o + 8 <= n;) { IntPtr p = b + o; int g = Marshal.ReadInt32(p, 4); if (g < 8) break; if (Marshal.ReadInt32(p) == art) tu(p, art); o += g; } } finally { Marshal.FreeHGlobal(b); }
    }
    static void Faeden(IntPtr p, int ab, List<int> l) { long m = Marshal.ReadInt64(p, ab); int gruppe = Marshal.ReadInt16(p, ab + 8); for (int i = 0; i < 64; i++) if ((m >> i & 1) != 0) l.Add(gruppe * 64 + i); }
    // Auslastung seit dem letzten Aufruf, direkt von Windows
    public void Messe() {
        int n = Math.Min(64, Environment.ProcessorCount); long[] b = new long[n * 6]; int ist; if (NtQuerySystemInformation(8, b, n * 48, out ist) != 0) return; long[] vor = alt; alt = b; if (vor == null || vor.Length != b.Length) return;
        double[] last = new double[n]; for (int i = 0; i < n; i++) { double leer = b[6 * i] - vor[6 * i], alles = b[6 * i + 1] - vor[6 * i + 1] + b[6 * i + 2] - vor[6 * i + 2]; last[i] = alles > 0 ? Math.Max(0, Math.Min(100, 100 * (1 - leer / alles))) : 0; }
        foreach (Kern k in Alle) { double[] f = k.Faeden.Where(i => i < n).Select(i => last[i]).ToArray(); k.Last = f.Length > 0 ? f.Max() : 0; k.Einzeln = f; } Gesamt = last.Average(); Max = Alle.Max(k => k.Last);
    }
    public bool Doppelt => Alle.Any(k => k.Faeden.Count > 1);
    // jeder Thread fuer sich, in der Reihenfolge von Windows; Index zeigt auf den Kern
    public List<Kern> Threads() => Alle.SelectMany(k => k.Faeden.Select((f, i) => new Kern { Faeden = { f }, Gut = k.Gut, Index = k.Index, Last = i < k.Einzeln.Length ? k.Einzeln[i] : 0 })).OrderBy(k => k.Faeden[0]).ToList();
    // Aussage aus der Lastverteilung; das Spiel selbst wird dafuer nicht angefasst
    public string Urteil() {
        if (!Gemischt) return GutName == "" ? "alle gleich" : "alle " + GutName; double gut = Alle.Where(k => k.Gut).Sum(k => k.Last), alles = Alle.Sum(k => k.Last); if (Gesamt < 5 || alles <= 0) return "wenig Last";
        double t = gut / alles; return (t >= .6 ? "richtig" : t >= .4 ? "gemischt" : "falsch") + ", " + Math.Round(100 * t) + " % " + GutName;
    }
}

// ---------- FPS-Statistik ----------
class Statistik {
    const int N = 1 << 18; readonly float[] z = new float[N]; long zahl; int letzte = Environment.TickCount - 100000, zuletztGerechnet; readonly List<double> sek = new List<double>(); double sekSumme; int sekZahl; float gpuSumme; int gpuZahl; float zeitSumme;
    public double? Fps, Zeit, Avg, Low1, Low01, Min, Max, GpuZeit; public int Fenster = 60;
    public void Neu() { zahl = 0; sek.Clear(); sekSumme = 0; sekZahl = 0; Fps = Zeit = Avg = Low1 = Low01 = Min = Max = GpuZeit = null; }
    public bool Laeuft => Environment.TickCount - letzte < 1500 && zahl > 5;
    public void Nimm(List<float> t, List<float> g) {
        for (int i = 0; i < t.Count; i++) {
            float x = t[i]; z[zahl++ % N] = x; sekSumme += x; sekZahl++; if (i < g.Count && g[i] >= 0) { gpuSumme += g[i]; gpuZahl++; zeitSumme += x; }
            if (sekSumme >= 1000) { sek.Add(1000 * sekZahl / sekSumme); if (sek.Count > 600) sek.RemoveAt(0); sekSumme = 0; sekZahl = 0; }
        }
        if (t.Count > 0) letzte = Environment.TickCount; if (gpuZahl > 0 && zeitSumme >= 400) { GpuZeit = gpuSumme / gpuZahl; gpuSumme = zeitSumme = 0; gpuZahl = 0; }
    }
    public void Rechne() {
        if (!Laeuft) { Fps = Zeit = GpuZeit = null; return; }
        double s = 0; int n = 0; long da = Math.Min(zahl, N); while (n < da && s < 1000) s += z[(zahl - 1 - n++) % N]; Fps = 1000 * n / s; Zeit = s / n;
        if (Environment.TickCount - zuletztGerechnet < 1000) return; zuletztGerechnet = Environment.TickCount;
        s = 0; n = 0; while (n < da && s < Fenster * 1000.0) s += z[(zahl - 1 - n++) % N]; Avg = 1000 * n / s; float[] w = new float[n]; for (int i = 0; i < n; i++) w[i] = z[(zahl - 1 - i) % N]; Array.Sort(w);
        Low1 = n >= 100 ? Low(w, .01) : (double?)null; Low01 = n >= 1000 ? Low(w, .001) : (double?)null;
        List<double> k = sek.Skip(Math.Max(0, sek.Count - Fenster)).ToList(); if (k.Count > 0) { Min = k.Min(); Max = k.Max(); }
    }
    // Low wie MSI Afterburner: die langsamsten Bilder zusammenzaehlen, bis sie den Anteil p der Zeit ausmachen; das Bild an dieser Grenze zaehlt. w ist aufsteigend sortiert
    public static double Low(float[] w, double p) { double grenze = 0, s = 0; foreach (float x in w) grenze += x; grenze *= p; int i = w.Length - 1; for (; i > 0; i--) { s += w[i]; if (s >= grenze) break; } return 1000.0 / w[i]; }
    public float[] Letzte(int n) { n = (int)Math.Min(n, Math.Min(zahl, N)); float[] r = new float[n]; for (int i = 0; i < n; i++) r[i] = z[(zahl - n + i) % N]; return r; }
}

// ---------- alles zusammen ----------
class Platte { public string Stamm, Modell; public List<string> Buchstaben = new List<string>(); public string Kurz => Buchstaben.Count > 0 ? string.Join(" ", Buchstaben) : Modell; public string Wahl => Buchstaben.Count > 0 ? Buchstaben[0] : Stamm; }
// Verzoegerung ins Internet: alle 3 Sekunden ein kleines Testpaket, nur waehrend gemessen wird
class PingMesser {
    public volatile string Ziel = ""; readonly object schloss = new object(); readonly Queue<long> letzte = new Queue<long>(); string fuer = "";
    public PingMesser() { new Thread(Lauf) { IsBackground = true, Name = "Ping" }.Start(); }
    void Lauf() {
        using (System.Net.NetworkInformation.Ping p = new System.Net.NetworkInformation.Ping()) while (true) {
            string z = Ziel; if (z != fuer) { fuer = z; lock (schloss) letzte.Clear(); } if (z == "") { Thread.Sleep(300); continue; }
            long ms = -1; try { System.Net.NetworkInformation.PingReply r = p.Send(z, 1000); if (r.Status == System.Net.NetworkInformation.IPStatus.Success) ms = r.RoundtripTime; } catch (System.Net.NetworkInformation.PingException) { }
            lock (schloss) { letzte.Enqueue(ms); while (letzte.Count > 20) letzte.Dequeue(); } for (int i = 0; i < 10 && Ziel == z; i++) Thread.Sleep(300);
        }
    }
    public double? Ms { get { lock (schloss) { long[] a = letzte.Reverse().Take(5).ToArray(); foreach (long x in a) if (x >= 0) return x; return null; } } }       // nach 5 Ausfaellen hintereinander leer
    public double? Verlust { get { lock (schloss) return letzte.Count == 0 ? (double?)null : 100.0 * letzte.Count(x => x < 0) / letzte.Count; } }
}

// Takt je Thread und Prozessor-Leistung direkt von Windows: ohne Treiber, ohne Adminrechte, fuer AMD und Intel. Laeuft nur, wenn der Sensor-Treiber etwas davon nicht liefert
class WinMesser {
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQueryW(string q, IntPtr u, out IntPtr h);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounterW(IntPtr h, string p, IntPtr u, out IntPtr c);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr h);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr h);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArrayW(IntPtr c, int f, ref int n, out int z, IntPtr b);
    public volatile bool An; public volatile double[] Takt; volatile object watt; public double? Watt => watt as double?;
    public WinMesser() { new Thread(Lauf) { IsBackground = true, Name = "Windows-Werte", Priority = ThreadPriority.BelowNormal }.Start(); }
    void Lauf() {
        while (true) {
            if (!An) { Thread.Sleep(300); continue; }
            IntPtr q = IntPtr.Zero;
            try {
                if (PdhOpenQueryW(null, IntPtr.Zero, out q) != 0) { q = IntPtr.Zero; Thread.Sleep(30000); continue; }
                IntPtr echt = Zaehler(q, @"\Processor Information(*)\Actual Frequency"), basis = Zaehler(q, @"\Processor Information(*)\Processor Frequency"), anteil = Zaehler(q, @"\Processor Information(*)\% Processor Performance"), strom = Zaehler(q, @"\Energy Meter(*)\Power"); PdhCollectQueryData(q);
                while (An) {
                    Thread.Sleep(700); if (PdhCollectQueryData(q) != 0) continue; double[] a = Threads(Lies(echt));
                    if (a == null) { double[] b = Threads(Lies(basis)), c = Threads(Lies(anteil)); if (b != null && c != null && b.Length == c.Length) a = b.Select((x, i) => x * c[i] / 100).ToArray(); }      // aelteres Windows
                    Takt = a; List<double> w = Lies(strom).Where(x => x.Key.EndsWith("_PKG", StringComparison.OrdinalIgnoreCase) && x.Value > 0).Select(x => x.Value / 1000).ToList(); watt = w.Count > 0 ? (object)w.Sum() : null;
                }
            } catch (Exception) { Thread.Sleep(5000); } finally { Takt = null; watt = null; if (q != IntPtr.Zero) PdhCloseQuery(q); }
        }
    }
    static IntPtr Zaehler(IntPtr q, string p) { IntPtr c; return PdhAddEnglishCounterW(q, p, IntPtr.Zero, out c) == 0 ? c : IntPtr.Zero; }
    static List<KeyValuePair<string, double>> Lies(IntPtr c) {
        List<KeyValuePair<string, double>> r = new List<KeyValuePair<string, double>>(); int n = 0, z; if (c == IntPtr.Zero) return r; const int ART = 0x200 | 0x8000; PdhGetFormattedCounterArrayW(c, ART, ref n, out z, IntPtr.Zero); if (n <= 0) return r; IntPtr b = Marshal.AllocHGlobal(n);      // Kommazahl, ohne Grenze bei 100 %
        try { if (PdhGetFormattedCounterArrayW(c, ART, ref n, out z, b) == 0) for (int i = 0; i < z; i++) { IntPtr p = b + i * 24; if (Marshal.ReadInt32(p, 8) <= 1) r.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)) ?? "", BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p, 16)))); } } finally { Marshal.FreeHGlobal(b); }
        return r;
    }
    // "0,5" = Gruppe und Thread; Summen (_Total) fallen weg
    static double[] Threads(List<KeyValuePair<string, double>> l) {
        List<double[]> r = new List<double[]>(); foreach (KeyValuePair<string, double> x in l) { string[] s = x.Key.Split(','); int a, b; if (s.Length == 2 && int.TryParse(s[0], out a) && int.TryParse(s[1], out b)) r.Add(new[] { a, b, x.Value }); }
        return r.Count == 0 || !r.Any(x => x[2] > 0) ? null : r.OrderBy(x => x[0]).ThenBy(x => x[1]).Select(x => x[2]).ToArray();
    }
}

class Lage {
    public readonly PingMesser Netz = new PingMesser();
    public readonly Leitung Leitung = new Leitung(); public readonly Kerne Kerne = new Kerne(); public readonly Statistik Bilder = new Statistik(); public string Spiel = "", Bildart = "", GpuWahl = ""; public bool Beispiel;
    readonly Dictionary<string, List<Sensor>> karte = new Dictionary<string, List<Sensor>>(); List<Sensor> alle = new List<Sensor>(); int nr = -1; string wahl = null; readonly string cpuName; string gpuName = "";
    public List<Sensor> KernTakt = new List<Sensor>(), KernEcht = new List<Sensor>(), KernTemp = new List<Sensor>(); public List<string[]> Karten = new List<string[]>(), Netze = new List<string[]>(); public string Geraetname(string stamm) => Karten.Concat(Netze).Where(x => x[0] == stamm).Select(x => x[1]).FirstOrDefault() ?? "fehlt gerade"; public string KartenName => gpuName; public string CpuName => cpuName; public string KarteStamm = "";     // Kennung, Name
    public Lage() { cpuName = Kurzname(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string); new Thread(LiesRamTakt) { IsBackground = true }.Start(); }
    static string Kurzname(string n) { n = System.Text.RegularExpressions.Regex.Replace(n ?? "", @"\((R|TM|C)\)|NVIDIA|GeForce|\bAMD\b|\bIntel\b|\bCPU\b|\d+-Core|Processor|w/.*$|@.*$|\d+th Gen|with Radeon.*$", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return System.Text.RegularExpressions.Regex.Replace(n, @"\s+", " ").Trim(); }
    // ---------- Laufwerke: welcher Sensor zu welchem Buchstaben gehoert ----------
    public string SpielPlatte = ""; volatile List<Platte> platten = new List<Platte>(); public List<Platte> Platten => platten; volatile string geraten = "";
    void LiesPlatten(List<Platte> l) {
        try {
            Dictionary<int, string> modelle = new Dictionary<int, string>(); using (var s = new System.Management.ManagementObjectSearcher("SELECT Index, Model FROM Win32_DiskDrive")) foreach (var o in s.Get()) modelle[Convert.ToInt32(o["Index"])] = (o["Model"] as string ?? "").Trim();
            List<KeyValuePair<int, string>> teile = new List<KeyValuePair<int, string>>(); using (var s = new System.Management.ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition")) foreach (var o in s.Get()) { var a = System.Text.RegularExpressions.Regex.Match(o["Antecedent"] as string ?? "", @"Disk #(\d+)"); var b = System.Text.RegularExpressions.Regex.Match(o["Dependent"] as string ?? "", "\"([A-Z]:)"); if (a.Success && b.Success) teile.Add(new KeyValuePair<int, string>(int.Parse(a.Groups[1].Value), b.Groups[1].Value)); }
            foreach (Platte p in l) {
                Func<string, bool> gleich = m => m != "" && p.Modell != "" && (m.IndexOf(p.Modell, StringComparison.OrdinalIgnoreCase) >= 0 || p.Modell.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0); int nummer; if (!int.TryParse(p.Stamm.Split('/')[2], out nummer)) nummer = -1; List<int> k = modelle.Where(m => gleich(m.Value)).Select(m => m.Key).ToList();
                int i = k.Contains(nummer) ? nummer : k.Count == 1 ? k[0] : -1; p.Buchstaben = teile.Where(t => t.Key == i).Select(t => t.Value).OrderBy(t => t).ToList();       // nur zuordnen, wenn Modell und Nummer eindeutig sind
            }
            foreach (string b in l.SelectMany(p => p.Buchstaben)) try { if (geraten == "" && System.Text.RegularExpressions.Regex.IsMatch(new DriveInfo(b).VolumeLabel ?? "", "spiel|game", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) geraten = b; } catch (IOException) { } catch (UnauthorizedAccessException) { }
        } catch (Exception) { }
        platten = l.OrderBy(p => p.Kurz).ToList();
    }
    // null = alle Laufwerke zusammen, sonst das gemeinte; da = false, wenn es gerade fehlt
    Platte Welche(string wo, out bool da) { da = true; if (wo == "") return null; if (wo == "spiel") { wo = SpielPlatte != "" ? SpielPlatte : geraten; Platte s = platten.FirstOrDefault(p => p.Buchstaben.Contains(wo)); return s; } Platte r = platten.FirstOrDefault(p => p.Buchstaben.Contains(wo) || p.Stamm == wo); da = r != null; return r; }
    List<Sensor> Laufwerk(string q) { List<Sensor> l; bool da; if (!karte.TryGetValue(Katalog.Ohne(q), out l)) return null; Platte p = Welche(Katalog.Wo(q), out da); if (!da) return null; if (p != null) l = l.Where(s => Stamm(s.Id) == p.Stamm).ToList(); return l.Count > 0 ? l : null; }
    public string PlattenText(string wo) { bool da; Platte p = Welche(wo, out da); return wo == "" ? Spr.T("alle Laufwerke") : wo == "spiel" ? Spr.T("Spiele-Laufwerk") + " (" + (p == null ? Spr.T("noch nicht erkannt") : p.Kurz) + ")" : p == null ? wo + " " + Spr.T("(fehlt gerade)") : p.Kurz; }
    double? ramTakt; void LiesRamTakt() { try { using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher("SELECT ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory")) foreach (System.Management.ManagementBaseObject o in s.Get()) { double v = Convert.ToDouble(o["ConfiguredClockSpeed"] ?? o["Speed"] ?? 0); if (v > 0) { ramTakt = v; return; } } } catch (Exception) { } }
    // Treiberstand je Grafikkarte; bei NVIDIA stecken die letzten 5 Ziffern in der Windows-Nummer (32.0.16.2147 = 621.47)
    volatile Dictionary<string, string> treiberStand = new Dictionary<string, string>(); public string GpuTreiber { get { string t; return treiberStand.TryGetValue(gpuName, out t) ? t : ""; } }
    public void LiesTreiber() { new Thread(() => { try { Dictionary<string, string> d = new Dictionary<string, string>(); using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController")) foreach (System.Management.ManagementBaseObject o in s.Get()) { string n = o["Name"] as string ?? "", v = o["DriverVersion"] as string ?? "", z = v.Replace(".", ""); if (v != "") d[Kurzname(n)] = n.Contains("NVIDIA") && z.Length > 5 ? z.Substring(z.Length - 5, 3) + "." + z.Substring(z.Length - 2) : v; } treiberStand = d; } catch (Exception) { } }) { IsBackground = true }.Start(); }
    [StructLayout(LayoutKind.Sequential)] struct Mem { public int L; public int P; public ulong Ges, Frei, a, b, c, d, e; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    [DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out long kb);
    static double eingebaut = -1;
    // eingebauter Arbeitsspeicher in GB; meldet das BIOS nichts, zaehlt der nutzbare
    public static double RamGesamt() { if (eingebaut < 0) { long kb; Mem m = new Mem(); m.L = Marshal.SizeOf(typeof(Mem)); eingebaut = GetPhysicallyInstalledSystemMemory(out kb) && kb > 0 ? kb / 1048576.0 : GlobalMemoryStatusEx(ref m) ? m.Ges / 1073741824.0 : 0; } return eingebaut; }

    // ---------- Ersatz von Windows, wenn der Sensor-Treiber Takt oder Leistung nicht liefert ----------
    readonly WinMesser win = new WinMesser(); readonly List<Sensor> winTakt = new List<Sensor>(); readonly Sensor winWatt = new Sensor { Id = "win/watt", Name = "CPU Package", Geraet = "Windows", Art = "Cpu", Messart = "Power" }; List<Sensor> trTakte, trWatt, trKern = new List<Sensor>(), trEcht = new List<Sensor>(); bool ohneTreiber;
    internal bool OhneTreiber { get => ohneTreiber; set { ohneTreiber = value; nr = -1; } }       // nur fuer Tests: so tun, als ob kein Treiber da ist
    public bool TreiberDa => Leitung.Treiber && !ohneTreiber; public bool TaktVonWindows => KernTakt == winTakt;
    static bool Lebt(List<Sensor> l) => l != null && l.Any(s => s.Wert > 0);
    void Merke() { karte.TryGetValue("cpu.takte", out trTakte); karte.TryGetValue("cpu.watt", out trWatt); trKern = KernTakt; trEcht = KernEcht; }
    void Ersatz() {
        bool takt = Lebt(trTakte), kern = takt && trKern.Count == Kerne.Alle.Count, watt = Lebt(trWatt); win.An = Leitung.Gewollt && !(kern && watt);
        double[] w = win.Takt; bool da = w != null && Kerne.Alle.Sum(k => k.Faeden.Count) == w.Length;
        if (da) {
            if (winTakt.Count != Kerne.Alle.Count) { winTakt.Clear(); foreach (Kern k in Kerne.Alle) winTakt.Add(new Sensor { Id = "win/takt/" + k.Index, Name = "Core #" + (k.Index + 1), Geraet = "Windows", Art = "Cpu", Messart = "Clock" }); }
            List<int> folge = Kerne.Alle.SelectMany(k => k.Faeden).OrderBy(i => i).ToList(); for (int i = 0; i < winTakt.Count; i++) winTakt[i].Wert = Math.Round(Kerne.Alle[i].Faeden.Max(f => w[folge.IndexOf(f)]));       // der schnellere Thread zaehlt
        }
        Setz("cpu.takte", takt || !da ? trTakte : winTakt); KernTakt = kern || !da ? trKern : winTakt; KernEcht = Lebt(trEcht) || !da ? trEcht : new List<Sensor>();
        winWatt.Wert = win.Watt; Setz("cpu.watt", watt || !winWatt.Wert.HasValue ? trWatt : new List<Sensor> { winWatt });
    }
    void Setz(string q, List<Sensor> l) { if (l == null) karte.Remove(q); else karte[q] = l; }
    static string Stamm(string id) { string[] t = id.Split('/'); return t.Length > 2 ? "/" + t[1] + "/" + t[2] + "/" : id; }
    void Suche(string q, IEnumerable<Sensor> von, string messart, params string[] namen) {
        if (karte.ContainsKey(q)) return; List<Sensor> l = von.Where(s => s.Messart == messart).ToList();
        foreach (string n in namen) { Sensor s = l.FirstOrDefault(x => n.EndsWith("*") ? x.Name.StartsWith(n.TrimEnd('*'), StringComparison.OrdinalIgnoreCase) : string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)); if (s != null) { karte[q] = new List<Sensor> { s }; return; } }
    }
    // Welche Sensoren zu welchem Wert gehoeren; laeuft nur, wenn sich die Geraeteliste aendert
    void Ordne() {
        lock (Leitung.Schloss) { if (nr == Leitung.ListeNr && wahl == GpuWahl) return; nr = Leitung.ListeNr; wahl = GpuWahl; alle = Leitung.Sensoren; }
        karte.Clear(); List<Sensor> gpus = alle.Where(s => s.Art.StartsWith("Gpu")).ToList(), cpu = alle.Where(s => s.Art == "Cpu" && !ohneTreiber).ToList(), brett = alle.Where(s => s.Art == "SuperIO" || s.Art == "Motherboard" || s.Art == "EmbeddedController").ToList(), ram = alle.Where(s => s.Art == "Memory").ToList();
        Karten = gpus.GroupBy(s => Stamm(s.Id)).Select(g => new[] { g.Key, g.First().Geraet }).ToList();
        string beste = Karten.Any(k => k[0] == GpuWahl) ? GpuWahl : gpus.GroupBy(s => Stamm(s.Id)).OrderByDescending(g => g.Where(s => s.Name == "GPU Memory Total" || s.Name == "D3D Dedicated Memory Total").Select(s => s.Wert ?? 0).DefaultIfEmpty(0).Max()).ThenByDescending(g => g.First().Art == "GpuNvidia" ? 2 : g.First().Art == "GpuAmd" ? 1 : 0).Select(g => g.Key).FirstOrDefault();
        List<Sensor> gpu = gpus.Where(s => Stamm(s.Id) == beste).ToList(); KarteStamm = beste ?? ""; gpuName = gpu.Count > 0 ? Kurzname(gpu[0].Geraet) : "";
        // einmal fuer die gewaehlte Karte und einmal fuer jede Karte einzeln (gpu.temp@<Kennung>)
        Action<string, List<Sensor>> jeKarte = (w, k) => {
        Suche("gpu.last" + w, k, "Load", "GPU Core", "D3D 3D"); Suche("gpu.temp" + w, k, "Temperature", "GPU Core", "GPU Package", "GPU Hot Spot", "GPU VR SoC", "GPU*"); Suche("gpu.hotspot" + w, k, "Temperature", "GPU Hot Spot"); Suche("gpu.vramtemp" + w, k, "Temperature", "GPU Memory Junction", "GPU Memory"); Suche("gpu.chipmax" + w, k, "Temperature", "GPU Memory Chip Max"); Suche("gpu.takt" + w, k, "Clock", "GPU Core"); Suche("gpu.vramtakt" + w, k, "Clock", "GPU Memory");
        Suche("gpu.watt" + w, k, "Power", "GPU Package", "GPU Board Power", "GPU Power", "GPU Total*", "GPU Core"); Suche("gpu.volt" + w, k, "Voltage", "GPU Core Voltage", "GPU Core"); Suche("gpu.vram" + w, k, "SmallData", "D3D Dedicated Memory Used", "GPU Memory Used", "D3D Shared Memory Used"); Suche("gpu.vramges" + w, k, "SmallData", "GPU Memory Total", "D3D Dedicated Memory Total"); Suche("gpu.luefter" + w, k, "Fan", "GPU Fan", "GPU*"); Suche("gpu.luefterp" + w, k, "Control", "GPU Fan", "GPU*"); Suche("gpu.ctrl" + w, k, "Load", "GPU Memory Controller"); Suche("gpu.video" + w, k, "Load", "GPU Video Engine"); Suche("gpu.bus" + w, k, "Load", "GPU Bus"); Suche("gpu.geteilt" + w, k, "SmallData", "D3D Shared Memory Used");
        }; jeKarte("", gpu); foreach (string[] x in Karten) jeKarte("@" + x[0], gpus.Where(y => Stamm(y.Id) == x[0]).ToList()); Netze = alle.Where(y => y.Art == "Network").GroupBy(y => Stamm(y.Id)).Select(y => new[] { y.Key, y.First().Geraet }).ToList();
        List<Sensor> schon = new[] { "gpu.temp", "gpu.hotspot", "gpu.vramtemp", "gpu.chipmax" }.Where(karte.ContainsKey).Select(x => karte[x][0]).ToList(); GpuRest = gpu.Where(s => s.Messart == "Temperature" && !schon.Contains(s)).ToList();
        Suche("cpu.temp", cpu, "Temperature", "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "Package", "Core Max", "CPU Cores", "Core Average", "CPU Core #1", "Core #1"); Suche("cpu.temp", brett, "Temperature", "CPU Core", "CPU*"); Suche("cpu.watt", cpu, "Power", "CPU Package", "Package", "CPU Cores"); Suche("cpu.volt", cpu, "Voltage", "Core (SVI2 TFN)", "Core (SVI3 TFN)", "CPU Core"); Suche("cpu.volt", brett, "Voltage", "Vcore", "CPU Core", "CPU Vcore"); Suche("cpu.volt", cpu, "Voltage", "CPU Core #1", "Core #1 VID");
        Func<Sensor, bool> einKern = s => s.Name.Contains("#") && !s.Name.Contains("Effective") && !s.Name.Contains("Distance") && !s.Name.Contains("Thread"); KernTakt = cpu.Where(s => s.Messart == "Clock" && einKern(s)).ToList(); KernTemp = cpu.Where(s => s.Messart == "Temperature" && einKern(s)).ToList();
        if (KernTakt.Count != Kerne.Alle.Count) KernTakt = KernTakt.Count > 0 && Kerne.Alle.Count > KernTakt.Count ? new List<Sensor>() : KernTakt; if (KernTemp.Count != Kerne.Alle.Count) KernTemp = new List<Sensor>();       // nur zeigen, wenn die Zuordnung eindeutig ist
        KernEcht = cpu.Where(s => s.Messart == "Clock" && s.Name.Contains("#") && s.Name.Contains("Effective") && !s.Name.Contains("Thread")).ToList(); if (KernEcht.Count != Kerne.Alle.Count) KernEcht = new List<Sensor>(); Suche("cpu.takteff", cpu, "Clock", "Cores (Average Effective)");
        List<Sensor> taktAlle = cpu.Where(s => s.Messart == "Clock" && einKern(s)).ToList(); if (taktAlle.Count > 0) karte["cpu.takte"] = taktAlle;
        List<Sensor> dimm = ram.Where(s => s.Messart == "Temperature" && s.Name.StartsWith("DIMM")).ToList(); if (dimm.Count > 0) karte["ram.temp"] = dimm;
        Suche("mb.vrm", brett, "Temperature", "VRM MOS", "VRM*", "MOS*"); Suche("mb.temp", brett, "Temperature", "System", "Motherboard", "Mainboard", "System*");
        foreach (string[] n in new[] { new[] { "netz.runter", "Download Speed" }, new[] { "netz.hoch", "Upload Speed" }, new[] { "netz.mbit.runter", "Download Speed" }, new[] { "netz.mbit.hoch", "Upload Speed" } }) { List<Sensor> l = alle.Where(s => s.Art == "Network" && s.Messart == "Throughput" && s.Name == n[1]).ToList(); if (l.Count > 0) karte[n[0]] = l; }
        List<Sensor> disks = alle.Where(s => s.Art == "Storage").ToList(), pt = disks.Where(s => s.Messart == "Temperature" && !s.Name.Contains("Warning") && !s.Name.Contains("Critical") && !s.Name.Contains("Limit")).GroupBy(s => Stamm(s.Id)).Select(g => g.OrderBy(s => s.Name.StartsWith("Composite") ? 0 : 1).First()).ToList(); if (pt.Count > 0) karte["m2.temp"] = pt;
        List<Platte> neu = disks.GroupBy(s => Stamm(s.Id)).Select(g => new Platte { Stamm = g.Key, Modell = (g.First().Geraet ?? "").Trim() }).ToList(); new Thread(() => LiesPlatten(neu)) { IsBackground = true }.Start();
        foreach (string[] n in new[] { new[] { "m2.lesen", "Read Rate" }, new[] { "m2.schreiben", "Write Rate" }, new[] { "m2.aktiv", "Total Activity" } }) { List<Sensor> l = disks.Where(s => s.Name == n[1]).ToList(); if (l.Count > 0) karte[n[0]] = l; }
        List<Sensor> kuehl = alle.Where(s => s.Art == "Cooler").ToList(), dreht = kuehl.Where(s => s.Messart == "Fan" && !s.Name.Contains("Pump")).ToList(), nass = kuehl.Where(s => s.Messart == "Temperature").ToList(); if (dreht.Count == 0) dreht = brett.Where(s => s.Messart == "Fan" && !s.Name.Contains("Pump")).ToList(); if (dreht.Count > 0) karte["kuehl.luefter"] = dreht; luefter = kuehl.Where(s => s.Messart == "Fan").ToList(); if (luefter.Count == 0) luefter = brett.Where(s => s.Messart == "Fan").ToList(); if (nass.Count > 0) karte["kuehl.wasser"] = nass; Suche("kuehl.fluss", kuehl, "Flow", "Flow*");
        Suche("akku", alle.Where(s => s.Art == "Battery"), "Level", "Charge Level"); Merke(); Ersatz();
    }
    // einzelne Luefter und Pumpen, die etwas melden; kuehl.luefter@<Kennung> = genau dieser
    List<Sensor> luefter = new List<Sensor>(); public List<Sensor> Luefter { get { Ordne(); return luefter.Where(s => s.Wert.HasValue).ToList(); } }
    public string LuefterName(string id, bool lang = false) { Sensor s = luefter.FirstOrDefault(x => x.Id == id); if (s == null) return Spr.T("Lüfter") + " " + Spr.T("(fehlt gerade)"); string n = s.Name.Replace("Pump Fan", "Pumpe").Replace("Pump", "Pumpe").Replace("Pumpee", "Pumpe").Replace("Fan", "Lüfter").Replace("#", ""); if (lang && s.Art == "Cooler" && n.StartsWith("Lüfter ")) n = "Lüfter-Anschluss" + n.Substring(6); List<string> geraete = luefter.Select(x => Stamm(x.Id)).Distinct().ToList(); return Spr.T(n) + (geraete.Count > 1 ? " (" + s.Geraet + ")" : ""); }
    // alles, was die gewaehlte Karte sonst noch an Temperaturen meldet (AMD: Spannungswandler, Wasser; NVIDIA: Messstellen und Speicherchips)
    public List<Sensor> GpuRest = new List<Sensor>(); public static string GpuRestName(string n) { switch (n) { case "GPU VR VDDC": return "Spannungswandler Kern"; case "GPU VR MVDD": return "Spannungswandler Speicher"; case "GPU VR SoC": return "Spannungswandler SoC"; case "GPU Liquid": return "Wasserkühlung"; case "GPU PLX": return "PLX-Chip"; case "GPU Hot Spot": return "Hotspot"; } return n.Replace("GPU Memory Chip ", "Speicherchip ").Replace("GPU Sensor ", "Messstelle ").Replace("GPU ", ""); }
    public List<Sensor> Sensorliste() { Ordne(); return alle; }
    double? Roh(string q) { List<Sensor> l; return karte.TryGetValue(q, out l) ? l[0].Wert : null; }

    readonly List<float> t = new List<float>(), g = new List<float>();
    public void Schritt() { Ordne(); Ersatz(); t.Clear(); g.Clear(); string m; Leitung.Hole(t, g, out m); if (m != "") Bildart = m; Bilder.Nimm(t, g); Bilder.Rechne(); }
    public List<float> Neueste => t;          // Bildzeiten des letzten Schritts

    double? Zahl(string q) {
        List<Sensor> l;
        if (q.StartsWith("m2.")) { l = Laufwerk(q); return l == null ? null : q.StartsWith("m2.temp") || q.StartsWith("m2.aktiv") ? l.Max(s => s.Wert) : l.Sum(s => s.Wert ?? 0) / 1048576; }
        if (Katalog.Ohne(q) == "gpu.vramp") { string w0 = q.Substring(9); double? a = Roh("gpu.vram" + w0), b = Roh("gpu.vramges" + w0); return a.HasValue && b > 0 ? 100 * a / b : null; }
        if (q.StartsWith("netz.") && Katalog.Wo(q) != "") { if (!karte.TryGetValue(Katalog.Ohne(q), out l)) return null; Sensor n = l.FirstOrDefault(x => Stamm(x.Id) == Katalog.Wo(q)); return n == null ? (double?)null : q.StartsWith("netz.mbit.") ? (n.Wert ?? 0) * 8 / 1000000 : (n.Wert ?? 0) / 1048576; }
        if (q.StartsWith("kuehl.luefter@")) return luefter.FirstOrDefault(s => s.Id == Katalog.Wo(q))?.Wert;
        switch (q) {
            case "fps": return Bilder.Fps; case "fps.avg": return Bilder.Avg; case "fps.1": return Bilder.Low1; case "fps.01": return Bilder.Low01; case "fps.min": return Bilder.Min; case "fps.max": return Bilder.Max; case "frametime": return Bilder.Zeit; case "frame.gpu": return Bilder.GpuZeit;

            case "cpu.last": return Kerne.Gesamt; case "cpu.kernmax": return Kerne.Max;
            case "cpu.takt": case "cpu.taktmax": if (!karte.TryGetValue("cpu.takte", out l)) return null; double[] w = l.Where(s => s.Wert > 0).Select(s => s.Wert.Value).ToArray(); return w.Length == 0 ? (double?)null : q == "cpu.takt" ? w.Average() : w.Max();
            case "ram.belegt": case "ram.frei": case "ram.prozent": Mem m = new Mem(); m.L = Marshal.SizeOf(typeof(Mem)); if (!GlobalMemoryStatusEx(ref m)) return null; double ges = m.Ges / 1073741824.0, frei = m.Frei / 1073741824.0; return q == "ram.frei" ? frei : q == "ram.belegt" ? ges - frei : 100 * (1 - frei / ges);
            case "ram.takt": return ramTakt; case "ram.temp": return karte.TryGetValue(q, out l) ? l.Max(s => s.Wert) : null;
            case "kuehl.luefter": if (!karte.TryGetValue(q, out l) || !l.Any(s => s.Wert.HasValue)) return null; return l.Where(s => s.Wert > 0).Select(s => s.Wert).DefaultIfEmpty(0).Average(); case "kuehl.wasser": return karte.TryGetValue(q, out l) ? l.Max(s => s.Wert) : null;
            case "ping": return Netz.Ms; case "ping.verlust": return Netz.Verlust;
            case "netz.mbit.runter": case "netz.mbit.hoch": return karte.TryGetValue(q, out l) ? l.Max(s => s.Wert ?? 0) * 8 / 1000000 : (double?)null;       // der staerkste Anschluss, sonst zaehlt ein VPN doppelt
            case "netz.runter": case "netz.hoch": return karte.TryGetValue(q, out l) ? l.Sum(s => s.Wert ?? 0) / 1048576 : (double?)null;
        }
        return Roh(q);
    }
    static CultureInfo De => Spr.Kultur;
    static string EinheitVon(string messart, ref int stellen, ref double? v) {
        switch (messart) {
            case "Temperature": return "°C"; case "Load": case "Control": case "Level": case "Humidity": return "%"; case "Clock": return "MHz"; case "Power": return "W"; case "Voltage": stellen = 3; return "V"; case "Current": stellen = 1; return "A"; case "Fan": return "U/min"; case "Flow": return "l/h";
            case "Data": stellen = 1; return "GB"; case "SmallData": return "MB"; case "Throughput": stellen = 1; v = v / 1048576; return "MB/s"; case "Timing": stellen = 1; return "ns"; case "Energy": return "mWh"; case "Noise": return "dB"; case "Factor": stellen = 1; return "x"; default: stellen = 1; return "";
        }
    }
    // Text, Einheit und Zahl eines Wertes; false = dieser PC liefert ihn nicht
    public bool Hole(string q, int stellen, out string text, out string einheit, out double? zahl) {
        text = einheit = ""; zahl = null; if (string.IsNullOrEmpty(q)) return false; int st = 0;
        if (q.StartsWith("s:")) { string id = q.Substring(2); Sensor s = alle.FirstOrDefault(x => x.Id == id); if (s == null) return false; zahl = s.Wert; einheit = EinheitVon(s.Messart, ref st, ref zahl); }
        else {
            if (q.StartsWith("gpu.name@")) { string g0 = Karten.Where(x => x[0] == Katalog.Wo(q)).Select(x => x[1]).FirstOrDefault(); text = g0 == null ? "" : Kurzname(g0); if (text == "Graphics" || text == "Radeon Graphics" || text == "") text = g0 ?? ""; return text != ""; }
            switch (q) {
                case "gpu.name": text = gpuName != "" ? gpuName : Beispiel ? "Grafikkarte" : ""; return text != ""; case "cpu.name": text = cpuName; return text != ""; case "uhr": text = DateTime.Now.ToString("HH:mm"); return true; case "datum": text = Spr.Datum(DateTime.Now); return true; case "cpu.kerne": text = Kerne.Urteil(); return true;
                case "spiel": text = Spiel != "" ? Spiel : Beispiel ? "Mein Spiel" : ""; return text != "";
                case "frame.bremse": double? gz = Bilder.GpuZeit, fz = Bilder.Zeit; text = gz.HasValue && fz > 0 ? (gz / fz > .85 ? "Grafikkarte" : "CPU oder FPS-Grenze") : Beispiel ? "Grafikkarte" : "–"; return true;
            }
            Quelle k = Katalog.Finde(q); if (k == null) return false; einheit = k.Einheit; st = k.Stellen; zahl = Zahl(q); if (!zahl.HasValue && Beispiel && k.Gruppe.StartsWith("Bilder")) zahl = k.Probe; if (!zahl.HasValue && !k.Gruppe.StartsWith("Bilder")) return false;
        }
        text = zahl.HasValue ? zahl.Value.ToString("F" + (stellen >= 0 ? stellen : st), De) : "–"; return true;
    }
    public string NameVon(string q) { if (q != null && q.StartsWith("s:")) { string id = q.Substring(2); Sensor s = alle.FirstOrDefault(x => x.Id == id); return s == null ? "Sensor fehlt" : s.Name; } if (q != null && q.StartsWith("kuehl.luefter@")) return LuefterName(Katalog.Wo(q)); Quelle k = Katalog.Finde(q); if (k != null && Katalog.Wo(q) != "") { bool da; Platte p = Welche(Katalog.Wo(q), out da); string wo = Katalog.Wo(q); if (wo == "spiel") wo = SpielPlatte != "" ? SpielPlatte : geraten; if (p != null) return Spr.T(k.Kurz) + " " + (p.Buchstaben.Contains(wo) ? wo : p.Kurz); } return k == null ? q ?? "" : k.Kurz; }
    public bool Gibt(string q) { string a, b; double? c; return Hole(q, -1, out a, out b, out c); }
}
