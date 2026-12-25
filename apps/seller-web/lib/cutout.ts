import type { Cutout } from './photo-edit.ts';

// Mirror the server's edge-connected mask on the resized output, before compression.
export function isolate(data:Uint8ClampedArray,w:number,h:number,mask:Cutout) {
  const sample=4*((mask.corner>=2?(h-1)*w:0)+(mask.corner%2)*(w-1));
  const seen=new Uint8Array(w*h), queue=new Uint32Array(w*h);
  let count=0;
  function visit(i:number) {
    if(seen[i]) return;
    seen[i]=1;
    const p=i*4;
    if(!data[p+3] || (data[sample+3] && Math.abs(data[p]-data[sample])<=mask.tolerance &&
      Math.abs(data[p+1]-data[sample+1])<=mask.tolerance && Math.abs(data[p+2]-data[sample+2])<=mask.tolerance))
      queue[count++]=i;
  }
  for(let x=0;x<w;x++){visit(x);visit((h-1)*w+x);}
  for(let y=0;y<h;y++){visit(y*w);visit(y*w+w-1);}
  for(let n=0;n<count;n++){
    const i=queue[n];
    if(i%w>0) visit(i-1);
    if(i%w<w-1) visit(i+1);
    if(i>=w) visit(i-w);
    if(i<w*h-w) visit(i+w);
  }
  for(let n=0;n<count;n++) data.fill(0,queue[n]*4,queue[n]*4+4);
  for(let p=3;p<data.length;p+=4) if(data[p]) return true;
  return false;
}
