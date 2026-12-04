# msp-tweaker

**Honest about every gain.** A Windows tweaker for games that looks for real problems (driver defaults that cut clocks, Wi-Fi scans that spike ping, CPU parking that fails, a game's frame queue) and says how sure each fix is. Every tweak carries an impact tag: *measured*, *depends on your setup*, *small* or *debated*. Debated tweaks, including some that tests measured as worse, are offered with that warning instead of being hidden, so you can measure them yourself.

Each tweak shows what it does, when it helps, its trade-offs and the exact change it makes. Applying or reverting one shows each step live: restore point, write, verify. The status of every tweak is read live from Windows. The UI has light and dark themes and comes in English, Portuguese, Spanish, French, German, Dutch, Turkish, Russian, Greek and Arabic (right to left). You can switch both in the title bar, and the app remembers your choice. There is no account, no telemetry and no online catalog: everything the app needs ships inside the exe.

## Download

1. Download [`msp-tweaker.exe`](https://github.com/Minessp/msp-tweaker/releases/latest/download/msp-tweaker.exe) from the latest release.
2. Double-click it and accept the administrator prompt.
3. If SmartScreen says "Windows protected your PC", click **More info**, then **Run anyway**. This appears because the file is not code-signed.

You do not need to install anything, and you do not need .NET. Before you delete the app, revert the tweaks you applied.

## Tweaks

The **System** tab holds Windows and driver tweaks; **Games** holds per-game settings (Fortnite for now). A tweak only shows as available when it applies to your hardware. The other tabs are tools, described under [Tools](#tools).

| Tab | Group | Tweak | Impact | Risk | Reboot |
| --- | --- | --- | --- | --- | --- |
| System | NVIDIA driver | CUDA without dropping the memory clock | measured | Driver |  |
| System | NVIDIA driver | 10 GB NVIDIA shader cache | depends on setup |  |  |
| System | NVIDIA driver | Low latency for DX11 games without Reflex | measured |  |  |
| System | Processor | Global timer resolution | measured | Kernel | yes |
| System | Processor | Ryzen X3D: games on the V-Cache cores | measured |  |  |
| System | Network | Wi-Fi without background scans | measured |  |  |
| System | Network | Intel I225/I226: repair RSS | measured | Driver | yes |
| System | Network | Network throttling off | debated |  |  |
| System | Network | Nagle's algorithm off | depends on setup |  | yes |
| System | Network | Network adapter stays powered | depends on setup | Driver | yes |
| System | Network | Wi-Fi without power saving | depends on setup |  |  |
| System | Network | Ethernet without power saving (EEE / Green) | depends on setup | Driver |  |
| System | Network | Windows Update does not saturate the connection | depends on setup |  |  |
| System | Network | Ethernet without interrupt moderation | debated | Driver |  |
| Games | Game settings | Performance rendering mode | measured |  |  |
| Games | Game settings | NVIDIA Reflex On + Boost | measured |  |  |
| Games | Game settings | Frame rate cap for G-Sync/FreeSync | measured |  |  |
| System | Power | USB without selective suspend | depends on setup |  |  |
| System | Power | Power throttling off | depends on setup |  |  |
| System | Power | Processor idle states off | debated | Driver |  |
| System | Power | Max Performance power plan | small |  |  |
| System | Priority | High CPU priority for games | depends on setup |  |  |
| System | Priority | Multimedia scheduler: game profile | debated |  |  |
| System | Priority | Foreground boost with short time slices | debated |  |  |
| System | Priority | Game Mode on | small |  |  |
| System | Memory and disk | Hibernation and Fast Startup off | small |  | yes |
| System | Memory and disk | No last-access timestamps | small |  | yes |
| System | Memory and disk | SysMain (Superfetch) off | debated |  |  |
| System | Memory and disk | Memory compression off | debated |  | yes |
| System | Input | Mouse acceleration off | depends on setup |  | yes |
| System | Input | Fastest key repeat | small |  | yes |
| System | Services | Store apps do not run in the background | small |  |  |
| System | Services | Xbox services off | small |  |  |
| System | Services | Printing and fax services off | small |  |  |
| System | Services | Error reporting off | small |  |  |
| System | GPU | Background recording off | depends on setup |  |  |
| System | GPU | Optimizations for windowed games | depends on setup |  |  |
| System | GPU | Hardware-accelerated GPU scheduling | debated | Driver | yes |
| System | Kernel & boot | Memory Integrity (HVCI) off | measured | Kernel | yes |
| System | Kernel & boot | Hypervisor and VBS off | measured | Kernel | yes |
| System | Kernel & boot | Spectre/Meltdown mitigations off | debated | Kernel | yes |
| System | Kernel & boot | Clean boot clock "tweaks" | debated | Driver | yes |
| System | Kernel & boot | Message-signaled interrupts (MSI) on GPU and network | depends on setup | Kernel | yes |

NVIDIA settings are written to the global driver profile through NVAPI, the same store the NVIDIA Control Panel uses. Fortnite settings edit `%LOCALAPPDATA%\FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini`; close the game first, because it rewrites that file when it exits. The Wi-Fi tweak installs a logon task that runs `msp-tweaker.exe --wifi-guard`, because Windows turns background scanning back on after every reconnect.

**Impact:** *measured* has a source in the tweak's description; *depends on your setup* helps only in the case it names; *small* is real but you may not feel it; *debated* means tests disagree and some measured it worse. The list shows the tag as signal bars, and **Apply all** on the Home page only takes measured tweaks without driver or kernel risk.

**Risk:** no icon means safe and instantly reversible. A triangle marks driver settings, a lightning bolt marks kernel or security changes. Marked tweaks ask for confirmation and create a restore point first.

## Tools

- **Network.** Pick your country once. *Game server ping* measures the 8 regions nearest to it for games whose servers are publicly known: Fortnite (Epic's own ping hosts), CS2, Dota 2, Deadlock and TF2 (Valve's relay list, fetched live from Steam) and six Amazon GameLift games (GameLift's UDP ping beacons). Only games with a sourced endpoint are listed, so the number is the real path to the game's servers. *DNS* times every public resolver in `Data/dns.json` that serves your country (raw UDP queries, all servers in parallel) and can switch your adapter to the fastest; *Back to original* restores your previous servers or DHCP. A faster resolver speeds up launchers and logins, not in-game ping. The *connection test* pings your router and 1.1.1.1 to show whether loss starts at home or past it.
- **Memory.** Live in-use, standby, modified and free memory, plus a map in the style of RAMMap: every physical page by what it holds and the list it sits on (read through the same memory-manager query RAMMap uses, 16 GB in under a second), standby and repurposed pages by priority, per-process working sets, and the physical address ranges. RAMMap's *Empty* commands are there with what each one moves: trim background apps (keeps the game), empty all working sets, empty the system working set, flush the modified list, purge standby or only priority 0, and combine identical pages. It can also clear standby automatically (more than 1 GB standby and less than 1 GB free, checked every 5 s) while the app is open. None of this makes a game faster unless free memory runs out; the page says so.
- **Timer.** Pick the timer resolution to keep, from the finest your PC supports (0.500 ms on most) to the 15.625 ms default, with presets, a slider and a 0.001 ms stepper. A logon task runs `msp-tweaker.exe --timer <value>` (about 12 MB, no window), so it holds with the app closed. A Sleep(1) test charts 100 calls against the 1 ms line. Pair it with *Global timer resolution* on the System tab, or Windows 11 gives the fine timer only to the process that asks for it.
- **Disk.** A map of a drive in the style of WinDirStat: contents with size bars, file types by share, and a treemap colored by type. NTFS drives are read straight from the master file table (1.6 million files in about 6 s); other file systems are walked folder by folder. Select a block to show it in Explorer or move it to the Recycle Bin after a confirmation. The drive root, Windows and NTFS system files are never offered for deletion.
- **Debloat.** Removes preinstalled apps from a fixed list for your user, through Windows' own package manager; apps that run in the background are marked as the ones that cost memory and CPU. *Reinstall* re-registers the copy Windows keeps, or points you to the Store. Startup apps are turned on and off with the same flag Task Manager uses; nothing is deleted.

### Left out on purpose

These have no measured gain, or cannot be done safely:

- **BBR2, autotuning off, RWIN, "gaming DNS":** TCP-only or no effect on game traffic; a faster DNS speeds up logins, not ping.
- **Interrupt affinity, xHCI interrupt moderation:** need per-machine measurement; the last one needs a vulnerable kernel driver.
- **NVIDIA "Prefer maximum performance", forced Resizable BAR:** no measurement, or mixed results per game.
- **Fortnite `Engine.ini` cvars and "fps" launch flags:** ignored by shipping builds or unmeasured; `-NOTEXTURESTREAMING` hurts 3 to 4 GB cards.
- **Privacy, appearance and "energy profile" categories, BIOS and per-app tuners:** not about game performance.
- **RAMMap's File Summary:** file names per page need a kernel driver.
- **Games without a public server endpoint:** a ping to a guessed host or an anycast address shows a number unrelated to the game's servers, so those games are not listed.

## Safety

- **State is read from the live system.** The app does not rely on what it remembers. "Optimal" means there is nothing to do.
- **Every change is backed up.** Before it writes anything, the app saves the original value in `HKLM\SOFTWARE\msp-tweaker`. **Revert** restores that exact value. The backup is in HKLM so a standard user cannot plant values that Revert would then apply as admin.
- **Restore point.** Before the first marked tweak in a session, the app creates a system restore point. If Windows refuses, you can cancel or continue without one.
- **BitLocker.** If BitLocker is on, the app suspends it for one reboot before it changes boot settings, so Windows does not ask for the recovery key.

## Requirements

- Windows 10 or 11, x64
- Administrator rights. The app always runs elevated.
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), which Windows 11 and updated Windows 10 already have. The app offers the download page if it is missing.
- To build: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Node.js](https://nodejs.org/) 24 or newer

## Build from source

```powershell
git clone <repo-url> msp-tweaker
cd msp-tweaker
dotnet build
.\bin\Debug\net10.0-windows10.0.19041.0\win-x64\msp-tweaker.exe
```

`dotnet build` also builds the interface in `ui/` (Svelte and Vite; `npm ci` runs the first time) and embeds it in the exe. Windows shows a UAC prompt. If you use `dotnet run`, run it from an **administrator** terminal, because a normal terminal cannot start an elevated app.

To work on the interface alone, run `npm run dev` in `ui/`: it serves the page with sample data in place of the Windows calls.

### Single executable

```powershell
dotnet publish -c Release
```

Output: `bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\msp-tweaker.exe`. This is one self-contained file.

### Releases

Every push to `main` that changes more than Markdown files runs `.github/workflows/release.yml`. It builds the exe on GitHub and publishes it as release `v1.0.<run number>`, with notes generated from the commits.

### Logo

The logo is drawn once in `ui/src/lib/Logo.svelte`; `Assets\msp-tweaker.ico` is a pre-rendered copy of it.

### Self-test

```powershell
msp-tweaker.exe --selftest
```

This checks the parsers for `powercfg`, `bcdedit` and the backup format, the DNS packet code, the game list, the NTFS record and run-list parser, the disk tree sums, that tweak ids are unique, and that every translation covers the labels and keeps its format holes. It does not change the system. `npm test` in `ui/` checks the treemap layout.

## License notes

The app embeds the [IBM Plex](https://github.com/IBM/plex) Sans, Sans Arabic and Mono typefaces (`Fonts/OFL.txt`) and [Saira](https://github.com/Omnibus-Type/Saira), all under the SIL Open Font License 1.1.
