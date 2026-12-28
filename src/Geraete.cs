// FPS-Overlay: Angaben zu Grafikkarte, Prozessor, Mainboard und Arbeitsspeicher. Nur lesen: Windows, Registrierung und bei NVIDIA die offizielle Schnittstelle NVML
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

class Karteninfo { public string Name = "", Chip = "", Bauart = "", Marke = "", Kennung = "", Bios = "", Treiber = "", TreiberDatum = "", Pcie = "", Bar = "", Bild = ""; public double Speicher, WattNormal; public int Bus, Kerne, TaktMax, SpeicherMax, TempBremse; public int Nr = -1; public uint Knoten; }      // Nr: Nummer bei NVML, Speicher in GB
class Kartenlage { public string Pcie = "", Stufe = "", Grund = "", Treiber = ""; public double Grenze; }
class Riegel { public string Platz = "", Name = "", Art = ""; public double Gb, Volt; public int Tempo, TempoMax; }
class Rechner { public string Cpu = "", Code = "", Fertigung = "", Sockel = "", Familie = "", Mikrocode = "", Befehle = "", Virtuell = "", Brett = "", Bios = ""; public int Kerne, Threads, Grundtakt, L1, L2, L3; public List<Riegel> Ram = new List<Riegel>(); public List<Karteninfo> Karten = new List<Karteninfo>(); }

static class Geraete {
    // ---------- NVML ----------
    [StructLayout(LayoutKind.Sequential)] struct Drei { public ulong A, B, C; }
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCount_v2(out uint n);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetName(IntPtr h, byte[] t, uint n);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetVbiosVersion(IntPtr h, byte[] t, uint n);
    [DllImport("nvml.dll")] static extern int nvmlSystemGetDriverVersion(byte[] t, uint n);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr h, out Drei m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetBAR1MemoryInfo(IntPtr h, out Drei m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryBusWidth(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetNumGpuCores(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetArchitecture(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxPcieLinkGeneration(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxPcieLinkWidth(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrPcieLinkGeneration(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxClockInfo(IntPtr h, int art, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerManagementLimit(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperatureThreshold(IntPtr h, int art, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPerformanceState(IntPtr h, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr h, out ulong v);
    delegate int Lese(out uint v);
    // 0, wenn Karte oder Treiber den Wert nicht kennen
    static int Zahl(Lese f) { try { uint v; return f(out v) == 0 && v < int.MaxValue ? (int)v : 0; } catch (EntryPointNotFoundException) { return 0; } }
    static string Text(Func<byte[], int> f) { byte[] b = new byte[96]; try { return f(b) == 0 ? Encoding.ASCII.GetString(b).Split('\0')[0].Trim() : ""; } catch (EntryPointNotFoundException) { return ""; } }
    static readonly List<IntPtr> griffe = new List<IntPtr>();
    static void Nvml(List<Karteninfo> l) {
        try {
            uint n; if (nvmlInit_v2() != 0 || nvmlDeviceGetCount_v2(out n) != 0) return; griffe.Clear(); string treiber = Text(b => nvmlSystemGetDriverVersion(b, 80)); string[] arten = { "", "", "Kepler", "Maxwell", "Pascal", "Volta", "Turing", "Ampere", "Ada Lovelace", "Hopper", "Blackwell" };
            for (uint i = 0; i < n; i++) {
                IntPtr h; if (nvmlDeviceGetHandleByIndex_v2(i, out h) != 0) { griffe.Add(IntPtr.Zero); continue; } griffe.Add(h); string name = Text(b => nvmlDeviceGetName(h, b, 96)); Karteninfo k = l.FirstOrDefault(x => x.Nr < 0 && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)); if (k == null) continue;
                k.Nr = (int)i; string bios = Text(b => nvmlDeviceGetVbiosVersion(h, b, 32)); if (bios != "") k.Bios = bios.ToUpperInvariant(); if (treiber != "") k.Treiber = treiber; Drei m; if (nvmlDeviceGetMemoryInfo(h, out m) == 0) k.Speicher = m.A / 1073741824.0;
                k.Bus = Zahl((out uint v) => nvmlDeviceGetMemoryBusWidth(h, out v)); k.Kerne = Zahl((out uint v) => nvmlDeviceGetNumGpuCores(h, out v)); int art = Zahl((out uint v) => nvmlDeviceGetArchitecture(h, out v)); if (art > 1 && art < arten.Length) k.Bauart = arten[art];
                int g = Zahl((out uint v) => nvmlDeviceGetMaxPcieLinkGeneration(h, out v)), w = Zahl((out uint v) => nvmlDeviceGetMaxPcieLinkWidth(h, out v)); if (g > 0 && w > 0) k.Pcie = Pcie(w, g);
                k.TaktMax = Zahl((out uint v) => nvmlDeviceGetMaxClockInfo(h, 0, out v)); k.SpeicherMax = Zahl((out uint v) => nvmlDeviceGetMaxClockInfo(h, 2, out v)); k.WattNormal = Zahl((out uint v) => nvmlDeviceGetPowerManagementDefaultLimit(h, out v)) / 1000.0; k.TempBremse = Zahl((out uint v) => nvmlDeviceGetTemperatureThreshold(h, 3, out v));
                try { if (nvmlDeviceGetBAR1MemoryInfo(h, out m) == 0 && m.A > 0 && k.Speicher > 0) k.Bar = m.A / 1073741824.0 >= k.Speicher * .9 ? "an" : "aus"; } catch (EntryPointNotFoundException) { }
            }
        } catch (DllNotFoundException) { } catch (BadImageFormatException) { } catch (EntryPointNotFoundException) { }
    }
    static string Pcie(int breit, int stand) => "PCIe " + stand + ".0 x" + breit;
    static string Grund(ulong g) {
        if ((g & 0x68) != 0) return "Temperatur"; if ((g & 0x84) != 0) return "Leistungsgrenze"; if ((g & 0x200) != 0) return "Grenze der Karte"; if ((g & 0x400) != 0) return "Spannungsgrenze"; if ((g & 0x112) != 0) return "Takt-Einstellung"; return (g & 1) != 0 ? "Leerlauf" : g == 0 ? "nichts" : "";
    }

    // ---------- laufende Angaben: eigener Faden, liest nur, solange eine Seite danach fragt ----------
    static volatile Karteninfo gefragt; static int zuletzt = Environment.TickCount - 100000; static Thread faden; static volatile Kartenlage lage; static volatile Karteninfo lageVon;
    public static Kartenlage Jetzt(Karteninfo k) { gefragt = k; zuletzt = Environment.TickCount; if (faden == null) { faden = new Thread(Lauf) { IsBackground = true, Name = "Karte", Priority = ThreadPriority.BelowNormal }; faden.Start(); } return lageVon == k ? lage : null; }
    static void Lauf() {
        while (true) {
            Karteninfo k = gefragt; if (k != null && Environment.TickCount - zuletzt < 3000) try { Kartenlage n = Lies(k); lage = n; lageVon = k; } catch (EntryPointNotFoundException) { } catch (DllNotFoundException) { }
            Thread.Sleep(1000);
        }
    }
    static Kartenlage Lies(Karteninfo k) {
        Kartenlage r = new Kartenlage(); if (k.Nr < 0 || k.Nr >= griffe.Count || griffe[k.Nr] == IntPtr.Zero) { int b0 = Knotenwert(k.Knoten, 10), g0 = Knotenwert(k.Knoten, 9); if (b0 > 0 && g0 > 0) r.Pcie = Pcie(b0, g0); return r; }
        IntPtr h = griffe[k.Nr]; int g = Zahl((out uint v) => nvmlDeviceGetCurrPcieLinkGeneration(h, out v)), w = Zahl((out uint v) => nvmlDeviceGetCurrPcieLinkWidth(h, out v)); if (g > 0 && w > 0) r.Pcie = Pcie(w, g); uint p; if (nvmlDeviceGetPerformanceState(h, out p) == 0 && p < 16) r.Stufe = "P" + p;
        r.Grenze = Zahl((out uint v) => nvmlDeviceGetPowerManagementLimit(h, out v)) / 1000.0; ulong u; try { if (nvmlDeviceGetCurrentClocksThrottleReasons(h, out u) == 0) r.Grund = Grund(u); } catch (EntryPointNotFoundException) { } return r;
    }

    // ---------- PCIe-Angaben von Windows, fuer jeden Hersteller ----------
    [StructLayout(LayoutKind.Sequential)] struct Schluessel { public Guid G; public uint Nr; }
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint knoten, string id, uint f);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint knoten, ref Schluessel k, out uint art, byte[] b, ref uint n, uint f);
    // 9, 10: Tempo und Breite jetzt, 11, 12: hoechstens (DEVPKEY_PciDevice_*)
    static int Knotenwert(uint knoten, uint nr) { if (knoten == 0) return 0; Schluessel k = new Schluessel { G = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62"), Nr = nr }; uint art, n = 4; byte[] b = new byte[4]; return CM_Get_DevNode_PropertyW(knoten, ref k, out art, b, ref n, 0) == 0 && art == 7 ? BitConverter.ToInt32(b, 0) : 0; }

    // ---------- einmal lesen ----------
    static volatile Rechner da; static int gestartet; public static Rechner Da { get { if (Interlocked.Exchange(ref gestartet, 1) == 0) new Thread(() => { Rechner r = new Rechner(); Versuche(() => LiesNamen()); Versuche(() => Prozessor(r)); Versuche(() => Brett(r)); Versuche(() => Ram(r)); Versuche(() => Karten(r)); da = r; }) { IsBackground = true, Name = "Geraete" }.Start(); return da; } }
    static void Versuche(Action a) { try { a(); } catch (Exception) { } }       // WMI kann auf fremden PCs vieles werfen; dann fehlt nur dieser Teil
    static IEnumerable<ManagementBaseObject> Wmi(string s) { using (ManagementObjectSearcher m = new ManagementObjectSearcher(s)) foreach (ManagementBaseObject o in m.Get()) yield return o; }
    static string T(object o) => Regex.Replace(Convert.ToString(o, CultureInfo.InvariantCulture) ?? "", @"\s+", " ").Trim();
    static int I(object o) { try { return o == null ? 0 : Convert.ToInt32(o, CultureInfo.InvariantCulture); } catch (OverflowException) { return 0; } catch (FormatException) { return 0; } }
    static string Tag(string wmi) { DateTime t; return wmi.Length >= 8 && DateTime.TryParseExact(wmi.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? Spr.Datum(t) : ""; }
    static readonly Dictionary<string, string> chips = new Dictionary<string, string>(); static readonly List<string[]> cpus = new List<string[]>();
    static void LiesNamen() { using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Chips.txt")) using (StreamReader r = new StreamReader(s, Encoding.UTF8)) { string z; while ((z = r.ReadLine()) != null) { string[] t = z.Split('\t'); if (t[0] == "G") chips[t[1] + ":" + t[2]] = t[3]; else if (t[0] == "C") cpus.Add(t); } } }
    // Codename: Familie und Modell muessen passen, dann gewinnt das genaueste Namensmuster (# = Ziffer)
    public static string[] Codename(string marke, int familie, int modell, string name) {
        string[] best = null; foreach (string[] t in cpus) { if (t[1] != marke || t[2] != familie.ToString() || t[3] != modell.ToString()) continue; string m = Regex.Replace(Regex.Replace(t[4], @"[.*+?()|{}^$\\]", @"\$0"), "#", "[0-9]"); if (Regex.IsMatch(name, m) && (best == null || int.Parse(t[7]) > int.Parse(best[7]))) best = t; }
        return best == null ? new[] { "", "" } : new[] { best[5], best[6] };
    }
    [DllImport("kernel32.dll")] static extern bool IsProcessorFeaturePresent(int f);
    static void Prozessor(Rechner r) {
        foreach (ManagementBaseObject o in Wmi("SELECT Name, Description, Manufacturer, SocketDesignation, NumberOfCores, NumberOfLogicalProcessors, L2CacheSize, L3CacheSize, MaxClockSpeed, VirtualizationFirmwareEnabled FROM Win32_Processor")) {
            r.Cpu = T(o["Name"]); r.Sockel = T(o["SocketDesignation"]); r.Kerne += I(o["NumberOfCores"]); r.Threads += I(o["NumberOfLogicalProcessors"]); r.L2 = I(o["L2CacheSize"]); r.L3 = I(o["L3CacheSize"]); r.Grundtakt = I(o["MaxClockSpeed"]); r.Virtuell = o["VirtualizationFirmwareEnabled"] is bool && (bool)o["VirtualizationFirmwareEnabled"] ? "an" : "aus";
            Match m = Regex.Match(T(o["Description"]), @"Family (\d+) Model (\d+) Stepping (\d+)"); if (m.Success) { r.Familie = m.Groups[1].Value + " / " + m.Groups[2].Value + " / " + m.Groups[3].Value; string[] c = Codename(T(o["Manufacturer"]) == "AuthenticAMD" ? "A" : "I", int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), r.Cpu); r.Code = c[0]; r.Fertigung = c[1]; }
        }
        if (r.Virtuell == "aus") foreach (ManagementBaseObject o in Wmi("SELECT HypervisorPresent FROM Win32_ComputerSystem")) if (o["HypervisorPresent"] is bool && (bool)o["HypervisorPresent"]) r.Virtuell = "an";       // laeuft Hyper-V schon, meldet Windows das Erste falsch
        foreach (ManagementBaseObject o in Wmi("SELECT Level, InstalledSize FROM Win32_CacheMemory")) if (I(o["Level"]) == 3) r.L1 += I(o["InstalledSize"]);       // Level 3 = L1 bei WMI
        byte[] u = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "Update Revision", null) as byte[]; if (u != null && u.Length >= 4) { uint w = u.Length >= 8 ? BitConverter.ToUInt32(u, 4) : 0; if (w == 0) w = BitConverter.ToUInt32(u, 0); if (w != 0) r.Mikrocode = "0x" + w.ToString("X8"); }
        r.Befehle = string.Join(", ", new[] { new { N = "SSE2", F = 10 }, new { N = "SSE3", F = 13 }, new { N = "SSSE3", F = 36 }, new { N = "SSE4.1", F = 37 }, new { N = "SSE4.2", F = 38 }, new { N = "AVX", F = 39 }, new { N = "AVX2", F = 40 }, new { N = "AVX-512", F = 41 } }.Where(x => IsProcessorFeaturePresent(x.F)).Select(x => x.N));
    }
    static void Brett(Rechner r) {
        foreach (ManagementBaseObject o in Wmi("SELECT Manufacturer, Product FROM Win32_BaseBoard")) r.Brett = (Kurz(T(o["Manufacturer"])) + " " + T(o["Product"])).Trim();
        foreach (ManagementBaseObject o in Wmi("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS")) { string t = Tag(T(o["ReleaseDate"])); r.Bios = T(o["SMBIOSBIOSVersion"]) + (t == "" ? "" : " (" + t + ")"); }
    }
    static string Kurz(string h) => h.StartsWith("Micro-Star") ? "MSI" : h.StartsWith("ASUSTeK") ? "ASUS" : h.StartsWith("Gigabyte") ? "Gigabyte" : Regex.Replace(h, @",? (Inc|Ltd|Corporation|Corp|Co|COMPUTER)\b\.?.*$", "", RegexOptions.IgnoreCase);
    static void Ram(Rechner r) {
        Dictionary<int, string> arten = new Dictionary<int, string> { { 24, "DDR3" }, { 26, "DDR4" }, { 27, "LPDDR" }, { 28, "LPDDR2" }, { 29, "LPDDR3" }, { 30, "LPDDR4" }, { 34, "DDR5" }, { 35, "LPDDR5" } };
        foreach (ManagementBaseObject o in Wmi("SELECT Manufacturer, PartNumber, Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, DeviceLocator, ConfiguredVoltage FROM Win32_PhysicalMemory")) {
            string h = T(o["Manufacturer"]), a; if (h == "Unknown" || Regex.IsMatch(h, "^[0-9A-Fa-fx]*$")) h = ""; if (!arten.TryGetValue(I(o["SMBIOSMemoryType"]), out a)) a = "";
            r.Ram.Add(new Riegel { Platz = T(o["DeviceLocator"]), Name = (h + " " + T(o["PartNumber"])).Trim(), Art = a, Gb = Convert.ToDouble(o["Capacity"] ?? 0, CultureInfo.InvariantCulture) / 1073741824, Tempo = I(o["ConfiguredClockSpeed"]), TempoMax = I(o["Speed"]), Volt = I(o["ConfiguredVoltage"]) / 1000.0 });
        }
    }
    static readonly Dictionary<string, string> marken = new Dictionary<string, string> { { "1043", "ASUS" }, { "1458", "Gigabyte" }, { "1462", "MSI" }, { "3842", "EVGA" }, { "19da", "ZOTAC" }, { "1569", "Palit" }, { "10b0", "Gainward" }, { "196e", "PNY" }, { "1da2", "Sapphire" }, { "174b", "Sapphire" }, { "148c", "PowerColor" }, { "1682", "XFX" }, { "1eae", "XFX" }, { "1849", "ASRock" }, { "1b4c", "GALAX / KFA2" }, { "7377", "Colorful" }, { "10de", "NVIDIA" }, { "1002", "AMD" }, { "8086", "Intel" }, { "1028", "Dell" }, { "103c", "HP" }, { "17aa", "Lenovo" }, { "1025", "Acer" } };
    static void Karten(Rechner r) {
        foreach (ManagementBaseObject o in Wmi("SELECT Name, PNPDeviceID, DriverVersion, DriverDate, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController")) {
            string id = T(o["PNPDeviceID"]); Match m = Regex.Match(id, @"^PCI\\VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})(?:&SUBSYS_([0-9A-F]{4})([0-9A-F]{4}))?(?:&REV_([0-9A-F]{2}))?", RegexOptions.IgnoreCase); if (!m.Success) continue;       // virtuelle Anzeigen weglassen
            Karteninfo k = new Karteninfo { Name = T(o["Name"]), Treiber = T(o["DriverVersion"]), TreiberDatum = Tag(T(o["DriverDate"])), Kennung = (m.Groups[1].Value + " " + m.Groups[2].Value).ToUpperInvariant() + (m.Groups[5].Success ? ", Rev. " + m.Groups[5].Value.ToUpperInvariant() : "") }; string s; if (chips.TryGetValue((m.Groups[1].Value + ":" + m.Groups[2].Value).ToLowerInvariant(), out s)) k.Chip = s; if (marken.TryGetValue(m.Groups[4].Value.ToLowerInvariant(), out s)) k.Marke = s;
            int b = I(o["CurrentHorizontalResolution"]); if (b > 0) k.Bild = b + " x " + I(o["CurrentVerticalResolution"]) + ", " + I(o["CurrentRefreshRate"]) + " Hz";
            uint knoten; if (CM_Locate_DevNodeW(out knoten, id, 0) == 0) { k.Knoten = knoten; int w = Knotenwert(knoten, 12), g = Knotenwert(knoten, 11); if (w > 0 && g > 0) k.Pcie = Pcie(w, g); }
            string fach = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Enum\" + id, "Driver", null) as string;
            if (fach != null) { string wo = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Class\" + fach; object g = Registry.GetValue(wo, "HardwareInformation.qwMemorySize", null), v = Registry.GetValue(wo, "HardwareInformation.BiosString", null); if (g is long) k.Speicher = (long)g / 1073741824.0; string t = v is byte[] ? Encoding.Unicode.GetString((byte[])v).Split('\0')[0] : v as string ?? ""; k.Bios = Regex.Replace(t, "^Version ?", "").Trim(); }
            r.Karten.Add(k);
        }
        Nvml(r.Karten);
    }
}
