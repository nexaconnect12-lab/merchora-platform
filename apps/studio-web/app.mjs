import {setupTryOn} from './try-on.mjs';
import {setupAR} from './ar.mjs';
import {reconstruct,drawModel,obj} from './reconstruct.mjs';
import {sequence,angle,step,complete,place} from './spin.mjs';
import {spinView} from './photos.mjs';
let cursor=0;
import {archive,turnArchive} from './archive.mjs';
import {edges} from './format.mjs';
import {importBatch} from './photos.mjs';
import {openVault,derive,unlock,seal,transact} from './vault.mjs';
const $=id=>document.getElementById(id);
const note=text=>$('status').textContent=text;
let db,keys,record,projects=[],active,dirty=false,busy=false;
function showList(){
  const q=$('search').value.trim().toLowerCase();
  const list=$('list');
  list.replaceChildren();
  for(const item of projects.filter(p=>p.name.toLowerCase().includes(q))){
    const button=document.createElement('button');
    button.textContent=item.name;
    if(active.id!==item.id)button.className='quiet';
    button.onclick=()=>switchProject(item);
    list.append(button);
  }
  if(!list.children.length)list.textContent=projects.length?'No matching projects.':'Your first project starts here.';
}
function switchProject(item){
  if(busy||dirty&&!confirm('Discard unsaved changes?'))return;
  active=item?structuredClone(item):{id:crypto.randomUUID(),name:'',description:'',photos:[]};
  $('name').value=active.name;
  $('description').value=active.description;
  $('state').textContent=item?'SAVED PROJECT':'NEW PROJECT';
  cursor=0;
  drawSpin();
  drawPhotos();
  $('buildMesh').disabled=!complete(active.spin??[]);
  $('review').disabled=!active.photos.length;
  dirty=false;
  note('');
  showList();
}
function changed(){
  dirty=true;
  $('buildMesh').disabled=true;
  $('review').disabled=true;
  $('state').textContent='UNSAVED CHANGES';
  note('');
}
$('editor').oninput=changed;
$('search').oninput=showList;
$('new').onclick=()=>switchProject();
$('lock').onclick=()=>{if(!dirty||confirm('Lock and discard unsaved changes?'))location.reload();};
window.addEventListener('pageshow',e=>{if(e.persisted)location.reload();});
$('login').onsubmit=async e=>{
  e.preventDefault();
  if(busy)return;
  const password=$('pass').value;
  if(!record&&password!==$('confirm').value)return note('Passphrases must match.');
  busy=true;
  $('enter').disabled=true;
  $('login').reset();
  try{
    const derived=await derive(password,record?.salt);
    if(!record){
      const next=await seal(derived,1,[]);
      await transact(db,next);
      record=next;
    }
    projects=await unlock(derived,record);
    keys=derived;
    $('welcome').hidden=true;
    $('workspace').hidden=$('lock').hidden=false;
    busy=false;
    switchProject(projects[0]);
  }catch{note('Could not open this workspace. Check your passphrase or reload.');}
  finally{busy=false;$('enter').disabled=false;}
};
$('editor').onsubmit=async e=>{
  e.preventDefault();
  if(busy)return;
  const name=$('name').value.trim();
  if(!name)return note('Enter a product name.');
  busy=true;
  $('editor').inert=true;
  try{
    const updated={...active,name,description:$('description').value.trim()};
    const list=[updated,...projects.filter(p=>p.id!==active.id)];
    const next=await seal(keys,record.revision+1,list);
    await transact(db,next);
    record=next;projects=list;
    dirty=busy=false;
    $('search').value='';
    switchProject(updated);
    note('Saved on this device.');
  }catch(error){note(error.message);}
  finally{busy=false;$('editor').inert=false;}
};
try{
  db=await openVault();
  record=await transact(db);
  $('heading').textContent=record?'Welcome back':'Create a workspace';
  $('enter').textContent=record?'Unlock':'Create workspace';
  $('repeat').hidden=$('warning').hidden=!!record;
  $('welcome').hidden=false;
}catch{note('Local storage unavailable. Use a supported browser with site data enabled.');}

function drawPhotos(){
  const strip=$('strip');
  strip.replaceChildren();
  active.photos.forEach((photo,i)=>{
    const figure=document.createElement('figure');
    const image=document.createElement('img');
    image.alt='Product photo '+(i+1);
    image.src=photo.preview;
    const caption=document.createElement('figcaption');
    caption.textContent=(i===0?'Primary':'Photo '+(i+1))+' · '+photo.width+' × '+photo.height;
    figure.append(image,caption);
    function action(text,fn){
      const button=document.createElement('button');
      button.type='button';button.className='quiet';button.textContent=text;
      button.onclick=()=>{if(!busy&&fn()!==false){changed();drawPhotos();}};
      figure.append(button);
    }
    function move(to){
      active.photos.splice(i,1);
      active.photos.splice(to,0,photo);
    }
    if(i)action('Make primary',()=>move(0));
    if(i>1)action('Move earlier',()=>move(i-1));
    if(i<active.photos.length-1)action('Move later',()=>move(i+1));
    action('Remove',()=>{
      if(!confirm('Remove this photo from the project on the next save?'))return false;
      active.photos.splice(i,1);
    });
    strip.append(figure);
  });
}
$('photos').oninput=e=>e.stopPropagation();
$('photos').onchange=async()=>{
  const files=Array.from($('photos').files);
  $('photos').value='';
  if(!files.length||busy)return;
  busy=true;$('editor').inert=true;
  try{
    active.photos=await importBatch(active.photos,files);
    drawPhotos();changed();
    note('Photos added. Save the project to keep them.');
  }catch(error){note(error.message);}
  finally{busy=false;$('editor').inert=false;}
};

for(const [key,edge] of Object.entries(edges)){
  $('size').add(new Option(edge?edge+' × '+edge+' · JPEG on white':'Original dimensions · PNG',key));
}
function scaleNotice(){
  const edge=edges[$('size').value];
  const count=active.photos.filter(p=>Math.max(p.width,p.height)<edge).length;
  $('scaling').textContent=count?count+' small photos will be enlarged.':'No enlargement.';
}
$('size').onchange=scaleNotice;
$('review').onclick=()=>{
  if(busy||dirty||!active.photos.length)return;
  $('title').textContent=active.name;
  $('summary').textContent=active.description;
  $('contents').textContent='Photos: '+active.photos.length;
  $('consent').checked=false;
  $('download').disabled=true;
  $('issue').textContent='';
  scaleNotice();
  $('export').showModal();
};
$('consent').onchange=()=>$('download').disabled=!$('consent').checked;
$('cancel').onclick=()=>$('export').close();
$('export').oncancel=e=>{if(busy)e.preventDefault();};
$('download').onclick=async()=>{
  if(busy||dirty||!$('consent').checked||!$('export').open)return;
  busy=true;
  $('export').inert=true;
  try{
    const blob=await archive(active,$('size').value);
    const current=await transact(db);
    if(current?.revision!==record.revision)throw Error('Another tab saved changes. Lock and reopen before export.');
    const link=document.createElement('a');
    link.download='merchora-project.zip';
    link.href=URL.createObjectURL(blob);
    link.click();
    setTimeout(()=>URL.revokeObjectURL(link.href),30000);
    $('export').close();
    note('ZIP prepared. Keep your downloaded copy private.');
  }catch(error){$('issue').textContent=error.message;}
  finally{busy=false;$('export').inert=false;}
};

$('turn').oninput=e=>e.stopPropagation();
function drawSpin(){
  const frames=active.spin??sequence();
  const filled=frames.filter(Boolean).length;
  $('spinError').textContent='';
  $('count').value=frames.length;
  $('delta').textContent=360/frames.length+'°';
  $('progress').textContent=filled+' / '+frames.length+' views · '+angle(frames,cursor)+'° selected';
  $('angles').replaceChildren();
  frames.forEach((view,i)=>{
    const button=document.createElement('button');
    button.type='button';
    button.textContent=(view?'✓ ':'')+angle(frames,i)+'°';
    if(!view)button.className='quiet';
    button.setAttribute('aria-pressed',String(i===cursor));
    button.onclick=()=>{cursor=i;drawSpin();};
    $('angles').append(button);
  });
  const view=frames[cursor];
  $('watch').disabled=!complete(frames);
  $('clearView').disabled=!view;
  $('empty').textContent=view?'':'Add '+angle(frames,cursor)+'° view';
  $('view').hidden=!view;
  if(view){
    $('view').src=view.preview;
    $('view').alt='Product at '+angle(frames,cursor)+'°';
  }else $('view').removeAttribute('src');
}
$('count').onchange=()=>{
  if(active.spin?.some(Boolean)&&!confirm('Clear all angles and change the step size?'))return drawSpin();
  active.spin=sequence(Number($('count').value));
  cursor=0;
  changed();
  drawSpin();
};
$('clearView').onclick=()=>{
  if(!confirm('Remove this angle on the next save?'))return;
  active.spin[cursor]=null;
  changed();
  drawSpin();
};
for(const input of [$('batch'),$('camera')])input.onchange=async()=>{
  const files=Array.from(input.files);
  input.value='';
  if(busy||!files.length)return;
  const frames=active.spin??sequence();
  if(files.length===1&&frames[cursor]&&!confirm('Replace the selected angle?'))return;
  busy=$('editor').inert=true;
  try{
    if(files.length>frames.length-cursor)throw Error('Too many files for the remaining angles.');
    const batch=[];
    for(const file of files)batch.push(await spinView(file));
    active.spin=place(frames,cursor,batch);
    if(!complete(active.spin)){
      do{cursor=step(frames,cursor,1);}while(active.spin[cursor]);
    }
    changed();
    drawSpin();
  }catch(error){$('spinError').textContent=error.message;}
  finally{busy=$('editor').inert=false;}
};

let position=0,timer,drag;
function pause(){
  clearInterval(timer);
  timer=null;
  $('play').textContent='Play';
}
function rotate(by){
  position=step(active.spin,position,by);
  $('spinImage').src=active.spin[position].preview;
  $('degrees').textContent=angle(active.spin,position)+'° · '+(position+1)+' / '+active.spin.length;
}
$('watch').onclick=()=>{
  if(!complete(active.spin))return;
  position=0;
  rotate(0);
  $('turnTitle').textContent=$('name').value||'Full turn';
  $('agreeSpin').checked=false;
  $('saveHint').hidden=!dirty;
  $('agreeSpin').disabled=dirty;
  $('spinZip').disabled=true;
  $('spinIssue').textContent='';
  $('viewer').showModal();
};
$('viewer').onclose=()=>{
  pause();
  drag=null;
  $('spinImage').removeAttribute('src');
};
$('done').onclick=()=>$('viewer').close();
$('prev').onclick=()=>{pause();rotate(-1);};
$('next').onclick=()=>{pause();rotate(1);};
$('play').onclick=()=>{
  if(timer)return pause();
  timer=setInterval(()=>rotate(1),3600/active.spin.length);
  $('play').textContent='Pause';
};
$('viewer').onkeydown=e=>{
  if(['ArrowRight','ArrowLeft'].includes(e.key)){
    e.preventDefault();
    pause();
    rotate(e.key==='ArrowRight'?1:-1);
  }
};
$('spinImage').onpointerdown=e=>{
  pause();
  e.target.setPointerCapture(e.pointerId);
  drag=e.clientX;
};
$('spinImage').onpointermove=e=>{
  if(drag===null||!e.target.hasPointerCapture(e.pointerId))return;
  const n=Math.trunc((e.clientX-drag)/24);
  if(n){rotate(n);drag+=24*n;}
};
$('spinImage').onlostpointercapture=()=>{drag=null;};
$('agreeSpin').onchange=()=>$('spinZip').disabled=dirty||!$('agreeSpin').checked;
$('viewer').oncancel=e=>{if(busy)e.preventDefault();};
$('spinZip').onclick=async()=>{
  if(busy||dirty||!$('viewer').open||!$('agreeSpin').checked)return;
  pause();
  busy=$('viewer').inert=true;
  try{
    const blob=turnArchive(active.spin);
    if((await transact(db))?.revision!==record.revision)throw Error('Workspace changed. Lock and reopen.');
    const link=document.createElement('a');
    link.download='merchora-turn.zip';
    link.href=URL.createObjectURL(blob);
    link.click();
    setTimeout(()=>URL.revokeObjectURL(link.href),30000);
    $('viewer').close();
  }catch(error){$('spinIssue').textContent=error.message;}
  finally{busy=$('viewer').inert=false;}
};

let mesh;
function paintMesh(){
  if(mesh)drawModel($('surface'),mesh,Number($('yaw').value),Number($('tilt').value));
}
$('yaw').oninput=$('tilt').oninput=paintMesh;
$('buildMesh').onclick=async()=>{
  if(busy||dirty||!complete(active.spin??[]))return;
  busy=$('editor').inert=true;
  $('spinError').textContent='Reconstructing…';
  try{
    mesh=await reconstruct(active.spin,Number($('threshold').value));
    if((await transact(db))?.revision!==record.revision)throw Error('Workspace changed. Lock and reopen.');
    $('stats').textContent=mesh.vertices.length+' vertices · '+mesh.faces.length+' faces · '+
      Math.floor(mesh.fit*100)+'% minimum silhouette coverage';
    $('yaw').value=32;
    $('tilt').value=22;
    paintMesh();
    $('agreeModel').checked=false;
    $('saveModel').disabled=true;
    $('modelIssue').textContent=$('spinError').textContent='';
    $('model').showModal();
  }catch(error){mesh=null;$('spinError').textContent=error.message;}
  finally{busy=$('editor').inert=false;}
};
$('agreeModel').onchange=()=>$('saveModel').disabled=!$('agreeModel').checked;
$('closeModel').onclick=()=>$('model').close();
$('model').oncancel=e=>{if(busy)e.preventDefault();};
$('model').onclose=()=>{
  mesh=null;
  $('surface').getContext('2d').clearRect(0,0,560,560);
};
$('saveModel').onclick=async()=>{
  if(busy||dirty||!mesh||!$('model').open||!$('agreeModel').checked)return;
  busy=$('model').inert=true;
  try{
    if((await transact(db))?.revision!==record.revision)throw Error('Workspace changed. Lock and reopen.');
    const link=document.createElement('a');
    link.download='merchora-shape.obj';
    link.href=URL.createObjectURL(new Blob([obj(mesh)],{type:'text/plain'}));
    link.click();
    setTimeout(()=>URL.revokeObjectURL(link.href),30000);
    $('model').close();
  }catch(error){$('modelIssue').textContent=error.message;}
  finally{busy=$('model').inert=false;}
};
setupAR(()=>mesh);
setupTryOn(()=>active.photos);
