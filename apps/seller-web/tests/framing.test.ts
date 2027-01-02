import test from 'node:test';
import assert from 'node:assert/strict';
import {foreground,contains,suggest,risks} from '../lib/framing.ts';
import {initial,validEdit,turn} from '../lib/photo-edit.ts';

const size={width:120,height:100};
const product={x:40,y:20,width:30,height:40};
function scene(){
  const pixels=new Uint8ClampedArray(120*100*4).fill(255);
  function paint(x:number,y:number,w:number,h:number,color:number){
    for(let j=y;j<y+h;j++) for(let i=x;i<x+w;i++){
      const p=(120*j+i)*4;
      pixels.fill(color,p,p+3);
    }
  }
  paint(40,20,30,40,80);
  return {pixels,paint,detect:()=>foreground(pixels,120,100,size)};
}

test('a thin attached edge and interior lettering survive analysis without pixel changes',()=>{
  const {paint,pixels,detect}=scene();
  paint(70,34,9,1,100);
  paint(45,30,1,9,255);paint(45,30,7,1,255);
  const original=pixels.slice();
  assert.deepEqual(detect(),{...product,width:39});
  assert.deepEqual(pixels,original);
  assert.deepEqual(foreground(pixels,120,100,{width:241,height:201}),{x:80,y:40,width:79,height:81});
});
test('low contrast, heavy shadows, edge contact and separate watermarks require manual framing',()=>{
  for(const mark of [[40,20,30,40,238],[40,60,30,9,240],[0,25,40,3,90],[103,86,9,1,220]] as const){
    const {paint,detect}=scene();
    paint(mark[0],mark[1],mark[2],mark[3],mark[4]);
    assert.equal(detect(),null);
  }
  assert.equal(foreground(new Uint8ClampedArray(48000),120,100,size),null);
});
test('padding centers the box, preserves edits and refuses impossible proportions',()=>{
  const edit={...initial(size),longEdge:24,enhance:{brightness:5,contrast:0,saturation:0,sharpen:0}};
  assert.deepEqual(suggest(edit,size,product,10,'custom'),{...edit,x:36,y:16,width:38,height:48});
  const square=suggest(edit,size,product,10,'1:1')!;
  assert.equal(square.width,48);
  assert.equal(square.height,48);
  assert.equal(square.x,31);
  assert.equal(suggest(edit,size,{...product,x:1},10,'custom'),null);
  assert.equal(suggest(edit,size,product,50,'16:9'),null);
  for(const ratio of ['custom','original','1:1','4:5','3:4','4:3','16:9','9:16']){
    const crop=suggest(edit,size,product,5,ratio)!;
    assert.ok(validEdit(crop) && contains(crop,product) && contains({...size,x:0,y:0},crop));
    assert.ok(contains(turn(crop,size,true),turn({...edit,...product},size,true)));
  }
});
test('manual overrides, isolation and fidelity risks require fresh detail review',()=>{
  const edit=initial(size);
  assert.deepEqual(risks(edit,size,product),[]);
  assert.match(risks({...edit,width:50},size,product).join(),/cuts into/);
  assert.match(risks({...edit,width:50},size,null).join(),/Uncertain/);
  const warnings=risks({...edit,format:'jpeg',cutout:{corner:0,tolerance:32,background:'#ffffff'},
    enhance:{brightness:0,contrast:0,saturation:40,sharpen:60}},size,product);
  assert.equal(warnings.length,3);
});
