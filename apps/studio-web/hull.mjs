// Orthographic turntable, Y up, +Z toward camera at zero, clockwise from above.
export const size=48;
const N=size;
export function carve(masks){
  if(![12,24].includes(masks.length))throw Error('Use a full 12 or 24 view turn.');
  const cameras=Array.from(masks,(mask,i)=>{
    if(!(mask instanceof Uint8Array)||mask.length!==N*N||!mask.includes(1)||mask.some(v=>v>1))
      throw Error('Invalid silhouette.');
    for(let j=0;j<N;j++)if(mask[j]||mask[N*(N-1)+j]||mask[j*N]||mask[j*N+N-1])
      throw Error('Leave a clear margin around the product.');
    const a=2*Math.PI*i/masks.length;
    return {mask,c:Math.cos(a),s:Math.sin(a),seen:new Uint8Array(N*N)};
  });
  const grid=new Uint8Array(N**3);
  const index=(x,y,z)=>x+N*(y+N*z);
  let voxels=0;
  for(let x=0;x<N;x++)for(let z=0;z<N;z++){
    const u=cameras.map(({c,s})=>Math.floor(N/2+c*(x+0.5-N/2)-s*(z+0.5-N/2)));
    if(u.some(p=>p<0||p>=N))continue;
    for(let y=0;y<N;y++){
      const row=(N-1-y)*N;
      if(!cameras.every(({mask},i)=>mask[row+u[i]]))continue;
      grid[index(x,y,z)]=1;
      voxels++;
      cameras.forEach(({seen},i)=>{seen[row+u[i]]=1;});
    }
  }
  const fit=Math.min(...cameras.map(({mask,seen})=>seen.reduce((a,b)=>a+b)/mask.reduce((a,b)=>a+b)));
  if(voxels<64||fit<0.75)throw Error('Views disagree. Check centering, lighting and angle order.');
  const vertices=[],faces=[],ids=new Map();
  function vertex(p){
    const key=p.join(',');
    if(!ids.has(key)){
      ids.set(key,vertices.length);
      vertices.push(p.map(v=>(v-N/2)/N));
    }
    return ids.get(key);
  }
  for(let z=0;z<N;z++)for(let y=0;y<N;y++)for(let x=0;x<N;x++){
    const k=index(x,y,z);
    if(!grid[k])continue;
    for(let axis=0;axis<3;axis++)for(const sign of [-1,1]){
      // Clear mask borders guarantee an empty outer layer on every axis.
      if(grid[k+sign*N**axis])continue;
      const p=[x,y,z];
      if(sign>0)p[axis]++;
      const corners=[];
      for(const i of [0,1,3,2]){
        const q=p.slice();
        q[(axis+1)%3]+=i&1;
        q[(axis+2)%3]+=i>>1;
        corners.push(vertex(q));
      }
      if(sign<0)corners.reverse();
      faces.push(corners);
      if(faces.length>24000)throw Error('Too much detail. Use a cleaner background.');
    }
  }
  return {vertices,faces,voxels,fit};
}
