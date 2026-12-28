const signatures={
  'image/png':[137,80,78,71,13,10,26,10],
  'image/jpeg':[255,216,255],
  'image/webp':[82,73,70,70]
};
export function checkBytes(type,bytes){
  const signature=signatures[type];
  if(!Array.isArray(signature)||!signature.every((v,i)=>v===bytes[i])||
     (type==='image/webp'&&String.fromCharCode(...bytes.slice(8,12))!=='WEBP'))
    throw Error('Choose a valid PNG, JPEG or WebP photo.');
}
export function originalBlob(photo){
  const bytes=Uint8Array.from(atob(photo.base64),ch=>ch.charCodeAt(0));
  checkBytes(photo.type,bytes);
  return new Blob([bytes],{type:photo.type});
}
export async function spinView(file){
  if(!file.size||file.size>4000000)throw Error('Choose files up to 4 MB each.');
  return importPhoto(file,true);
}
async function importPhoto(file,spin=false){
  const bytes=new Uint8Array(await file.arrayBuffer());
  checkBytes(file.type,bytes);
  const bitmap=await createImageBitmap(file).catch(()=>{throw Error('This photo cannot be decoded.');});
  try{
    const {width,height}=bitmap;
    if(!width||!height||width*height>25000000)throw Error('Choose an image up to 25 megapixels.');
    const scale=Math.min(1,720/Math.max(width,height));
    const preview=document.createElement('canvas');
    preview.width=Math.max(1,Math.round(width*scale));
    preview.height=Math.max(1,Math.round(height*scale));
    preview.getContext('2d').drawImage(bitmap,0,0,preview.width,preview.height);
    if(spin)return {width,height,preview:preview.toDataURL('image/webp',0.86)};
    const base64=await new Promise((resolve,reject)=>{
      const reader=new FileReader();
      reader.onload=()=>resolve(reader.result.split(',')[1]);
      reader.onerror=()=>reject(Error('Unable to read this photo.'));
      reader.readAsDataURL(file);
    });
    return {id:crypto.randomUUID(),base64,type:file.type,width,height,preview:preview.toDataURL('image/webp',0.86)};
  }finally{bitmap.close();}
}
export async function importBatch(existing,files){
  if(existing.length+files.length>6)throw Error('Each project can hold six photos.');
  if(files.some(f=>!f.size||f.size>4000000))throw Error('Choose files up to 4 MB each.');
  const photos=[...existing];
  for(const file of files){
    const next=await importPhoto(file);
    if(photos.some(p=>p.base64===next.base64))throw Error('This photo is already in the project.');
    photos.push(next);
  }
  return photos;
}
