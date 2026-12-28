// Steuerung der Grafikkarte ueber NVIDIAs offizielle Schnittstelle NVML. Undervolting laeuft ueber die Spannungskurve (TuningKurve.cs).
using System;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Linq;
using System.Text;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]   // DLLs nur aus System32, nie aus dem Programmordner

class GpuKarte {

    [StructLayout(LayoutKind.Sequential)] struct Versatz { public uint version, art, stufe; public int wert, min, max; }
    [StructLayout(LayoutKind.Sequential)] struct Auslastung { public uint gpu, speicher; }
    [StructLayout(LayoutKind.Sequential)] struct Pci {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] alt; public uint domain, bus, device, id, sub;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] neu;
    }
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCount_v2(out uint n);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetName(IntPtr h, byte[] t, uint n);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPciInfo_v3(IntPtr h, out Pci p);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr h, int art, out uint mhz);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr h, int art, out uint grad);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr h, out uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr h, out Auslastung a);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPerformanceState(IntPtr h, out uint p);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerManagementLimit(IntPtr h, out uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr h, out uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr h, out uint min, out uint max);
    [DllImport("nvml.dll")] static extern int nvmlDeviceSetPowerManagementLimit(IntPtr h, uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockOffsets(IntPtr h, ref Versatz v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceSetClockOffsets(IntPtr h, ref Versatz v);

    const uint VERSION = 24u | (1u << 24);
    readonly IntPtr h;
    public readonly string Name; public readonly uint Bus;
    public readonly int WattMin, WattMax, WattNormal;
    public readonly Kurve Kurve; public readonly string KurveFehlt = "";

    public GpuKarte() {
        try { if (nvmlInit_v2() != 0) throw new Exception("Der NVIDIA-Treiber antwortet nicht."); }
        catch (DllNotFoundException) { throw new Exception("Kein NVIDIA-Treiber gefunden. Das Programm geht nur mit NVIDIA-Karten."); }
        uint n; if (nvmlDeviceGetCount_v2(out n) != 0 || n == 0) throw new Exception("Keine NVIDIA-Karte gefunden.");
        Pruefe(nvmlDeviceGetHandleByIndex_v2(0, out h), "Karte öffnen");
        byte[] t = new byte[96]; Name = nvmlDeviceGetName(h, t, 96) == 0 ? Encoding.ASCII.GetString(t).Split('\0')[0].Replace("NVIDIA ", "") : "NVIDIA-Karte";
        Pci p; if (nvmlDeviceGetPciInfo_v3(h, out p) == 0) Bus = p.bus;
        uint a, b, c;
        if (nvmlDeviceGetPowerManagementLimitConstraints(h, out a, out b) == 0 && nvmlDeviceGetPowerManagementDefaultLimit(h, out c) == 0) { WattMin = (int)(a / 1000); WattNormal = (int)(c / 1000); WattMax = (int)(b / 1000); }
        try { Kurve = new Kurve(Bus); } catch (Exception f) { KurveFehlt = f.Message; }
        Lies(0); // wirft, wenn die Karte Taktversatz nicht unterstuetzt
    }

    static void Pruefe(int r, string was) {
        if (r == 0) return;
        throw new Exception(was + ": " + (r == 4 ? "Administrator-Rechte fehlen." : r == 3 ? "Diese Karte oder dieser Treiber unterstützt das nicht." : r == 15 ? "Die Karte hat sich aufgehängt, bitte den PC neu starten." : "NVIDIA-Fehler " + r + "."));
    }
    Versatz Lies(uint art) { Versatz v = new Versatz { version = VERSION, art = art }; Pruefe(nvmlDeviceGetClockOffsets(h, ref v), "Taktversatz lesen"); return v; }
    void Schreib(uint art, int wert) {
        Versatz v = Lies(art); if (v.wert == wert) return;
        v.version = VERSION; v.wert = Math.Max(v.min, Math.Min(v.max, wert)); Pruefe(nvmlDeviceSetClockOffsets(h, ref v), art == 0 ? "Kerntakt setzen" : "Speichertakt setzen");
    }

    public Einstellung Normal { get { return new Einstellung(0, 0, WattNormal); } }
    public Einstellung Grenzen(Einstellung e) {
        return new Einstellung(e.Volt > 0 ? 0 : Math.Max(Grenze.KernMin, Math.Min(Grenze.KernMax, e.Kern)), Math.Max(Grenze.SpeicherMin, Math.Min(Grenze.SpeicherMax, e.Speicher)), WattMax == 0 ? 0 : Math.Max(WattMin, Math.Min(WattMax, e.Watt)), e.Volt, e.Plus);
    }
    public Einstellung Jetzt() { uint w = 0; if (WattMax > 0) nvmlDeviceGetPowerManagementLimit(h, out w); int v = 0, p = 0; bool uv = Kurve != null && Kurve.Jetzt(out v, out p); return new Einstellung(uv ? 0 : Lies(0).wert, Lies(2).wert, (int)(w / 1000), v, p); }

    public void Setze(Einstellung e) {
        e = Grenzen(e);
        if (WattMax > 0 && Jetzt().Watt != e.Watt) Pruefe(nvmlDeviceSetPowerManagementLimit(h, (uint)e.Watt * 1000), "Leistungsgrenze setzen");
        if (e.Volt > 0 && Kurve == null) throw new Exception(KurveFehlt);
        if (e.Volt == 0 && Kurve != null) Kurve.Normal();
        Schreib(2, e.Speicher);      // zuerst: der Treiber loescht beim Setzen des Speichertakts die Spannungskurve
        if (e.Volt == 0 || !Uv()) Schreib(0, e.Kern);
        if (e.Volt > 0) Kurve.Setze(e.Volt, e.Plus);
        Einstellung j = Jetzt();
        if (j.Kern != e.Kern || j.Speicher != e.Speicher || j.Volt != e.Volt || j.Plus != e.Plus || (WattMax > 0 && j.Watt != e.Watt)) throw new Exception("Der Treiber hat die Werte nicht übernommen (jetzt Kern " + j.Kern + ", Speicher " + j.Speicher + ", " + j.Watt + " W).");
    }
    bool Uv() { int a, b; return Kurve != null && Kurve.Jetzt(out a, out b); }
    // Zuruecksetzen versucht jeden Wert einzeln: scheitert einer, kommen die anderen trotzdem dran
    public void Zurueck() {
        Exception f = null;
        try { if (Kurve != null) Kurve.Normal(); } catch (Exception x) { f = x; }
        try { Schreib(0, 0); } catch (Exception x) { f = x; }
        try { Schreib(2, 0); } catch (Exception x) { f = x; }
        try { if (WattMax > 0 && Jetzt().Watt != WattNormal) Pruefe(nvmlDeviceSetPowerManagementLimit(h, (uint)WattNormal * 1000), "Leistungsgrenze setzen"); } catch (Exception x) { f = x; }
        if (f != null) throw f;
    }

    public Messung Miss() {
        Messung m = new Messung(); uint w; Auslastung a;
        nvmlDeviceGetClockInfo(h, 0, out m.Kern); nvmlDeviceGetClockInfo(h, 2, out m.Speicher); nvmlDeviceGetTemperature(h, 0, out m.Temp); nvmlDeviceGetPerformanceState(h, out m.Zustand);
        if (nvmlDeviceGetPowerUsage(h, out w) == 0) m.Watt = w / 1000.0;
        if (nvmlDeviceGetUtilizationRates(h, out a) == 0) m.Last = a.gpu;
        if (Kurve != null) m.Volt = Kurve.Volt();
        return m;
    }
}

// Leitung nur fuers Tuning. Befehle, je eine Zeile:
//   I = Karte   M = Messwerte   F <Sekunden> = Frist scharf   S <Kern> <Speicher> <Watt> = setzen (nur mit scharfer Frist)   B = behalten   N = Normalwerte   K = Spannungskurve
//   A = Stand fuer den Windows-Start   A 1 = jetzige Werte beim Start wieder setzen   A 0 = nicht mehr
//   Bei S koennen noch <mV> <MHz> fuer das Undervolting folgen
// Laeuft die Frist ab oder bricht die Verbindung ab, bevor "behalten" kam, stellt der Dienst auf Normal.
class TuningLeitung {
    public const string Name = "FPS-Overlay-Tuning";
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle h, out uint pid);
    static readonly string Marke = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "FPS-Overlay", "tuning-offen"), StartDatei = Marke.Replace("tuning-offen", "tuning-start"), StartAus = StartDatei + "-aus", Laeuft = Marke.Replace("tuning-offen", "tuning-laeuft");      // Laeuft liegt da, solange behaltene Werte aktiv sind: findet der Dienst die Datei beim Start, ist der PC damit ausgestiegen
    readonly Func<System.IO.Pipes.PipeSecurity> rechte; readonly System.Threading.ManualResetEvent stopp = new System.Threading.ManualResetEvent(false); readonly System.Threading.Thread faden;
    GpuKarte karte; DateTime frist = DateTime.MaxValue; bool verstellt; Einstellung? gesetzt; readonly System.Threading.AutoResetEvent wach = new System.Threading.AutoResetEvent(false);
    public void Aufgewacht() { wach.Set(); }
    public TuningLeitung(Func<System.IO.Pipes.PipeSecurity> r) { rechte = r; faden = new System.Threading.Thread(Lauf) { IsBackground = true, Name = "Tuning" }; faden.Start(); }
    public void Stopp() { stopp.Set(); faden.Join(8000); }

    bool Scharf { get { return frist != DateTime.MaxValue; } }
    void Normal(string warum) {
        for (int i = 0; ; i++) try { if (karte == null) karte = new GpuKarte(); karte.Zurueck(); break; } catch (Exception f) { karte = null; if (i >= 5) { Dienst.Log("Tuning: Zuruecksetzen ging nicht: " + f.Message); break; } System.Threading.Thread.Sleep(1000); }
        frist = DateTime.MaxValue; verstellt = false; gesetzt = null; Weg(Laeuft); Weg(Marke); Dienst.Log("Tuning: Normalwerte (" + warum + ")");
    }
    static void Weg(string datei) { try { System.IO.File.Delete(datei); } catch (Exception) { } }
    static string Text(Einstellung e) { return string.Join(";", new[] { e.Kern, e.Speicher, e.Watt, e.Volt, e.Plus }.Select(x => x.ToString(CultureInfo.InvariantCulture))); }
    void SchreibStart() { System.IO.File.WriteAllText(Laeuft, "x"); System.IO.File.WriteAllText(StartDatei, karte.Name.Replace(';', ' ') + ";" + Text(gesetzt.Value)); Weg(StartAus); }
    static string[] LiesStart(string datei) { try { string[] t = System.IO.File.ReadAllText(datei).Trim().Split(';'); return t.Length == 6 ? t : null; } catch (Exception) { return null; } }
    void BeimStart() {
        bool offen = System.IO.File.Exists(Marke), lief = System.IO.File.Exists(Laeuft); if (offen || lief) Normal("Dienst war unterbrochen"); string[] t = LiesStart(StartDatei); if (t == null) return;
        if (lief) { try { Weg(StartAus); System.IO.File.Move(StartDatei, StartAus); } catch (Exception) { Weg(StartDatei); } Dienst.Log("Tuning: PC oder Dienst ist mit den gespeicherten Werten ausgestiegen, Windows-Start abgeschaltet"); return; }
        if (offen) { Dienst.Log("Tuning: letzter Test wurde unterbrochen, diesmal Normalwerte"); return; }
        for (int i = 0; ; i++) try { karte = new GpuKarte(); break; } catch (Exception f) { if (i >= 45) { Dienst.Log("Tuning: Windows-Start: " + f.Message); return; } if (stopp.WaitOne(2000)) return; }        // der Grafiktreiber ist kurz nach dem Start noch nicht bereit
        try {
            if (karte.Name.Replace(';', ' ') != t[0]) { Weg(StartDatei); Dienst.Log("Tuning: andere Grafikkarte, gespeicherte Werte verworfen"); return; }
            int[] w = t.Skip(1).Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray(); Einstellung e = karte.Grenzen(new Einstellung(w[0], w[1], w[2], w[3], w[4])); System.IO.File.WriteAllText(Laeuft, "x"); verstellt = true; karte.Setze(e); gesetzt = e; Dienst.Log("Tuning: beim Start gesetzt: " + Text(e));
        } catch (Exception f) { Normal("Windows-Start ging nicht: " + f.Message); }
    }
    // Nach Energiesparen oder Schnellstart kann der Treiber die Werte vergessen haben
    void Wieder() {
        if (gesetzt == null || Scharf) return; Einstellung e = gesetzt.Value;
        for (int i = 0; ; i++) try { karte = new GpuKarte(); if (!karte.Jetzt().Equals(e)) { karte.Setze(e); Dienst.Log("Tuning: nach dem Aufwachen wieder gesetzt"); } return; } catch (Exception f) { karte = null; if (i >= 10) { Normal("Aufwachen: " + f.Message); return; } if (stopp.WaitOne(1000)) return; }
    }
    void Lauf() {
        BeimStart();
        while (!stopp.WaitOne(0)) {
            try {
                using (System.IO.Pipes.NamedPipeServerStream p = new System.IO.Pipes.NamedPipeServerStream(Name, System.IO.Pipes.PipeDirection.InOut, 1, System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous, 256, 1024, rechte())) {
                    IAsyncResult w = p.BeginWaitForConnection(null, null); int g; while ((g = System.Threading.WaitHandle.WaitAny(new[] { w.AsyncWaitHandle, stopp, wach })) == 2) Wieder(); if (g == 1) break; p.EndWaitForConnection(w);
                    if (Erlaubt(p)) Bediene(p); else { Dienst.Log("Tuning: fremdes Programm abgewiesen"); stopp.WaitOne(500); }
                }
            } catch (System.IO.IOException) { } catch (ObjectDisposedException) { } catch (InvalidOperationException) { } catch (Exception f) { Dienst.Log("Tuning: " + f.Message); stopp.WaitOne(2000); }
            if (Scharf) Normal("Verbindung weg");
        }
        Weg(Laeuft); if (verstellt) Normal("Dienst endet");
    }
    // Nur das Overlay aus dem eigenen Programmordner darf verstellen; dort duerfen nur Administratoren schreiben
    static bool Erlaubt(System.IO.Pipes.NamedPipeServerStream p) {
        uint pid; if (!GetNamedPipeClientProcessId(p.SafePipeHandle, out pid)) return false;
        string soll = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "FPS-Overlay.exe"));
        using (System.Diagnostics.Process x = System.Diagnostics.Process.GetProcessById((int)pid)) return string.Equals(x.MainModule.FileName, soll, StringComparison.OrdinalIgnoreCase);
    }
    void Bediene(System.IO.Stream p) {
        byte[] b = new byte[64]; StringBuilder z = new StringBuilder();
        while (true) {
            IAsyncResult w = p.BeginRead(b, 0, b.Length, null, null);
            while (System.Threading.WaitHandle.WaitAny(new[] { w.AsyncWaitHandle, stopp }, 200) != 0) { if (stopp.WaitOne(0)) return; if (wach.WaitOne(0)) Wieder(); if (Scharf && DateTime.UtcNow > frist) Normal("Zeit abgelaufen"); }
            int n = p.EndRead(w); if (n == 0) return; if (Scharf && DateTime.UtcNow > frist) Normal("Zeit abgelaufen");
            for (int i = 0; i < n; i++) {
                if (b[i] != '\n') { if (z.Length >= 40) return; z.Append((char)b[i]); continue; }
                string a; try { a = "ok;" + Befehl(z.ToString().Split(' ')); } catch (Exception f) { karte = null; a = "f;" + f.Message.Replace('\n', ' ').Replace('\r', ' '); }
                z.Clear(); byte[] t = Encoding.UTF8.GetBytes(a + "\n"); p.Write(t, 0, t.Length); p.Flush();
            }
        }
    }
    string Befehl(string[] t) {
        if (karte == null) karte = new GpuKarte(); CultureInfo c = CultureInfo.InvariantCulture;
        switch (t[0]) {
            case "I": return karte.Name.Replace(';', ' ') + ";" + karte.Bus + ";" + karte.WattMin + ";" + karte.WattMax + ";" + karte.WattNormal + ";" + karte.KurveFehlt.Replace(';', ' ');
            case "K": if (karte.Kurve == null) throw new Exception(karte.KurveFehlt); return string.Join(",", karte.Kurve.Stand().Where(x => x[0] >= Grenze.VoltMin).Select(x => x[0].ToString(c) + ":" + (x[1] - x[2]).ToString(c)));
            case "M": Messung m = karte.Miss(); Einstellung e = karte.Jetzt(); return string.Join(";", new[] { m.Kern, m.Speicher, m.Temp, (long)Math.Round(m.Watt), m.Last, e.Kern, e.Speicher, e.Watt, Scharf ? Math.Max(0, (long)Math.Ceiling((frist - DateTime.UtcNow).TotalSeconds)) : -1, m.Volt, e.Volt, e.Plus }.Select(x => x.ToString(c)));
            case "F": int s = int.Parse(t[1], c); if (s < 1 || s > 180) throw new Exception("Frist ungültig."); frist = DateTime.UtcNow.AddSeconds(s); return "";
            case "S": if (!Scharf) throw new Exception("Die Zeit war schon abgelaufen."); Einstellung n = new Einstellung(int.Parse(t[1], c), int.Parse(t[2], c), int.Parse(t[3], c), t.Length > 5 ? int.Parse(t[4], c) : 0, t.Length > 5 ? int.Parse(t[5], c) : 0);
                System.IO.File.WriteAllText(Marke, "x"); Weg(Laeuft); gesetzt = null; verstellt = true; try { karte.Setze(n); } catch (Exception) { Normal("Setzen ging nicht"); throw; } n = karte.Grenzen(n); gesetzt = n; Dienst.Log("Tuning: Kern " + n.Kern + ", Speicher " + n.Speicher + ", " + n.Watt + " W" + (n.Volt > 0 ? ", ab " + n.Volt + " mV +" + n.Plus + " MHz" : "")); return "";
            case "B": if (!Scharf) throw new Exception("Die Zeit war schon abgelaufen."); if (gesetzt != null && System.IO.File.Exists(StartDatei)) SchreibStart(); frist = DateTime.MaxValue; Weg(Marke); return "";
            case "A": if (t.Length > 1 && t[1] == "1") { if (Scharf || gesetzt == null) throw new Exception("Erst Werte ausprobieren und behalten."); SchreibStart(); } else if (t.Length > 1) { Weg(StartDatei); Weg(StartAus); Weg(Laeuft); }
                string[] an = LiesStart(StartDatei), aus = LiesStart(StartAus); return (an != null ? "1;" : aus != null ? "2;" : "0;") + string.Join(";", (an ?? aus ?? new[] { "", "0", "0", "0", "0", "0" }).Skip(1));
            case "N": bool scharf = Scharf; DateTime f = frist; Normal("auf Wunsch"); if (scharf && t.Length > 1) frist = f; Einstellung j = karte == null ? new Einstellung(1, 1, 0) : karte.Jetzt(); if (j.Kern != 0 || j.Speicher != 0 || j.Volt != 0) throw new Exception("Zurücksetzen ging nicht. Ein PC-Neustart stellt alles auf Normal."); return "";
        }
        throw new Exception("Unbekannter Befehl.");
    }
}
