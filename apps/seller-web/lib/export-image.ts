import type {Channel} from './export.ts';

// Internal transfer sizes, independent of regional upload rules.
export const edges={store:0,tiktok:1200,shopee:1000,lazada:1600} satisfies Record<Channel,number>;
export async function formatPhoto(channel:Channel,file:Blob){
  if(!['image/png','image/jpeg','image/webp'].includes(file.type) || !file.size || file.size>16000000)
    throw Error('Unsupported photo.');
  const bitmap=await createImageBitmap(file);
  const canvas=document.createElement('canvas');
  try{
    const {width,height}=bitmap;
    if(!width || !height || width*height>25000000) throw Error('Invalid dimensions.');
    const edge=edges[channel];
    canvas.width=edge||width;
    canvas.height=edge||height;
    const ctx=canvas.getContext('2d')!;
    if(edge){
      ctx.fillStyle='#fff';
      ctx.fillRect(0,0,edge,edge);
      ctx.imageSmoothingQuality='high';
    }
    const scale=edge?edge/Math.max(width,height):1;
    ctx.drawImage(bitmap,(canvas.width-width*scale)/2,(canvas.height-height*scale)/2,width*scale,height*scale);
    const type=edge?'image/jpeg':'image/png';
    const blob=await new Promise<Blob|null>(resolve=>canvas.toBlob(resolve,type,0.94));
    if(!blob || !blob.size || blob.type!==type || blob.size>12000000) throw Error('Image encoding failed.');
    return {bytes:new Uint8Array(await blob.arrayBuffer()),extension:edge?'jpg':'png',width:canvas.width,height:canvas.height,
      sourceWidth:width,sourceHeight:height,upscaled:scale>1};
  }finally{bitmap.close();canvas.width=canvas.height=0;}
}
