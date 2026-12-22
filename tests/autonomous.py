"""Opt-in live Codex acceptance test. Use a new output directory."""
import array
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import wave

cli=Path(sys.argv[1]).resolve()
root=Path(sys.argv[2]).resolve()
root.mkdir(parents=True,exist_ok=False)
def run(*args, text=None, fail=False):
    p=subprocess.run([cli,*args],input=text,capture_output=True,encoding='utf-8',timeout=930)
    obj=json.loads(p.stdout)
    assert (obj['ok'] and p.returncode==0) if not fail else (not obj['ok'] and p.returncode!=0),obj
    print(args[:2],obj.get('error') or 'passed',flush=True)
    return obj.get('result')

def digest(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()

def verify(folder, bpm):
    score=run('inspect',folder/'song.tempu')
    assert score['bpm']==bpm and score['bars']==8 and len(score['tracks'])==5
    report=json.loads((folder/'report.json').read_text())
    assert report['tracks']==5 and report['midi']
    assert (folder/'score.mid').read_bytes()[:14]==bytes.fromhex("4d546864000000060001000601e0")
    paths=sorted((folder/'stems').glob('*.wav'))
    assert len(paths)==5
    for path,stats in zip([folder/'mix.wav',*paths],[report['mix'],*report['stems']]):
        with wave.open(str(path)) as audio:
            assert audio.getparams()[:4]==(2,2,48000,round(48000*8*240/bpm))
            pcm=array.array('h',audio.readframes(audio.getnframes()))
            peak=max(map(abs,pcm))
            assert 0<peak<32767 and peak/32768==stats['peak'],(path,peak)
    return score

run('codex','status')
a,b=root/'Original',root/'Revision'
brief="""Compose an original instrumental named Test Piece. Exactly 8 bars at 120 BPM, exactly five tracks in order:
0 pluck melody in D minor, 1 warm pad chords, 2 syncopated bass, 3 kick, 4 hat.
Give the lead an eight-beat hook and a late variation. Use a four-chord progression, drums entering in bar two,
and a quiet last beat. Use moderate gains below 0.55. Keep each part audible. Only use those five voices."""
run('codex','compose',brief,a)
original=verify(a,120)
before=digest(a/'song.tempu')
run('codex','edit',a/'song.tempu','-',b,text="""Set tempo to exactly 96 BPM. Only on track 0 change the echo to 0.33,
and transpose every melody note up exactly one octave (+12 MIDI), preserving its timing and velocity.
Make no other changes. Return a song bpm edit and one track edit with the complete updated notes array and echo.""")
revision=verify(b,96)
assert digest(a/'song.tempu')==before
assert revision['tracks'][1:]==original['tracks'][1:]
lead=original['tracks'][0]
expected={**lead,'echo':.33,'notes':[[t,n+12,d,v] for t,n,d,v in lead['notes']]}
assert revision['tracks'][0]==expected
assert digest(a/'mix.wav')!=digest(b/'mix.wav')
run('edit',a/'song.tempu',b/'plan.json',root/'replay.tempu')
assert run('inspect',root/'replay.tempu')==revision
run('render',root/'replay.tempu',root/'replay.wav','48000')
x,y=[array.array('h',p.read_bytes()[44:]) for p in (root/'replay.wav',b/'mix.wav')]
assert len(x)==len(y) and max(abs(i-j) for i,j in zip(x,y))<=2
print('Replay PCM within 2 units',flush=True)
run('codex','compose','do not run',a,fail=True)
assert digest(a/'song.tempu')==before
print('Autonomous acceptance passed',flush=True)
