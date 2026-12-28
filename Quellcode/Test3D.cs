// 3D-Testfenster: belastet die Grafikkarte sichtbar, waehrend man Takt und Spannung einstellt. Laeuft als eigener Prozess (FPS-Overlay.exe /3d),
// damit das Overlay weiterlaeuft, wenn der Grafiktreiber wegen zu scharfer Werte aussteigt.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using WF = System.Windows.Forms;

// Seite des Overlays: starten, Messwerte hinschicken, beenden
class Test3D {
    Process p; bool gewollt; public Action<string> Ende;
    public bool An { get { return p != null; } }
    public void Start() {
        if (p != null) return; gewollt = false;
        Process n = new Process { EnableRaisingEvents = true, StartInfo = new ProcessStartInfo(typeof(Test3D).Assembly.Location, "/3d") { UseShellExecute = false, RedirectStandardInput = true } };
        n.Exited += (s, e) => System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() => { if (p != n) return; int c = n.ExitCode; p = null; n.Dispose(); Ende?.Invoke(gewollt || c == 0 ? "" : c == 3 ? "Der 3D-Test geht mit diesem Grafiktreiber nicht." : "Der 3D-Test ist abgestürzt. Diese Werte sind vermutlich zu scharf, nimm weniger Takt oder etwas mehr Spannung."); }));
        n.Start(); p = n;
    }
    public void Sende(string t) { try { p?.StandardInput.WriteLine(t); p?.StandardInput.Flush(); } catch (Exception f) when (f is System.IO.IOException || f is InvalidOperationException) { } }
    public void Stopp() { Process n = p; if (n == null) return; gewollt = true; try { n.StandardInput.Close(); if (!n.WaitForExit(1500)) n.Kill(); } catch (Exception f) when (f is System.IO.IOException || f is InvalidOperationException || f is System.ComponentModel.Win32Exception) { } }
}

class Fenster3D : WF.Form {
    [StructLayout(LayoutKind.Sequential)] struct Format { public ushort groesse, version; public uint flags; public byte art, farbe, r, rs, g, gs, b, bs, a, als, ak, ar, ag, ab, aa, tiefe, schablone, aux, ebene, res; public uint em, sm, dm; }
    [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, ref Format f);
    [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr dc, int n, ref Format f);
    [DllImport("gdi32.dll")] static extern bool SwapBuffers(IntPtr dc);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("opengl32.dll")] static extern IntPtr wglGetCurrentContext();
    [DllImport("opengl32.dll")] static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport("opengl32.dll")] static extern bool wglMakeCurrent(IntPtr dc, IntPtr c);
    [DllImport("opengl32.dll")] static extern bool wglDeleteContext(IntPtr c);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] static extern IntPtr wglGetProcAddress(string n);
    [DllImport("opengl32.dll")] static extern IntPtr glGetString(uint n);
    [DllImport("opengl32.dll")] static extern uint glGetError();
    [DllImport("opengl32.dll")] static extern void glViewport(int x, int y, int w, int h);
    [DllImport("opengl32.dll")] static extern void glRectf(float a, float b, float c, float d);
    [DllImport("opengl32.dll")] static extern void glFinish();
    delegate uint FNeu(uint art); delegate uint FNeu0(); delegate void FEins(uint a); delegate void FZwei(uint a, uint b); delegate int FTausch(int n); delegate void FIv(uint a, uint was, out int w);
    delegate void FQuelle(uint s, int n, string[] t, int[] l); delegate int FOrt(uint p, string n); delegate void F1f(int o, float a); delegate void F2f(int o, float a, float b); delegate void F1i(int o, int a);
    static T G<T>(string n) { IntPtr p = wglGetProcAddress(n); long w = p.ToInt64(); if (w >= -1 && w <= 3) throw new NotSupportedException(n); return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }

    // Eine Achteldrehung dauert 3,14 s und die Figur ist achtfach gleich: so ist die Last in jeder Messung gleich
    const string BILD = @"#version 130
uniform vec2 g; uniform float t; uniform int n;
vec2 bulb(vec3 p) { vec3 z = p; float d = 1.0, r = length(z), f = 1e9; for (int i = 0; i < 7; i++) { r = length(z); if (r > 2.0) break; float a = acos(clamp(z.y / r, -1.0, 1.0)) * 8.0, b = atan(z.z, z.x) * 8.0; d = pow(r, 7.0) * 8.0 * d + 1.0; z = pow(r, 8.0) * vec3(sin(a) * cos(b), cos(a), sin(a) * sin(b)) + p; f = min(f, dot(z, z)); } return vec2(0.5 * log(max(r, 1e-6)) * r / d, f); }
vec3 farbe(vec2 px) {
  vec2 u = (px - 0.5 * g) / g.y * 2.0; float w = t * 0.25; vec3 o = vec3(sin(w) * 2.6, 0.9, cos(w) * 2.6), v = normalize(-o), r = normalize(cross(v, vec3(0, 1, 0))), d = normalize(v * 1.9 + r * u.x + cross(r, v) * u.y);
  vec3 h = mix(vec3(0.05, 0.07, 0.13), vec3(0.16, 0.10, 0.28), 0.5 + 0.5 * u.y); float s = 1.0, schein = 0.0; vec2 q = vec2(0);
  for (int i = 0; i < 110; i++) { q = bulb(o + d * s); schein += 0.012 / (1.0 + 60.0 * abs(q.x)); if (q.x < 0.0008 * s || s > 5.0) break; s += q.x * 0.9; }
  if (s > 5.0) return h + schein * vec3(0.35, 0.45, 1.0);
  vec3 p = o + d * s; vec2 e = vec2(0.0012, 0); vec3 k = normalize(vec3(bulb(p + e.xyy).x - bulb(p - e.xyy).x, bulb(p + e.yxy).x - bulb(p - e.yxy).x, bulb(p + e.yyx).x - bulb(p - e.yyx).x)), l = normalize(vec3(0.7, 0.9, 0.4));
  float sch = 1.0, a = 0.02; for (int i = 0; i < 40; i++) { float c = bulb(p + k * 0.004 + l * a).x; sch = min(sch, 12.0 * c / a); a += clamp(c, 0.01, 0.12); if (sch < 0.02 || a > 2.5) break; } sch = clamp(sch, 0.0, 1.0);
  float ao = clamp(1.0 - 6.0 * (0.05 - bulb(p + k * 0.05).x), 0.2, 1.0); vec3 m = 0.5 + 0.5 * cos(vec3(0.0, 0.9, 2.1) + 5.0 * sqrt(q.y) + 0.4 * t);
  return m * (0.22 * ao + 1.0 * sch * max(dot(k, l), 0.0)) + pow(max(dot(reflect(d, k), l), 0.0), 40.0) * sch + schein * 0.3;
}
void main() { vec3 c = vec3(0); for (int i = 0; i < n; i++) c += farbe(gl_FragCoord.xy + fract(vec2(float(i) * 0.7549, float(i) * 0.5698)) - 0.5); gl_FragColor = vec4(pow(c / float(n), vec3(0.45)), 1.0); }";

    readonly WF.Panel feld = new Flaeche(); readonly WF.Label zeile = new WF.Label(); volatile bool ende; volatile string werte = ""; volatile int breit = 1, hoch = 1; int fehler; Thread maler;
    class Flaeche : WF.Panel { protected override WF.CreateParams CreateParams { get { WF.CreateParams c = base.CreateParams; c.ClassStyle |= 0x20; return c; } } protected override void OnPaintBackground(WF.PaintEventArgs e) { } protected override void OnPaint(WF.PaintEventArgs e) { } }

    Fenster3D() {
        Text = Spr.T("FPS-Overlay 3D-Test"); BackColor = Color.FromArgb(15, 18, 23); ForeColor = Color.White; KeyPreview = true; StartPosition = WF.FormStartPosition.Manual; Rectangle s = WF.Screen.PrimaryScreen.WorkingArea; int b = s.Width / 2, h = b * 9 / 16; Bounds = new Rectangle(s.Right - b - 20, s.Top + 20, b, Math.Min(h, s.Height - 40)); MinimumSize = new Size(480, 320);
        using (System.IO.Stream l = typeof(Fenster3D).Assembly.GetManifestResourceStream("logo.ico")) Icon = new Icon(l);
        zeile.Dock = WF.DockStyle.Bottom; zeile.Font = new Font("Segoe UI", 12, FontStyle.Bold); zeile.Height = zeile.Font.Height * 2; zeile.TextAlign = ContentAlignment.MiddleCenter; zeile.Text = Spr.T("Startet …"); feld.Dock = WF.DockStyle.Fill; Controls.Add(feld); Controls.Add(zeile);
        KeyDown += (o, e) => { if (e.KeyCode == WF.Keys.Escape) Close(); }; feld.Resize += (o, e) => Groesse(); FormClosing += (o, e) => { ende = true; maler?.Join(3000); };
        Shown += (o, e) => { Groesse(); IntPtr dc = GetDC(feld.Handle); maler = new Thread(() => { try { Male(dc); } catch (Exception f) { fehler = f is NotSupportedException ? 3 : 4; } if (!ende) try { BeginInvoke(new Action(Close)); } catch (InvalidOperationException) { } }) { IsBackground = true }; maler.Start(); };
        new Thread(() => { string z; while ((z = Console.In.ReadLine()) != null) werte = z; try { BeginInvoke(new Action(Close)); } catch (InvalidOperationException) { Environment.Exit(0); } }) { IsBackground = true }.Start();     // Overlay weg oder will schliessen
    }
    void Groesse() { breit = Math.Max(1, feld.ClientSize.Width); hoch = Math.Max(1, feld.ClientSize.Height); }

    void Male(IntPtr dc) {
        wglGetCurrentContext(); Format f = new Format { groesse = 40, version = 1, flags = 0x25, farbe = 32 }; int nr = ChoosePixelFormat(dc, ref f); if (nr == 0 || !SetPixelFormat(dc, nr, ref f)) throw new NotSupportedException("Bildformat");
        IntPtr c = wglCreateContext(dc); if (c == IntPtr.Zero || !wglMakeCurrent(dc, c)) throw new NotSupportedException("OpenGL");
        try {
            uint s = G<FNeu>("glCreateShader")(0x8B30), p = G<FNeu0>("glCreateProgram")(); G<FQuelle>("glShaderSource")(s, 1, new[] { BILD }, null); G<FEins>("glCompileShader")(s); G<FZwei>("glAttachShader")(p, s); G<FEins>("glLinkProgram")(p); int ok; G<FIv>("glGetProgramiv")(p, 0x8B82, out ok); if (ok == 0) throw new NotSupportedException("Programm");
            G<FEins>("glUseProgram")(p); try { G<FTausch>("wglSwapIntervalEXT")(0); } catch (NotSupportedException) { }
            FOrt ort = G<FOrt>("glGetUniformLocation"); int og = ort(p, "g"), ot = ort(p, "t"), on = ort(p, "n"); F1f f1 = G<F1f>("glUniform1f"); F2f f2 = G<F2f>("glUniform2f"); F1i i1 = G<F1i>("glUniform1i");
            string karte = (Marshal.PtrToStringAnsi(glGetString(0x1F01)) ?? "").Split('/')[0].Replace("NVIDIA ", ""); int last = 1, bilder = 0; Stopwatch uhr = Stopwatch.StartNew(), runde = Stopwatch.StartNew();
            while (!ende) {
                glViewport(0, 0, breit, hoch); f2(og, breit, hoch); f1(ot, (float)uhr.Elapsed.TotalSeconds); i1(on, last); glRectf(-1, -1, 1, 1); SwapBuffers(dc); glFinish(); bilder++; uint e = glGetError(); if (e != 0 && !ende) throw new Exception("OpenGL " + e);
                double sek = runde.Elapsed.TotalSeconds; bool anfang = uhr.Elapsed.TotalSeconds < 4; if (sek < (anfang ? .3 : 3.1416)) continue; double ms = sek * 1000 / bilder; bilder = 0; runde.Restart();
                if (anfang) last = Math.Max(1, Math.Min(64, (int)Math.Round(last * Math.Min(2, 9 / ms))));       // am Anfang auf etwa 110 Bilder je Sekunde einstellen, danach fest: so sieht man, was mehr Takt bringt
                string t = Math.Round(1000 / ms) + (anfang ? Spr.T(" FPS, stellt sich ein") : " FPS") + "   ·   " + (werte != "" ? werte : karte); try { BeginInvoke(new Action(() => zeile.Text = t)); } catch (InvalidOperationException) { return; }
            }
        } finally { wglMakeCurrent(IntPtr.Zero, IntPtr.Zero); wglDeleteContext(c); }
    }
    public static int Los() { WF.Application.EnableVisualStyles(); using (Fenster3D f = new Fenster3D()) { WF.Application.Run(f); return f.fehler; } }
}