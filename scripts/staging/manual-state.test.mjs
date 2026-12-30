import test from 'node:test';
import assert from 'node:assert/strict';
import {create,storage} from './manual-state.mjs';

function registry(){
  const labels=new Map(),attached=new Set();
  const run=([kind,command,...args])=>{
    if(kind==='ps')return attached.has(args.at(-1).slice(7))?'busy':'';
    assert.equal(kind,'volume');
    if(command==='ls')return [...labels.keys()].join('\n');
    if(command==='create'){
      assert.ok(!labels.has(args.at(-1)));
      labels.set(args.at(-1),args[1].split('=')[1]);
      return args.at(-1);
    }
    assert.equal(command,'inspect');
    return labels.get(args.at(-1));
  };
  return {run,labels,attached};
}

test('fresh manual profiles isolate accounts and retain the same three named mounts',()=>{
  const local=create(),db=registry();
  assert.equal(new Set(local.passwords).size,3);
  assert.notEqual(local.id,create().id);
  const first=storage(local,db.run);
  assert.equal(db.labels.size,3);
  local.ready=true;
  const next=storage(local,db.run);
  for(const name of ['db','realm-db','objects']){
    assert.deepEqual(next.mount(name),first.mount(name));
    assert.ok(next.mount(name)[1].includes(local.id+'-'+name+','));
  }
  assert.throws(()=>next.mount('other'));
});

test('missing, unowned and busy volumes fail without replacement',()=>{
  const local=create(),db=registry();
  storage(local,db.run);
  local.ready=true;
  const target=local.id+'-realm-db';
  db.attached.add(target);
  assert.throws(()=>storage(local,db.run),/attached/);
  db.attached.clear();
  db.labels.set(target,'another');
  assert.throws(()=>storage(local,db.run),/Unowned/);
  db.labels.delete(target);
  assert.throws(()=>storage(local,db.run),/Missing/);
  assert.equal(db.labels.size,2);
});
