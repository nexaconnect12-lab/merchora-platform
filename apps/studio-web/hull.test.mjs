import test from 'node:test';
import assert from 'node:assert/strict';
import {carve,size as n} from './hull.mjs';

function box(count){
  return Array.from({length:count},(_,i)=>{
    const a=2*Math.PI*i/count;
    const half=12*Math.abs(Math.cos(a))+6*Math.abs(Math.sin(a));
    return Uint8Array.from({length:n*n},(_,k)=>Number(
      Math.abs(k%n+0.5-n/2)<half&&Math.abs(Math.floor(k/n)+0.5-n/2)<8));
  });
}
test('calibrated box recovers width, height, depth and closed outward surface',()=>{
  for(const count of [12,24]){
    const mesh=carve(box(count));
    assert.deepEqual(mesh,carve(box(count)));
    assert.ok(mesh.fit>0.9);
    assert.ok(Math.abs(mesh.voxels-24*16*12)<240);
    const edge=new Set();
    for(const f of mesh.faces){
      for(let i=0;i<4;i++)edge.add(f[i]+':'+f[(i+1)%4]);
      const [a,b,c]=f.map(i=>mesh.vertices[i]);
      const normal=a.map((_,j)=>{
        const u=(j+1)%3,v=(j+2)%3;
        return (b[u]-a[u])*(c[v]-a[v])-(b[v]-a[v])*(c[u]-a[u]);
      });
      assert.ok(normal.reduce((sum,x,i)=>sum+x*a[i],0)>0);
    }
    assert.equal(edge.size,mesh.faces.length*4);
    for(const e of edge)assert.ok(edge.has(e.split(':').reverse().join(':')));
    for(const [i,w] of [24,16,12].entries()){
      const values=mesh.vertices.map(p=>p[i]);
      assert.equal((Math.max(...values)-Math.min(...values))*n,w);
    }
  }
});
test('incomplete, blank, clipped and inconsistent views fail closed',()=>{
  assert.throws(()=>carve(box(11)));
  const views=box(12);
  views[0].fill(0);
  assert.throws(()=>carve(views),/Invalid/);
  views[0][0]=1;
  assert.throws(()=>carve(views),/margin/);
  views[0][0]=0;
  views[0][n+1]=1;
  assert.throws(()=>carve(views),/disagree/);
});
