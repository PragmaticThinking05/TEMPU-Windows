"""Optional offline integration test. Requires setup-vocals.ps1."""
import json
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

with tempfile.TemporaryDirectory() as tmp:
    target = Path(tmp) / 'short test.wav'
    score = Path(tmp) / 'test.json'
    score.write_text(json.dumps(dict(bpm=120, bars=1, phrases=[
        dict(at=[1], line='Light', notes=[[2, 69, 'Light', 'l ay t']])
    ])))
    cmd = [sys.argv[1], 'sing', score, target]
    reply = subprocess.run(cmd, capture_output=True)
    assert reply.returncode == 0 and json.loads(reply.stdout)['ok'], reply
    with wave.open(str(target)) as w:
        assert (w.getnframes(), w.getnchannels(), w.getframerate()) == (88200, 1, 44100)
        assert max(memoryview(w.readframes(88200)).cast('h')) > 2000
    previous = target.read_bytes()
    assert subprocess.run(cmd, capture_output=True).returncode != 0
    assert target.read_bytes() == previous
    print('Singing and overwrite checks passed')
    target = Path(tmp) / 'wordless.wav'
    score.write_text(json.dumps(dict(bpm=120,bars=1,expression=.8,phrases=[
        dict(at=[.5],line='Arc',gain=.84,notes=[[1,64,'Ooh','uw'],[2,69,'~','-']])
    ])))
    cmd[-1] = target
    reply = subprocess.run(cmd,capture_output=True)
    assert reply.returncode == 0 and json.loads(reply.stdout)['ok'], reply
    with wave.open(str(target)) as w:
        samples = memoryview(w.readframes(88200)).cast('h')
        for start in (19000,41000):
            assert max(samples[start:start+8192]) > 1500
    print('Wordless tie and pitch inference passed')
