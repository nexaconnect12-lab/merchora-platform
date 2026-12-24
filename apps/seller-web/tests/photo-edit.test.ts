import test from 'node:test';
import assert from 'node:assert/strict';
import {isolate} from '../lib/cutout.ts';

test('cutouts preserve enclosed details, respect sample corner and detect empty output',()=>{
  const mask={corner:0,tolerance:10,background:'transparent'};
  const pixels=()=>new Uint8ClampedArray([0,10,0,0,200, 0,150,150,150,0, 0,150,0,150,0, 0,150,150,150,0, 0,0,0,0,0]
    .flatMap(red=>[red,0,0,255]));
  const data=pixels();
  assert.ok(isolate(data,5,5,mask));
  assert.deepEqual([0,1,4,6,12,24].map(i=>data[4*i+3]),[0,0,255,255,255,0]);
  const alt=pixels();
  assert.ok(isolate(alt,5,5,{...mask,corner:1}));
  assert.equal(alt[19],0);
  assert.equal(alt[3],255);
  assert.equal(isolate(new Uint8ClampedArray(64).fill(255),4,4,mask),false);
  const e=initial({width:512,height:512});
  assert.ok(validEdit({...e,cutout:mask}));
  assert.ok(validEdit({...e,format:'jpeg',cutout:{...mask,background:'#Ab0123'}}));
  assert.equal(validEdit({...e,format:'jpeg',cutout:mask}),false);
  for(const bad of [{corner:-1},{tolerance:161},{tolerance:1.2},{background:'red'},{extra:1}])
    assert.equal(validEdit({...e,cutout:{...mask,...bad}}),false);
});
import {initial,bounds,position,preset,turn,crop,output,validEdit} from '../lib/photo-edit.ts';

test('rotating a noncentral crop preserves the same region and returns exactly after four turns',()=>{
  const size={width:1200,height:800};
  const e=position(crop(initial(size),size,400,300),size,100,20);
  const right=turn(e,size,true);
  assert.deepEqual(right,{...e,x:480,y:100,width:300,height:400,rotation:90});
  assert.deepEqual(turn(right,size,false),e);
  let current=e;
  for(let n=0;n<4;n++) current=turn(current,size,true);
  assert.deepEqual(current,e);
});

test('presets stay within rotated bounds, clamp panning and never upscale',()=>{
  const size={width:1600,height:900};
  for(const ratio of ['original','1:1','4:5','3:4','4:3','16:9','9:16']){
    const b=bounds(size,90);
    const e=position(preset(turn(initial(size),size,true),b,ratio,70),b,-40,3000);
    assert.ok(validEdit(e));
    assert.equal(e.x,0);
    assert.equal(e.y+e.height,b.height);
    if(ratio!=='original'){
      const [w,h]=ratio.split(':').map(Number);
      assert.equal(e.width*h,e.height*w);
    }
    assert.ok(output(e).width<=e.width && output(e).height<=e.height);
  }
  assert.deepEqual(output({...initial(size),longEdge:640}),{width:640,height:360});
});

test('only closed, bounded, integer edits and supported formats are accepted',()=>{
  const e=initial({width:400,height:200});
  for(const bad of [{x:-1},{x:8100},{width:0},{height:3.3},{longEdge:401},{rotation:360},
    {format:'svg'},{extra:true}]) assert.equal(validEdit({...e,...bad} as typeof e),false);
});
