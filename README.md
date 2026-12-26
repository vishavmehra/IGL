# IGL: Your voice is the strategy

[![core-tests](https://github.com/vishavmehra/IGL/actions/workflows/core-tests.yml/badge.svg)](https://github.com/vishavmehra/IGL/actions/workflows/core-tests.yml)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-blue.svg)](LICENSE)

IGL is a short booth game in which you are the in-game leader of a squad of four: hold one button,
call where the enemies are, and tell your squad where to go. Speech is recognised on the PC itself,
so the game needs no internet.

![A round of IGL: the squad on the arena while an enemy at B main is called](media/round.jpg)

**No microphone? Press Ctrl+Shift+K** for keyboard mode. It also turns on by itself when no
microphone is found.

<!-- MISSING: GIF of a player calling and the squad moving. -->
<!-- MISSING: demo video link (public YouTube, under 3 minutes). -->

A fan-made entry for the Cloud9 x JetBrains "Sky's The Limit" 2026 hackathon, Category 3
(Event Mini Game). It is not an official Cloud9 or JetBrains product, and neither company endorses it.
The arena, names, art and sounds are original.

## Play it

**No download is published yet.** Until then, [build it from source](#build-from-source-windows).
You need Windows 10 or 11 (64-bit) and a headset with a microphone, or just the keyboard.

**System requirements.** 8 GB of memory or more: in a 5-minute run of the exported game, with the
speech model loaded, it used up to 810 MB. It draws with Direct3D 12. It has been run on one
development laptop with an RTX 2060; weaker PCs have not been tried.

<!-- MISSING: download links (itch.io page and GitHub Release zip) and the unzip-and-run steps. -->

## How to play

1. Press **Space** to start. Stay quiet while the game tunes to the room.
2. **Hold Space**, speak, let go. Hold it every time you talk.
3. When enemies appear, call them: **"two b main"**, "one mid", "vent".
4. Send your squad before the attack: **"rotate a"**, "rotate b", "hold", "push mid", "fall back".
5. Play three rounds, hear your best call in your own voice, enter three initials.

Zones: A long, A short, A site, mid, tower, garden, B main, B site, vent. The count is optional.
Speak English. PageUp, PageDown, F13 to F15 and a gamepad's A or shoulder buttons also work as the
talk button, so a USB foot pedal or arcade button that sends one of these will do.

### Keyboard mode

| Call a zone | Key | Call a zone | Key | Give an order | Key |
| --- | --- | --- | --- | --- | --- |
| A Long | 1 | Garden | 6 | Rotate to A | Q |
| A Short | 2 | B Main | 7 | Rotate to B | W |
| A Site | 3 | B Site | 8 | Hold | E |
| Mid | 4 | Vent | 9 | Push mid | R |
| Tower | 5 | | | Fall back | T |

Use the number row. **Shift** + number means two enemies there, **Ctrl** + number means three.
Space still starts the game. Keyboard scores are kept on a separate board.

## Booth setup

**Hardware:** one Windows PC, a headset with a boom microphone, and optionally a USB talk button and
a second monitor for the leaderboard. A headset with a boom microphone helps most in a loud hall. For
an event, bring a spare headset, a USB hub and mic covers or wipes, because strangers share the
headset. The talk button has not been tried with real hardware.

1. Unzip the game to a local folder, not a network drive (or build it, below). Plug in the laptop, set
   its power plan to high performance, and set display scaling to 100% or 125%.
2. Set the headset as the default input and output in Windows. Turn off sleep and notifications.
3. Start the game with **START-BOOTH.cmd** (in the Windows build), which starts it again if it
   crashes. It should be fullscreen; press **F11** if it is not.
4. With two monitors, the leaderboard opens on the second one. If the screens are the wrong way
   round, press **Ctrl+Shift+S**.
5. Press **Ctrl+Shift+M** in the venue. Speak, check that the level bar moves and the right
   microphone is named, and move the microphone if needed.
6. Play one session yourself, then clear today's board (**Ctrl+Shift+L** twice).

At the end of the day, quit with **Ctrl+Shift+Q** twice, then wipe the headset. That also ends the
starter. After 5 crashes in 10 minutes it stops and shows **CALL STAFF**; the time and exit code of
each exit are in `booth.log`, in the game's user folder. Running `IGL.exe` directly also works.

<!-- MISSING: measured booth numbers (players per hour, session length) from a real event or playtest. -->

### Staff keys

| Keys | Action |
| --- | --- |
| Ctrl+Shift+R | Reset to the start screen |
| Ctrl+Shift+M | Show or hide the microphone test panel and the staff key list |
| Ctrl+Shift+D | Switch to the next microphone (remembered) |
| Ctrl+Shift+K | Keyboard mode on or off (remembered). It cannot be turned off while there is no working microphone |
| Ctrl+Shift+S | Two monitors: swap game and leaderboard. Three or more: move the leaderboard on |
| Ctrl+Shift+I | Remove the last leaderboard entry |
| Ctrl+Shift+L, twice within 3 s | Clear today's leaderboard |
| Ctrl+Shift+Q, twice within 3 s | Quit |
| F11 | Fullscreen on or off (remembered) |

Alt+F4 and the close button are ignored on purpose, so a visitor cannot close the game.

### If something is wrong

| What you see | What to do |
| --- | --- |
| "Say again?" often | Ctrl+Shift+M: check the microphone name. Move the boom to the corner of the mouth |
| "Keyboard mode" banner | Plug in the headset, check mute and the Windows microphone permission. Ctrl+Shift+M shows the reason |
| Calls appear while the player is silent | Check that the talk button is not stuck; plug it in again |
| Leaderboard not on the second monitor | Check the monitor is connected and set to extend the desktop, then Ctrl+Shift+S |
| Stutter | Plug in the laptop and use the high performance power plan |
| The game closed or crashed | START-BOOTH.cmd starts it again by itself; otherwise start it again. The leaderboard is saved in a way that survives a crash. Note the time for a bug report |
| Wrong microphone | Ctrl+Shift+D |
| No sound | Check the output device in Windows |
| A screen seems stuck | Ctrl+Shift+R |

Files are in `%APPDATA%\Godot\app_userdata\IGL\`: `leaderboard.json`, `sessions.log`, `settings.cfg`.

## How it works

```text
 keyboard ----------------------------+
 microphone -> voice detection -> Vosk +--> inputs
                                            |
                                            v
      src/IGL.Core   pure C#: phrase parser, rounds, scoring, squad, fights, session, board
                                            |
                                     events + snapshot
                                            v
      game/          Godot 4 shell: screens, audio, input, second window, files
```

- **Offline speech.** [Vosk](https://alphacephei.com/vosk/) listens only for a fixed list of game
  phrases, which keeps the choice small and needs no server.
- **Fast orders.** A complete order such as "rotate b" can be acted on while the button is still held.
- **Fair timing.** Your reaction is measured from when you start speaking, not from when recognition
  finishes.
- **Deterministic rules.** The rules engine has no Godot code, files, network, clock or unseeded
  randomness. Time goes in as tick lengths and randomness comes from a seed, so tests can play whole
  sessions.
- **Teammates are scripted, not learned.** An order sends each of the four to a set place along the
  arena's paths after a short reaction delay, and a very small behaviour tree shows each one as
  fighting, moving or holding. They make no plans of their own: you are the leader.
- **Teammates** answer out loud, with a caption for every line. The voices are computer-generated,
  made in advance with Piper; nothing is generated while you play.

### Scoring and fairness

All the numbers are in [`Balance.cs`](src/IGL.Core/Config/Balance.cs).

| What you did | Points |
| --- | --- |
| Right zone / neighbouring zone | +100 / +40, plus up to +150 for speed |
| Wrong zone / called your own teammate | -50 / -75 |
| Right count / wrong count | +50 / -10 |
| Right calls in a row | +25 more each time, up to +100 |
| Right site ordered in time / too late / wrong site | +200 / +80 / -100 |
| Said "hold" while a fake (one of your own) was showing | +120 |
| Won the round | +200 |

- A call up to 1.2 seconds after the enemy vanished still counts.
- Your squad needs up to 5 seconds to rotate, so order early.
- Fights are odds, not certainty. More defenders, an early rotation and good calls help. The chance
  is never above 95% or below 5%.
- Round one is gentle: a correct rotation in time gives at least an 85% chance to win.
- Difficulty adapts between rounds, never during one.

These numbers come from design and simulation. They have not been tuned with real players.

### Booth behaviour

- A session is capped at 150 seconds.
- If a player walks away during a round, the game resets after 45 seconds without input.
- Reset replaces the whole session state in one step.
  [Reset tests](tests/IGL.Core.Tests/Session/ResetContractTests.cs) cover the rules engine from every
  phase.
- The leaderboard shows a daily top ten and keeps an all-time best, in a local file.

## What has been tested

- Automated unit, contract and simulation tests for the rules engine and the speech processing.
- Voice, with **synthetic recordings** played into the real game over 14 full sessions: from button
  release to the squad moving, median 317 ms, 95th percentile 350 ms.
- **Not yet tested:** a person speaking to it, a noisy room, two monitors, a full hour unattended.

<!-- MISSING: results with real people (who, how many, what was recognised). -->
<!-- MISSING: noisy-room result. -->
<!-- MISSING: 60-minute soak of the exported build (sessions, memory growth, crashes). -->

## Questions reviewers ask

| Question | Answer |
| --- | --- |
| I don't have a microphone | Press Ctrl+Shift+K for keyboard mode |
| A Mac says the app can't be opened | The app is unsigned: run the `codesign` commands in the zip, then right-click, Open, and allow the microphone. Untested: nobody has run it on a Mac |
| Is my voice recorded? | No. Audio is held in memory only, for recognition and the replay; it is never written to disk or sent |
| Does it need the internet? | No, not to play |

## Report a bug

[Open an issue](https://github.com/vishavmehra/IGL/issues) with this filled in. Leave out names and
other personal details.

```text
Build version (top corner of the start screen):
OS and machine:
Mic/headset:
What happened:
What you expected:
Round/phase:
```

## Build from source (Windows)

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and
[Godot 4.7.2, .NET edition](https://godotengine.org/). An internet connection is needed once, for
NuGet packages and the speech model (about 40 MB). Run in PowerShell:

```powershell
git clone https://github.com/vishavmehra/IGL
cd IGL
powershell -ExecutionPolicy Bypass -File tools\fetch_model.ps1
dotnet build game/IGL.Game.csproj
godot --path game --import
godot --path game
```

`godot` means your Godot .NET executable; use its full path if it is not on `PATH`. If the first
import of a fresh copy crashes, run it again.

To make a program that needs neither Godot nor .NET, install the Godot 4.7.2 export templates and run
`.\tools\export.ps1`. It builds `export\windows` and a zip in `export\`.

In a debug run, **F5** opens a box where a typed phrase is treated as speech, and **F3** shows timing
information. Neither is in the released program.

### macOS (untested)

**Nobody has run IGL on a Mac.** `tools/fetch_model.sh` fetches the model, and
`.\tools\export.ps1 -Platform macos` builds `IGL-<version>-macos.zip` from Windows (it needs Python). The app is unsigned:
run the two `codesign` commands the script prints, then right-click, Open, and allow the microphone.

## Tests

```powershell
dotnet test tests/IGL.Core.Tests
dotnet test tests/IGL.Voice.Tests
python -m unittest discover -s tools/tests
```

## Built with JetBrains

**[PLACEHOLDER: which JetBrains tools were used and what each one did, with screenshots. To be
written only after that work has really been done.]**

**AI use.** Claude models planned, wrote and reviewed code, with Claude Code. The project owner chose
the idea and makes the decisions.

## Privacy and offline

- **Voice stays in memory.** Audio is held only for the current session, for recognition and the
  replay. At reset the game wipes its own copies and replaces the speech recogniser, so nothing said
  carries over to the next player. It is never written to disk or sent anywhere. With the button up,
  the microphone level is measured and the audio is dropped.
  [A test](tests/IGL.Core.Tests/Contracts/NoAudioPersistenceTests.cs) guards the speech code against
  file writes.
- **No network at runtime.** The game code makes no network calls. For the rules engine this is
  enforced by [banned-API rules](src/IGL.Core/BannedSymbols.txt) and a
  [test](tests/IGL.Core.Tests/Contracts/NoNetworkTests.cs).
- **What is saved, on this PC only:** the leaderboard (initials, score, title, fastest reaction,
  date), one summary line per session with no words and no initials, and staff settings. Godot may
  also write its usual log file.

## Third-party components

| Component | Use | Licence |
| --- | --- | --- |
| [Godot Engine](https://godotengine.org/license/) 4.7.2 and its built-in font | Game shell | MIT; engine third-party notices apply |
| .NET 8 | Runtime and SDK | MIT |
| [Vosk](https://alphacephei.com/vosk/) 0.3.38 | Speech recognition | Apache-2.0 |
| vosk-model-small-en-us-0.15 (downloaded, not in this repository) | Speech model | Apache-2.0 as listed by Alpha Cephei |
| GCC runtime libraries and winpthreads, shipped inside the Vosk package | Windows runtime | GPL-3.0 with the GCC Runtime Library Exception 3.1; MIT and BSD style. Texts in `tools/licences` |
| xUnit | Tests | Apache-2.0 |
| Microsoft.NET.Test.Sdk, BannedApiAnalyzers | Tests and build checks | MIT |
| Big Shoulders Display and Archivo, in `game/fonts` | Fonts | SIL OFL 1.1 (texts next to the fonts) |
| Teammate voice lines in `game/audio/voice` | Made with [Piper](https://github.com/OHF-Voice/piper1-gpl) (development tool, not shipped) | See below |
| Sound effects and music in `game/audio` | Made by `tools/gen_sfx.py` for this project | Own work |

**Voice credits.** Vale: Piper voice en_GB-alba-medium, trained on the
[Alba speech corpus](https://datashare.ed.ac.uk/handle/10283/3270) (Cassia Valentini-Botinhao and
Junichi Yamagishi, University of Edinburgh) and fine-tuned from a voice trained on the Hi-Fi TTS
dataset, both [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/); the clips were trimmed,
levelled, brightened and given a radio effect. Nova (en_US-kristin) and the commander (en_US-norman): LibriVox recordings, public domain.
Rook (en_US-joe) and Echo (en_US-mike): CC0. Licences are as stated on the Piper model cards.

An exported build includes `THIRD-PARTY.txt` with the licence texts.

## Licence

[MIT](LICENSE).
