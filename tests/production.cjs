const test=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');

function context() {
  const box=vm.createContext({});
  for(const file of ['Web/song.js','WindowsWeb/production.js'])
    vm.runInContext(fs.readFileSync(path.join(__dirname,'../src',file),'utf8'),box);
  return box;
}
const note={track:'new',voice:'pluck',notes:[[0,60,1,.6]]};
const json=(...edits)=>JSON.stringify({message:'Music',edits});
test('allow only valid musical edits and keep input intact',()=>{
  const ctx=context(), base=ctx.blank();
  const good=ctx.validateProduction(base,json(note));
  assert.equal(base.tracks.length,0);
  assert.equal(good.next.tracks[0].voice,'pluck');
  for (const raw of ['bad',json(),json({...note,path:'extra'}),json({...note,mute:'yes'}),
    json({...note,notes:[[0,200,1,.6]]}),json({...note,period:500}),json({track:50,gain:.2}),
    json({track:'song',bpm:102},note,{track:'song',script:'invalid'})]) {
    assert.throws(()=>ctx.validateProduction(base,raw));
    assert.equal(base.tracks.length,0);
  }
  assert.throws(()=>ctx.validateProduction(good.next,json({track:0,voice:'pluck'})),/nothing/);
});

test('bound malformed responses to one correction, omit chat and audio context',async()=>{
  const ctx=context();
  const base=ctx.demo();
  base.chat=[{me:true,text:'private-chat'}];
  base.references=[{...base.tracks[0],voice:'audio',name:'private-file',
    asset:'12345678-1234-1234-1234-123456789ABC',analysis:{seconds:1}}];
  let calls=0;
  ctx.bridge=async(op,value)=>{
    if(op==='input') return JSON.stringify(base);
    assert.equal(op,'composePlan');
    assert.doesNotMatch(value,/private-chat|private-file|12345678-1234/);
    calls++;
    return '{}';
  };
  await assert.rejects(ctx.produceWithCodex({action:'edit',brief:'Transpose',rate:44100}),/rejected/);
  assert.equal(calls,2);
});

test('provider failure is not retried',async()=>{
  const ctx=context();
  let calls=0;
  ctx.bridge=async()=>{calls++;throw Error('provider unavailable')};
  await assert.rejects(ctx.produceWithCodex({action:'compose',brief:'Create',rate:48000}),/provider unavailable/);
  assert.equal(calls,1);
});
