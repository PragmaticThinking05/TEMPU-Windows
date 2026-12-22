// Windows adapter. The controller owns paths, the page owns score semantics.
const host = window.chrome.webview;
let requestNumber = 0;
const replies = new Map();
host.addEventListener('message', ({data}) => {
  const call = replies.get(data.id);
  if (!call) return;
  replies.delete(data.id);
  if (data.error) call.reject(Error(data.error));
  else call.resolve(data.result);
});
function notifyHost(op, value) { host.postMessage({id:0, op, value}); }
window.webkit = {messageHandlers:{tempu:{postMessage(payload) {
  return new Promise((resolve,reject) => {
    const id = ++requestNumber;
    replies.set(id,{resolve,reject});
    host.postMessage({...payload,id});
  });
}}}};
let editorReady=false;
window.addEventListener('error', e => {
  // Chromium defers remaining resize observations to the next paint.
  if (e.message === 'ResizeObserver loop completed with undelivered notifications.') return;
  if (editorReady) return fail(e.message);
  if (e.message) notifyHost('fatal',e.message+' at '+e.lineno);
});
window.addEventListener('keydown', e => {
  if (!e.ctrlKey || e.altKey || document.querySelector('dialog[open]')) return;
  const action = {s:saveSong,o:openSong,n:fresh,z:()=>historyStep(e.shiftKey),y:()=>historyStep(true),
    e:()=>exportStudio(), j:toggleChat, l:()=>{document.body.classList.remove('closed'); document.getElementById('prompt').focus();},
    ',':()=>settingsView(),1:()=>document.getElementById('arrange').click(),2:()=>document.getElementById('mix').click(),3:()=>document.getElementById('crate').click(),
    t:()=>editCommand('split'),d:()=>editCommand('repeat')}[e.key.toLowerCase()];
  if (!action || (e.target.matches('input,textarea') && /[zy]/i.test(e.key))) return;
  e.preventDefault();
  e.stopImmediatePropagation();
  Promise.resolve(action()).catch(fail);
},true);

async function runWindows() {
  const job = window.windowsJob;
  if (!job || job.command === 'smoke') {
    await start();
    if (!job) { editorReady=true; return notifyHost('ready',true); }
    check(song.tracks.length && buffers.length === song.tracks.length,'Demo preparation failed');
    await persist();
    await recover(await bridge('restore'));
    await window.testLink(() => new Promise(resolve=>setTimeout(resolve,350)));
    const sampled = await sound(layer('Sample test','piano',[[0,60,1,.8]],4,[[0,4,0]],0),120);
    check(sampled.numberOfChannels===2 && sampled.getChannelData(0).some(x=>Math.abs(x)>.005),'Piano test failed');
    await play();
    const before = output?.currentTime;
    await new Promise(resolve=>setTimeout(resolve,350));
    const advanced = playing && output.currentTime > before;
    const state = output?.state, clock = output?.currentTime;
    halt();
    return notifyHost('complete',{title:song.title,tracks:buffers.length,playback:advanced,state,clock,before,
      controls:document.querySelectorAll('button').length});
  }
  if (job.command === 'instruments') {
    const bank=await bridge('bank');
    return notifyHost('complete',{bank:bank.bank,voices:Object.entries(programs).map(([voice,id])=>{
      const preset=bank.presets.find(p=>p.bank===(id===128?128:0) && p.program===(id===128?0:id));
      return {voice,articulations:orchestra[voice]||[],available:!!preset,...preset};
    })});
  }
  if (job.command === 'codex') return produceWithCodex(job);
  const {command,rate,plan} = job;
  if (command === 'import-midi') song = valid(readMidi(bytes(await bridge('input'))));
  else song = command === 'create' ? blank() : valid(JSON.parse(await bridge('input')));
  if (command === 'inspect') return notifyHost('complete',song);
  let files = 1;
  if (plan !== null || command === 'import-midi') {
    if (plan !== null) song = applyPlan(song,{message:'CLI',...JSON.parse(plan)},null);
    await bridge('project',JSON.stringify(song));
  } else if (command === 'export-midi') await bridge('output',encode(midiFile(song)));
  else {
    check(song.tracks.length,'Add a layer before rendering');
    buffers = await prepare(song);
    const stems = command === 'export-stems';
    files = stems ? song.tracks.length : 1;
    const spec = exportSpec(stems?'stems':'mix',16,rate,false,false);
    for (let i=0;i<files;i++) await bridge('output',encode(await makeWave(spec,stems?i:-1)));
  }
  notifyHost('complete',{command,title:song.title,bpm:song.bpm,bars:song.bars,tracks:song.tracks.length,files});
}

