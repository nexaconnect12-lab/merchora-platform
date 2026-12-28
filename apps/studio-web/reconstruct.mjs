import {complete} from './spin.mjs';
import {size,carve} from './hull.mjs';

// Composite against white so transparent cutouts and opaque studio backdrops
// follow the same contrast rule. Preserve aspect ratio with centered padding.
export async function reconstruct(frames,threshold=48){
  if(!complete(frames)||![24,48,80].includes(threshold))throw Error('Check the turn and contrast setting.');
  const canvas=document.createElement('canvas');
  canvas.width=canvas.height=size;
  const ctx=canvas.getContext('2d',{willReadFrequently:true});
  const masks=[];
  let dimensions;
  for(const frame of frames){
    if(!/^data:image\/(png|webp);base64,/.test(frame.preview))throw Error('Local previews only.');
    const image=new Image();
    image.src=frame.preview;
    await image.decode();
    const w=image.naturalWidth,h=image.naturalHeight;
    dimensions??=[w,h];
    if(w!==dimensions[0]||h!==dimensions[1]||Math.max(w,h)>720||Math.min(w,h)<size)
      throw Error('Use matching previews at least 48 pixels on each side.');
    const scale=size/Math.max(w,h);
    ctx.fillStyle='white';
    ctx.fillRect(0,0,size,size);
    ctx.drawImage(image,(size-w*scale)/2,(size-h*scale)/2,w*scale,h*scale);
    const {data}=ctx.getImageData(0,0,size,size);
    const mask=Uint8Array.from({length:size*size},(_,i)=>
      Number(Math.min(data[i*4],data[i*4+1],data[i*4+2])<255-threshold));
    masks.push(mask);
  }
  return carve(masks);
}
