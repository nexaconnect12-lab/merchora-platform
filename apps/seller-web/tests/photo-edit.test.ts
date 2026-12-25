import test from 'node:test';
import assert from 'node:assert/strict';
import {isolate} from '../lib/cutout.ts';
import {enhance,neutral} from '../lib/enhance.ts';

test('enhancement matches server pixels and skips sharpening across alpha boundaries',()=>{
  const data=new Uint8ClampedArray(Array.from({length:25},(_,i)=>[i===12?200:150,0,0,255]).flat());
  data[3]=0;
  data[7]=128;
  const original=data.slice();
  enhance(data,5,neutral);
  assert.deepEqual(data,original);
  const settings={brightness:10,contrast:20,saturation:-100,sharpen:50};
  enhance(data,5,settings);
  assert.deepEqual([...data.slice(48,52)],[65,65,65,255]);
  assert.deepEqual([...data.slice(24,28)],[38,38,38,255]);
  assert.deepEqual([...data.slice(0,8)],[150,0,0,0,38,38,38,128]);
  const e=initial({width:100,height:100});
  assert.ok(validEdit({...e,enhance:settings}));
  for(const bad of [{brightness:51},{contrast:-51},{saturation:51},{sharpen:-1},{brightness:1.5},{extra:true}])
    assert.equal(validEdit({...e,enhance:{...settings,...bad}}),false);
});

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
import {initial,bounds,position,preset,turn,crop,output,validEdit,profiles,fitProfile} from '../lib/photo-edit.ts';

test('listing sizes center within the current frame, retain the recipe and never stretch or upscale',()=>{
  const base={...initial({width:1499,height:1297}),x:27,y:15,rotation:90,format:'webp' as const,quality:71};
  for(const profile of profiles){
    const next=fitProfile(base,profile)!;
    assert.ok(validEdit(next));
    assert.equal(next.quality,71);
    assert.equal(next.rotation,90);
    assert.equal(next.width*profile.height,next.height*profile.width);
    assert.deepEqual(output(next),{width:profile.width,height:profile.height});
    assert.ok(Math.abs(2*(next.x-base.x)+next.width-base.width)<=1);
    assert.ok(Math.abs(2*(next.y-base.y)+next.height-base.height)<=1);
    assert.equal(fitProfile({...base,width:profile.width-1},profile),null);
    assert.equal(fitProfile({...base,height:profile.height-1},profile),null);
  }
});

test('compression quality is optional for legacy versions and limited to lossy formats',()=>{
  const e=initial({width:300,height:300});
  assert.ok(!validEdit({...e,quality:90}));
  for(const format of ['jpeg','webp'] as const){
    for(const quality of [null,40,95]) assert.ok(validEdit({...e,format,quality}));
    for(const quality of [39,95.1,96,50.5,NaN]) assert.ok(!validEdit({...e,format,quality}));
  }
});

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
