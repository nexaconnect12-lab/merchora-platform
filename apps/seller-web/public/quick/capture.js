import {openVault,maxBytes} from './vault.js';

const el=id=>document.getElementById(id);
const status=text=>{el('status').textContent=text;};
const scopeCookie=()=>document.cookie.match(/(?:^|; )studio-local=([0-9a-f]{64})(?:;|$)/)?.[1];
const scope=scopeCookie();
let vault,session,drafts=[],photos=[],editing=null,urls=[],locked=false;
let last=Date.now();
const active=()=>!locked && !!scope && scopeCookie()===scope;
const total=items=>items.reduce((n,d)=>n+d.photos.reduce((s,p)=>s+p.size,0),0);

function release() {
  for (const url of urls) URL.revokeObjectURL(url);
  urls=[];
  el('angles').replaceChildren();
  el('list').replaceChildren();
}

function lock() {
  locked=true;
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
  photos.forEach((photo,i)=>{
    const box=document.createElement('div');
    const img=document.createElement('img');
    img.src=URL.createObjectURL(photo);urls.push(img.src);
    img.alt='Angle '+(i+1);
    box.append(img,button('Remove '+(i+1),()=>{photos.splice(i,1);render();}));
    el('angles').append(box);
  });
  drafts.forEach((draft,i)=>{
    const row=document.createElement('li');
    const text=document.createElement('span');
    text.textContent=(i+1)+'. '+(draft.name||'Untitled product')+' · Photos '+draft.photos.length;
    row.append(text,button('Edit',()=>{
      if ((photos.length || el('name').value || editing) && !confirm('Discard unsaved entry changes?')) return;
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
  editing=null;photos=[];el('name').value='';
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
  const draft={id:editing||crypto.randomUUID(),name,photos};
  void persist(editing?drafts.map(d=>d.id===editing?draft:d):[...drafts,draft],true);
};
el('cancel').onclick=()=>{reset();render();status('Unsaved entry cancelled.');};
el('erase').onclick=async()=>{
  if (!active() || !confirm('Permanently erase every local draft for this store on this device?')) return;
  try { await session.erase(active);lock();location.reload(); }
  catch { status('Unable to erase. Reload and unlock again.'); }
};

async function add(event) {
  const files=[...event.target.files];
  event.target.value='';
  if (!active()) return lock();
  if (photos.length+files.length>6) return status('Choose up to six photos per product.');
  if (total([...drafts.filter(d=>d.id!==editing),{photos:[...photos,...files]}])>maxBytes)
    return status('Photos exceed the 32 MiB limit. Choose fewer or smaller images.');
  el('editor').disabled=true;
  try {
    for (const file of files) {
      if (!['image/jpeg','image/png','image/webp'].includes(file.type) || file.size>10000000) throw Error();
      const bitmap=await createImageBitmap(file);
      const pixels=bitmap.width*bitmap.height;
      bitmap.close();
      if (!pixels || pixels>24000000) throw Error();
    }
    if (!active()) return;
    photos.push(...files);render();status('Review your photos, then save locally.');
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
