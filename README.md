<p align="center"><img src="images/title.png" width="620" alt="FPS-Overlay: FPS, temperatures and load on top of your game"></p>

<p align="center">
  <b>FPS, temperatures, clock speeds, power and load, right on top of your game.</b><br>
  Windows 10/11 (64-bit) · English, Deutsch, Français, Español, Italiano, Türkçe
</p>

<p align="center">
  <a href="https://github.com/juergen2025sys/FPS-Overlay/releases/latest"><b>⬇ Download FPS-Overlay 3.5</b></a>
  &nbsp;·&nbsp; <a href="#why-this-tool-exists">Why</a>
  &nbsp;·&nbsp; <a href="#install">Install</a>
  &nbsp;·&nbsp; <a href="#questions-and-answers">Questions</a>
  &nbsp;·&nbsp; <a href="#deutsch">Deutsch</a>
</p>

---

## Why this tool exists

It started with a simple problem: the overlay I had been using no longer showed up in Battlefield 6 on my PC. I only wanted to see my FPS and temperatures while playing, so this became its own small program.

A few things bothered me about overlays, and they shaped this one:

- **Readable on a 4K screen.** Small gray numbers in a corner are no help in the middle of a fight. The designs use large, clear digits, and the size can be changed while you play.
- **It must not cover the game.** The background is transparent, and you decide how much of it you see.
- **It should look good right away.** I did not want to spend an evening building a layout. You pick a finished design with one click and change only what you like.
- **Show the values I care about.** For example the SSD the game is really installed on, the clock speed of the cores, or the fans.
- **Explain what happened.** A number on the screen is gone after a second. That is why there is a report after each game: how smooth it was, when it stuttered and how warm the PC got.
- **Leave the game alone.** The program does not hook into the game. It only reads what Windows and the hardware report.

What began as a few numbers on the screen has grown into 52 designs, six languages, game profiles, sensor graphs and a tuning page. It is a hobby project, it is free, and it is here because others may have the same problem.

## What you get

<table>
<tr>
<td width="46%"><a href="images/designs.png"><img src="images/designs.png" alt="Twelve of the 52 designs"></a></td>
<td>

**52 finished designs**

From a single FPS number to gauges, a radar or a tube radio. One click sets values, colors, size and position. Names, colors and values can be changed afterwards.

Available values: FPS, 1 % low, 0.1 % low, frametime, GPU, CPU, RAM, SSD, fans, network and ping.

</td>
</tr>
<tr>
<td><a href="images/presets.png"><img src="images/presets.png" alt="The Presets page with a live preview"></a></td>
<td>

**Live preview and game profiles**

You see every change at once on the right. You can also give each game its own profile. The overlay then switches by itself when that game starts.

</td>
</tr>
<tr>
<td><a href="images/report.png"><img src="images/report.png" alt="Report with FPS, stutters and temperatures"></a></td>
<td>

**A report after every game**

It opens in your browser and stays on your PC. You get charts, stutters with a likely cause, temperatures and a comparison with your earlier rounds.

</td>
</tr>
<tr>
<td><a href="images/sensors.png"><img src="images/sensors.png" alt="Sensors page with a graph for every value"></a></td>
<td>

**Sensors with graphs** (new in 3.5)

Every value with its own graph of the last 5 minutes. Point at a row to see min, average and max. You can write the values to a CSV file or save the page as a picture.

</td>
</tr>
<tr>
<td><a href="images/hardware.png"><img src="images/hardware.png" alt="Graphics card and processor pages"></a></td>
<td>

**Graphics card and processor in detail** (new in 3.5)

Chip, memory, bus width, PCIe link, BIOS, driver, Resizable BAR, what limits the clock right now, code name, caches, motherboard and RAM modules. These pages only read, they change nothing.

</td>
</tr>
<tr>
<td><a href="images/gpu-tuning.png"><img src="images/gpu-tuning.png" alt="GPU tuning page"></a></td>
<td>

**GPU tuning (optional)**

For NVIDIA cards: undervolting search, clocks and power limit.

**At your own risk.** Wrong values can crash the PC. The card returns to normal values after a restart unless you switch on "Apply again when Windows starts".

</td>
</tr>
<tr>
<td><a href="images/languages.png"><img src="images/languages.png" alt="The program in six languages"></a></td>
<td>

**Six languages**

The program follows the language of Windows. You can change it any time under **General**.

</td>
</tr>
</table>

<sub>Click a picture to enlarge it. The numbers in the pictures are examples, not benchmark results.</sub>

**Private:** no account, no telemetry, no update check.
## Install

1. Download `FPS-Overlay-Setup-3.5.exe` from [Releases](https://github.com/juergen2025sys/FPS-Overlay/releases/latest) and run it.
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
powershell -ExecutionPolicy Bypass -File build.ps1
```

All texts are in [`src/Sprachen.txt`](src/Sprachen.txt), one line per text, separated by tabs. Corrections from native speakers are welcome.

## Third-party parts

| Part | License |
|---|---|
| [PresentMon](https://github.com/GameTechDev/PresentMon) 2.6.1, Intel Corporation | MIT |
| [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 0.9.6 | [MPL 2.0](licenses/MPL-2.0.txt) |
| [RAMSPDToolkit](https://github.com/Blacktempel/RAMSPDToolkit), [DiskInfoToolkit](https://github.com/Blacktempel/DiskInfoToolkit), [BlackSharp.Core](https://github.com/Blacktempel/BlackSharp), Florian K. | [MPL 2.0](licenses/MPL-2.0.txt) |
| [HidSharp](https://software.seekye.com/hidsharp) 2.6.4, James F. Bellinger | [Apache 2.0](licenses/Apache-2.0.txt) |
| [PawnIO](https://github.com/namazso/PawnIO) 2.2.0, namazso | [GPL 2.0 or later](driver/PawnIO-Lizenz.txt) with [exception](licenses/PawnIO-notice-and-exception.txt) |
| [PawnIO.Modules](https://github.com/namazso/PawnIO.Modules) 0.2.12 (`Nvidia.bin`), namazso | [LGPL 2.1 or later](driver/PawnIO-Module-Lizenz.txt) |
| System.* libraries, Microsoft Corporation | MIT |
| Chip names from [pci.ids](https://pci-ids.ucw.cz/), The PCI ID Project | BSD 3-Clause |
| Processor code names from [libcpuid](https://github.com/anrieff/libcpuid), Veselin Georgiev | BSD 2-Clause |

All parts are unmodified, except the two name lists: they were shortened and converted into [`src/Chips.txt`](src/Chips.txt). The source code of PawnIO and PawnIO.Modules is attached to the [release](https://github.com/juergen2025sys/FPS-Overlay/releases/latest) as `Third-party-sources-3.5.zip`. Copyright notices and the MIT and BSD texts are in [LIZENZEN.txt](src/LIZENZEN.txt).
---

## Deutsch

FPS-Overlay zeigt FPS, Temperaturen, Takt, Leistung und Auslastung direkt im Spiel. Neu in 3.5: Sensoren mit Kurven und je eine Seite mit allen Angaben zu Grafikkarte und Prozessor.

**Warum es das Tool gibt:** Mein bisheriges Overlay erschien auf meinem PC in Battlefield 6 nicht mehr. Ich wollte beim Spielen nur meine FPS und Temperaturen sehen: gut lesbar in 4K, durchsichtig, damit nichts vom Spiel verdeckt wird, und ohne erst lange ein Layout zu bauen. Daraus ist dieses Hobbyprojekt entstanden.

1. `FPS-Overlay-Setup-3.5.exe` unter [Releases](https://github.com/juergen2025sys/FPS-Overlay/releases/latest) laden und starten.
2. Das Spiel auf **Randlos** oder **Rahmenloses Fenster** stellen.
3. FPS-Overlay **vor** dem Spiel starten und unter **Fertige Anzeigen** ein Design wählen.

Die Sprache richtet sich nach Windows und lässt sich unter **Allgemein** ändern. Das Setup ist nicht signiert, deshalb kann Windows eine Warnung zeigen. GPU-Tuning geschieht auf eigene Gefahr.