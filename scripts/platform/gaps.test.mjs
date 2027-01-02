import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';

const report=readFileSync(new URL('../../docs/PLATFORM_INTEGRATION_GAPS.md',import.meta.url),'utf8');
function verify(text){
  const phases=new Set();
  for(const row of text.split(/\r?\n/).filter(line=>/^\| \d/.test(line))){
    const cells=row.split('|').slice(1,-1).map(s=>s.trim());
    assert.equal(cells.length,4);
    assert.ok(cells.slice(1).every(cell=>cell.length>30));
    for(const part of cells[0].split(', ')){
      assert.match(part,/^\d+(–\d+)?$/);
      const [start,end=start]=part.split('–').map(Number);
      assert.ok(start>=1&&end>=start&&end<=17);
      for(let id=start;id<=end;id++)phases.add(id);
    }
    const links=[...cells[1].matchAll(/\]\(([\w./-]+\.md)\)/g)];
    assert.ok(links.length);
    for(const [,path] of links)assert.ok(readFileSync(new URL('../../docs/'+path,import.meta.url)).length);
  }
  assert.equal(phases.size,17);
}
test('every phase has integration evidence, a gap and an exit check',()=>verify(report));
test('missing phases or absent evidence cannot pass review',()=>{
  assert.throws(()=>verify(report.replace('14–17','14–16')));
  assert.throws(()=>verify(report.replace('PHASE_13_ACCEPTANCE.md','ABSENT.md')));
});
