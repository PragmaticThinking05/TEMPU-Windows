"""Local CHiAKi English singing synthesis from beat-aligned syllables."""
import json, os, sys
from pathlib import Path
import numpy as np
import onnxruntime as ort
from scipy.ndimage import gaussian_filter1d
from scipy.io.wavfile import write
from scipy.signal import butter, sosfilt

SR = 44100
FPS = SR / 512
CREDIT = "Vocal: CHiAKi (DiffSinger)"
VOWELS = "aa ae ah ao aw ax ay eh er ey ih iy ow oy uh uw".split()


def singer(bank):
    opts = ort.SessionOptions()
    opts.intra_op_num_threads = 4
    opts.inter_op_num_threads = 1
    ort.set_seed(77)
    files = bank / 'files'
    def model(path):
        return ort.InferenceSession(str(path), opts, providers=['CPUExecutionProvider'])
    linguistic, variance, acoustic = [model(files / (s+'.onnx')) for s in
                                      ('linguistic-variance','variance','acoustic')]
    vocoder = model(next((bank/'dsvocoder').glob('*.onnx')))
    symbols, var_symbols = [json.loads((files / f).read_text(encoding='utf8'))
                            for f in ('phonemes.json','phonemes-variance.json')]
    pitch_models = []

    def infer(notes, beat, expression=0, inhale=False):
        if not 0 <= expression <= 1:
            raise ValueError("expression must be between zero and one")
        if expression and not pitch_models:
            pitch_models.extend(model(files / f) for f in ('linguistic-pitch.onnx', 'pitch.onnx'))
        note_ends, keys = [round(.35*FPS)], [notes[0][1]]
        phones, ends, pitch = ['SP'], [round(.35*FPS)], [notes[0][1]]*round(.35*FPS)
        if inhale:
            phones, ends = ['SP','AP'], [6,ends[0]]
        time = .35
        for index, (length, midi, lyric, phonetic) in enumerate(notes):
            if not (0 < length <= 16 and 40 <= midi <= 88):
                raise ValueError('Invalid note for '+lyric)
            time += length*beat
            n = round(time*FPS)-len(pitch)
            if n < 1:
                raise ValueError("Note is shorter than one model frame")
            keys.append(midi)
            note_ends.append(len(pitch)+n)
            ph = phonetic.split()
            if phonetic == "-":
                if not expression or not index:
                    raise ValueError("Ties require expression and a preceding note")
                if phones[-1].split("/")[-1] not in VOWELS:
                    raise ValueError("A tied note needs a preceding open vowel")
                ends[-1] += n
                pitch.extend([midi]*n)
                continue
            vowel, = [i for i,p in enumerate(ph) if p in VOWELS]
            if n < len(ph):
                raise ValueError('Too short for '+lyric)
            consonant = max(1,min(7,round(.43*n/max(1,len(ph)-1))))
            lengths = [consonant]*len(ph)
            if expression:
                lengths = [9 if p in ('s','sh','z','f','v','th') else
                           4 if p in ('t','k','p','d','b','g') else 6 for p in ph]
                lengths[vowel] = 0
                while sum(lengths) > max(len(ph)-1,round(n*.48)):
                    lengths[lengths.index(max(lengths))] -= 1
            lengths[vowel] = 0
            lengths[vowel] = n-sum(lengths)
            for i,p in enumerate(ph):
                phones.append(p if p in symbols else 'en/'+p)
                ends.append(ends[-1]+lengths[i])
            t = np.arange(n)/FPS
            pitch.extend(midi+.16*np.minimum(1,t*2)*np.sin(2*np.pi*5.3*t)
                         - (.65 if index == 0 else .18)*np.exp(-t*15))
        phones.append('SP')
        ends.append(len(pitch)+32)
        pitch.extend([pitch[-1]]*32)
        midi = gaussian_filter1d(np.array([pitch],np.float32), 3, axis=1)

        z = np.zeros_like(midi)
        def emb(folder):
            v = np.fromfile(bank/folder/'embeds/chiaki.emb',np.float32)
            return np.tile(v,(1,len(pitch),1))
        def tokens(table):
            return np.array([[table[p] for p in phones]],np.int64)
        lang = np.array([[3 if p.startswith('en/') else 0 for p in phones]],np.int64)
        dur = np.diff([0]+ends).astype(np.int64)[None,:]
        if expression:
            lp, pm = pitch_models
            encoded = lp.run(None,dict(tokens=tokens(var_symbols), languages=lang, ph_dur=dur))[0]
            nd = np.diff([0]+note_ends+[len(pitch)]).astype(np.int64)[None,:]
            pred, = pm.run(None,dict(encoder_out=encoded,ph_dur=dur,
                note_midi=np.array([keys+[keys[-1]]],np.float32),note_dur=nd,
                pitch=z,expr=z+1,retake=np.ones_like(z,bool),spk_embed=emb('dspitch'),
                steps=np.array(16,np.int64)))
            midi += expression*np.clip(pred-midi,-2,2)
        f0 = 440*2**((midi-69)/12)
        enc = linguistic.run(None,dict(tokens=tokens(var_symbols), languages=lang, ph_dur=dur))[0]
        breath,tension = variance.run(None,dict(encoder_out=enc,ph_dur=dur,pitch=midi,
            breathiness=z,tension=z,retake=np.ones((1,len(pitch),2),bool),
            spk_embed=emb('dsvariance'),steps=np.array(10,np.int64)))
        mel, = acoustic.run(None,dict(tokens=tokens(symbols),languages=lang,durations=dur,
            f0=f0,tension=tension,breathiness=breath,gender=z,velocity=z+1,
            spk_embed=emb(''),depth=np.array(.3,np.float32),steps=np.array(16,np.int64)))
        wav = vocoder.run(None,dict(mel=mel,f0=f0))[0].reshape(-1)
        if not np.all(np.isfinite(wav)) or np.std(wav)<.0001:
            raise ValueError('Invalid vocal signal')
        wav = sosfilt(butter(2,105,fs=SR,btype='highpass',output='sos'),wav)
        wav[:4000] *= np.linspace(0,1,4000)
        wav[-6000:] *= np.linspace(1,0,6000)
        return np.tanh(.27*wav/np.percentile(abs(wav),96))
    return infer


def main(score, output):
    dest = Path(output)
    if dest.exists():
        raise FileExistsError(dest)
    data = json.loads(Path(score).read_text(encoding='utf-8-sig'))
    if not 40 <= data['bpm'] <= 240 or not 1 <= data['bars'] <= 512:
        raise ValueError('Expected 40-240 BPM and 1-512 bars')
    beat = 60/data['bpm']
    mix = np.zeros(round(data['bars']*4*beat*SR))
    home = Path(os.environ.get('LOCALAPPDATA', '.'))/'TEMPU.Windows/Vocals/Chiaki'
    infer = singer(Path(os.environ.get('TEMPU_VOICEBANK',home)))
    for phrase in data['phrases']:
        print('Singing',phrase['line'],file=sys.stderr,flush=True)
        gain = phrase.get('gain',1)
        if not 0 < gain <= 2:
            raise ValueError("Invalid phrase gain")
        wave = gain*infer(phrase['notes'],beat,phrase.get('expression',data.get('expression',0)),
                          phrase.get('inhale',False))
        for at in phrase['at']:
            start = round((at*beat-.35)*SR)
            pos = max(0,start)
            end = min(len(mix),start+len(wave))
            if at<0 or end<=pos or start+len(wave)-.36*SR>len(mix):
                raise ValueError('Phrase outside song')
            mix[pos:end] += wave[pos-start:end-start]
    if not np.any(mix):
        raise ValueError('Empty score')
    with dest.open('xb') as f:
        write(f,SR,(mix*28000/np.max(abs(mix))).astype('<i2'))
    print(json.dumps(dict(ok=True,result=dict(output=str(dest),credit=CREDIT))))


if __name__ == '__main__':
    try:
        main(*sys.argv[1:])
    except Exception as error:
        print(json.dumps(dict(ok=False,error=str(error))))
        sys.exit(1)
