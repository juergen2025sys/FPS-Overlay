// GPU-Tuning: was Dienst und Fenster gemeinsam brauchen
class Messung { public uint Kern, Speicher, Temp, Last, Zustand; public double Watt; public int Volt; }
struct Einstellung {
    public int Kern, Speicher, Watt, Volt, Plus;      // Volt (mV) und Plus (MHz) nur beim Undervolting: ab diesem Punkt der Kurve bleibt der Takt gleich. 0 = aus
    public Einstellung(int k, int s, int w, int v = 0, int p = 0) { Kern = k; Speicher = s; Watt = w; Volt = v; Plus = p; }
}
// Feste Obergrenzen, egal was der Treiber sonst erlauben wuerde. Der Dienst prueft sie bei jedem Befehl selbst.
static class Grenze { public const int KernMin = -200, KernMax = 1000, KernAuto = 200, SpeicherMin = -500, SpeicherMax = 2000, SpeicherAuto = 1000, VoltMin = 800, PlusMax = 600; }
