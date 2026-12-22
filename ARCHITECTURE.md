# Phase 1 source audit and Windows design

Baseline [ethanplusai/tempu, 0.3.0](https://github.com/ethanplusai/tempu/tree/e2820ca985d90fe337b18bfc886a376121781801), e2820ca985d90fe337b18bfc886a376121781801, 2026-12-21. MIT, copyright (c) 2026 Ethan+. Reviewed README, docs/architecture.md, build and review scripts, CI, Studio, Voice, Web, Python entry points and Tests. The upstream checkout stays independent. All upstream paths below refer to that commit.

## Actual program

build.sh constructs a macOS 14 .app with Swift 5, Objective-C++17 ARC, Info.plist, icon and bundled resources. build-review.sh supplies the review variant. There is no front-end package build. Web/index.html orders local classic scripts under a restrictive CSP. Studio/main.swift supplies a main-frame WKScriptMessageHandlerWithReply and injects mode flags. Web/audio.js sends {op,value,...extra} to webkit.messageHandlers.tempu.postMessage, receiving a Promise for a JSON-compatible value or an error. Native callbacks also push transport, device, MIDI, speech and agent activity to JS. Long-running requests are dispatched separately from UI dialogs. No HTTP server is needed.

Web/actions.js starts restore → status → model/preferences → recover/prepare → setup → Crate → paint. Web/song.js owns valid, applyPlan and selection rules. Web/producer.js and tools.js expand constrained edits. Chat can preview, discard or keep an edit. Local autosaves are a raw score or {recovery:1,take} with old/new scores excluding live buffers. Studio/Services.swift archive/unpack instead write portable UTF-8 JSON {song,audio}, including .relay on read. audio maps IDs to base64 RIFF WAV for tracks and references. Remap each shared ID once to a new local UUID on import. Crate.json is a separate index. Never interpret project IDs as paths.

Quarter-note beats start at zero. Four beats per bar are assumed throughout. Layer patterns repeat every period, notes are [beat,MIDI,duration,velocity], clips [start,length,offset,gain?,fadeIn?,fadeOut?,semitones?,reverse?]. Automation pairs use song beats. Sample cuts also use seconds. Web/audio.js builds 44.1 kHz buffers and shares graph scheduling, gain, tone, drive, panorama, feedback delay and master compression between live and offline contexts. Web/export.js supports range, rate, depth, normalization and isolated renders. Compressed stems need not sum to the master. Web/midi.js writes format 1, 480 PPQ, excluding audio and effects. Upstream --render uses inputProject/outputMix/finish and still needs WebKit. MIDI input for Perform is distinct from file import.

## Dependency replacement matrix

|Upstream boundary|Windows choice and remaining work|
|---|---|
|Cocoa/AppKit, Foundation, UTType, AppDelegate menus, panels, NSWorkspace, application support, LibraryUpgrade|WinForms, file dialogs, LocalAppData and atomic .NET IO. Leave Mac libraries untouched. Map keyboard shortcuts and URL allowlists explicitly.|
|WebKit, WKWebView, scheme/resource loading, screenshots|WebView2 local HTTPS virtual host, fixed navigation, JSON messages with request IDs and explicit operation dispatch. Reuse Web scripts.|
|AVFoundation AVAudioUnitSampler, gs_instruments.dls, Apple Loops CAF, LoopSource|Preserve program names. Approximate seven bank voices with existing synthesizers initially. Evaluate licensed SF2 and FluidSynth separately before distribution. No Apple content.|
|afconvert, AVAudioFile, AVAudioEngine, CoreAudio output notifications, Voice/Vocal.mm|Web Audio for playback, decoding and export. Consider FFmpeg for unsupported imports, WASAPI via NAudio for low-latency capture and device routing. miniaudio would add a native boundary. Defer both until device tests justify one. Retain portable Voice/VocalRack.hpp behind a future C ABI.|
|CoreMIDI PerformanceInput, Speech PromptSpeech, microphone privacy and entitlements|Windows MIDI or permission-gated Web MIDI, opt-in offline recognizer, device permissions and monitoring tests required.|
|Process, shell .command files, Homebrew/nvm paths, URLSession, curl, Keychain/Security|Explicit executable lookup and arguments, HttpClient for loopback, Windows Credential Manager if secrets become necessary. No keys in JS.|
|Customer, CryptoKit, codesign, spctl, ditto, unzip, Mac package verification and feedback|Disable official-build services. Require independent signed release process before updates.|
|StudioLink.swift and studio_link.py|Local snapshot, score, pinned audio and revision-bound proposal/receipt files. Port Library path and atomic exchange together. Keep human review separate from explicit CLI edits.|
|taste.py, separate.py, setup-music.sh, listen.py|Retarget Python paths and environments. CPU HTDemucs overlap-add, Basic Pitch and MERT are candidates. MLX/MOSS is Apple-specific and needs a separate backend. No assumption of CUDA.|
|AgentActivity, Services, LocalAI, Taste, Crate|Codex ephemeral read-only JSON events and Claude print mode feed constrained plans. Search is separate. Local Ollama checks /api/show before /api/chat for local qwen3:8b. Keep Lyria billing, cloud storage and login disabled pending separate consent and implementation.|

## Decision

Use a shared WebView2 engine in a visible editor and an invisible STA message loop for explicit CLI jobs. This avoids divergent DSP and edit semantics, at the cost of a signed-in desktop and runtime dependency. Separate project IO from the host and keep browser adaptations in Windows scripts. Large base64 messages, offline buffers, untrusted project metadata, device changes and overlapping saves need bounded tests. Browser engine updates can affect sample parity. Compare timing and signal levels in addition to hashes.

## Windows implementation

src/Core holds archive storage and Studio Link. src/Host owns local origin mapping, command dispatch, file dialogs, process adapters and lifecycle. Desktop and CLI are separate entry points into Studio.Run. src/Web contains the original scripts with Windows startup, shortcuts, default model, link smoke hook and synth substitutions. src/WindowsWeb supplies a Promise adapter with correlated IDs, CLI job dispatcher and MIDI reader. src/Python contains the optional analysis and separation helpers. Native permissions and pop-ups are denied. The CLI accepts paths exclusively through process arguments and runs project IO in temporary storage. UI dialogs remain native. Both entry points depend on the same upstream prepare, graph, play, makeWave, midiFile, valid and applyPlan functions.

To update upstream, compare the pinned Web tree against the new commit and review Windows-specific modifications before merging. Repeat portable tests and exercise bridge shape changes, archive migration and offline renders. Keep the MIT notice supplied with that revision.

## Codex automation

The CLI routes codex status directly to a login check. compose and edit instantiate a CodexJob scoped to one WebView session. The allowed dispatch set is independent of interactive dialogs. production.js uses the original prompt builder with a reduced score, validates a restricted JSON field set, calls applyPlan and reuses prepare, makeWave and midiFile. It allows one validation correction and never retries a failed provider call. No untrusted tool call or path from the plan is dispatched. A silent mix or mismatched stem lengths aborts publication.

CodexLocator resolves a configured path, PATH or the installed MSIX family. Agents.Exec passes arguments without shell interpolation, drains stdout and stderr concurrently, extracts token counts from JSONL and reads only the last message as the plan. The temporary agent directory is separate from the output. A sibling staging directory is published via a single directory move, so CLI jobs can never replace an existing destination. Per-job telemetry is in usage.json. The interactive history stores metadata under activity.json when enabled. It does not retain raw prompts or replies.

## Sampled instrument engine

The Windows sampler supersedes the initial synth substitutes in the audit matrix. MeltySynth 2.4.1 shares a lazy immutable SoundFont per process. Sampler.RenderAsync serializes work off the UI thread and uses fresh MIDI state per pattern, 128-voice polyphony, 16-frame blocks and 44100 Hz stereo. Note releases precede retriggers. It uses the drum channel for bank 128. PCM16 transfer has a peak guard and a five-millisecond pattern-end fade. Web Audio applies a fixed +6 dB input trim, then the original caching, transport, mixer, effects and offline export paths. The sampler adds no built-in reverb or chorus. No network access or model invocation is needed for synthesis.

src/Web/song.js defines supported program IDs. The editor, Codex prompt, instrument inventory, MIDI converter and renderer share them. The numeric kit sentinel 128 selects drum bank 128 program zero. Instrument-name metadata on Standard MIDI files preserves TEMPU identifiers sharing a program. A project stores notes and the voice ID, not the bank. Use the same bank version to reproduce a render.

## Orchestral performance

src/Host/Orchestra.cs reads indexed ranges of interleaved 32 kHz signed PCM16 from the packaged bank. Pattern rendering uses the 44.1 kHz stereo bridge and existing Web Audio graph. Layer selection uses a velocity threshold of 0.62 when two dynamics are present. Round-robin state is local to the pattern and resets on render, which keeps repeated bounces reproducible. The score stores pattern-relative technique changes independently of the four-number note format. Changing those fields invalidates cached audio.

## Local singing

The sing command launches Python/sing.py directly. It maps timed English phones to 512-sample frames, adds portamento and vibrato to the MIDI contour, predicts breathiness and tension and runs CHiAKi acoustic and vocoder ONNX graphs on CPU. No WebView or provider call is needed for singing.

A positive expression control loads the linguistic pitch encoder and pitch predictor on demand. Tied notes advance the MIDI timeline while extending the previous vowel in the phone timeline. Both timelines end on the same frame.
