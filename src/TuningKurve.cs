// Spannungskurve der NVIDIA-Karte: zu jeder Spannung gehoert ein Takt. NVIDIA beschreibt diese Aufrufe nicht offiziell.
// Aufbau nachgelesen in LACT (github.com/ilya-zlobintsev/LACT, Pull Request 957) und an einer RTX 5090 mit Treiber 621.47 geprueft.
// Es wird nur der Takt je Spannungspunkt verschoben. Undervolting heisst: ein niedriger Punkt bekommt mehr Takt, alle Punkte darueber werden darauf abgeflacht.
// Die Karte braucht die hoeheren Spannungen dann nicht mehr; hoeher als normal wird die Spannung nie.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

class Kurve {
    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Hole(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F0();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FListe([Out] IntPtr[] g, out int n);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FZahl(IntPtr g, out uint n);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FFeld(IntPtr g, byte[] b);
    const uint INFO = 0x507B4B59, STAND = 0x21537AD4, LESEN = 0x23F1B133, SETZEN = 0x0733E009, SPANNUNG = 0x465F9BCF;
    const int KOPF = 0x44;      // Version (4), Maske (32), Reserve (32)
    readonly IntPtr g; readonly byte[] maske = new byte[32]; readonly List<int> punkte = new List<int>();

    static T F<T>(uint id) { IntPtr p = Hole(id); if (p == IntPtr.Zero) throw new Exception("Dieser Treiber gibt die Spannungskurve nicht heraus."); return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }
    static byte[] Feld(int n) { byte[] b = new byte[n]; BitConverter.GetBytes(1 << 16 | n).CopyTo(b, 0); return b; }

    public Kurve(uint bus) {
        if (IntPtr.Size != 8) throw new Exception("Undervolting braucht ein 64-Bit-Windows.");
        try { F<F0>(0x0150E828)(); } catch (DllNotFoundException) { throw new Exception("Kein NVIDIA-Treiber gefunden."); }
        IntPtr[] l = new IntPtr[64]; int n; if (F<FListe>(0xE5AC921F)(l, out n) != 0 || n < 1) throw new Exception("Keine NVIDIA-Karte gefunden.");
        for (int i = 0; i < n; i++) { uint b; if (F<FZahl>(0x1BE0B8E5)(l[i], out b) == 0 && b == bus) g = l[i]; }
        if (g == IntPtr.Zero) throw new Exception("Die Karte wurde für die Spannungskurve nicht gefunden.");
        byte[] info = Feld(0x182C); for (int i = 4; i < 36; i++) info[i] = 255; if (F<FFeld>(INFO)(g, info) != 0) throw new Exception("Diese Karte oder dieser Treiber gibt die Spannungskurve nicht heraus.");
        Array.Copy(info, 4, maske, 0, 32);
        for (int i = 0; i < 255; i++) if ((maske[i / 8] >> i % 8 & 1) != 0 && BitConverter.ToInt32(info, KOPF + 24 * i) == 0 && info[KOPF + 24 * i + 4] == 1) punkte.Add(i);
        // Passt der Aufbau nicht genau, wird nichts verstellt
        int[][] k = Stand(); bool gut = k.Length >= 40 && k.Any(x => x[0] >= 900) && k[0][0] >= 300 && k[k.Length - 1][0] <= 1400 && k.All(x => x[1] >= 100 && x[1] <= 4500 && Math.Abs(x[2]) <= 1000);
        for (int i = 1; gut && i < k.Length; i++) gut = k[i][0] > k[i - 1][0]; if (!gut) throw new Exception("Die Spannungskurve sieht bei dieser Karte anders aus als erwartet. Zur Sicherheit wird sie nicht verstellt.");
    }
    byte[] Lies(uint id, int n) { byte[] b = Feld(n); Array.Copy(maske, 0, b, 4, 32); int r = F<FFeld>(id)(g, b); if (r != 0) throw new Exception("Spannungskurve lesen: NVIDIA-Fehler " + r + "."); return b; }
    // je Punkt: Spannung in mV, jetziger Takt in MHz, Versatz in MHz
    public int[][] Stand() { byte[] s = Lies(STAND, 0x1C28), c = Lies(LESEN, 0x2420); return punkte.Select(i => new[] { BitConverter.ToInt32(s, KOPF + 28 * i + 8) / 1000, BitConverter.ToInt32(s, KOPF + 28 * i + 4) / 1000, BitConverter.ToInt32(c, KOPF + 36 * i + 20) / 1000 }).ToArray(); }
    public int Volt() { byte[] b = Feld(0x4C); return F<FFeld>(SPANNUNG)(g, b) == 0 ? BitConverter.ToInt32(b, 0x28) / 1000 : 0; }

    // Undervolting ist an, wenn unten kein Versatz steht, weiter oben aber schon (ein normaler Kerntakt-Versatz gilt fuer alle Punkte)
    public bool Jetzt(out int volt, out int plus) { int[][] k = Stand(); volt = plus = 0; if (k[0][2] != 0) return false; int[] p = k.FirstOrDefault(x => x[2] != 0); if (p == null) return false; volt = p[0]; plus = p[2]; return true; }

    void Schreib(int[] versatz) {
        byte[] c = Lies(LESEN, 0x2420); Array.Clear(c, 4, 32);
        for (int j = 0; j < punkte.Count; j++) { int i = punkte[j]; c[4 + i / 8] |= (byte)(1 << i % 8); BitConverter.GetBytes(versatz[j] * 1000).CopyTo(c, KOPF + 36 * i + 20); }
        int r = F<FFeld>(SETZEN)(g, c); if (r != 0) throw new Exception("Spannungskurve setzen: " + (r == -137 ? "Administrator-Rechte fehlen." : "NVIDIA-Fehler " + r + "."));
        int[][] k = Stand(); for (int j = 0; j < k.Length; j++) if (k[j][2] != versatz[j]) throw new Exception("Der Treiber hat die Spannungskurve nicht übernommen.");
    }
    public void Setze(int volt, int plus) {
        if (volt < Grenze.VoltMin || plus < 1 || plus > Grenze.PlusMax) throw new Exception("Undervolting-Werte außerhalb der Grenzen.");
        int[][] k = Stand(); int z = Array.FindIndex(k, x => x[0] == volt); if (z < 1 || z > k.Length - 3) throw new Exception("Diesen Spannungspunkt gibt es bei dieser Karte nicht.");
        int ziel = k[z][1] - k[z][2] + plus; int[] v = new int[k.Length]; for (int j = z; j < k.Length; j++) { v[j] = j == z ? plus : ziel - (k[j][1] - k[j][2]); if (v[j] > plus || v[j] < -1000) throw new Exception("Undervolting-Werte passen nicht zur Kurve dieser Karte."); }
        Schreib(v);
    }
    public void Normal() { int a, b; if (Jetzt(out a, out b)) Schreib(new int[punkte.Count]); }
}
