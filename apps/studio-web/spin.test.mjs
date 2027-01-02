import test from 'node:test';
import assert from 'node:assert/strict';
import {sequence,angle,complete,step,place} from './spin.mjs';

const views=Array.from({length:24},(_,preview)=>({preview,width:200,height:300}));
test('one revolution has equal steps without repeating the starting angle',()=>{
  assert.throws(()=>sequence(10));
  for(const count of [12,24]){
    const frames=sequence(count);
    assert.equal(angle(frames,count-1),360-360/count);
    assert.equal(step(frames,0,-1),count-1);
    assert.equal(step(frames,count-1,1),0);
    assert.equal(complete(frames),false);
    assert.ok(complete(place(frames,0,views.slice(0,count))));
  }
});
test('atomic batches reject duplicates, overlap, overflow and orientation changes',()=>{
  const frames=place(sequence(),0,views.slice(0,2));
  assert.throws(()=>place(frames,1,views.slice(2,4)),/overlap/);
  assert.throws(()=>place(frames,2,[views[0]]),/Duplicate/);
  assert.throws(()=>place(frames,11,views.slice(2,4)));
  assert.throws(()=>place(frames,2,[{...views[2],height:200}]),/orientation/);
  assert.equal(place(frames,1,[views[4]])[1],views[4]);
  assert.equal(frames[1],views[1]);
});
