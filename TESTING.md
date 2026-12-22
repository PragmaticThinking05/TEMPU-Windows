# Validation

In the pinned checkout run node --check on each Web/*.js and node --test Tests/*.cjs. All syntax checks and 91 tests passed on Windows. Covers score, rhythm, Link, customer, performance, playback graph and voice logic. In an x64 VS developer prompt run cl /EHsc /std:c++17 /O2 /D_USE_MATH_DEFINES /IVoice Tests\VocalSweep.cpp then VocalSweep.exe. Passed 55 isolated and 55 connected tones across five rates with one C4244 warning. These checks do not exercise hardware.

.github/workflows/check.yml uses macos-15 and Tests/check.sh --headless. Swift UpdateCheck, VoiceCheck, RenderParity, speech probe and logged-in WebKit integration require Apple tooling and were not run.

## Windows validation

From the release source folder after packaging, run the following tests in an interactive Windows desktop session. Integration plays a local demo. The singing test requires separate voice setup.

    python tests/integration.py dist/tempu.exe
    python tests/samples.py dist/tempu.exe
    python tests/orchestra.py dist/tempu.exe
    python tests/singing.py dist/tempu.exe
    node --test tests/production.cjs

Cloud tests are optional. Review scripts and provider usage before running autonomous.py, sample_composer.py or orchestra.py --live.
