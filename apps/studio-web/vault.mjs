const encoder=new TextEncoder();
const random=n=>crypto.getRandomValues(new Uint8Array(n));

export async function derive(passphrase,salt=random(16)){
  if(passphrase.length<12||passphrase.length>256)throw Error('Use a passphrase of 12–256 characters.');
  const material=await crypto.subtle.importKey('raw',encoder.encode(passphrase),'PBKDF2',false,['deriveKey']);
  const key=await crypto.subtle.deriveKey({name:'PBKDF2',salt,iterations:600000,hash:'SHA-256'},
    material,{name:'AES-GCM',length:256},false,['encrypt','decrypt']);
  return {key,salt};
}
function algorithm(iv,revision){
  return {name:'AES-GCM',iv,additionalData:encoder.encode('merchora-studio-v1/'+revision)};
}
export async function seal(keys,revision,projects){
  const data=encoder.encode(JSON.stringify(projects));
  if(data.length>32*1024*1024)throw Error('Local workspace full. Reduce the photo sizes.');
  const iv=random(12);
  const bytes=await crypto.subtle.encrypt(algorithm(iv,revision),keys.key,data);
  return {salt:keys.salt,iv,revision,bytes};
}
export async function unlock(keys,record){
  const data=await crypto.subtle.decrypt(algorithm(record.iv,record.revision),keys.key,record.bytes);
  return JSON.parse(new TextDecoder().decode(data));
}
export function openVault(){
  return new Promise((resolve,reject)=>{
    const request=indexedDB.open('merchora-studio',1);
    request.onupgradeneeded=()=>request.result.createObjectStore('vault');
    request.onsuccess=()=>resolve(request.result);
    request.onerror=()=>reject(Error('Local storage unavailable.'));
  });
}
export function transact(db,next){
  return new Promise((resolve,reject)=>{
    const tx=db.transaction('vault',next?'readwrite':'readonly');
    const store=tx.objectStore('vault');
    const current=store.get('workspace');
    let conflict=false;
    current.onsuccess=()=>{
      if(!next)return;
      if((current.result?.revision??0)+1!==next.revision||
        (current.result&&String(current.result.salt)!==String(next.salt))){
        conflict=true;tx.abort();return;
      }
      store.put(next,'workspace');
    };
    tx.oncomplete=()=>resolve(current.result);
    tx.onabort=()=>reject(Error(conflict?'Another tab saved changes. Lock and reopen to refresh.':'Storage failed. Changes were not saved.'));
  });
}
