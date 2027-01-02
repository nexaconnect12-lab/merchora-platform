import test from 'node:test';
import assert from 'node:assert/strict';
import {anchors} from './accessories.mjs';

test('portrait proportions align lenses, earlobes and neckline independently of adjustments',()=>{
  for(const id of ['narrow','oval','broad']){
    const [eyes]=anchors(id,'glasses');
    const [a,b]=anchors(id,'earrings');
    assert.equal(a.x+b.x,480);
    assert.equal(a.y,b.y);
    assert.ok(b.x-a.x>eyes.width);
    assert.equal(eyes.x,240);
    assert.ok(anchors(id,'necklace')[0].y>a.y);
    const [left,right]=anchors(id,'earrings',{dx:5,dy:-6,scale:150,rotation:30});
    assert.equal(left.x,a.x+5);
    assert.equal(right.y,b.y-6);
    assert.ok(Math.abs(left.width-a.width*1.5)<1e-9);
    assert.equal(left.radians,Math.PI/6);
  }
  assert.ok(anchors('broad','glasses')[0].width>anchors('oval','glasses')[0].width);
});
test('unsupported or out-of-range fitting data is rejected',()=>{
  assert.throws(()=>anchors('unknown','glasses'));
  assert.throws(()=>anchors('oval','unknown'));
  for(const bad of [{dx:Infinity},{dy:41},{rotation:-31},{scale:NaN},{scale:59}])
    assert.throws(()=>anchors('oval','glasses',bad));
});
