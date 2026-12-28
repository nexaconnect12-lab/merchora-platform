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
  dirty=false;
  note('');
  showList();
}
function changed(){
  dirty=true;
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
