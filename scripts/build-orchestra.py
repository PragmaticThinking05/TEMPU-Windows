"""Rebuild the CC0 VSCO subset from a local pinned checkout. Python 3.13, NumPy 2.5.5, SciPy 1.18.1."""
import hashlib, json, sys, warnings
from pathlib import Path
from itertools import groupby
import numpy as np
from scipy.io import wavfile
from scipy.signal import resample_poly

root=Path(__file__).resolve().parents[1]/'src/Orchestra'
source=Path(sys.argv[1])
manifest=json.loads((root/'sources.json').read_text())
warnings.filterwarnings('ignore',category=wavfile.WavFileWarning)
index=[]
def prepare(row):
    path=source/row['path']
    if not path.exists(): path=source/row['sha']
    data=path.read_bytes()
    if hashlib.sha1(('blob %d\0'%len(data)).encode()+data).hexdigest()!=row['sha']:
        raise ValueError('Source differs: '+row['path'])
    rate,x=wavfile.read(path)
    if x.ndim==1:x=np.column_stack((x,x))
    assert x.shape[1]==2
    x=x.astype(np.float64)
    x-=x.mean(axis=0)
    # Trim only leading room noise, retaining the player's attack.
    a=np.max(np.abs(x),axis=1)
    start=max(0,np.argmax(a>a.max()*.024)-int(rate*.014))
    end=len(a)-np.argmax(a[::-1]>a.max()*.008)+int(rate*.09)
    x=x[start:min(end,start+int(rate*5.2))]
    x=resample_poly(x,32000,rate,axis=0)
    # Match the loudest 50 ms window and leave room for transients.
    blocks=x[:len(x)//1600*1600].reshape(-1,3200)
    power=np.sqrt((blocks**2).mean(axis=1)).max()
    x*=min(.16/power,.92/np.abs(x).max())
    x[:96]*=np.linspace(0,1,96)[:,None]
    n=min(len(x)//4,1920)
    x[-n:]*=np.linspace(1,0,n)[:,None]
    return np.rint(x*32767).astype('<i2').tobytes()

for voice,items in groupby(manifest,key=lambda r:r['voice']):
    temp=root/(voice+'.tmp')
    with temp.open('wb') as out:
        for row in items:
            pcm=prepare(row)
            index.append(dict(voice=voice,art=row['art'],key=row['key'],layer=row['layer'],rr=row['rr'],
                              offset=out.tell(),frames=len(pcm)//4))
            out.write(pcm)
        print(voice,out.tell(),flush=True)
    temp.replace(root/(voice+'.pcm'))
(root/'index.json').write_text(json.dumps(index,separators=(',',':'))+'\n',encoding='utf8')
