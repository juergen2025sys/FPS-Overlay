<p align="center"><img src="Bilder/title.png" alt="FPS-Overlay: FPS, temperatures and load on top of your game"></p>

<p align="center">
  <b>FPS, temperatures, clock speeds, power and load, right on top of your game.</b><br>
  Windows 10/11 (64-bit) · English, Deutsch, Français, Español, Italiano, Türkçe
</p>

<p align="center">
  <a href="https://github.com/juergen2025sys/FPS-Overlay/releases/latest"><b>⬇ Download FPS-Overlay 3.4</b></a>
  &nbsp;·&nbsp; <a href="#install">Install</a>
  &nbsp;·&nbsp; <a href="#questions-and-answers">Questions</a>
  &nbsp;·&nbsp; <a href="#deutsch">Deutsch</a>
</p>

---

## What it does

| | |
|---|---|
| **In-game overlay** | FPS, 1 % low, 0.1 % low, frametime, GPU, CPU, RAM, SSD, fans, network and ping |
| **52 finished designs** | One click sets values, colors, size and position. Names, colors and values can be changed |
| **Report after every game** | Charts, stutters, temperatures and a comparison with your earlier rounds |
| **A profile for each game** | The overlay switches by itself when a game starts |
| **GPU tuning** | Optional, for NVIDIA cards: undervolting search, clocks and power limit |
| **Private** | No account, no telemetry, no update check |

## Designs

![Twelve of the 52 designs](Bilder/designs.png)

## Pick one and play

![The Presets page with a live preview](Bilder/presets.png)

## See how the round went

After each game you get a report that opens in your browser. It stays on your PC.

![Report with FPS, stutters and temperatures](Bilder/report.png)

## GPU tuning

![GPU tuning page](Bilder/gpu-tuning.png)

> **At your own risk.** Wrong values can crash the PC. The card returns to normal values after a restart unless you switch on "Apply again when Windows starts".

## Six languages

The program follows the language of Windows. You can change it any time under **General**.

![The program in six languages](Bilder/languages.png)

<sub>The numbers in the pictures are examples, not benchmark results.</sub>

## Install

1. Download `FPS-Overlay-Setup-3.4.exe` from [Releases](https://github.com/juergen2025sys/FPS-Overlay/releases/latest) and run it.
2. Set your game to **Borderless** or **Borderless window**. In true fullscreen no other window can be on top.
3. Start FPS-Overlay **before** the game and pick a design under **Presets**.

| Hotkey | |
|---|---|
| `Ctrl` + `Alt` + `O` | Overlay on/off |
| `Ctrl` + `Alt` + `Page Up` / `Page Down` | Larger / smaller |

The setup installs a small service that reads the sensors. CPU temperature, voltage and fan speeds need the free sensor driver [PawnIO](https://pawnio.eu/). The setup offers to install it if it is missing.

To remove the program, use **Windows Settings → Apps → FPS-Overlay**.

## Questions and answers

**Windows shows a warning when I start the setup.**
The file is not signed with a paid certificate. You can compare its SHA-256 with the value on the release page or build the program yourself.

**Does it work with anti-cheat?**
FPS-Overlay does not hook into games and does not bypass any protection. It only draws a transparent window on top. Whether a game accepts overlays is up to that game.

**No FPS are shown.**
Start FPS-Overlay before the game and check that the game runs borderless.

**Which hardware was it tested on?**
Mainly a Ryzen 7 9800X3D with a GeForce RTX 5090. Other hardware should work, but has been tested less. Please open an [issue](https://github.com/juergen2025sys/FPS-Overlay/issues) if a value is missing.

**What goes to the internet?**
Only a ping to `1.1.1.1` (Cloudflare) to show your latency. It is on by default. You can change the address or switch it off in the settings.

## Build it yourself

You need the .NET SDK (only for its compiler) and .NET Framework 4.8.

```powershell
powershell -ExecutionPolicy Bypass -File bauen.ps1
```

All texts are in [`Quellcode/Sprachen.txt`](Quellcode/Sprachen.txt), one line per text, separated by tabs. Corrections from native speakers are welcome.

## Third-party parts

FPS measuring by [PresentMon](https://github.com/GameTechDev/PresentMon) (MIT), sensors by [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL 2.0), sensor driver PawnIO (GPL 2.0 or later with exception). The full list is in [LIZENZEN.txt](Quellcode/LIZENZEN.txt).

---

## Deutsch

FPS-Overlay zeigt FPS, Temperaturen, Takt, Leistung und Auslastung direkt im Spiel.

1. `FPS-Overlay-Setup-3.4.exe` unter [Releases](https://github.com/juergen2025sys/FPS-Overlay/releases/latest) laden und starten.
2. Das Spiel auf **Randlos** oder **Rahmenloses Fenster** stellen.
3. FPS-Overlay **vor** dem Spiel starten und unter **Fertige Anzeigen** ein Design wählen.

Die Sprache richtet sich nach Windows und lässt sich unter **Allgemein** ändern. Das Setup ist nicht signiert, deshalb kann Windows eine Warnung zeigen. GPU-Tuning geschieht auf eigene Gefahr.