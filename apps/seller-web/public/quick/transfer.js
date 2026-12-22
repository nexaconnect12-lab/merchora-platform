const block=1024*1024;
async function descriptor(photo) {
  const bytes=await crypto.subtle.digest('SHA-256',await photo.arrayBuffer());
  const digest=Array.from(new Uint8Array(bytes),v=>v.toString(16).padStart(2,'0')).join('');
  return {length:photo.size,type:photo.type,digest};
}

export async function transfer(draft,scope,active,progress,discard=false) {
  const photos=[];
  for (const file of draft.photos) photos.push(await descriptor(file));
  if (new Set(photos.map(p=>p.digest)).size!==photos.length) return {state:'duplicate'};
  const plan={name:draft.name,expectedRevision:draft.revision??0,photos,...(draft.primary==null?{}:{primary:draft.primary})};
  async function send(action,extra={}) {
    if (!active()) throw Error();
    const response=await fetch('/quick/sync',{method:'POST',redirect:'error',cache:'no-store',
      headers:{'Content-Type':'application/json','X-Draft':draft.id,'X-Workspace':scope},
      body:JSON.stringify({...plan,action,...extra}),signal:AbortSignal.timeout(55000)});
    if ([401,403,404].includes(response.status)) return {state:'access'};
    if (response.status===400) return {state:'invalid'};
    if (response.status!==200 && response.status!==409) throw Error();
    return response.json();
  }
  if (discard) return send('discard');
  let reply=await send('probe');
  if (reply.state!=='resume') return reply;
  const body=new Blob(reply.needed?.map(i=>draft.photos[i]) ?? draft.photos);
  while (reply.state==='resume' && reply.offset<body.size) {
    const offset=reply.offset;
    if (!Number.isSafeInteger(offset) || offset<0) throw Error();
    progress('Sending photos · '+Math.floor(100*offset/body.size)+'%');
    const part=body.slice(offset,offset+block);
    const chunk=await new Promise((resolve,reject)=>{
      const reader=new FileReader();
      reader.onload=()=>resolve(reader.result.split(',')[1]);
      reader.onerror=reject;
      reader.readAsDataURL(part);
    });
    reply=await send('append',{offset,chunk});
    if (reply.state==='resume' && reply.offset!==offset+part.size) throw Error();
  }
  if (reply.state!=='resume') return reply;
  if (reply.offset!==body.size) throw Error();
  progress('Verifying private photos…');
  return send('commit');
}
