# Implementation plan and remaining work

1. **Audited.** Pin MIT source and run portable test baselines. See ARCHITECTURE.md.
2. **Built.** .NET x64 WinForms host and local WebView2 bridge. Continue Windows shortcut translation and instrument UI accessibility checks.
3. **Working subset.** Archives, WAV assets, recovery, preferences and Crate storage. Acquire real Mac fixtures, exercise all dialogs, test interruption and serialize concurrent editor access.
4. **Working subset.** Shared live/offline Web Audio, FluidR3 GM samples, MIDI, export and stems. Next compare physical transients and route changes, test large buffers and evaluate additional articulations. Measure before choosing a native capture library. Port VocalRack with a C ABI and add sample rate tests before enabling vocal sessions.
5. **Working automation.** JSON CLI and Studio Link preview. The live Codex CLI passed composition, targeted revision, rendering and replay. Exercise interactive chat, loopback agents and custom model selection separately. Validate Python environments independently. Preserve explicit approval boundaries for interactive edits.
6. **Regression coverage.** Extend current tests with physical loopback, real projects, concurrent writes, malformed input fuzzing, cancellation and long stability runs.
7. **Portable preview.** Validate the runtime on a clean machine, resolve unported functions, then evaluate signing and an installer. Keep multimedia orchestration external through timed WAV and stem exports.

## Local singing

Optional local singing is available via the CLI. Future extensions could add automatic syllabification and in-editor note editing.
