// Standard MIDI 0/1, metrical timing. Split channels to keep parts editable.
function readMidi(data) {
  let pos = 0, end = data.length;
  function take(n) {
    check(pos+n <= end, 'Truncated MIDI');
    const start = pos;
    pos += n;
    return data.subarray(start,pos);
  }
  const read = (n=1) => take(n).reduce((v,b)=>v*256+b,0);
  function variable() {
    let value = 0;
    for (let i=0;i<4;i++) {
      const b = read();
      value = value*128 + (b&127);
      if (b<128) return value;
    }
    throw Error('Invalid MIDI variable-length quantity');
  }
  check(read(4)===0x4d546864 && read(4)===6 && read(2)<=1,'Expected standard MIDI format 0 or 1');
  const count = read(2), ppq = read(2);
  check(count && ppq && ppq<32768,'SMPTE time division unsupported');
  const score = blank();
  let tempo, last = 0;
  score.title = 'MIDI import';
  const voicesByProgram = {10:'bell',38:'bass',81:'saw',89:'pad',
    ...Object.fromEntries(Object.entries(programs).map(([voice,id])=>[id,voice]))};
  for (let i=0;i<count;i++) {
    check(read(4)===0x4d54726b,'Missing MIDI track');
    const length = read(4);
    end = pos+length;
    check(end<=data.length,'Truncated MIDI track');
    let tick=0, running=0, name='', hint='';
    const parts=new Map(), held=new Map(), patches=[];
    while (pos<end) {
      tick += variable();
      const beat=tick/ppq;
      last=Math.max(last,beat);
      let status=read();
      if (status<128) { pos--; status=running; }
      running=status<240?status:0;
      if (status===255) {
        const type=read(), value=take(variable());
        if (type===3) name=new TextDecoder().decode(value).slice(0,240);
        if (type===4) {
          const label=new TextDecoder().decode(value);
          if (label.startsWith('TEMPU ') && voices.includes(label.slice(6))) hint=label.slice(6);
        }
        if (type===81) {
          const us=value.reduce((v,b)=>v*256+b,0);
          check(value.length===3 && us && (!tempo || tempo===us),'Tempo changes unsupported');
          tempo=us;
          score.bpm=Math.round(60000000/us*1000)/1000;
        }
        if (type===88) check(value[0]===4 && value[1]===2,'Only 4/4 MIDI supported');
        continue;
      }
      if (status===240 || status===247) { take(variable()); continue; }
      check(status>=128 && status<240,'Invalid MIDI status');
      const kind=status>>4, ch=status&15, pitch=read(), velocity=kind===12||kind===13?0:read();
      check(pitch<128 && velocity<128,'Invalid MIDI data');
      if (kind===12) patches[ch]=pitch;
      if (kind!==8 && kind!==9) continue;
      const key=ch*128+pitch;
      if (kind===9 && velocity) {
        const voice=hint || (ch===9?'kit':voicesByProgram[patches[ch]??0]||'keys');
        const group=ch+'-'+voice;
        if (!parts.has(group)) parts.set(group,{voice,notes:[]});
        const notes=parts.get(group).notes;
        check(notes.length<2048,'Too many notes in a MIDI part');
        const note=[beat,pitch,0,velocity/127];
        notes.push(note);
        if (!held.has(key)) held.set(key,[]);
        held.get(key).push(note);
      } else {
        const note=held.get(key)?.shift();
        if (note) note[2]=Math.max(.01,beat-note[0]);
      }
    }
    end=data.length;
    for (const {voice,notes} of parts.values()) {
      check(notes.every(n=>n[2]>0),'Unclosed MIDI note');
      score.tracks.push(layer(name||voice,voice,notes,4,[],score.tracks.length%8));
    }
  }
  check(score.tracks.length,'No MIDI notes');
  score.bpm=tempo?score.bpm:120;
  score.bars=Math.max(1,Math.ceil(last/4));
  for (const t of score.tracks) { t.period=score.bars*4; t.clips=[[0,t.period,0]]; }
  return score;
}
if (typeof module !== 'undefined') module.exports=readMidi;
