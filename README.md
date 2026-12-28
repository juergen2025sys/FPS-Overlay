# FPS-Overlay

Shows FPS, temperatures, clock speeds, power and load on top of your game. Windows 10/11, 64 bit.
Languages: English, Deutsch, Français, Español, Italiano, Türkçe.

- 50+ ready-made designs, one click each; values, names and colors can be changed
- FPS, 1 % low, 0.1 % low and frametime (measured by Intel PresentMon)
- After every game: a report with charts, stutters, bottleneck and comparison with earlier rounds
- Each game can have its own profile
- Optional GPU tuning for NVIDIA cards (undervolting search, clock, power limit)

The program does not hook into games. It only draws a transparent window on top, so set the game to **borderless** mode.
It does not bypass any anti-cheat; whether a game accepts overlays is up to the game.

## Install

Download `FPS-Overlay-Setup-3.4.exe` from *Releases* and run it. The file is not signed, so Windows may show a warning.
The setup installs a small service that reads the sensors. CPU temperature, voltage and fan speeds need the free sensor driver PawnIO, which the setup can install as well.

GPU tuning is used at your own risk: wrong values can crash the PC. All values return to normal after a restart unless you choose otherwise.

## Privacy

No telemetry, no update check. The only thing sent to the internet is an optional ping to 1.1.1.1 (can be changed or switched off under *General*).

## Build

Needs the .NET SDK (compiler only) and .NET Framework 4.8.

```powershell
powershell -ExecutionPolicy Bypass -File bauen.ps1
```

Translations are in `Quellcode/Sprachen.txt`, one line per text, separated by tabs. Corrections are welcome.

## Third-party parts

See [LIZENZEN.txt](Quellcode/LIZENZEN.txt): PresentMon (MIT), LibreHardwareMonitorLib (MPL 2.0), PawnIO (GPL 2.0+ with exception) and others.

---

**Deutsch:** Zeigt FPS, Temperaturen, Takt und Auslastung im Spiel. Setup aus *Releases* laden und starten, das Spiel auf „Randlos“ stellen. Die Sprache richtet sich nach Windows und lässt sich unter „Allgemein“ ändern.