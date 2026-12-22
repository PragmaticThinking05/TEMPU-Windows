"""Explicit opt-in live test. Uses Codex account allowance, no music generation provider."""
from pathlib import Path
import array, json, subprocess, sys, wave
cli=Path(sys.argv[1]).resolve()
folder=Path(sys.argv[2]).resolve()
folder.mkdir(parents=True,exist_ok=False)
def run(*args):
    p=subprocess.run([cli,*args],capture_output=True,encoding='utf8',timeout=915)
    reply=json.loads(p.stdout)
    assert p.returncode==0 and reply['ok'],reply
    return reply['result']

a,b=folder/'Quartet',folder/'Woodwind'
request="""Compose an original acoustic chamber miniature titled Chamber Demo in 4/4, eight bars, 96 BPM.
Use exactly four sampled voices in this order: piano, cello, violin, harp. No synth voices.
Give the piano gentle flowing broken chords, the cello a moving bass line, and the violin a singable
melody with space for harp answers. Warm and intimate, a little wistful. Include a contrasting phrase
and a resolved final chord with room for decay. Use dynamics and idiomatic pitch ranges.
Use compact looping patterns. Avoid clipping and keep the melody prominent."""
run('codex','compose',request,a)
def verify(out,lead):
    report=json.loads((out/'report.json').read_text())
    assert report['bank']=='FluidR3_GM.sf2' and report['seconds']==20 and report['tracks']==4,report
    assert [s['voice'] for s in report['stems']]==['piano','cello',lead,'harp']
    for s in report['stems']:
        assert s['sampled'] and 0<s['peak']<.9999
    for path in [out/'mix.wav',*sorted((out/'stems').glob('*.wav'))]:
        with wave.open(str(path)) as w:
            assert w.getparams()[:4]==(2,2,48000,960000)
            pcm=array.array('h',w.readframes(960000))
            assert 0<max(map(abs,pcm))<32767
    assert (out/'score.mid').read_bytes()[:14]==bytes.fromhex('4d546864000000060001000501e0')
    print(lead,report['mix'],[(s['name'],round(s['rms'],4)) for s in report['stems']],flush=True)
    return run('inspect',out/'song.tempu')

first=verify(a,'violin')
run('codex','edit',a/'song.tempu','Change only the voice of zero-based track 2 from violin to flute. Preserve its name, notes, timing and all other fields. Return just one edit.',b)
second=verify(b,'flute')
first['tracks'][2]['voice']='flute'
assert first==second
for i in range(1,5):
    x,y=[array.array('h',(d/'stems'/f'{i:02}.wav').read_bytes()[44:]) for d in (a,b)]
    delta=max(abs(l-r) for l,r in zip(x,y))
    assert (delta>100 if i==3 else delta<=2),(i,delta)
print('Sampled composition, isolated instrument swap and rendering passed')
