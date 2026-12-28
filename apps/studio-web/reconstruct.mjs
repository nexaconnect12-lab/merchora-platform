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

export function drawModel(canvas,mesh,yaw,tilt,transparent=false){
  const ctx=canvas.getContext('2d');
  const a=yaw*Math.PI/180,b=tilt*Math.PI/180;
  const points=mesh.vertices.map(([x,y,z])=>{
    const depth=x*Math.sin(a)+z*Math.cos(a);
    return [x*Math.cos(a)-z*Math.sin(a),y*Math.cos(b)-depth*Math.sin(b),
      y*Math.sin(b)+depth*Math.cos(b)];
  });
  ctx.fillStyle='#f1efe6';
  if(transparent)ctx.clearRect(0,0,canvas.width,canvas.height);
  else ctx.fillRect(0,0,canvas.width,canvas.height);
  const scale=canvas.width*0.56;
  const sorted=[];
  for(const face of mesh.faces){
    const corners=face.map(i=>points[i]);
    const [p,q,r]=corners;
    const u=q.map((v,i)=>v-p[i]),v=r.map((v,i)=>v-p[i]);
    const nz=u[0]*v[1]-u[1]*v[0];
    if(nz<=0)continue;
    const nx=u[1]*v[2]-u[2]*v[1],ny=u[2]*v[0]-u[0]*v[2];
    const light=Math.max(0,(-0.4*nx+0.7*ny+0.5*nz)*size*size);
    sorted.push({corners,light,z:p[2]+r[2]});
  }
  sorted.sort((a,b)=>a.z-b.z);
  for(const {corners,light} of sorted){
    ctx.beginPath();
    for(const [x,y] of corners)ctx.lineTo(canvas.width/2+x*scale,canvas.height/2-y*scale);
    ctx.closePath();
    ctx.fillStyle=ctx.strokeStyle='hsl(163 34% '+(21+light*45)+'%)';
    ctx.fill();
    ctx.stroke();
  }
}

export function obj(mesh){
  return ['# Merchora visual hull, unit frame, Y up',
    ...mesh.vertices.map(p=>'v '+p.join(' ')),
    ...mesh.faces.map(f=>'f '+f.map(i=>i+1).join(' '))].join('\n')+'\n';
}
