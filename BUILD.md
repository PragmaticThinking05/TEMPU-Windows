# Build and packaging

Windows x64, VS 2026 .NET desktop workload, .NET SDK 10.0.401 or compatible 10.0 SDK, Evergreen WebView2. The C++ workload is only needed to repeat the optional upstream DSP sweep. Python and Node are optional test tools. No Mac checkout, npm install or paid application is required.

Open TEMPU.Windows.sln and set TEMPU.Windows as the startup project. Debug and Release target x64 via Directory.Build.props even when using the Any CPU solution configuration. Alternatively run from the repository root in PowerShell.

```powershell
./scripts/restore-bank.ps1
dotnet restore TEMPU.Windows.sln --locked-mode
dotnet build TEMPU.Windows.sln --no-restore -m:1 -c Debug
dotnet build TEMPU.Windows.sln --no-restore -m:1 -c Release
.\src\Desktop\bin\Release\net10.0-windows\win-x64\TEMPU.Windows.exe
```

Package from a clean checkout with PowerShell 7 and `./scripts/package.ps1`. The first restore needs NuGet access. The script produces dist and TEMPU-win-x64.zip, merges both application outputs and copies the SDK and runtime notices. Keep existing packages elsewhere before rerunning. The WebView2 runtime must already be installed. No signing or installer is provided. Use the same SDK and Evergreen version when comparing audio. Lock files pin packages, while a different SDK patch can change the included runtime.

## Optional features

* The executable CLI is directly usable by Codex. For in-editor cloud chat make codex.exe available on PATH and sign in separately using codex login. The editor honors model and effort selection. The autonomous CLI also supports the environment overrides described in CLI.md. Sending chat may share score, chat and musical context with the provider and incur usage. Only the opt-in tests/autonomous.py suite invokes cloud composition.
* For local chat, supply Ollama with local qwen3:8b GGUF on 127.0.0.1 port 11434. Refresh Agents. No automatic model downloads.
* TEMPU_SPLIT_PYTHON can point to a dedicated absolute python.exe with torch, numpy, demucs and safetensors. Supply HTDemucs weights at the cache location in src/Python/separate.py. Input must be stereo PCM16 44100 Hz.
* TEMPU_TASTE_PYTHON can point to a separate absolute python.exe with upstream music analysis dependencies. Place the exact MERT files named in src/Python/taste.py under %LOCALAPPDATA%\TEMPU.Windows\Models\mert. Only use trusted model files matching the pinned checksums. Both Python integrations are experimental and untested with weights. Restart after setting environment variables.
* The optional client scripts/studio_link.py uses only Python's standard library. See CLI.md.

The source ZIP includes the bank. Git excludes the 148398306-byte asset. Run scripts/restore-bank.ps1 under PowerShell 7.3+ with Windows tar.exe to verify it or download a missing copy. The script checks SHA-256 against the pinned Debian package and extracted bank before copying. An unexpected local file is left untouched. The packaging script calls this check automatically. No download occurs in the application.

## VSCO recording preparation

The source archive contains the prepared Orchestra files and requires no separate orchestral sample download. To reproduce this subset from a checkout of sgossner/VSCO-2-CE at 440300901dfe9275fd84e0b7763af1f8443ae62e, use Python 3.13 with NumPy 2.5.5 and SciPy 1.18.1. Run python scripts/build-orchestra.py PATH_TO_VSCO_CHECKOUT. Only the files identified in src/Orchestra/sources.json are read. The script verifies Git blob IDs and rebuilds the PCM and index in place. No Python runtime is needed for playback.

## Local singing

For optional singing run scripts/setup-vocals.ps1 with Python 3.13 available. This installs CHiAKi separately in %LOCALAPPDATA%\TEMPU.Windows\Vocals. See CLI.md for usage.
