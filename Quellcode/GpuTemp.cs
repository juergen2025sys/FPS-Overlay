// Hotspot und einzelne Speicherchips von NVIDIA-Karten, die NVIDIA selbst nicht mehr herausgibt (RTX 50). Gelesen wird ueber den Sensor-Treiber PawnIO
// mit dem signierten Modul Nvidia.bin (PawnIO.Modules 0.2.12, LGPL 2.1). Das Modul kann nur lesen, es gibt darin keinen Schreibbefehl.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

class GpuTemp : IDisposable {
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string n, uint zugriff, uint teilen, IntPtr s, uint art, uint attr, IntPtr v);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] ein, int en, byte[] aus, int an, out int da, IntPtr o);
    const uint ART = 41394u << 16, LADEN = ART | 0x821 << 2, TUN = ART | 0x841 << 2; const int NAME = 32; public const int Kanaele = 6, Chips = 48;
    readonly SafeFileHandle h; readonly Mutex pci; int bus = -1; public int Bus { get { return bus; } }
    public GpuTemp(byte[] modul) {
        h = CreateFileW(@"\\?\GLOBALROOT\Device\PawnIO", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero); if (h.IsInvalid) throw new IOException("PawnIO nicht erreichbar, Code " + Marshal.GetLastWin32Error()); int n;
        if (!DeviceIoControl(h, LADEN, modul, modul.Length, null, 0, out n, IntPtr.Zero)) { int f = Marshal.GetLastWin32Error(); h.Dispose(); throw new IOException("Modul nicht geladen, Code " + f); }
        try { pci = new Mutex(false, @"Global\Access_PCI"); } catch (UnauthorizedAccessException) { try { pci = Mutex.OpenExisting(@"Global\Access_PCI", System.Security.AccessControl.MutexRights.Synchronize | System.Security.AccessControl.MutexRights.Modify); } catch (Exception) { } }      // denselben Riegel benutzen auch andere Messprogramme
    }
    long[] Frag(string was, int b, int laenge) {
        byte[] ein = new byte[NAME + 24], aus = new byte[laenge * 8]; Encoding.ASCII.GetBytes(was, 0, was.Length, ein, 0); BitConverter.GetBytes((long)b).CopyTo(ein, NAME); int n;
        if (!DeviceIoControl(h, TUN, ein, ein.Length, aus, aus.Length, out n, IntPtr.Zero) || n != aus.Length) return null; long[] w = new long[laenge]; Buffer.BlockCopy(aus, 0, w, 0, n); return w;
    }
    static bool Echt(double t) { return t > -20 && t < 150; }
    // null = gerade besetzt, dann gilt der letzte Wert weiter. Felder ohne Messwert sind null
    public bool Lies(out double?[] kanal, out double?[] chip) {
        kanal = new double?[Kanaele]; chip = new double?[Chips]; bool mein = false; try { mein = pci == null || pci.WaitOne(10); } catch (AbandonedMutexException) { mein = true; } if (!mein) return false;
        try {
            if (bus < 0) for (int b = 0; b < 256 && bus < 0; b++) if (Frag("ioctl_read_thermal_registers", b, Kanaele) != null || Frag("ioctl_read_memory_temperatures", b, Chips + 2) != null) bus = b;      // das Modul prueft selbst, ob dort eine passende NVIDIA-Karte sitzt
            if (bus < 0) return true; long[] w = Frag("ioctl_read_thermal_registers", bus, Kanaele);
            if (w != null) for (int i = 0; i < Kanaele; i++) if ((w[i] & 1L << 30) != 0) { double t = (w[i] & 0xFFFF) / 256.0; if (Echt(t)) kanal[i] = Math.Round(t, 1); }
            w = Frag("ioctl_read_memory_temperatures", bus, Chips + 2); if (w != null && w[1] == Chips) for (int i = 0; i < Chips; i++) { int t = unchecked((int)w[i + 2]); if (t != int.MinValue && Echt(t)) chip[i] = t; }
            return true;
        } finally { if (pci != null) pci.ReleaseMutex(); }
    }
    public void Dispose() { h.Dispose(); if (pci != null) pci.Dispose(); }
}
