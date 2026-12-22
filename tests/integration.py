"""Run on an interactive Windows desktop with WebView2 installed."""
import array
import base64
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import wave

root = Path(__file__).resolve().parents[1]
cli = Path(sys.argv[1]).resolve() if len(sys.argv)>1 else root/"src/CLI/bin/Release/net10.0-windows/win-x64/tempu.exe"

def run(*args, failure=False, stdin=None):
    result = subprocess.run([cli,*args], cwd=folder, capture_output=True, text=True,
                            encoding="utf-8", input=stdin, timeout=100)
    data=json.loads(result.stdout)
    assert result.returncode == (1 if failure else 0) and data["ok"] != failure, (args, data)
    print(args[0], data.get("error") or "OK", flush=True)
    return data.get("result")

def audio(path):
    with wave.open(str(path)) as source:
        assert source.getparams()[:4] == (2,2,48000,768000)
        frames=array.array("h",source.readframes(source.getnframes()))
        peak=max(map(abs,frames))
        assert 0<peak<32767, peak
        return next(i//2 for i,sample in enumerate(frames) if abs(sample)>50)

with tempfile.TemporaryDirectory() as temp:
    folder=Path(temp)
    desktop=subprocess.run([cli.with_name("TEMPU.Windows.exe"),"--smoke"],cwd=folder,capture_output=True,timeout=50)
    assert desktop.returncode==0, desktop
    print("Desktop passed",flush=True)
    smoke=run("smoke")
    assert smoke["tracks"]==7 and smoke["playback"] and smoke["controls"]>30, smoke
    run("create", root/"examples/demo.json","input.tempu")
    run("edit","input.tempu","-","song.tempu",stdin=(root/"examples/edit.json").read_text())
    song=run("inspect","song.tempu")
    assert song["bpm"]==120 and len(song["tracks"])==6 and song["tracks"][2]["gain"]==.38
    run("edit","song.tempu","-","bad.tempu",stdin='{"edits":[{"track":0,"notes":[[0,180,1,1]]}]}',failure=True)
    assert not (folder/"bad.tempu").exists()
    run("export-midi","song.tempu","music.mid")
    assert (folder/"music.mid").read_bytes()[:14]==bytes.fromhex("4d546864000000060001000701e0")
    run("import-midi","music.mid","roundtrip.tempu")
    parsed=run("inspect","roundtrip.tempu")
    assert len(parsed["tracks"])==6 and parsed["bpm"]==120 and parsed["tracks"][2]["notes"][0][1]==74
    run("render","song.tempu","mix.wav","48000")
    audio(folder/"mix.wav")
    run("export-stems","song.tempu","parts","48000")
    starts=[audio(path) for path in sorted((folder/"parts").glob("*.wav"))]
    print("Stem starts",starts,flush=True)
    assert len(starts)==6 and abs(starts[3]-96000)<1000 and abs(starts[4]-216000)<1000
    with wave.open(str(folder/"sample.wav"),"wb") as w:
        w.setparams((2,2,44100,0,"NONE","none"))
        w.writeframes(b"\x00\x04\x00\x04"*44100)
    sample=base64.b64encode((folder/"sample.wav").read_bytes()).decode()
    for t in song["tracks"][:2]:
        t.update(voice="audio",asset="shared",period=2,notes=[],clips=[[0,2,0]])
    legacy=folder/"legacy.relay"
    legacy.write_text(json.dumps(dict(song=song,audio={"shared":sample})))
    run("edit",legacy,"-","copy.tempu",stdin='{"edits":[]}')
    saved=json.loads((folder/"copy.tempu").read_text())
    assert list(saved["audio"].values())==[sample]
    assert saved["song"]["tracks"][0]["asset"]==saved["song"]["tracks"][1]["asset"]
    run("render","copy.tempu","with-audio.wav")
    print("Windows integration passed")

