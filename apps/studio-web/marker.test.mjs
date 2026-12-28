import {locate} from './marker.mjs';
import assert from 'node:assert/strict';
import test from 'node:test';

function sample(...squares){
  const data=new Uint8ClampedArray(160*120*4);
  for(const [x,y,c,size=8] of squares){
    for(let j=y;j<y+size;j++)for(let i=x;i<x+size;i++)
      data.set(c?[0,255,255,255]:[255,0,255,255],4*(160*j+i));
  }
  return locate({width:160,height:120,data});
}
test('marker pair follows movement, relative depth and in-plane rotation',()=>{
  assert.deepEqual(sample([52,56],[100,56,1]),{x:0.5,y:0.5,roll:0,span:0.3});
  assert.deepEqual(sample([30,28,0,4],[30,52,1,4]),{x:0.2,y:0.35,roll:Math.PI/2,span:0.15});
});
test('missing, clipped, ambiguous and mismatched markers hide the model',()=>{
  for(const pair of [[],[[20,20]],[[0,20],[40,20,1]],[[10,20],[70,20],[110,20,1]],
    [[10,20],[50,20,1,4]],[[10,20],[21,20,1]]])assert.equal(sample(...pair),null);
});
