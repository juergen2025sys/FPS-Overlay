// FPS-Overlay: Sprachen. Der deutsche Text ist der Schluessel, die Uebersetzungen stehen in Sprachen.txt; fehlt eine, bleibt der deutsche Text stehen
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

static class Spr {
    public static readonly string[] Codes = { "de", "en", "fr", "es", "it", "tr" }, Namen = { "Deutsch", "English", "Français", "Español", "Italiano", "Türkçe" };
    static readonly string[] fest = { "de-DE", "en-GB", "fr-FR", "es-ES", "it-IT", "tr-TR" };
    static readonly CultureInfo windows = CultureInfo.CurrentCulture;
    public static string Code = "de"; public static CultureInfo Kultur = CultureInfo.GetCultureInfo("de-DE"); public static Action<string> Fehlt;        // Fehlt: nur fuer die Pruefung
    public class Muster { public Regex R; public string Nach, Von; public int Laenge; }
    static Dictionary<string, string> genau = new Dictionary<string, string>(); static List<Muster> muster = new List<Muster>(); static ConcurrentDictionary<string, string> merk = new ConcurrentDictionary<string, string>();

    // wahl: Kuerzel aus Codes oder "" fuer die Sprache von Windows
    public static void Setze(string wahl) {
        string c = Codes.Contains(wahl) ? wahl : CultureInfo.InstalledUICulture.TwoLetterISOLanguageName; if (!Codes.Contains(wahl) && Codes.Contains(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)) c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; if (!Codes.Contains(c)) c = "en"; int nr = Array.IndexOf(Codes, c);
        string kurz = windows.DateTimeFormat.ShortDatePattern; bool passt = windows.TwoLetterISOLanguageName == c; Kultur = passt && c != "de" && (kurz.StartsWith("d") || kurz.StartsWith("M")) ? windows : CultureInfo.GetCultureInfo(fest[nr]);
        CultureInfo k = passt || wahl == "" ? windows : Kultur; Thread.CurrentThread.CurrentCulture = k; CultureInfo.DefaultThreadCurrentCulture = k;
        Dictionary<string, string> g = new Dictionary<string, string>(); List<Muster> m = new List<Muster>();
        if (nr > 0) using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Sprachen.txt")) using (StreamReader r = new StreamReader(s, Encoding.UTF8)) {
            string z; while ((z = r.ReadLine()) != null) {
                if (z == "" || z[0] == '#') continue; string[] t = z.Split('\t'); if (t.Length <= nr || t[nr] == "") continue; string de = t[0].Replace("\\n", "\n"), x = t[nr].Replace("\\n", "\n");
                if (!de.Contains("{0}")) { g[de] = x; continue; } m.Add(new Muster { Von = de, Nach = x, Laenge = Regex.Replace(de, @"\{\d\}", "").Length, R = new Regex("^" + Regex.Replace(Regex.Escape(de), @"\\\{\d}", "(.+?)") + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant) });
            }
        }
        genau = g; muster = m.OrderByDescending(x => x.Laenge).ToList(); merk = new ConcurrentDictionary<string, string>(); Code = c;
    }
    public static IEnumerable<KeyValuePair<string, string>> Genau => genau; public static IEnumerable<Muster> Alle => muster;

    public static string T(string s) {
        if (Code == "de" || string.IsNullOrEmpty(s)) return s; string r; if (merk.TryGetValue(s, out r)) return r; if (merk.Count > 6000) merk.Clear();
        int a = 0, b = s.Length; while (a < b && char.IsWhiteSpace(s[a])) a++; while (b > a && char.IsWhiteSpace(s[b - 1])) b--; string k = s.Substring(a, b - a), n = k.Any(char.IsLetter) ? Suche(k) : k; if (n == null) { Fehlt?.Invoke(k); n = k; }
        return merk[s] = s.Substring(0, a) + n + s.Substring(b);
    }
    static string Suche(string k) {
        string r; if (genau.TryGetValue(k, out r)) return r; Match nr = Regex.Match(k, @"^(.+) (\d+)$", RegexOptions.Singleline); if (nr.Success && genau.TryGetValue(nr.Groups[1].Value, out r)) return r + " " + nr.Groups[2].Value;       // "Balken 2", "Kern 5"
        if (k.Length > 1 && k[k.Length - 1] == ':') { string v = k.Substring(0, k.Length - 1).TrimEnd(), t = T(v); if (t != v) return t + (Code == "fr" ? " :" : ":"); }
        string[] satz = k.IndexOf('\n') >= 0 ? k.Split('\n') : null;
        if (satz == null) foreach (Muster m in muster) { Match t = m.R.Match(k); if (t.Success) return Regex.Replace(m.Nach, @"\{(\d)\}", x => T(t.Groups[x.Groups[1].Value[0] - '0' + 1].Value)); }
        // mehrere Zeilen oder Saetze: jeden fuer sich
        if (satz != null) return string.Join("\n", satz.Select(T)); satz = Regex.Split(k, @"(?<=[.!?:]) (?=[A-ZÄÖÜ])"); if (satz.Length > 1 && satz.Any(x => T(x) != x)) return string.Join(" ", satz.Select(T)); return null;
    }
    // "0,5" wird "0.5", wo man das so schreibt
    public static string Zahl(string t) => Code != "de" && Kultur.NumberFormat.NumberDecimalSeparator == "." ? Regex.Replace(t, @"(?<=\d),(?=\d)", ".") : t;
    static string Tg => Code == "de" || Code == "tr" ? "dd.MM" : Kultur.DateTimeFormat.ShortDatePattern.StartsWith("M") ? "MM'/'dd" : "dd'/'MM"; static string Jr => Code == "de" || Code == "tr" ? "." : "'/'";
    public static string Tag(DateTime t) => t.ToString(Tg + (Code == "de" ? "." : "") + " HH:mm", CultureInfo.InvariantCulture); public static string Kurz(DateTime t) => t.ToString(Tg + Jr + "yy HH:mm", CultureInfo.InvariantCulture); public static string Datum(DateTime t) => t.ToString(Tg + Jr + "yyyy", CultureInfo.InvariantCulture);
}