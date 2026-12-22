import {openVault,maxBytes} from './vault.js';

import {camera,hints} from './guide.js';
import {transfer} from './transfer.js';

const el=id=>document.getElementById(id);
const status=text=>{el('status').textContent=text;};
const scopeCookie=()=>document.cookie.match(/(?:^|; )studio-local=([0-9a-f]{64})(?:;|$)/)?.[1];
const scope=scopeCookie();
let vault,session,drafts=[],photos=[],editing=null,urls=[],locked=false;
let last=Date.now();
const active=()=>!locked && !!scope && scopeCookie()===scope;
let primary=0,previous=null;
const guide=camera(active,addFiles,status);
function checkpoint() { previous={photos:[...photos],primary}; }
el('undo').onclick=()=>{
  if (!previous) return;
  ({photos,primary}=previous);
  previous=null;
  render();
};
function move(i,j) {
  checkpoint();
  const chosen=photos[primary];
  photos.splice(j,0,photos.splice(i,1)[0]);
  primary=photos.indexOf(chosen);
  render();
}
const total=items=>items.reduce((n,d)=>n+d.photos.reduce((s,p)=>s+p.size,0),0);

function release() {
  for (const url of urls) URL.revokeObjectURL(url);
  urls=[];
  el('angles').replaceChildren();
  el('list').replaceChildren();
}

function lock() {
  locked=true;
  guide.stop();previous=null;
  session=null;
  vault?.close();
  vault=null;
  drafts=[];photos=[];editing=null;
  release();
  document.querySelectorAll('input').forEach(input=>{input.value='';});
  el('workspace').hidden=el('gate').hidden=true;
  el('store').textContent='';
  status('Locked. Reload to unlock, or reopen from Product Studio online.');
}
window.addEventListener('pagehide',lock);
el('lock').onclick=()=>{lock();location.reload();};
for (const event of ['click','input','keydown']) document.addEventListener(event,()=>{last=Date.now();});
setInterval(()=>{
  if (!locked && scope && (!active() || Date.now()-last>300000)) lock();
},1000);
document.addEventListener('visibilitychange',()=>{
  if (!document.hidden && (!active() || Date.now()-last>300000)) lock();
});

function button(title,action) {
  const node=document.createElement('button');
  node.textContent=title;node.className='quiet';node.onclick=action;
  return node;
}
function render() {
  if (!active()) return lock();
  release();
  el('save').textContent=editing?'Save local changes':'Save locally & next';
  el('usage').textContent=drafts.length+' of 50 products · '+(total(drafts)/1048576).toFixed(1)+' of 32 MiB used';
  el('undo').hidden=!previous;
  photos.forEach((photo,i)=>{
    const box=document.createElement('article');
    const heading=document.createElement('strong');
    heading.textContent='Angle '+(i+1)+(primary===i?' · Primary':'');
    const note=document.createElement('p');
    const tools=document.createElement('div');
    tools.className='actions';
    const img=document.createElement('img');
    img.src=URL.createObjectURL(photo);urls.push(img.src);
    img.alt='Angle '+(i+1);
    img.onload=()=>{if(active() && img.isConnected) note.textContent=hints(img);};
    box.append(heading,img,note,tools);
    if(i!==primary) tools.append(button('Make primary',()=>{checkpoint();primary=i;render();}));
    if(i>0) tools.append(button('Move earlier',()=>move(i,i-1)));
    if(i+1<photos.length) tools.append(button('Move later',()=>move(i,i+1)));
    const label=document.createElement('label');
    label.className='pick';
    label.textContent='Replace';
    const input=document.createElement('input');
    input.type='file';input.accept=el('photos').accept;
    input.onchange=()=>{
      const file=input.files[0];
      input.value='';
      if(file && input.isConnected) void addFiles([file],i);
    };
    label.append(input);
    tools.append(label,button('Retake',()=>guide.start(i)),button('Remove '+(i+1),()=>{
      checkpoint();
      photos.splice(i,1);
      if(i===primary) primary=0;
      else if(i<primary) primary--;
      render();
    }));
    el('angles').append(box);
  });
  drafts.forEach((draft,i)=>{
    const row=document.createElement('li');
    const text=document.createElement('span');
    text.textContent=(i+1)+'. '+(draft.name||'Untitled product')+' · Photos '+draft.photos.length;
    row.append(text);
    if (draft.synced) row.append('Saved online · revision '+draft.revision+' ');
    if (!draft.synced) row.append(button(draft.pending?'Resume sync':'Sync now',()=>sync(draft)));
    if (draft.pending) row.append(button('Cancel transfer',()=>sync(draft,true)));
    else row.append(button('Edit',()=>{
      if ((photos.length || el('name').value || editing) && !confirm('Discard unsaved entry changes?')) return;
      previous=null;primary=draft.primary??0;
      editing=draft.id;photos=[...draft.photos];el('name').value=draft.name;
      render();el('name').focus();
    }),button('Discard',async()=>{
      if (!confirm('Permanently discard this local draft and its photos?')) return;
      await persist(drafts.filter(item=>item.id!==draft.id),editing===draft.id);
    }));
    el('list').append(row);
  });
}
function reset() {
  previous=null;primary=0;editing=null;photos=[];el('name').value='';
}
async function persist(next,clear) {
  if (!active()) return lock();
  el('editor').disabled=true;
  try {
    await session.save(next,active);
    if (!active()) return;
    drafts=next;
    if (clear) reset();
    render();status('Saved on this device.');
  } catch (error) {
    if (active()) status(error.name==='QuotaExceededError' ?
      'Storage limit reached. Remove photos or free space. This change was not saved.' :
      'Not saved. Another tab may have changed this vault. Check before reloading.');
  } finally { el('editor').disabled=false; }
}
el('save').onclick=()=>{
  const name=el('name').value.trim();
  if (!photos.length && !name) return status('Add a photo or product name.');
  const draft={...drafts.find(d=>d.id===editing),id:editing||crypto.randomUUID(),name,photos,primary,synced:false};
  void persist(editing?drafts.map(d=>d.id===editing?draft:d):[...drafts,draft],true);
};
el('cancel').onclick=()=>{reset();render();status('Unsaved entry cancelled.');};
el('erase').onclick=async()=>{
  if (drafts.some(d=>d.pending)) return status('Resume or cancel pending transfers first.');
  if (!active() || !confirm('Permanently erase every local draft for this store on this device?')) return;
  try { await session.erase(active);lock();location.reload(); }
  catch { status('Unable to erase. Reload and unlock again.'); }
};

async function sync(draft,discard=false) {
  if (!active()) return lock();
  if (editing || photos.length || el('name').value) return status('Save or cancel your current entry before syncing.');
  if (!draft.name) return status('Edit this draft and add a product name before syncing.');
  if (discard && !confirm('Remove any incomplete upload? Already committed drafts stay online.')) return;
  el('editor').disabled=true;
  const progress=message=>{if(active()) status(message);};
  async function update(changes) {
    const next=drafts.map(item=>item.id===draft.id?{...item,...changes}:item);
    await session.save(next,active);
    if (!active()) throw Error();
    drafts=next;
    render();
  }
  try {
    // Persist intent before the first request. Retries reconstruct the identical manifest.
    await update({pending:true});
    progress('Checking saved revision…');
    const result=await transfer(draft,scope,active,progress,discard);
    if (!active()) return;
    if (result.state==='saved' && Number.isSafeInteger(result.revision) && result.revision>0) {
      await update({pending:false,synced:true,revision:result.revision,bound:draft.photos.length});
      progress('Sync complete · Private draft revision '+result.revision);
    } else if (result.state==='discarded') {
      await update({pending:false});
      progress('Transfer cancelled. Local draft retained.');
    } else if (result.state==='conflict' || result.state==='confirmed') {
      const compare='Online revision '+result.revision+' · '+result.currentName+'\nLocal · '+draft.name;
      if (draft.revision && result.revision>0 && confirm(compare+'\nUse the online name and revision locally? Review before syncing again.')) {
        await update({pending:false,name:result.currentName,revision:result.revision});
        progress('Online name selected. Review photos and sync again when ready.');
      } else {
        progress('Revision conflict. Local draft retained. Compare in Studio before retrying.');
      }
    } else if (['invalid','duplicate','immutable'].includes(result.state)) {
      await update({pending:false});
      progress(result.state==='duplicate'?'Remove duplicate photos.':result.state==='immutable'?
        'Stored angles cannot be replaced. Compare the saved draft.':'Check image format, size and integrity. Sync supports up to 16 MP and 8192 pixels per side.');
    } else if (result.state==='layoutChanged') {
      progress('Online photos changed. Local edits retained. Compare in Studio before cancelling this transfer.');
    } else if (result.state==='access') {
      progress('Access expired or denied. Reopen quick capture from the authorized store online.');
    } else if (result.state==='quota') {
      progress('Upload space full. Cancel another incomplete transfer and retry.');
    } else progress('Transfer changed. Check other tabs and resume.');
  } catch { progress('Sync interrupted or unconfirmed. Check your connection and local storage, then retry.'); }
  finally { el('editor').disabled=false; }
}

async function add(event) {
  const files=[...event.target.files];
  event.target.value='';
  if(files.length) await addFiles(files);
}
el('guide').onclick=()=>guide.start();
el('batch').onchange=async event=>{
  const files=[...event.target.files];
  event.target.value='';
  if(!files.length || !active()) return;
  if(editing || photos.length || el('name').value) return status('Save or cancel your current entry before importing.');
  if(files.length+drafts.length>50 || total([...drafts,{photos:files}])>maxBytes)
    return status('Batch exceeds the 50 product or 32 MiB limit.');
  el('editor').disabled=true;
  try {
    await validate(files);
    if(active() && confirm('Save '+files.length+' separate products on this device?')) {
      const items=files.map(photo=>({id:crypto.randomUUID(),name:'',photos:[photo],primary:0}));
      await persist([...drafts,...items],true);
    }
  } catch { if(active()) status('Batch cancelled. Check all image formats and sizes.'); }
  finally { el('editor').disabled=false; }
};
async function validate(files) {
  for (const file of files) {
    if (!active() || !['image/jpeg','image/png','image/webp'].includes(file.type) || file.size>10000000) throw Error();
    const bitmap=await createImageBitmap(file);
    const pixels=bitmap.width*bitmap.height;
    bitmap.close();
    if (!pixels || pixels>24000000) throw Error();
  }
}
async function addFiles(files,index=photos.length) {
  if (!active()) return lock();
  const next=[...photos];
  next.splice(index,1,...files);
  if (next.length>6) return status('Choose up to six photos per product.');
  if (total([...drafts.filter(d=>d.id!==editing),{photos:next}])>maxBytes)
    return status('Photos exceed the 32 MiB limit. Choose fewer or smaller images.');
  el('editor').disabled=true;
  try {
    await validate(files);
    if (!active()) return;
    checkpoint();photos=next;render();status('Review your photos, then save locally.');
  } catch { if (active()) status('Choose readable JPEG, PNG or WebP photos within the size limits.'); }
  finally { el('editor').disabled=false; }
}
el('camera').onchange=el('photos').onchange=add;

el('unlock').onclick=async()=>{
  if (!active()) return lock();
  const password=el('password').value;
  if (password.trim().length<12 || (!vault.exists && password!==el('again').value))
    return status('Check the passphrase length and matching entries.');
  el('password').value=el('again').value='';
  el('credentials').disabled=true;
  try {
    const opened=await vault.unlock(password);
    if (!active()) return;
    if (!vault.exists) await opened.save([],active);
    if (!active()) return;
    session=opened;drafts=opened.drafts;
    el('gate').hidden=true;
    el('workspace').hidden=el('lock').hidden=false;
    render();status('Offline capture ready. Bookmark this page.');
  } catch {
    if (active()) status('Cannot open local drafts. Check the passphrase, storage space or reload.');
  } finally { el('credentials').disabled=false; }
};

async function prepare() {
  if (!scope) return lock();
  try {
    const installed=await navigator.serviceWorker.getRegistration('./');
    if (!installed?.active || installed.scope!==new URL('./',location.href).href)
      await navigator.serviceWorker.register('./sw.js',{scope:'./'});
    await Promise.race([navigator.serviceWorker.ready,new Promise((_,reject)=>setTimeout(reject,15000))]);
    vault=await openVault(scope);
    if (!active()) return lock();
    el('heading').textContent=vault.exists?'Unlock local drafts':'Set up encrypted storage';
    el('repeat').hidden=vault.exists;
    el('unlock').textContent=vault.exists?'Unlock':'Create local vault';
    el('gate').hidden=false;
    el('store').textContent='Store workspace · '+scope.slice(0,8);
    status('Offline tools installed');
  } catch {status('Offline tools unavailable. Check browser storage and reopen online.');}
}
void prepare();
