"""Exercise the production sampler without a model or visible editor."""
import array, hashlib, json, os, pathlib, subprocess, sys, tempfile, wave
cli=pathlib.Path(sys.argv[1]).resolve()

def call(*args,stdin=None,missing=False):
    env=os.environ.copy()
    if missing: env['TEMPU_SOUNDFONT']=str(root/'absent.sf2')
    p=subprocess.run([cli,*args],input=stdin,encoding='utf8',capture_output=True,cwd=root,env=env,timeout=200)
    reply=json.loads(p.stdout)
    if missing:
        assert p.returncode and 'SoundFont missing' in reply['error'] and not (root/'bad.wav').exists(),reply
        return
    assert p.returncode==0 and reply['ok'],reply
    return reply['result']

def samples(path):
    with wave.open(str(path)) as f:
        assert f.getparams()[:4]==(2,2,48000,96000)
        return array.array('h',f.readframes(96000))

with tempfile.TemporaryDirectory() as folder:
    root=pathlib.Path(folder)
    bank=call('instruments')
    assert len(bank['voices'])==50 and all(v['available'] for v in bank['voices'])
    plan=[dict(track='song',bars=1,bpm=120)]
    for item in bank['voices']:
        v=item['voice']
        key=36 if v=='kit' else 43 if 'bass' in v.lower() else 76 if v in ['piccolo','flute','glockenspiel'] else 60
        plan.append(dict(track='new',voice=v,name=v,notes=[[.25,key,.8,.42],[2,key,1,.9]]))
    call('create','-','test.tempu',stdin=json.dumps(dict(edits=plan)))
    call('render','test.tempu','bad.wav',missing=True)
    call('export-stems','test.tempu','parts','48000')
    signatures=set()
    for i,item in enumerate(bank['voices'],1):
        x=samples(root/'parts'/f'{i:02}.wav')
        soft=max(map(abs,x[:96000]))
        loud=max(map(abs,x[96000:]))
        first=next((j//2 for j,y in enumerate(x) if abs(y)>3),None)
        print(item['voice'],first,soft,loud,flush=True)
        assert first is not None and 5900<=first<25000 and 0<soft<loud<32767,item
        signatures.add(hashlib.sha256(x.tobytes()).digest())
    assert len(signatures)==len(bank['voices'])
    call('export-midi','test.tempu','test.mid')
    call('import-midi','test.mid','back.tempu')
    restored=call('inspect','back.tempu')
    assert [t['voice'] for t in restored['tracks']]==[v['voice'] for v in bank['voices']]
    print('All sampled voices passed')
