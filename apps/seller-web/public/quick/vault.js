const encode=text=>new TextEncoder().encode(text);
const random=size=>crypto.getRandomValues(new Uint8Array(size));
export const maxBytes=32*1024*1024;

export async function derive(passphrase,salt,scope) {
  const material=await crypto.subtle.importKey('raw',encode(passphrase),'PBKDF2',false,['deriveKey']);
  return crypto.subtle.deriveKey({name:'PBKDF2',hash:'SHA-256',iterations:600000,
    salt:new Uint8Array([...salt,...encode(scope)])},material,{name:'AES-GCM',length:256},false,['encrypt','decrypt']);
}

// One authenticated snapshot per store. Keep original bytes intact and encrypt names and order too.
export async function seal(key,scope,drafts) {
  const metadata=drafts.map(({id,name,photos,revision,bound,pending,synced,primary})=>({id,name,revision,bound,pending,synced,primary,photos:photos.map(({size,type})=>({size,type}))}));
  const header=encode(JSON.stringify(metadata));
  const length=new DataView(new ArrayBuffer(4));
  length.setUint32(0,header.length);
  const payload=new Blob([length,header,...drafts.flatMap(d=>d.photos)]);
  if (drafts.length>50 || payload.size>maxBytes) throw new DOMException('Local limit','QuotaExceededError');
  const iv=random(12);
  const data=await crypto.subtle.encrypt({name:'AES-GCM',iv,additionalData:encode(scope)},key,await payload.arrayBuffer());
  return {iv,data};
}

export async function unseal(key,scope,{iv,data}) {
  const bytes=await crypto.subtle.decrypt({name:'AES-GCM',iv,additionalData:encode(scope)},key,data);
  let offset=4+new DataView(bytes).getUint32(0);
  const drafts=JSON.parse(new TextDecoder().decode(bytes.slice(4,offset)));
  return drafts.map(({id,name,photos,revision,bound,pending,synced,primary})=>({id,name,revision,bound,pending,synced,primary,photos:photos.map(({type,size})=>{
    const photo=new Blob([new Uint8Array(bytes,offset,size)],{type});
    offset+=size;
    return photo;
  })}));
}

export async function openVault(scope) {
  const db=await new Promise((resolve,reject)=>{
    const request=indexedDB.open('merchora-quick-v1',1);
    request.onupgradeneeded=()=>request.result.createObjectStore('vaults');
    request.onsuccess=()=>resolve(request.result);
    request.onerror=()=>reject(request.error);
  });
  // Do not persist the browser's active-store selector alongside the ciphertext.
  const id=await crypto.subtle.digest('SHA-256',encode(scope));
  function transaction(update) {
    return new Promise((resolve,reject)=>{
      const tx=db.transaction('vaults',update?'readwrite':'readonly');
      const store=tx.objectStore('vaults');
      const request=store.get(id);
      tx.oncomplete=()=>resolve(request.result);
      tx.onabort=()=>reject(tx.error || new Error('Reload required'));
      request.onsuccess=()=>{
        if (!update) return;
        if (request.result?.revision!==update.previous || !update.active()) { tx.abort(); return; }
        try {
          if (update.record) store.put(update.record,id);
          else store.delete(id);
        } catch (error) {
          tx.abort();
          reject(error);
        }
      };
    });
  }
  const record=await transaction();
  const salt=record?.salt ?? random(16);
  let revision=record?.revision;
  return {
    exists:!!record,
    close:()=>db.close(),
    async unlock(passphrase) {
      const key=await derive(passphrase,salt,scope);
      const drafts=record ? await unseal(key,scope,record) : [];
      return {
        drafts,
        async save(items,active) {
          const next={...await seal(key,scope,items),salt,revision:crypto.randomUUID()};
          await transaction({previous:revision,record:next,active});
          revision=next.revision;
        },
        erase:active=>transaction({previous:revision,active})
      };
    }
  };
}
