# TEMPU for Windows · preview

An independent Windows x64 port of [Ethan+'s TEMPU](https://github.com/ethanplusai/tempu). This build shares TEMPU’s local editor and Web Audio graph with a JSON command-line composer. No music service or account is needed for editing, rendering or export.

## Sampled instruments

The portable build includes the FluidR3 GM SoundFont. Select a Sample voice under Add a layer or in the instrument selector. List all 50 supported presets with `.\tempu.exe instruments`. Piano, nylon guitar, strings, brass, Rhodes, drawbar organ and tenor sax replace the previous approximations. See [instrument choices and limits](INSTRUMENTS.md).

To try the instrument demo without an account, run these commands in PowerShell from the extracted directory.

```powershell
.\tempu.exe create examples\quartet.json quartet.tempu
.\tempu.exe edit quartet.tempu examples\flute.json woodwind.tempu
.\tempu.exe render quartet.tempu violin.wav 48000
.\tempu.exe render woodwind.tempu flute.wav 48000
```

## Compose with Codex

Run `.\tempu.exe codex status` then `.\tempu.exe codex compose "Write eight bars of original syncopated piano, bass and drums at 110 BPM" MySong` from PowerShell. The new MySong directory includes the editable project and rendered audio. See [CLI.md](CLI.md) for editing and replay. This optional mode needs a signed-in Codex CLI and uses your account allowance.

## Start

Extract the entire portable ZIP into a writable folder and run **TEMPU.Windows.exe**. Keep the SoundFonts, Web, Python and runtime files alongside it. The unsigned build includes .NET 10 and requires the Microsoft WebView2 Evergreen runtime. Use one editor instance per user. Your autosave, WebView settings, recordings, Crate, Studio Link and host.log are under %LOCALAPPDATA%\TEMPU.Windows. Copy portable projects to a safe location before clearing that folder.

The first session opens Violet Hour. Press Space to play, Ctrl+N for a blank session, Ctrl+O to open, Ctrl+S to save a portable copy and Ctrl+E for export. Select a layer to edit its pattern or mix. Use Ctrl+1 and Ctrl+2 for Arrange and Mixer. Use Ctrl+Z and Ctrl+Y for history. The original interface still exposes some Mac-only options. See [compatibility](KNOWN_LIMITATIONS.md).

To hear the included original example, run these commands in PowerShell from the extracted directory, then open song.tempu in the editor.

```powershell
.\tempu.exe create examples\demo.json draft.tempu
.\tempu.exe edit draft.tempu examples\edit.json song.tempu
.\tempu.exe render song.tempu song.wav 48000
```

See [CLI and Studio Link](CLI.md), [build and optional integrations](BUILD.md), [source audit](ARCHITECTURE.md), [plan](PORTING_PLAN.md), [testing](TESTING.md), [progress](PROGRESS.md) and [licenses](THIRD_PARTY_LICENSES.md).

## Orchestral edition

Keep the Orchestra folder beside the executables. The Sound rack offers recorded playing techniques for 13 instruments. Use [INSTRUMENTS.md](INSTRUMENTS.md) for the mapping and [CLI.md](CLI.md) for autonomous changes within a pattern. Projects without an articulation use the existing GM or synth path.

## Local singing

Use [offline singing](CLI.md#offline-female-lead-vocals) to render a female vocal from timed English syllables with CHiAKi. Try `tempu sing examples\singing.json CHiAKi.wav` after voice setup.

The [wordless vocal examples](CLI.md#expressive-wordless-vocals) use the optional neural pitch model and sustained vowel harmonies.
