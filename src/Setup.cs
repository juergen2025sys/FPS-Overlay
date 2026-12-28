// FPS-Overlay-Setup: eigenes Installationsprogramm. Dieselbe Datei liegt nach der Installation als FPS-Overlay-Entfernen.exe im Programmordner.
// Ohne Fenster:  /still [/ordner=PFAD] [/kein-autostart] [/kein-symbol] [/treiber]     Entfernen:  /entfernen [/still] [/alles]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("FPS-Overlay-Setup")]
[assembly: AssemblyProduct("FPS-Overlay")]
[assembly: AssemblyDescription("Installiert oder entfernt FPS-Overlay")]
[assembly: AssemblyVersion("3.4.0.0")]
[assembly: AssemblyFileVersion("3.4.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

static class Arbeit {
    public const string Version = "3.5.0", Exe = "FPS-Overlay.exe", Weg = "FPS-Overlay-Entfernen.exe", Dienst = "FPS-Overlay-Dienst", Eigen = @"SOFTWARE\FPS-Overlay", Apps = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\FPS-Overlay", Lauf = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    static RegistryKey Basis() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }
    public static string Protokoll = Path.Combine(Path.GetTempPath(), "FPS-Overlay-Setup.log");
    static void Log(string t) { try { File.AppendAllText(Protokoll, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + t + "\r\n"); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    public static string Eingetragen() {
        using (RegistryKey b = Basis()) using (RegistryKey k = b.OpenSubKey(Eigen)) { string o = k == null ? null : k.GetValue("Ordner") as string; return o != null && File.Exists(Path.Combine(o, Exe)) ? o : null; }
    }
    public static string Vorschlag() {
        string o = Eingetragen(); if (o != null) return o; if (Directory.Exists(@"D:\Programme") && Schreibbar(@"D:\Programme") == null) return @"D:\Programme\FPS-Overlay";
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FPS-Overlay");
    }
    // Der Messdienst laeuft mit Systemrechten. Deshalb darf kein uebergeordneter Ordner von normalen Benutzern aenderbar sein. null = gut, sonst der Ordner
    static string Schreibbar(string ordner) {
        const FileSystemRights schlecht = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        for (DirectoryInfo d = new DirectoryInfo(ordner); d != null && d.Parent != null; d = d.Parent) {
            if (!d.Exists) continue; if ((d.Attributes & FileAttributes.ReparsePoint) != 0) return d.FullName;
            foreach (FileSystemAccessRule r in d.GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier))) {
                if (r.AccessControlType != AccessControlType.Allow || (r.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue; string s = r.IdentityReference.Value;
                if (s == "S-1-5-18" || s == "S-1-5-32-544" || s.StartsWith("S-1-5-80-956008885-")) continue; if ((r.FileSystemRights & schlecht) != 0) return d.FullName;
            }
        }
        return null;
    }
    // null = in Ordnung, sonst der Grund. Der Ordner bekommt immer den eigenen Namen, damit nie fremde Dateien betroffen sind.
    public static string Pruefe(ref string ordner) {
        try {
            string o = (ordner ?? "").Trim().Trim('"'); if (o.Length < 3 || o[1] != ':' || o[2] != '\\') return "Bitte einen vollständigen Pfad angeben, zum Beispiel C:\\Program Files\\FPS-Overlay.";
            o = Path.GetFullPath(o).TrimEnd('\\'); if (!string.Equals(Path.GetFileName(o), "FPS-Overlay", StringComparison.OrdinalIgnoreCase)) o = Path.Combine(o + "\\", "FPS-Overlay");
            DriveInfo l = new DriveInfo(o.Substring(0, 1)); if (!l.IsReady || l.DriveType != DriveType.Fixed) return "Das Laufwerk " + o.Substring(0, 2) + " ist nicht da oder keine feste Platte.";
            string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows); if (o.StartsWith(w + "\\", StringComparison.OrdinalIgnoreCase)) return "Bitte nicht in den Windows-Ordner installieren.";
            string offen = Schreibbar(Path.GetDirectoryName(o)); if (offen != null) return "Der Ordner " + offen + " ist nicht geschützt: Jedes Programm könnte dort Dateien austauschen. Bitte C:\\Program Files wählen.";
            if (Directory.Exists(o)) {
                if ((File.GetAttributes(o) & FileAttributes.ReparsePoint) != 0) return "Dieser Ordner ist eine Verknüpfung. Bitte einen anderen wählen.";
                if (!File.Exists(Path.Combine(o, Exe)) && Directory.GetFileSystemEntries(o).Any(x => !Eigene.Any(e => string.Equals(e.Split('\\')[0], Path.GetFileName(x), StringComparison.OrdinalIgnoreCase)))) return "In diesem Ordner liegen schon andere Dateien. Bitte einen anderen wählen.";
            }
            ordner = o; return null;
        } catch (Exception f) { return "Dieser Pfad geht nicht: " + f.Message; }
    }

    // ---------- Dateien ----------
    static ZipArchive Paket() { return new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("paket.zip"), ZipArchiveMode.Read); }
    static string[] namen; static string[] Namen { get { if (namen == null) using (ZipArchive z = Paket()) namen = z.Entries.Select(e => e.FullName.Replace('/', '\\')).ToArray(); return namen; } }
    static IEnumerable<string> Eigene { get { foreach (string n in Namen.Where(x => x != Exe).Concat(new[] { Weg, Exe })) { yield return n + ".neu"; yield return n + ".alt"; yield return n; } } }       // Exe zuletzt: solange sie da ist, laesst sich das Entfernen wiederholen
    static void Loesche(string p) { for (int i = 0; File.Exists(p); i++) try { File.SetAttributes(p, FileAttributes.Normal); File.Delete(p); } catch (Exception) { if (i > 25) throw; Thread.Sleep(200); } }
    static void Raeume(string o) {              // loescht nur eigene Dateien; Ordner gehen nur, wenn sie leer sind
        foreach (string n in Eigene) Loesche(Path.Combine(o, n)); foreach (string d in new[] { Path.Combine(o, "Dienst"), o }) if (Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
    }
    static void Beende(string ordner) {
        EventWaitHandle e; if (EventWaitHandle.TryOpenExisting(@"Local\FPS-Overlay-Ende", out e)) using (e) e.Set(); string ziel = Path.Combine(ordner, Exe);
        for (int i = 0; i < 40; i++) {
            bool da = false;
            foreach (Process p in Process.GetProcessesByName("FPS-Overlay")) using (p) { try { if (!string.Equals(p.MainModule.FileName, ziel, StringComparison.OrdinalIgnoreCase)) continue; da = true; if (i == 15) { p.Kill(); p.WaitForExit(3000); } } catch (Exception) { } }
            if (!da) return; Thread.Sleep(200);
        }
        throw new IOException("FPS-Overlay läuft noch und ließ sich nicht beenden.");
    }
    static int Sc(string arg) { ProcessStartInfo s = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"), arg) { UseShellExecute = false, CreateNoWindow = true }; using (Process p = Process.Start(s)) return p.WaitForExit(15000) ? p.ExitCode : -1; }
    static bool DienstDa() { return ServiceController.GetServices().Any(s => s.ServiceName == Dienst); }
    static void DienstStopp() { if (!DienstDa()) return; using (ServiceController c = new ServiceController(Dienst)) { if (c.Status != ServiceControllerStatus.Stopped) { if (c.Status != ServiceControllerStatus.StopPending) c.Stop(); c.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20)); } } }
    static void DienstStart() { using (ServiceController c = new ServiceController(Dienst)) { if (c.Status == ServiceControllerStatus.Stopped) c.Start(); c.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20)); } }
    static void DienstNeu(string o) {
        string pfad = "\"\\\"" + Path.Combine(o, "Dienst\\" + Dienst + ".exe") + "\\\"\""; int e = Sc((DienstDa() ? "config " : "create ") + Dienst + " binPath= " + pfad + " start= auto obj= LocalSystem DisplayName= \"FPS-Overlay Messdienst\""); if (e != 0) throw new IOException("Der Messdienst ließ sich nicht eintragen (Code " + e + ").");
        Sc("description " + Dienst + " \"Liest Hardware-Sensoren und Bildzeiten für FPS-Overlay. Misst nur, solange die Anzeige sie braucht.\""); Sc("failure " + Dienst + " reset= 86400 actions= restart/5000/restart/30000//"); DienstStart();
    }
    static void DienstWeg() { if (!DienstDa()) return; DienstStopp(); int e = Sc("delete " + Dienst); if (e != 0 && e != 1072) throw new IOException("Der Messdienst ließ sich nicht entfernen (Code " + e + ")."); }
    // nur Administratoren duerfen den Programmordner aendern
    static void Sperre(string o) {
        DirectorySecurity s = new DirectorySecurity(); s.SetAccessRuleProtection(true, false); InheritanceFlags i = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit; SecurityIdentifier a = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        s.AddAccessRule(new FileSystemAccessRule(a, FileSystemRights.FullControl, i, PropagationFlags.None, AccessControlType.Allow));
        s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, i, PropagationFlags.None, AccessControlType.Allow));
        s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute, i, PropagationFlags.None, AccessControlType.Allow)); s.SetOwner(a);
        if (Directory.Exists(o)) Directory.SetAccessControl(o, s); else Directory.CreateDirectory(o, s);
    }

    static string Menue { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "FPS-Overlay.lnk"); } }
    static string Tisch { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "FPS-Overlay.lnk"); } }
    static void Verknuepfe(string lnk, string ziel) {
        Type t = Type.GetTypeFromProgID("WScript.Shell"); object w = Activator.CreateInstance(t); object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, w, new object[] { lnk }); Type u = l.GetType();
        u.InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { ziel }); u.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, l, new object[] { Path.GetDirectoryName(ziel) });
        u.InvokeMember("Description", BindingFlags.SetProperty, null, l, new object[] { "FPS und Hardware-Werte im Spiel anzeigen" }); u.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
    }

    public static void Installiere(string o, bool autostart, bool symbol, Action<int, string> stand) {
        string grund = Pruefe(ref o); if (grund != null) throw new IOException(grund); string vorher = Eingetragen(), ziel = Path.Combine(o, Exe); bool update = File.Exists(ziel); Log("Installation " + Version + " nach " + o);
        stand(10, "Laufendes FPS-Overlay beenden"); Beende(o); if (vorher != null) Beende(vorher); DienstStopp(); List<string> getauscht = new List<string>();
        try {
            stand(30, "Dateien kopieren"); Sperre(o); string dd = Path.Combine(o, "Dienst"); if (Directory.Exists(dd) && (File.GetAttributes(dd) & FileAttributes.ReparsePoint) != 0) throw new IOException("Der Ordner Dienst ist eine Verknüpfung."); Sperre(dd);
            using (ZipArchive z = Paket()) foreach (ZipArchiveEntry e in z.Entries) { string n = Path.Combine(o, e.FullName.Replace('/', '\\')); Loesche(n + ".neu"); using (Stream q = e.Open()) using (FileStream f = File.Create(n + ".neu")) q.CopyTo(f); }
            string selbst = Application.ExecutablePath, weg = Path.Combine(o, Weg); List<string> alle = Namen.ToList(); if (!string.Equals(selbst, weg, StringComparison.OrdinalIgnoreCase)) { Loesche(weg + ".neu"); File.Copy(selbst, weg + ".neu", true); File.SetAttributes(weg + ".neu", FileAttributes.Normal); alle.Add(Weg); }
            foreach (string n in alle) { string p = Path.Combine(o, n); Loesche(p + ".alt"); getauscht.Add(p); if (File.Exists(p)) File.Move(p, p + ".alt"); File.Move(p + ".neu", p); }
            stand(55, "Messdienst einrichten"); DienstNeu(o); stand(70, "Verknüpfungen anlegen"); Verknuepfe(Menue, ziel); if (symbol) Verknuepfe(Tisch, ziel); else File.Delete(Tisch);
            stand(80, "In Windows eintragen");
            using (RegistryKey b = Basis()) {
                using (RegistryKey k = b.CreateSubKey(Eigen)) { k.SetValue("Ordner", o); k.SetValue("Autostart", autostart ? 1 : 0, RegistryValueKind.DWord); k.SetValue("Version", Version); }
                using (RegistryKey k = b.OpenSubKey(Lauf, true)) k.SetValue("FPS-Overlay", "\"" + ziel + "\" /still");       // ob es wirklich mitstartet, entscheidet die Einstellung im Programm
                using (RegistryKey k = b.CreateSubKey(Apps)) {
                    k.SetValue("DisplayName", "FPS-Overlay"); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "FPS-Overlay"); k.SetValue("DisplayIcon", ziel); k.SetValue("InstallLocation", o); k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                    k.SetValue("UninstallString", "\"" + weg + "\" /entfernen"); k.SetValue("QuietUninstallString", "\"" + weg + "\" /entfernen /still"); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", (int)(Namen.Concat(new[] { Weg }).Sum(n => new FileInfo(Path.Combine(o, n)).Length) / 1024), RegistryValueKind.DWord);
                }
            }
        } catch (Exception x) {
            Log("Fehler: " + x.Message);
            try {
                DienstStopp(); foreach (string p in getauscht) { if (File.Exists(p + ".alt")) { Loesche(p); File.Move(p + ".alt", p); } else if (!update) Loesche(p); }
                foreach (string n in Eigene.Where(n => n.EndsWith(".neu"))) Loesche(Path.Combine(o, n)); if (update || vorher != null) { DienstNeu(vorher ?? o); Starte(); Log("alte Version wiederhergestellt"); } else { DienstWeg(); Raeume(o); File.Delete(Menue); File.Delete(Tisch); }
            } catch (Exception f) { Log("Wiederherstellen ging nicht: " + f.Message); }
            throw;
        }
        stand(90, "Aufräumen"); try { foreach (string n in Eigene.Where(n => n.EndsWith(".alt"))) Loesche(Path.Combine(o, n)); if (vorher != null && !string.Equals(vorher, o, StringComparison.OrdinalIgnoreCase)) Raeume(vorher); } catch (Exception f) { Log("Aufräumen unvollständig: " + f.Message); }
        stand(100, "Fertig"); Log("fertig");
    }
    // mit normalen Rechten starten, nicht mit denen des Setups
    public static void Starte() { string o = Eingetragen(); if (o != null) Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Path.Combine(o, Exe) + "\""); }
    internal static bool? Probe;       // nur fuer Tests
    public static bool TreiberFehlt() { return Probe ?? !ServiceController.GetDevices().Any(s => s.ServiceName == "PawnIO"); }
    // Sensor-Treiber PawnIO: das unveraenderte, signierte Setup des Herstellers liegt bei und wird nur auf Wunsch gestartet
    const string TreiberSumme = "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032"; public static string TreiberText = "";
    internal static string TreiberPacke(string ordner) {
        string n = Path.Combine(ordner, "PawnIO_setup.exe"); using (Stream q = Assembly.GetExecutingAssembly().GetManifestResourceStream("treiber.exe")) using (FileStream f = File.Create(n)) q.CopyTo(f);
        using (System.Security.Cryptography.SHA256 s = System.Security.Cryptography.SHA256.Create()) using (FileStream f = File.OpenRead(n)) if (BitConverter.ToString(s.ComputeHash(f)).Replace("-", "") != TreiberSumme) throw new IOException("Die Treiber-Datei ist beschädigt."); return n;
    }
    // Ein Fehler hier macht die Installation des Programms nicht rueckgaengig
    public static void Treiber(Action<int, string> stand) {
        string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp", "FPS-Overlay-" + Guid.NewGuid().ToString("N"));
        try {
            stand(100, "Sensor-Treiber PawnIO installieren"); Sperre(d); int e;
            using (Process p = Process.Start(new ProcessStartInfo(TreiberPacke(d), "-install -silent") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = d })) { if (!p.WaitForExit(120000)) throw new IOException("Das Treiber-Setup antwortet nicht."); e = p.ExitCode; }
            Log("Treiber: Code " + e); if (e != 0 && e != 3010) throw new IOException("Code " + e); TreiberText = e == 3010 ? "Bitte den PC einmal neu starten, damit der Sensor-Treiber läuft." : "Der Sensor-Treiber ist auch installiert."; DienstStopp(); DienstStart();
        } catch (Exception f) { Log("Treiber: " + f.Message); TreiberText = "Der Sensor-Treiber ließ sich nicht installieren (" + f.Message + ")."; }
        finally { try { Loesche(Path.Combine(d, "PawnIO_setup.exe")); if (Directory.Exists(d)) Directory.Delete(d); } catch (Exception) { } }
    }

    public static void Entferne(string o, bool alles, Action<int, string> stand) {
        Log("Entfernen aus " + o); stand(15, "FPS-Overlay beenden"); Beende(o); stand(30, "Messdienst entfernen"); DienstWeg(); stand(50, "Dateien löschen"); Raeume(o); stand(70, "Einträge in Windows löschen");
        using (RegistryKey b = Basis()) { b.DeleteSubKeyTree(Apps, false); b.DeleteSubKeyTree(Eigen, false); using (RegistryKey k = b.OpenSubKey(Lauf, true)) k.DeleteValue("FPS-Overlay", false); }
        stand(80, "Verknüpfungen löschen"); File.Delete(Menue); File.Delete(Tisch); Weg2(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "FPS-Overlay"), "dienst.log", "tuning-offen");
        if (alles) { string bi = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FPS-Overlay", "Bilder"); if (Directory.Exists(bi)) Weg2(bi, Directory.GetFiles(bi, "*.png").Select(Path.GetFileName).ToArray()); } if (alles) Weg2(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FPS-Overlay"), "einstellungen.json", "einstellungen.json.neu", "einstellungen.json.defekt", "fehler.txt"); stand(100, "Fertig"); Log("entfernt");
    }
    static void Weg2(string d, params string[] n) { if (!Directory.Exists(d)) return; foreach (string x in n) File.Delete(Path.Combine(d, x)); if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d); }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool MoveFileEx(string a, string b, int f);
    // Das Programm kann sich nicht selbst loeschen: aus einer Kopie in einem nur fuer Administratoren beschreibbaren Ordner weitermachen.
    public static bool Umziehen(string[] a) {
        string o = Path.GetDirectoryName(Application.ExecutablePath); if (!string.Equals(Eingetragen(), o, StringComparison.OrdinalIgnoreCase)) return false;
        string t = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), "FPS-Overlay-" + Guid.NewGuid().ToString("N")); Sperre(t);
        string n = Path.Combine(t, Weg); File.Copy(Application.ExecutablePath, n); MoveFileEx(n, null, 4); MoveFileEx(t, null, 4);        // beim naechsten Neustart weg
        ProcessStartInfo s = new ProcessStartInfo(n, string.Join(" ", a)); s.UseShellExecute = false; Process.Start(s).Dispose(); return true;       // nicht warten: solange dieses Programm laeuft, ist seine Datei gesperrt
    }
}

class SetupFenster : Form {
    readonly Panel feld = new Panel(); readonly bool weg; bool arbeitet; string ordner; bool autostart = true, symbol = true, treiber = true, alles, starten = true; Point griff;
    static int P(double x) { return Stil.P(x); }
    public SetupFenster(bool entfernen, string o) {
        weg = entfernen; ordner = o; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(P(760), P(480)); Text = "FPS-Overlay-Setup"; Icon = Stil.Symbol(new Size(32, 32)); BackColor = Stil.Grund; Font = Stil.Normal; KeyPreview = true;
        Panel l = new Panel(); l.SetBounds(0, 0, P(250), P(480)); l.Paint += Seite; l.MouseDown += Zieh; l.MouseMove += Zieh2; Controls.Add(l); feld.SetBounds(P(250), 0, P(510), P(480)); feld.BackColor = Stil.Grund; feld.MouseDown += Zieh; feld.MouseMove += Zieh2; Controls.Add(feld);
        if (weg) Abschied(); else Start();
    }
    protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ClassStyle |= 0x20000; c.Style |= 0x20000; return c; } }     // Schatten, Verkleinern ueber die Taskleiste
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Stil.Rahmen(Handle); }
    protected override void OnFormClosing(FormClosingEventArgs e) { if (arbeitet) e.Cancel = true; base.OnFormClosing(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); base.OnKeyDown(e); }
    void Zieh(object s, MouseEventArgs e) { griff = e.Location; } void Zieh2(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Location = new Point(Left + e.X - griff.X, Top + e.Y - griff.Y); }
    static void Mitte(Graphics g, string t, Font f, Color c, Rectangle r) { using (StringFormat s = new StringFormat()) using (Brush b = new SolidBrush(c)) { s.Alignment = StringAlignment.Center; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.DrawString(t, f, b, r, s); } }
    void Seite(object o, PaintEventArgs e) {
        Graphics g = e.Graphics; Stil.Fein(g); Rectangle r = ((Control)o).ClientRectangle; using (Brush b = new LinearGradientBrush(new Rectangle(0, -1, r.Width, r.Height + 2), Color.FromArgb(30, 64, 175), Color.FromArgb(91, 33, 182), 60f)) g.FillRectangle(b, r);
        using (Pen p = new Pen(Color.FromArgb(26, 255, 255, 255), P(2))) for (int i = 0; i < 9; i++) { float x = P(20 + 26 * i), h = P(24 + 46 * Math.Abs(Math.Sin(i * .9))); p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, x, P(395) - h, x, P(395) + h); }     // angedeutetes Diagramm
        g.DrawImage(Stil.Logo, P(75), P(92), P(100), P(100)); Mitte(g, "FPS-Overlay", Stil.Titel, Color.White, new Rectangle(0, P(206), r.Width, P(40))); Mitte(g, "Version " + Arbeit.Version, Stil.Normal, Color.FromArgb(215, 230, 255), new Rectangle(0, P(246), r.Width, P(26)));
    }
    void Leer(string t, string u) {
        while (feld.Controls.Count > 0) feld.Controls[0].Dispose(); Schild a = new Schild(t, Stil.Titel, Stil.Text); a.SetBounds(P(30), P(34), P(450), P(40)); feld.Controls.Add(a); Schild b = new Schild(u, Stil.Normal, Stil.Leise); b.TextAlign = ContentAlignment.TopLeft; b.SetBounds(P(31), P(80), P(450), P(66)); feld.Controls.Add(b);
        if (!arbeitet) { Knopf x = new Knopf("\u2715", 0); x.AccessibleName = Spr.T("Schließen"); x.TabStop = false; x.SetBounds(P(466), P(8), P(36), P(30)); x.Click += delegate { Close(); }; feld.Controls.Add(x); }
    }
    Knopf Unten(string t, int art, ref int rechts, EventHandler k) { Knopf b = new Knopf(t, art); b.Size = new Size(Math.Max(b.Width, P(120)), P(40)); rechts -= b.Width; b.Location = new Point(rechts, P(418)); rechts -= P(10); b.Click += k; feld.Controls.Add(b); return b; }

    void Start() {
        string alt = Arbeit.Eingetragen(); bool neuer = alt != null || File.Exists(Path.Combine(ordner, Arbeit.Exe)); Leer(neuer ? "FPS-Overlay aktualisieren" : "FPS-Overlay installieren", neuer ? "Eine ältere Version wird ersetzt. Deine Einstellungen bleiben erhalten." : "Zeigt FPS, Temperaturen, Takt und Auslastung im Spiel. Greift nicht in Spiele ein und braucht kein Internet.");
        Schild s = new Schild("Ordner", Stil.Fett, Stil.Text); s.SetBounds(P(31), P(152), P(200), P(24)); feld.Controls.Add(s); TextBox t = new TextBox(); t.Font = Stil.Schrift(10.5f, false); t.BorderStyle = BorderStyle.FixedSingle; t.BackColor = Stil.Karte; t.ForeColor = Stil.Text; t.Text = ordner; t.AccessibleName = Spr.T("Ordner"); t.SetBounds(P(32), P(184), P(310), P(30)); feld.Controls.Add(t);
        Knopf w = new Knopf("Ändern …", 0); w.SetBounds(P(354), P(180), P(126), P(36)); feld.Controls.Add(w); w.Click += delegate { using (FolderBrowserDialog d = new FolderBrowserDialog()) { d.Description = Spr.T("In welchen Ordner soll FPS-Overlay?"); if (d.ShowDialog(this) == DialogResult.OK) { string x = d.SelectedPath; string f = Arbeit.Pruefe(ref x); t.Text = x; if (f != null) Sage(f); } } };
        Schalter a = new Schalter("Mit Windows starten", "Läuft still neben der Uhr. Später im Programm änderbar."); a.An = autostart; a.SetBounds(P(30), P(238), P(452), a.Height); feld.Controls.Add(a); Schalter b = new Schalter("Symbol auf dem Desktop", ""); b.An = symbol; b.SetBounds(P(30), P(298), P(452), b.Height); feld.Controls.Add(b);
        Schalter c = null; if (Arbeit.TreiberFehlt()) { c = new Schalter("Sensor-Treiber mitinstallieren", "PawnIO, für CPU-Temperatur, Volt und Lüfter."); c.An = treiber; c.SetBounds(P(30), P(346), P(452), c.Height); feld.Controls.Add(c); }
        else { Schild h = new Schild("Das Setup richtet auch einen kleinen Messdienst ein, der die Sensoren liest. Die Anzeige selbst läuft ohne Administratorrechte.", Stil.Klein, Stil.Leise); h.TextAlign = ContentAlignment.TopLeft; h.SetBounds(P(31), P(358), P(450), P(44)); feld.Controls.Add(h); }
        int r = P(480); Knopf los = Unten(neuer ? "Aktualisieren" : "Installieren", 1, ref r, delegate { string x = t.Text, f = Arbeit.Pruefe(ref x); if (f != null) { Sage(f); return; } ordner = x; autostart = a.An; symbol = b.An; if (c != null) treiber = c.An; bool mit = c != null && c.An; Tue(delegate(Action<int, string> st) { Arbeit.Installiere(ordner, autostart, symbol, st); if (mit) Arbeit.Treiber(st); }); }); Unten("Abbrechen", 0, ref r, delegate { Close(); }); ActiveControl = los;
    }
    void Abschied() {
        Leer("FPS-Overlay entfernen", "Das Programm und sein Messdienst werden von diesem PC gelöscht." + (Arbeit.TreiberFehlt() ? "" : " Der Sensor-Treiber PawnIO bleibt, weil ihn auch andere Programme nutzen können.")); Schalter a = new Schalter("Auch meine Einstellungen löschen", "Profile, Farben und Tasten."); a.SetBounds(P(30), P(170), P(452), a.Height); feld.Controls.Add(a);
        int r = P(480); Unten("Entfernen", 2, ref r, delegate { alles = a.An; Tue(delegate(Action<int, string> st) { Arbeit.Entferne(ordner, alles, st); }); }); ActiveControl = Unten("Abbrechen", 0, ref r, delegate { Close(); });
    }
    void Sage(string t) { MessageBox.Show(this, Spr.T(t), "FPS-Overlay-Setup", MessageBoxButtons.OK, MessageBoxIcon.Information); }
    class Balken : Teil { public int Wert; public Balken() { TabStop = false; AccessibleRole = AccessibleRole.ProgressBar; } protected override void OnPaint(PaintEventArgs e) { Stil.Fein(e.Graphics); Stil.Fuelle(e.Graphics, new RectangleF(0, 0, Width, Height), Height / 2f, Stil.Rille); if (Wert > 0) using (GraphicsPath p = Stil.Rund(new RectangleF(0, 0, Width * Wert / 100f, Height), Height / 2f)) using (Brush b = new LinearGradientBrush(new RectangleF(-1, 0, Width + 2, Height), Stil.Blau, Stil.Tuerkis, 0f)) e.Graphics.FillPath(b, p); } }
    void Tue(Action<Action<int, string>> was) {
        arbeitet = true; Leer(weg ? "Wird entfernt" : "Wird installiert", "Einen Moment bitte."); Balken b = new Balken(); b.SetBounds(P(32), P(210), P(448), P(12)); feld.Controls.Add(b); Schild s = new Schild("", Stil.Normal, Stil.Leise); s.SetBounds(P(31), P(232), P(450), P(26)); feld.Controls.Add(s);
        Thread t = new Thread(delegate() {
            Exception f = null; try { was(delegate(int w, string x) { Invoke(new Action(delegate { b.Wert = w; b.Invalidate(); s.Text = Spr.T(x); })); Thread.Sleep(150); }); } catch (Exception g) { f = g; }
            BeginInvoke(new Action(delegate { arbeitet = false; if (f == null) Fertig(); else Fehler(f.Message); }));
        }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    void Fertig() {
        int r = P(480); if (weg) { Leer("FPS-Overlay ist entfernt", alles ? "Programm und Einstellungen sind gelöscht." : "Deine Einstellungen sind noch da, falls du es wieder installierst."); ActiveControl = Unten("Schließen", 1, ref r, delegate { Close(); }); return; }
        Leer("Fertig", "FPS-Overlay ist installiert. Du findest es neben der Uhr und im Startmenü." + (Arbeit.TreiberText != "" ? "\n" + Arbeit.TreiberText : Arbeit.TreiberFehlt() ? "\nOhne Sensor-Treiber fehlen CPU-Temperatur, Volt und Lüfter." : "")); Schalter a = new Schalter("FPS-Overlay jetzt öffnen", ""); a.An = starten; a.SetBounds(P(30), P(170), P(452), a.Height); feld.Controls.Add(a);
        ActiveControl = Unten("Fertigstellen", 1, ref r, delegate { if (a.An) Arbeit.Starte(); Close(); });
    }
    void Fehler(string t) { Leer("Das hat nicht geklappt", t + "\n\nProtokoll: " + Arbeit.Protokoll); int r = P(480); Unten("Schließen", 0, ref r, delegate { Close(); }); if (!weg) Unten("Zurück", 0, ref r, delegate { Start(); }); }
}

static class SetupStart {
    [STAThread] static int Main(string[] a) {
        bool weg = Array.IndexOf(a, "/entfernen") >= 0, still = Array.IndexOf(a, "/still") >= 0; string o = null; foreach (string x in a) if (x.StartsWith("/ordner=", StringComparison.OrdinalIgnoreCase)) o = x.Substring(8);
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Spr.Setze(""); bool neu;
        try {
            if (weg && Arbeit.Umziehen(a)) return 0;
            using (Mutex m = new Mutex(true, @"Local\FPS-Overlay-Setup", out neu)) {
                if (!neu) { if (!still) MessageBox.Show(Spr.T("Das Setup läuft schon."), "FPS-Overlay-Setup"); return 2; }
                Stil.Waehle("auto");
                if (weg) { o = Arbeit.Eingetragen(); if (o == null) { if (!still) MessageBox.Show(Spr.T("FPS-Overlay ist nicht installiert."), "FPS-Overlay-Setup"); return 3; } } else o = o ?? Arbeit.Vorschlag();
                if (still) { Action<int, string> n = delegate(int w, string t) { }; if (weg) Arbeit.Entferne(o, Array.IndexOf(a, "/alles") >= 0, n); else { Arbeit.Installiere(o, Array.IndexOf(a, "/kein-autostart") < 0, Array.IndexOf(a, "/kein-symbol") < 0, n); if (Array.IndexOf(a, "/treiber") >= 0 && Arbeit.TreiberFehlt()) Arbeit.Treiber(n); Arbeit.Starte(); } return 0; }
                Application.Run(new SetupFenster(weg, o)); GC.KeepAlive(m); return 0;
            }
        } catch (Exception f) { try { File.AppendAllText(Arbeit.Protokoll, f + "\r\n"); } catch (Exception) { } if (!still) MessageBox.Show(f.Message, "FPS-Overlay-Setup", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
    }
}
