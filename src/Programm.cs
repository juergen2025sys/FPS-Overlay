// FPS-Overlay: Start, Symbol neben der Uhr, Tastenkuerzel, Erkennung des Spiels
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("FPS-Overlay")]
[assembly: AssemblyProduct("FPS-Overlay")]
[assembly: AssemblyDescription("Zeigt FPS und Hardware-Werte im Spiel")]
[assembly: AssemblyVersion("3.5.0.0")]
[assembly: AssemblyFileVersion("3.5.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

class Haupt {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, int mod, int taste);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    public static readonly string[] TastenNamen = { "Anzeige ein/aus", "Nächstes Profil", "FPS-Statistik neu starten", "Anzeige mit der Maus verschieben", "Anzeige größer", "Anzeige kleiner" };
    // diese Programme gelten im Vollbild nicht als Spiel (z. B. Videos im Browser); unter "Spiele" aenderbar
    static readonly HashSet<string> Fremd = new HashSet<string> { "", "explorer.exe", "firefox.exe", "chrome.exe", "msedge.exe", "brave.exe", "opera.exe", "vlc.exe", "mpc-hc64.exe", "mpc-be64.exe", "lockapp.exe", "searchhost.exe", "startmenuexperiencehost.exe", "shellexperiencehost.exe", "applicationframehost.exe", "claude.exe", "discord.exe", "powerpnt.exe", "steamwebhelper.exe", "fps-overlay.exe", "snippingtool.exe", "screenclippinghost.exe", "textinputhost.exe" };
    public readonly Daten D; public readonly Lage L = new Lage(); public readonly Tuning T = new Tuning(); public readonly Test3D Dreh = new Test3D(); public readonly Ueber U; public readonly List<string> Gesehen = new List<string>(); public readonly bool[] Belegt = new bool[6];
    readonly DispatcherTimer uhr = new DispatcherTimer(DispatcherPriority.Render), sichern = new DispatcherTimer(); WF.NotifyIcon symbol; HwndSource post; Fenster fenster; int runde, imSpielZuletzt = Environment.TickCount - 600000; string exe = "", handGewaehltFuer = null; readonly int ich = System.Diagnostics.Process.GetCurrentProcess().Id;
    public bool Spielt; Profil gezeigt; public readonly Dictionary<int, Aufzeichnung> Laufend = new Dictionary<int, Aufzeichnung>(); string letzteDatei;

    public Haupt(Daten d) {
        D = d; L.GpuWahl = d.Gpu; L.SpielPlatte = d.SpielPlatte; U = new Ueber(L); U.Bild.P = Aktuell; U.Verschoben += () => { Merke(); fenster?.Seite(); }; L.Leitung.Start(); T.Start(); Dreh.Ende = T.Sage;
        uhr.Interval = TimeSpan.FromMilliseconds(100); uhr.Tick += (s, e) => Schritt(); sichern.Interval = TimeSpan.FromMilliseconds(600); sichern.Tick += (s, e) => Sichere();
    }
    public void Los(bool zeigen) {
        post = new HwndSource(new HwndSourceParameters("FPS-Overlay-Tasten") { ParentWindow = new IntPtr(-3), Width = 0, Height = 0 }); post.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok) => { if (m == 0x312) { ok = true; Taste((int)w); } return IntPtr.Zero; });
        MeldeTasten(); BaueSymbol(); U.Show(); U.Hide(); uhr.Start(); if (zeigen) Zeige();
    }
    public Profil Bearbeitet => D.Profile.FirstOrDefault(p => p.Name == D.Aktiv) ?? D.Profile[0];
    public Profil Aktuell { get { Profil a = D.AutoProfil && Spielt && handGewaehltFuer != exe ? D.Profile.FirstOrDefault(p => p.Spiele.Contains(exe)) : null; return a ?? Bearbeitet; } }

    void Schritt() {
        runde++; if (runde % 5 == 0 && Dreh.An && T.Werte.Kern > 0) Dreh.Sende(T.Kurz); if (runde % 3 == 1) Vorne(); L.Schritt(); Zeichne(); int takt = Math.Max(1, Aktuell.Takt / 100); if (runde % takt != 0) return;
        L.Bilder.Fenster = Aktuell.Fenster; L.Kerne.Messe(); if (U.IsVisible) U.Bild.Neu(); if (fenster != null && fenster.IsVisible) fenster.Lebe();
    }
    // Werte je Spiel sammeln; die Datei entsteht, sobald das Spiel beendet ist
    void Zeichne() {
        Aufzeichnung a; if (Spielt && Laufend.TryGetValue(L.Leitung.Pid, out a)) { a.Bilder(L.Neueste); if (runde % 10 == 0 && L.Bilder.Laeuft) a.Sekunde(); }
        if (runde % 20 == 0 && Laufend.Count > 0) foreach (int p in Laufend.Keys.ToList()) if (!Aufzeichnung.Da(p)) { a = Laufend[p]; Laufend.Remove(p); if (a.Ende()) { letzteDatei = a.Datei; Aufzeichnung fertig = a; T.Lies(t => uhr.Dispatcher.BeginInvoke(new Action(() => fertig.Nachtrag(t)))); if (symbol != null) symbol.ShowBalloonTip(8000, Spr.T("Werte gespeichert"), a.Name + ": " + Path.GetFileName(a.Datei) + "\n" + Spr.T("Anklicken für die Auswertung"), WF.ToolTipIcon.None); fenster?.Seite(); } }
    }
    public void Oeffne(string p) { try { if (File.Exists(p) || Directory.Exists(p)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(p) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { } }
    void Vorne() {
        int pid; string e; bool voll; Fenster32.R schirm; bool da = Fenster32.Vorne(out pid, out e, out voll, out schirm);
        bool spiel = da && pid != ich && (D.Immer.Contains(e) || voll && !D.Nie.Contains(e) && !Fremd.Contains(e));
        if (spiel && e != exe) { exe = e; handGewaehltFuer = null; Gesehen.Remove(e); Gesehen.Insert(0, e); if (Gesehen.Count > 12) Gesehen.RemoveAt(12); string lw = Fenster32.Laufwerk(pid); if (lw != "" && lw != D.SpielPlatte) { D.SpielPlatte = L.SpielPlatte = lw; sichern.Stop(); sichern.Start(); } }
        Spielt = spiel; if (spiel) imSpielZuletzt = Environment.TickCount;
        if ((spiel || !D.NurImSpiel && da && pid != ich) && L.Leitung.Pid != pid) { L.Leitung.Pid = pid; L.Bilder.Neu(); L.Bildart = ""; L.Spiel = Path.GetFileNameWithoutExtension(e); }
        if (spiel && D.Aufzeichnen && !Laufend.ContainsKey(pid)) { Aufzeichnung a = Laufend[pid] = new Aufzeichnung(L, D, Fenster32.Titel(), e) { Bildschirm = (schirm.Re - schirm.L) + " x " + (schirm.U - schirm.O) }; L.LiesTreiber(); T.Lies(t => a.TuningVon = t); }
        bool zeig = D.Sichtbar && (spiel || !D.NurImSpiel) || U.Schieben; L.Leitung.Gewollt = zeig || fenster != null && fenster.IsVisible || Environment.TickCount - imSpielZuletzt < 60000; L.Leitung.Hotspot = D.HotspotAn; L.Netz.Ziel = L.Leitung.Gewollt && D.PingAn ? D.PingZiel : "";
        T.Offen = fenster != null && fenster.AufTuning || Dreh.An;
        if (gezeigt != Aktuell) { gezeigt = Aktuell; U.Bild.P = gezeigt; U.Bild.Neu(); }
        if (zeig) { if (!U.IsVisible) { U.Bild.Neu(); U.Show(); } U.Auf(schirm); } else if (U.IsVisible) U.Hide();
    }
    public void Merke() { sichern.Stop(); sichern.Start(); U.Bild.P = Aktuell; U.Bild.Neu(); U.Setze(); }
    public void Schluss() { foreach (Aufzeichnung a in Laufend.Values) a.Ende(); Laufend.Clear(); }
    public void Sichere() { sichern.Stop(); try { Speicher.Schreib(D, Speicher.Datei); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public void Ersetze(Daten n) { foreach (FieldInfo f in typeof(Daten).GetFields(BindingFlags.Public | BindingFlags.Instance)) f.SetValue(D, f.GetValue(n)); L.GpuWahl = D.Gpu; L.SpielPlatte = D.SpielPlatte; MeldeTasten(); Merke(); }

    public void MeldeTasten() {
        for (int i = 0; i < 6; i++) { UnregisterHotKey(post.Handle, i); Belegt[i] = false; int t = D.Tasten[i]; if (!D.TastenAn || t == 0) continue; int m = 0x4000 | ((t & 0x40000) != 0 ? 1 : 0) | ((t & 0x20000) != 0 ? 2 : 0) | ((t & 0x10000) != 0 ? 4 : 0); Belegt[i] = !RegisterHotKey(post.Handle, i, m, t & 0xFFFF); }
    }
    public void TastenAus() { for (int i = 0; i < 6; i++) UnregisterHotKey(post.Handle, i); }
    public void Taste(int i) {
        if (i == 0) { D.Sichtbar = !D.Sichtbar; Merke(); fenster?.Seite(); }
        else if (i == 1) { Profil a = Aktuell; int n = (D.Profile.IndexOf(a) + 1) % D.Profile.Count; D.Aktiv = D.Profile[n].Name; handGewaehltFuer = exe; Merke(); fenster?.Neu(); }
        else if (i == 2) L.Bilder.Neu();
        else if (i == 3) { U.Schieben = !U.Schieben; fenster?.Seite(); }
        else if (i == 4 || i == 5) { Profil a = Aktuell; a.Groesse = Math.Max(40, Math.Min(400, a.Groesse + (i == 4 ? 10 : -10))); Merke(); fenster?.Seite(); }
        Vorne();
    }

    static Stream Quelle(string n) => Assembly.GetExecutingAssembly().GetManifestResourceStream(n);
    void BaueSymbol() {
        symbol = new WF.NotifyIcon { Text = "FPS-Overlay", Visible = true }; using (Stream s = Quelle("logo.ico")) symbol.Icon = new System.Drawing.Icon(s, WF.SystemInformation.SmallIconSize);
        WF.ContextMenuStrip m = new WF.ContextMenuStrip(); m.Items.Add(Spr.T("Einstellungen öffnen"), null, (s, e) => Zeige()); WF.ToolStripMenuItem an = new WF.ToolStripMenuItem(Spr.T("Anzeige im Spiel")), prof = new WF.ToolStripMenuItem(Spr.T("Profil")), schieb = new WF.ToolStripMenuItem(Spr.T("Mit der Maus verschieben")), win = new WF.ToolStripMenuItem(Spr.T("Mit Windows starten")); win.Click += (s, e) => { D.Autostart = MitWindows ? "aus" : "an"; Merke(); fenster?.Seite(); }; an.Click += (s, e) => Taste(0); schieb.Click += (s, e) => Taste(3); m.Items.Add(an); m.Items.Add(prof); m.Items.Add(schieb); m.Items.Add(new WF.ToolStripSeparator()); m.Items.Add(win); m.Items.Add(new WF.ToolStripSeparator()); m.Items.Add(Spr.T("Beenden"), null, (s, e) => Ende());
        m.Opening += (s, e) => { an.Checked = D.Sichtbar; win.Checked = MitWindows; schieb.Checked = U.Schieben; prof.DropDownItems.Clear(); foreach (Profil p in D.Profile) { Profil q = p; WF.ToolStripMenuItem x = new WF.ToolStripMenuItem(Spr.T(p.Name).Replace("&", "&&")) { Checked = p == Aktuell }; x.Click += (a, b) => { D.Aktiv = q.Name; handGewaehltFuer = exe; Merke(); fenster?.Neu(); }; prof.DropDownItems.Add(x); } };
        symbol.ContextMenuStrip = m; symbol.BalloonTipClicked += (s, e) => Oeffne(Aufzeichnung.Beste(letzteDatei)); symbol.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) Zeige(); };
    }
    public void NeueSprache() { Spr.Setze(D.Sprache); if (symbol != null) { symbol.Visible = false; symbol.Dispose(); BaueSymbol(); } U.Bild.Neu(); U.Setze(); }
    public void Zeige() { if (fenster == null) { fenster = new Fenster(this); fenster.Closed += (s, e) => { fenster = null; if (U.Schieben) U.Schieben = false; }; } fenster.Show(); if (fenster.WindowState == WindowState.Minimized) fenster.WindowState = WindowState.Normal; fenster.Activate(); }
    public void Ende() { uhr.Stop(); Dreh.Stopp(); Schluss(); if (sichern.IsEnabled) Sichere(); TastenAus(); if (symbol != null) { symbol.Visible = false; symbol.Dispose(); } L.Leitung.Stopp(); Application.Current.Shutdown(); }
    public bool MitWindows => D.Autostart == "" ? AutostartVorgabe : D.Autostart == "an";
    public static bool AutostartVorgabe => (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\FPS-Overlay", "Autostart", 1) as int? ?? 1) != 0;
}

static class Start {
    static void Fehler(object x) { try { Directory.CreateDirectory(Speicher.Ordner); string p = Path.Combine(Speicher.Ordner, "fehler.txt"); if (File.Exists(p) && new FileInfo(p).Length > 200000) File.Delete(p); File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + x + "\r\n\r\n"); } catch (Exception) { } }
    [STAThread] static int Main(string[] a) {
        bool still = a.Contains("/still"), neu; AppDomain.CurrentDomain.UnhandledException += (s, e) => Fehler(e.ExceptionObject);
        if (a.Contains("/3d")) { Spr.Setze(Speicher.Lade().Sprache); return Fenster3D.Los(); }
        using (Mutex m = new Mutex(true, @"Local\FPS-Overlay", out neu)) {
            if (!neu) { EventWaitHandle z; if (!still && EventWaitHandle.TryOpenExisting(@"Local\FPS-Overlay-Zeig", out z)) using (z) z.Set(); return 0; }
            Daten d = Speicher.Lade(); if (still && (d.Autostart == "aus" || d.Autostart == "" && !Haupt.AutostartVorgabe)) return 0;
            Spr.Setze(d.Sprache); Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Haupt h = new Haupt(d); int fehler = 0; app.DispatcherUnhandledException += (s, e) => { Fehler(e.Exception); if (++fehler < 20) e.Handled = true; };
            using (EventWaitHandle zeig = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\FPS-Overlay-Zeig")) using (EventWaitHandle ende = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\FPS-Overlay-Ende")) {
                new Thread(() => { try { while (true) { int i = WaitHandle.WaitAny(new WaitHandle[] { zeig, ende }); app.Dispatcher.BeginInvoke(new Action(() => { if (i == 0) h.Zeige(); else h.Ende(); })); if (i == 1) return; } } catch (ObjectDisposedException) { } }) { IsBackground = true }.Start();
                app.SessionEnding += (s, e) => { h.Schluss(); h.Sichere(); }; app.Startup += (s, e) => h.Los(!still); app.Run();
            }
            GC.KeepAlive(m); return 0;
        }
    }
}
