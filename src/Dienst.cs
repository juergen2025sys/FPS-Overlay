// FPS-Overlay-Dienst: liest Sensoren (LibreHardwareMonitorLib) und Bildzeiten (PresentMon) und gibt sie ueber eine lokale Leitung an das Overlay.
// Fasst kein Spiel an: keine Einschleusung, kein Zugriff auf fremden Speicher. Misst nur, solange ein Overlay verbunden ist.
// Vom Overlay kommen hier nur die Zeilen "P <Prozessnummer>" und "H 1" oder "H 0" (Hotspot lesen oder nicht); alles andere wird verworfen. GPU-Tuning hat eine eigene Leitung (TuningDienst.cs).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("FPS-Overlay-Dienst")]
[assembly: AssemblyProduct("FPS-Overlay")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

class Dienst : ServiceBase {
    public const string Name = "FPS-Overlay-Dienst", Leitung = "FPS-Overlay";
    static readonly string Ordner = AppDomain.CurrentDomain.BaseDirectory;
    Zentrale zentrale;
    Dienst() { ServiceName = Name; CanShutdown = true; CanHandlePowerEvent = true; }
    protected override bool OnPowerEvent(PowerBroadcastStatus s) { if (s == PowerBroadcastStatus.ResumeAutomatic || s == PowerBroadcastStatus.ResumeSuspend || s == PowerBroadcastStatus.ResumeCritical) zentrale?.Aufgewacht(); return true; }
    protected override void OnStart(string[] a) { zentrale = new Zentrale(); zentrale.Start(); }
    protected override void OnStop() { zentrale?.Stopp(); }
    protected override void OnShutdown() { zentrale?.Stopp(); }

    static int Main(string[] a) {
        // Bibliotheken liegen im selben Ordner (nur Administratoren duerfen dort schreiben); kleine Versionsunterschiede sind in Ordnung
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(Ordner, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        if (a.Length > 0 && a[0] == "/probe") { Zentrale z = new Zentrale(); z.Start(); Thread.Sleep(a.Length > 1 ? int.Parse(a[1]) * 1000 : 20000); z.Stopp(); return 0; }      // Test ohne Installation
        Run(new Dienst()); return 0;
    }
    public static void Log(string t) {
        try {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "FPS-Overlay"), p = Path.Combine(d, "dienst.log");
            if (!Directory.Exists(d)) {
                DirectorySecurity s = new DirectorySecurity(); s.SetAccessRuleProtection(true, false); InheritanceFlags i = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
                foreach (WellKnownSidType w in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid }) s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(w, null), FileSystemRights.FullControl, i, PropagationFlags.None, AccessControlType.Allow));
                s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute, i, PropagationFlags.None, AccessControlType.Allow)); Directory.CreateDirectory(d, s);
            }
            if (File.Exists(p) && new FileInfo(p).Length > 200000) File.Delete(p);
            File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + t + "\r\n");
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

// ein verbundenes Overlay
class Kunde {
    public volatile int Pid; public volatile bool Hotspot; public readonly object Schloss = new object(); public List<float> Zeiten = new List<float>(), Gpu = new List<float>(); public string Art = "";
}

class Zentrale {
    readonly List<Kunde> kunden = new List<Kunde>(); volatile bool ende; readonly ManualResetEvent stopp = new ManualResetEvent(false);
    Sensoren sensoren; Bilder bilder; TuningLeitung tuning; const int PLAETZE = 4;

    public void Start() {
        Dienst.Log("gestartet"); tuning = new TuningLeitung(Rechte);
        for (int i = 0; i < PLAETZE; i++) new Thread(Bediene) { IsBackground = true, Name = "Leitung" + i }.Start();
        new Thread(Waechter) { IsBackground = true, Name = "Waechter" }.Start();
    }
    public void Aufgewacht() { tuning?.Aufgewacht(); }
    public void Stopp() { ende = true; stopp.Set(); tuning?.Stopp(); lock (this) { bilder?.Stopp(); sensoren?.Stopp(); bilder = null; sensoren = null; } Dienst.Log("beendet"); }
    public Kunde[] Kunden() { lock (kunden) return kunden.ToArray(); }

    // startet und beendet die Messung je nachdem, ob jemand zuhoert
    void Waechter() {
        // Bildzeiten muessen schon laufen, bevor ein Spiel startet: Windows lehnt den Start sonst bei manchen Spielen ab. Sensoren ruhen, bis jemand zuhoert.
        int leer = 0, ohne = 0, runde = 0; bool offen = false;
        while (!ende) {
            bool da = Kunden().Length > 0; Sensoren.Hotspot = Kunden().Any(k => k.Hotspot); leer = da ? 0 : leer + 1; if (runde++ % 8 == 0) offen = Offen(); ohne = da || offen ? 0 : ohne + 1;
            lock (this) {
                if (ende) return;
                if ((da || offen) && bilder == null) { bilder = new Bilder(this); Dienst.Log("Bildmessung an"); } else if (ohne > 40 && bilder != null) { bilder.Stopp(); bilder = null; Dienst.Log("Bildmessung aus, kein Overlay offen"); }
                if (da && sensoren == null) { sensoren = new Sensoren(); Dienst.Log("Sensoren an"); }
                else if (leer > 40 && sensoren != null) { sensoren.Stopp(); sensoren = null; Dienst.Log("Sensoren aus, kein Overlay verbunden"); }
                bilder?.Pruefe();
            }
            stopp.WaitOne(250);
        }
    }

    // laeuft das Overlay neben der Uhr?
    static bool Offen() { Process[] l = Process.GetProcessesByName("FPS-Overlay"); foreach (Process p in l) p.Dispose(); return l.Length > 0; }

    static PipeSecurity Rechte() {
        PipeSecurity s = new PipeSecurity();
        s.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));       // nur von diesem PC
        s.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.Read | PipeAccessRights.Write | PipeAccessRights.Synchronize, AccessControlType.Allow));
        s.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        s.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        return s;
    }
    void Bediene() {
        while (!ende) {
            Kunde k = null;
            try {
                using (NamedPipeServerStream p = new NamedPipeServerStream(Dienst.Leitung, PipeDirection.InOut, PLAETZE, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 65536, Rechte())) {
                    IAsyncResult w = p.BeginWaitForConnection(null, null); if (WaitHandle.WaitAny(new[] { w.AsyncWaitHandle, stopp }) == 1) return; p.EndWaitForConnection(w);
                    k = new Kunde(); lock (kunden) kunden.Add(k); Kunde ich = k; bool weg = false;
                    Thread lies = new Thread(() => { try { Lies(p, ich); } catch (Exception) { } weg = true; }) { IsBackground = true }; lies.Start();
                    Sende(p, k, () => weg);
                }
            } catch (IOException) { } catch (ObjectDisposedException) { } catch (Exception f) { Dienst.Log("Leitung: " + f.Message); stopp.WaitOne(2000); }
            finally { if (k != null) lock (kunden) kunden.Remove(k); }
        }
    }
    static void Lies(Stream p, Kunde k) {
        byte[] b = new byte[1]; StringBuilder z = new StringBuilder();
        while (p.Read(b, 0, 1) == 1) {
            if (b[0] != '\n') { if (z.Length >= 32) return; z.Append((char)b[0]); continue; }
            string t = z.ToString().Trim(); z.Clear(); int n; if (t == "H 1" || t == "H 0") { k.Hotspot = t == "H 1"; continue; }
            if (t.StartsWith("P ", StringComparison.Ordinal) && int.TryParse(t.Substring(2), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n != k.Pid) lock (k.Schloss) { k.Pid = n; k.Zeiten.Clear(); k.Gpu.Clear(); k.Art = ""; }
        }
    }
    void Sende(Stream p, Kunde k, Func<bool> weg) {
        JavaScriptSerializer js = new JavaScriptSerializer(); int liste = -1, stand = -1;
        while (!ende && !weg()) {
            Sensoren s = sensoren; StringBuilder aus = new StringBuilder();
            if (s != null) lock (s.Schloss) {
                if (s.ListeNr != liste) { liste = s.ListeNr; aus.Append(js.Serialize(new { a = "L", l = s.Liste, treiber = s.Treiber })).Append('\n'); }
                if (s.StandNr != stand) { stand = s.StandNr; aus.Append(js.Serialize(new { a = "W", w = s.Werte })).Append('\n'); }
            } else { liste = stand = -1; }
            lock (k.Schloss) { aus.Append(js.Serialize(new { a = "B", p = k.Pid, m = k.Art, t = k.Zeiten, g = k.Gpu })).Append('\n'); k.Zeiten.Clear(); k.Gpu.Clear(); }
            byte[] b = Encoding.UTF8.GetBytes(aus.ToString()); p.Write(b, 0, b.Length); p.Flush(); stopp.WaitOne(100);
        }
    }
}

// ---------- Sensoren ----------
class Eintrag { public string i, n, h, a, t; }        // Kennung, Name, Geraet, Geraeteart, Messart
class Sensoren {
    public readonly object Schloss = new object(); public List<Eintrag> Liste = new List<Eintrag>(); public List<double?> Werte = new List<double?>(); public int ListeNr = -1, StandNr = -1; public bool Treiber; public static volatile bool Hotspot;
    volatile bool ende; readonly Thread faden; string kennung = "";
    public Sensoren() { faden = new Thread(Lauf) { IsBackground = true, Name = "Sensoren", Priority = ThreadPriority.BelowNormal }; faden.Start(); }
    public void Stopp() { ende = true; faden.Join(6000); }
    static bool TreiberDa() { try { using (ServiceController c = new ServiceController("PawnIO")) return c.Status == ServiceControllerStatus.Running; } catch (InvalidOperationException) { return false; } }

    void Lauf() {
        LibreHardwareMonitor.Hardware.Computer c = null; Kuehlung kuehl = new Kuehlung(); GpuDazu gpu = new GpuDazu();
        try {
            c = new LibreHardwareMonitor.Hardware.Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsMotherboardEnabled = true, IsNetworkEnabled = true, IsBatteryEnabled = true, IsStorageEnabled = true };
            platten.Clear(); c.Open(); Treiber = TreiberDa(); Dienst.Log("Geraete: " + string.Join(", ", c.Hardware.Select(h => h.Name).Distinct()) + " | PawnIO " + Treiber); Stopwatch u = new Stopwatch(); int runde = 0;
            while (!ende) {
                u.Restart(); List<Eintrag> l = new List<Eintrag>(); List<double?> w = new List<double?>();
                foreach (LibreHardwareMonitor.Hardware.IHardware h in c.Hardware) Nimm(h, l, w); kuehl.Dazu(l, w); gpu.Dazu(l, w); Ordne(l, w);
                string k = string.Join("|", l.Select(x => x.i));
                lock (Schloss) { if (k != kennung) { kennung = k; Liste = l; ListeNr++; } Werte = w; StandNr++; }
                if (runde++ == 3) Dienst.Log("Sensoren: " + l.Count + ", eine Runde dauert " + u.ElapsedMilliseconds + " ms");
                for (long rest = Math.Max(200, 500 - u.ElapsedMilliseconds); rest > 0 && !ende; rest -= 50) Thread.Sleep(50);
            }
        } catch (Exception f) { Dienst.Log("Sensoren: " + f); }
        finally { gpu.Zu(); kuehl.Stopp(); try { c?.Close(); } catch (Exception) { } }
    }
    // Doppelte Kennungen trennen (GPU Bus und GPU Memory heissen beide load/3) und Anschluesse ohne Messwert leeren
    static void Ordne(List<Eintrag> l, List<double?> w) {
        HashSet<string> da = new HashSet<string>(); bool dreht = false;
        for (int i = 0; i < l.Count; i++) { string id = l[i].i; for (int n = 2; !da.Add(l[i].i); n++) l[i].i = id + "~" + n; if (l[i].a == "SuperIO" && l[i].t == "Fan" && w[i] > 0) dreht = true; }
        for (int i = 0; i < l.Count; i++) if (l[i].a == "SuperIO" && (l[i].t == "Fan" && !dreht || l[i].t == "Temperature" && w[i] <= -30)) w[i] = null;
    }
    static readonly Dictionary<LibreHardwareMonitor.Hardware.IHardware, DateTime> platten = new Dictionary<LibreHardwareMonitor.Hardware.IHardware, DateTime>();       // nur der Faden "Sensoren" greift zu
    static void Nimm(LibreHardwareMonitor.Hardware.IHardware h, List<Eintrag> l, List<double?> w) {
        // Laufwerke nur alle 30 s: jede Abfrage oeffnet alle Datentraeger direkt, das waren ueber 100 Sysmon-Meldungen je Sekunde (3.3.2)
        if (h.HardwareType == LibreHardwareMonitor.Hardware.HardwareType.Storage) { DateTime j = DateTime.UtcNow, z; if (!platten.TryGetValue(h, out z) || j < z || (j - z).TotalSeconds >= 30) { platten[h] = j; try { h.Update(); } catch (Exception) { } } }
        else try { h.Update(); } catch (Exception) { }           // ein stoerrisches Geraet darf die anderen nicht aufhalten
        foreach (LibreHardwareMonitor.Hardware.ISensor s in h.Sensors) {
            float? v = s.Value; l.Add(new Eintrag { i = s.Identifier.ToString(), n = s.Name, h = h.Name, a = h.HardwareType.ToString(), t = s.SensorType.ToString() });
            w.Add(v.HasValue && !float.IsNaN(v.Value) && !float.IsInfinity(v.Value) ? Math.Round(v.Value, 3) : (double?)null);
        }
        foreach (LibreHardwareMonitor.Hardware.IHardware u in h.SubHardware) Nimm(u, l, w);
    }
}

// ---------- Hotspot und Speicherchips der NVIDIA-Karte (GpuTemp.cs), nur wenn das Overlay es will ----------
class GpuDazu {
    GpuTemp g; bool tot; double?[] kanal = new double?[GpuTemp.Kanaele], chip = new double?[GpuTemp.Chips]; readonly bool[] kDa = new bool[GpuTemp.Kanaele], cDa = new bool[GpuTemp.Chips];
    public void Zu() { if (g != null) g.Dispose(); g = null; }
    void Aus(string warum) { Dienst.Log("Hotspot: " + warum); tot = true; Zu(); }
    public void Dazu(List<Eintrag> l, List<double?> w) {
        if (!Sensoren.Hotspot) { Zu(); tot = false; return; } if (tot) return;
        List<string[]> karten = l.Where(x => x.a == "GpuNvidia").Select(x => new { s = x.i.Split('/'), x.h }).Where(x => x.s.Length > 2).GroupBy(x => "/" + x.s[1] + "/" + x.s[2] + "/").Select(x => new[] { x.Key, x.First().h }).ToList(); if (karten.Count == 0) return; if (karten.Count > 1) { Aus("mehrere NVIDIA-Karten, die Zuordnung waere unsicher"); return; }
        try {
            bool neu = g == null; if (neu) using (Stream q = Assembly.GetExecutingAssembly().GetManifestResourceStream("nvidia.bin")) using (MemoryStream m = new MemoryStream()) { q.CopyTo(m); g = new GpuTemp(m.ToArray()); }
            double?[] a, b; if (g.Lies(out a, out b)) { kanal = a; chip = b; if (g.Bus < 0) { Aus("diese Karte gibt nichts her"); return; } } if (neu) Dienst.Log("Hotspot: Modul geladen, " + kanal.Count(x => x.HasValue) + " Messstellen, " + chip.Count(x => x.HasValue) + " Speicherchips");
        } catch (Exception f) { Aus(f.Message); return; }
        // einmal gesehene Messstellen bleiben in der Liste, damit sie nicht flackert
        Action<string, string, double?> rein = (id, n, v) => { l.Add(new Eintrag { i = karten[0][0] + "temperature/" + id, n = n, h = karten[0][1], a = "GpuNvidia", t = "Temperature" }); w.Add(v); }; bool alt = l.Any(x => x.a == "GpuNvidia" && x.n == "GPU Hot Spot");
        for (int i = 0; i < kanal.Length; i++) { kDa[i] |= kanal[i].HasValue; if (kDa[i] && !(i == 0 && alt)) rein("kanal" + i, i == 0 ? "GPU Hot Spot" : "GPU Sensor " + (i + 1), kanal[i]); }       // Messstelle 0 zeigt auch HWMonitor als Hotspot
        for (int i = 0; i < chip.Length; i++) cDa[i] |= chip[i].HasValue; if (!cDa.Any(x => x)) return; rein("chipmax", "GPU Memory Chip Max", chip.Max()); int nr = 0; for (int i = 0; i < chip.Length; i++) if (cDa[i]) rein("chip" + i, "GPU Memory Chip " + ++nr, chip[i]);
    }
}

// ---------- Wasserkuehlung (Aquacomputer): meldet nur einmal je Sekunde, darum ein eigener Faden; es wird nur gelesen ----------
class Kuehlung {
    class Leer : LibreHardwareMonitor.Hardware.ISettings { public bool Contains(string n) => false; public void SetValue(string n, string v) { } public string GetValue(string n, string v) => v; public void Remove(string n) { } }
    readonly object schloss = new object(); List<Eintrag> liste = new List<Eintrag>(); List<double?> werte = new List<double?>(); volatile bool ende; readonly Thread faden; readonly HashSet<string> lief = new HashSet<string>();
    public Kuehlung() { faden = new Thread(Lauf) { IsBackground = true, Name = "Kuehlung", Priority = ThreadPriority.BelowNormal }; faden.Start(); }
    public void Stopp() { ende = true; faden.Join(4000); }
    public void Dazu(List<Eintrag> l, List<double?> w) { lock (schloss) { foreach (Eintrag e in liste) l.Add(new Eintrag { i = e.i, n = e.n, h = e.h, a = e.a, t = e.t }); w.AddRange(werte); } }
    void Lauf() {
        for (int versuch = 0; !ende && versuch < 20; versuch++) {
            LibreHardwareMonitor.Hardware.Controller.AquaComputer.AquaComputerGroup g = null;
            try {
                g = new LibreHardwareMonitor.Hardware.Controller.AquaComputer.AquaComputerGroup(new Leer()); List<LibreHardwareMonitor.Hardware.IHardware> k = g.Hardware.Where(h => h.HardwareType == LibreHardwareMonitor.Hardware.HardwareType.Cooler).ToList();
                if (k.Count == 0) return; if (versuch == 0) Dienst.Log("Kuehlung: " + string.Join(", ", k.Select(h => h.Name)));
                while (!ende) {
                    List<Eintrag> l = new List<Eintrag>(); List<double?> w = new List<double?>();
                    for (int n = 0; n < k.Count; n++) {
                        k[n].Update(); foreach (LibreHardwareMonitor.Hardware.ISensor s in k[n].Sensors) {
                            string t = s.SensorType.ToString(), id = "/aqua/" + n + "/" + t.ToLowerInvariant() + "/" + s.Index; double? v = s.Value.HasValue && !float.IsNaN(s.Value.Value) ? Math.Round(s.Value.Value, 3) : (double?)null;
                            if (t == "Fan" || t == "Flow") { if (v > 0) lief.Add(id); else if (!lief.Contains(id)) v = null; }       // nie gelaufen = nichts angeschlossen; bleibt etwas stehen, steht dort 0
                            l.Add(new Eintrag { i = id, n = s.Name, h = k[n].Name, a = "Cooler", t = t }); w.Add(v);
                        }
                    }
                    lock (schloss) { liste = l; werte = w; } Thread.Sleep(20);
                }
            } catch (Exception f) { if (versuch < 3) Dienst.Log("Kuehlung: " + f.Message); lock (schloss) werte = werte.Select(x => (double?)null).ToList(); }
            finally { try { g?.Close(); } catch (Exception) { } }
            for (int i = 0; i < 100 && !ende; i++) Thread.Sleep(100);
        }
    }
}

// ---------- Bildzeiten ueber PresentMon ----------
class Bilder {
    class Quelle { public string Kette = ""; public Dictionary<string, int> Zahl = new Dictionary<string, int>(); public int Seit; }
    readonly Zentrale z; Process pm; Auftrag auftrag; int naechster, fehler; volatile bool ende; readonly Dictionary<int, Quelle> quellen = new Dictionary<int, Quelle>();
    public Bilder(Zentrale x) { z = x; Starte(); }

    void Starte() {
        try {
            ProcessStartInfo s = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PresentMon.exe"), "--output_stdout --no_console_stats --no_track_input --stop_existing_session --session_name FPS-Overlay") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            Process p = Process.Start(s); pm = p; auftrag = auftrag ?? new Auftrag(); auftrag.Nimm(p); p.PriorityClass = ProcessPriorityClass.AboveNormal;
            p.ErrorDataReceived += (o, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Dienst.Log("PresentMon: " + e.Data.Trim()); }; p.BeginErrorReadLine();
            new Thread(() => Lies(p)) { IsBackground = true, Name = "Bilder" }.Start();
        } catch (Exception f) { Dienst.Log("PresentMon startet nicht: " + f.Message); naechster = Environment.TickCount + 10000; }
    }
    public void Pruefe() {              // nach einem Absturz neu starten, mit wachsendem Abstand
        if (ende || pm != null && !pm.HasExited) return; if (pm != null) { Dienst.Log("PresentMon beendet, Code " + pm.ExitCode); pm.Dispose(); pm = null; naechster = Environment.TickCount + Math.Min(60000, 2000 << Math.Min(5, fehler++)); }
        if (Environment.TickCount - naechster >= 0) Starte();
    }
    public void Stopp() { ende = true; try { if (pm != null && !pm.HasExited) { pm.Kill(); pm.WaitForExit(2000); } } catch (Exception) { } auftrag?.Dispose(); Raeume(); }
    // eine abgebrochene Messung laesst in Windows eine offene Aufzeichnung zurueck: schliessen
    static void Raeume() { try { using (Process p = Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PresentMon.exe"), "--terminate_existing_session --session_name FPS-Overlay") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(3000); } catch (Exception) { } }

    static float Zahl(string[] f, int i) { float x; return i >= 0 && i < f.Length && float.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ? x : -1; }
    void Lies(Process p) {
        try {
            string zeile; int iP = -1, iK = -1, iM = -1, iT = -1, iG = -1;
            while ((zeile = p.StandardOutput.ReadLine()) != null) {
                string[] f = zeile.Split(',');
                if (iP < 0) { iP = Array.IndexOf(f, "ProcessID"); iK = Array.IndexOf(f, "SwapChainAddress"); iM = Array.IndexOf(f, "PresentMode"); iT = Array.IndexOf(f, "MsBetweenPresents"); iG = Array.IndexOf(f, "MsGPUBusy"); if (iP >= 0 && (iK < 0 || iT < 0 || iM < 0)) { Dienst.Log("PresentMon: unbekannte Spalten"); return; } continue; }
                int pid; if (f.Length <= iT || !int.TryParse(f[iP], out pid)) continue;
                Kunde[] alle = z.Kunden(); bool gefragt = false; foreach (Kunde k in alle) gefragt |= k.Pid == pid; if (!gefragt) { quellen.Remove(pid); continue; }
                Quelle q; if (!quellen.TryGetValue(pid, out q)) quellen[pid] = q = new Quelle { Kette = f[iK], Seit = Environment.TickCount };
                int n; q.Zahl.TryGetValue(f[iK], out n); q.Zahl[f[iK]] = n + 1;             // ein Programm kann mehrere Bildfolgen haben: die mit den meisten Bildern zaehlt
                if (Environment.TickCount - q.Seit > 1000) { q.Kette = q.Zahl.OrderByDescending(x => x.Value).First().Key; q.Zahl.Clear(); q.Seit = Environment.TickCount; }
                float t = Zahl(f, iT), g = Zahl(f, iG); if (f[iK] != q.Kette || t <= 0 || t > 10000) continue; fehler = 0;
                foreach (Kunde k in alle) lock (k.Schloss) if (k.Pid == pid && k.Zeiten.Count < 5000) { k.Zeiten.Add(t); k.Gpu.Add(g); k.Art = f[iM]; }
            }
        } catch (Exception f) { if (!ende) Dienst.Log("Bilder: " + f.Message); }
    }
}

// beendet PresentMon mit, wenn der Dienst endet oder abstuerzt
class Auftrag : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Basis { public long A, B; public uint Flags; public UIntPtr Min, Max; public uint Zahl; public UIntPtr Affin; public uint Prio, Plan; }
    [StructLayout(LayoutKind.Sequential)] struct Mehr { public Basis B; public ulong I1, I2, I3, I4, I5, I6; public UIntPtr M1, M2, M3, M4; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string n);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr h, int k, ref Mehr m, int g);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr h, IntPtr p);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    IntPtr h = CreateJobObject(IntPtr.Zero, null);
    public Auftrag() { Mehr m = new Mehr(); m.B.Flags = 0x2000; SetInformationJobObject(h, 9, ref m, Marshal.SizeOf(typeof(Mehr))); }
    public void Nimm(Process p) { AssignProcessToJobObject(h, p.Handle); }
    public void Dispose() { if (h != IntPtr.Zero) CloseHandle(h); h = IntPtr.Zero; }
}
