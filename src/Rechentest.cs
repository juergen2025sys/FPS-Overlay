// Belastet die Karte und prueft jedes Ergebnis nach. Laeuft ueber OpenCL, das der NVIDIA-Treiber mitbringt.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]     // DLLs nur aus System32

class Testergebnis { public long Fehler; public int Runden; public double GBs, Rate; }        // Rate = Rechenleistung, nur zum Vergleichen

class Rechentest : ITest {
    const string CL = "OpenCL.dll";
    [DllImport(CL)] static extern int clGetPlatformIDs(uint n, IntPtr[] p, out uint z);
    [DllImport(CL)] static extern int clGetPlatformInfo(IntPtr p, uint was, IntPtr n, byte[] t, IntPtr z);
    [DllImport(CL)] static extern int clGetDeviceIDs(IntPtr p, ulong art, uint n, IntPtr[] d, out uint z);
    [DllImport(CL)] static extern int clGetDeviceInfo(IntPtr d, uint was, IntPtr n, out uint t, IntPtr z);
    [DllImport(CL)] static extern IntPtr clCreateContext(IntPtr e, uint n, IntPtr[] d, IntPtr f, IntPtr u, out int r);
    [DllImport(CL)] static extern IntPtr clCreateCommandQueue(IntPtr c, IntPtr d, ulong e, out int r);
    [DllImport(CL)] static extern IntPtr clCreateBuffer(IntPtr c, ulong f, IntPtr n, IntPtr h, out int r);
    [DllImport(CL)] static extern IntPtr clCreateProgramWithSource(IntPtr c, uint n, string[] s, IntPtr l, out int r);
    [DllImport(CL)] static extern int clBuildProgram(IntPtr p, uint n, IntPtr[] d, string o, IntPtr f, IntPtr u);
    [DllImport(CL)] static extern IntPtr clCreateKernel(IntPtr p, string n, out int r);
    [DllImport(CL)] static extern int clSetKernelArg(IntPtr k, uint i, IntPtr n, ref IntPtr v);
    [DllImport(CL)] static extern int clSetKernelArg(IntPtr k, uint i, IntPtr n, ref uint v);
    [DllImport(CL)] static extern int clEnqueueNDRangeKernel(IntPtr q, IntPtr k, uint d, IntPtr o, IntPtr[] g, IntPtr l, uint n, IntPtr w, IntPtr e);
    [DllImport(CL)] static extern int clEnqueueReadBuffer(IntPtr q, IntPtr b, uint warte, IntPtr o, IntPtr n, int[] z, uint a, IntPtr w, IntPtr e);
    [DllImport(CL)] static extern int clEnqueueWriteBuffer(IntPtr q, IntPtr b, uint warte, IntPtr o, IntPtr n, int[] z, uint a, IntPtr w, IntPtr e);
    [DllImport(CL)] static extern int clFinish(IntPtr q);
    [DllImport(CL)] static extern int clReleaseMemObject(IntPtr b);
    [DllImport(CL)] static extern int clReleaseCommandQueue(IntPtr q);
    [DllImport(CL)] static extern int clReleaseContext(IntPtr c);

    const string QUELLE = @"
kernel void rechne(global uint4* aus, uint runden) {
  uint i = (uint)get_global_id(0); uint4 h = (uint4)(i, i ^ 0x9E3779B9u, i * 31u + 7u, ~i);
  float4 x = convert_float4(h & 0xFFFFu) / 65536.0f, y = x.wzyx * 0.5f + 0.25f;
  for (uint n = 0; n < runden; n++) {
    h = rotate(h * 1664525u + 1013904223u, (uint4)(7, 11, 13, 17)) ^ h.yzwx;
    x = mad(x, y, 0.37f); y = mad(y, 0.61f, x * 0.23f); x = x - floor(x);
    x = mad(x, x.yzwx, y * 0.11f); y = y - floor(y);
  }
  aus[i] = h ^ as_uint4(x) ^ as_uint4(y);
}
kernel void vergleiche(global const uint4* a, global const uint4* soll, global int* fehler) {
  size_t i = get_global_id(0); if (any(a[i] != soll[i])) atomic_inc(fehler);
}
kernel void fuelle(global uint4* a, uint s) { uint i = (uint)get_global_id(0); a[i] = (uint4)(i ^ s, i * 2654435761u + s, ~i ^ s, i + s); }
kernel void kopiere(global const uint4* a, global uint4* b) { size_t i = get_global_id(0); b[i] = a[i]; }
kernel void pruefe(global const uint4* a, uint s, global int* fehler) {
  uint i = (uint)get_global_id(0); if (any(a[i] != (uint4)(i ^ s, i * 2654435761u + s, ~i ^ s, i + s))) atomic_inc(fehler);
}";
    const int FELD = 1 << 20;               // Rechenfeld, 16 MB
    const int BLOCK = 1 << 25;              // Speicherfeld, 512 MB, zweimal
    IntPtr c, q, a, soll, m1, m2, zaehler, kRechne, kVergl, kFuelle, kKopiere, kPruefe;
    uint runden = 2000;

    static void P(int r, string was) { if (r != 0) throw new Exception("Rechentest: " + was + " (Fehler " + r + ")"); }

    public Rechentest(uint bus) {
        try { Aufbau(bus); } catch { Dispose(); throw; }
    }
    void Aufbau(uint bus) {
        uint n; int r; IntPtr[] ps = new IntPtr[8]; IntPtr d = IntPtr.Zero;
        P(clGetPlatformIDs(8, ps, out n), "OpenCL nicht verfügbar");
        for (uint i = 0; i < n && i < 8 && d == IntPtr.Zero; i++) {
            byte[] t = new byte[128]; clGetPlatformInfo(ps[i], 0x0902, (IntPtr)128, t, IntPtr.Zero); if (Encoding.ASCII.GetString(t).IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) continue;
            IntPtr[] ds = new IntPtr[8]; uint z; if (clGetDeviceIDs(ps[i], 4, 8, ds, out z) != 0) continue;
            for (uint j = 0; j < z && j < 8; j++) { uint b; if (clGetDeviceInfo(ds[j], 0x4008, (IntPtr)4, out b, IntPtr.Zero) == 0 && b == bus) d = ds[j]; }
        }
        if (d == IntPtr.Zero) throw new Exception("Rechentest: Die Karte wurde in OpenCL nicht gefunden.");
        IntPtr[] dd = { d };
        c = clCreateContext(IntPtr.Zero, 1, dd, IntPtr.Zero, IntPtr.Zero, out r); P(r, "Aufbau"); q = clCreateCommandQueue(c, d, 0, out r); P(r, "Aufbau");
        IntPtr p = clCreateProgramWithSource(c, 1, new[] { QUELLE }, IntPtr.Zero, out r); P(r, "Aufbau"); P(clBuildProgram(p, 1, dd, "", IntPtr.Zero, IntPtr.Zero), "Übersetzen");
        kRechne = K(p, "rechne"); kVergl = K(p, "vergleiche"); kFuelle = K(p, "fuelle"); kKopiere = K(p, "kopiere"); kPruefe = K(p, "pruefe");
        a = B(FELD * 16L); soll = B(FELD * 16L); m1 = B(BLOCK * 16L); m2 = B(BLOCK * 16L); zaehler = B(4);
        // Laenge so einstellen, dass ein Durchgang rund 40 ms dauert: weit weg vom 2-Sekunden-Limit von Windows
        Rechne(a); clFinish(q);
        for (int i = 0; i < 6; i++) { Stopwatch u = Stopwatch.StartNew(); Rechne(a); P(clFinish(q), "Rechnen"); double ms = u.Elapsed.TotalMilliseconds; if (ms > 30 && ms < 55) break; runden = (uint)Math.Max(200, Math.Min(400000, runden * Math.Max(.2, Math.Min(8, 40 / Math.Max(ms, .5))))); }
        Rechne(soll); P(clFinish(q), "Rechnen");
    }
    IntPtr K(IntPtr p, string n) { int r; IntPtr k = clCreateKernel(p, n, out r); P(r, n); return k; }
    IntPtr B(long n) { int r; IntPtr b = clCreateBuffer(c, 1, (IntPtr)n, IntPtr.Zero, out r); P(r, "Grafikspeicher belegen"); return b; }
    static void A(IntPtr k, uint i, IntPtr v) { P(clSetKernelArg(k, i, (IntPtr)IntPtr.Size, ref v), "Parameter"); }
    static void A(IntPtr k, uint i, uint v) { P(clSetKernelArg(k, i, (IntPtr)4, ref v), "Parameter"); }
    void L(IntPtr k, int n) { P(clEnqueueNDRangeKernel(q, k, 1, IntPtr.Zero, new[] { (IntPtr)n }, IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero), "Starten"); }
    void Rechne(IntPtr ziel) { A(kRechne, 0, ziel); A(kRechne, 1, runden); L(kRechne, FELD); }

    // Jede Runde: rechnen und mit dem Ergebnis bei Normalwerten vergleichen, dazu 512 MB schreiben, kopieren und pruefen
    public Testergebnis Lauf(double sekunden, Func<bool> abbruch) {
        Testergebnis t = new Testergebnis(); double zeit = 0, menge = 0; Stopwatch ges = Stopwatch.StartNew(); int[] null1 = { 0 }, f = new int[1]; List<double> raten = new List<double>();
        P(clEnqueueWriteBuffer(q, zaehler, 1, IntPtr.Zero, (IntPtr)4, null1, 0, IntPtr.Zero, IntPtr.Zero), "Schreiben");
        while (ges.Elapsed.TotalSeconds < sekunden && !abbruch()) {
            Stopwatch v = Stopwatch.StartNew(); for (int i = 0; i < 6; i++) { Rechne(a); A(kVergl, 0, a); A(kVergl, 1, soll); A(kVergl, 2, zaehler); L(kVergl, FELD); P(clFinish(q), "Rechnen"); } if (ges.Elapsed.TotalSeconds > sekunden / 2) raten.Add(6.0 * runden / v.Elapsed.TotalSeconds);     // erst wenn die Karte warm ist
            uint s = (uint)(t.Runden * 7919 + 13); A(kFuelle, 0, m1); A(kFuelle, 1, s); L(kFuelle, BLOCK); P(clFinish(q), "Speicher");
            Stopwatch u = Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) { bool h = i % 2 == 0; A(kKopiere, 0, h ? m1 : m2); A(kKopiere, 1, h ? m2 : m1); L(kKopiere, BLOCK); }
            P(clFinish(q), "Speicher"); zeit += u.Elapsed.TotalSeconds; menge += 10 * 2.0 * BLOCK * 16;
            A(kPruefe, 0, m1); A(kPruefe, 1, s); A(kPruefe, 2, zaehler); L(kPruefe, BLOCK); A(kPruefe, 0, m2); L(kPruefe, BLOCK);
            P(clEnqueueReadBuffer(q, zaehler, 1, IntPtr.Zero, (IntPtr)4, f, 0, IntPtr.Zero, IntPtr.Zero), "Lesen");
            t.Runden++; t.Fehler = f[0]; if (f[0] != 0) break;
        }
        t.Rate = raten.Count > 0 ? raten.OrderByDescending(x => x).Take(3).Average() : 0;      // die schnellsten Runden: andere Programme bremsen nur, sie machen nie schneller
         t.GBs = zeit > 0 ? menge / zeit / 1e9 : 0; return t;
    }

    public void Dispose() {
        foreach (IntPtr b in new[] { a, soll, m1, m2, zaehler }) if (b != IntPtr.Zero) clReleaseMemObject(b);
        a = soll = m1 = m2 = zaehler = IntPtr.Zero;
        if (q != IntPtr.Zero) clReleaseCommandQueue(q); if (c != IntPtr.Zero) clReleaseContext(c); q = c = IntPtr.Zero;
    }
}
