"""Test recording coverage and expression. Optional --live uses a signed-in Codex account."""
from pathlib import Path
import subprocess,sys,json,array,wave,tempfile,hashlib
cli=Path(sys.argv[1]).resolve()
def run(*args,stdin=None,fail=False):
    proc=subprocess.run([cli,*args],input=stdin,text=True,encoding='utf8',capture_output=True,timeout=930)
    obj=json.loads(proc.stdout)
    assert obj['ok']!=fail,obj
    return obj.get('result')
def pcm(file):
    with wave.open(str(file)) as w:
        assert w.getparams()[:3]==(2,2,48000)
        return array.array('h',w.readframes(w.getnframes()))
with tempfile.TemporaryDirectory() as folder:
    root=Path(folder)
    parts=[(v['voice'],a) for v in run('instruments')['voices'] for a in v['articulations']]
    assert len(parts)==45
    edits=[dict(track='song',bpm=120,bars=1)]
    for v,a in parts:
        key=dict(contrabass=40,tuba=41,cello=48,bassoon=53,violin=69,strings=69,flute=76).get(v,60)
        edits.append(dict(track='new',name=v+' '+a,voice=v,articulation=a,notes=[[0,key,.88,.44],[1,key,.88,.85],[2,key,.88,.85]]))
    run('create','-',root/'all.tempu',stdin=json.dumps(dict(edits=edits)))
    run('edit',root/'all.tempu','-',root/'invalid.tempu',stdin='{"edits":[{"track":0,"articulation":"invalid"}]}',fail=True)
    run('export-stems',root/'all.tempu',root/'stems','48000')
    signatures=set()
    for i,(v,a) in enumerate(parts,1):
        x=pcm(root/'stems'/f'{i:02}.wav')
        assert len(x)==192000 and 0<max(map(abs,x))<32767,(v,a)
        signatures.add(hashlib.sha256(x).digest())
        if a in ('spiccato','staccato','pizzicato'):
            assert x[48000:72000]!=x[96000:120000],(v,a)
    assert len(signatures)==len(parts)
    print('All 45 articulation renders passed',flush=True)
    if '--live' in sys.argv:
        run('codex','compose','Write an original 4 bar duet at 120 BPM with exactly two tracks. Track 0 voice strings articulation spiccato. Track 1 voice cello articulation sustain. No other voices. Use 4-beat repeating note patterns, pitches in the middle of each instrument range.',root/'a')
        a=run('inspect',root/'a/song.tempu')
        assert [(t['voice'],t['articulation']) for t in a['tracks']]==[('strings','spiccato'),('cello','sustain')]
        run('codex','edit',root/'a/song.tempu','Change ONLY track 0 articulation to pizzicato. Keep every other field including every note intact. Return one edit with track and articulation only.',root/'b')
        b=run('inspect',root/'b/song.tempu')
        a['tracks'][0]['articulation']='pizzicato'
        assert a==b
        for j in [1,2]:
            x,y=[pcm(root/s/'stems'/f'{j:02}.wav') for s in ['a','b']]
            delta=max(abs(k-l) for k,l in zip(x,y))
            assert delta>100 if j==1 else delta<=2
        print('Codex articulation swap passed')
