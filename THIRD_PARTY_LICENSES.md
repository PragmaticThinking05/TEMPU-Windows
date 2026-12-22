# Notices and provenance

TEMPU source, UI, tests and DSP are MIT, copyright (c) 2026 Ethan+. Preserve LICENSE in all distributions. No right to Apple's bank, sample library, commercial services, names or third-party recordings is inferred.

Microsoft.Web.WebView2 SDK and loader are governed by the license in the NuGet package. The Evergreen runtime is separately installed. .NET runtime distribution requires retaining its LICENSE.txt and ThirdPartyNotices.txt. Visual Studio, Git, Node and Python are development tools.

No model weights are bundled. Upstream optional environments reference NumPy, PyTorch, Demucs, safetensors, transformers 4.49.0, scipy, onnxruntime, soundfile, librosa, pretty_midi, mir_eval, resampy, Basic Pitch 0.4.0 and mlx-audio 0.6.11. Check each distribution and model license separately before shipping. Codex, Claude, Ollama, Google and their models have separate terms. No account is required for score operations.

The portable build contains .NETCore.App and WindowsDesktop.App 10.0.12 with package licenses and .NET third-party notices prefixed by framework name. Microsoft.Web.WebView2 1.0.4402.50 is accompanied by WebView2-LICENSE.txt and WebView2-NOTICE.txt. The full package terms take precedence over this inventory.

## Sampled instruments

* FluidR3_GM.sf2, copyright 2000–2002 and 2008 Frank Wen, 2008 Toby Smithe. The [Debian package](https://deb.debian.org/debian/pool/main/f/fluid-soundfont/fluid-soundfont-gm_3.1-6_all.deb) identifies the SoundFont as MIT. Only the unmodified GM bank and notice are distributed. The GPL-2+ packaging scripts are excluded. Preserve FluidR3-LICENSE.txt.
* [MeltySynth 2.4.1](https://www.nuget.org/packages/MeltySynth/2.4.1), MIT. The included MeltySynth-LICENSE.txt retains the C# Synth, TinySoundFont, SFZero and MeltySynth credits and terms.

The notices are under SoundFonts in the portable distribution and src/SoundFonts in the source tree. A replacement bank has its own license. Do not assume a freely downloadable bank permits redistribution.

## Versilian Studios Chamber Orchestra 2 Community Edition

The selected samples are from [VSCO 2 CE](https://versilian-studios.com/vsco-community/) by Versilian Studios / Sam Gossner, with Ivy Audio / Simon Dalzell credited where applicable. [Pinned source tree](https://github.com/sgossner/VSCO-2-CE/tree/440300901dfe9275fd84e0b7763af1f8443ae62e). Distributed under CC0 1.0 Universal. The source readme and dedication accompany the transformed stereo PCM files in Orchestra. The sources.json manifest identifies each original file and Git blob ID. The port selects, trims, gain-matches, resamples and maps these recordings. No endorsement is implied.

## Local singing

[CHiAKi v1.8.2](https://huggingface.co/chiakic/chiaki-diffsinger) is a separately installed voicebank under its own terms. Include **Vocal: CHiAKi (DiffSinger)** in song credits. Music publication and commercial use are permitted with attribution. Do not redistribute the standalone bank. See the bank’s terms.txt for restrictions including impersonation and model extraction. The bundled chiaki_vocoder uses Apache-2.0, with LICENSE and NOTICE in dsvocoder. The optional Python packages NumPy and SciPy (BSD-3-Clause) and ONNX Runtime (MIT) are installed separately with their own license files.
