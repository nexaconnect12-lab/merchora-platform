import {readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import {pathToFileURL} from 'node:url';
import {validate} from '../release/plan.mjs';
import {assess} from '../release/assessment.mjs';

export function inventory(matrix,read,revision,dirty){
  const release=assess(revision,dirty);
  if(release.decision!=='HOLD'||release.pending.length!==11||release.publication||release.paidAI)
    throw Error('Review release boundary');
  const rows=matrix.split(/\r?\n/).filter(line=>line.startsWith('| ['));
  if(rows.length!==17)throw Error('Expected exactly 17 records');
  const records=rows.map((row,index)=>{
    const phase=index+1;
    const [,label,scope,gap]=row.split('|').map(s=>s.trim());
    const file='PHASE_'+phase+'_ACCEPTANCE.md';
    if(!label.startsWith('['+phase+' · ')||!label.endsWith(']('+file+')')||!scope||!gap||
      (phase===9)!==(scope==='HOLD'))throw Error('Invalid phase '+phase);
    const bytes=read(file);
    const text=bytes.toString('utf8');
    if(!new RegExp('^# Phase '+phase+'\\b').test(text)||
      !(phase===9?/Decision \*\*HOLD\*\*/:phase===1?/All three milestones are complete/:/\bclosed\b/i).test(text))
      throw Error('Review decision for '+file);
    return {phase,file,scope,gap,sha256:createHash('sha256').update(bytes).digest('hex')};
  });
  return {release,records,checkpoints:validate()};
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const git=(...args)=>execFileSync('git',args,{encoding:'utf8'}).trim();
  const read=name=>readFileSync(new URL('../../docs/'+name,import.meta.url));
  console.log(JSON.stringify(inventory(read('PLATFORM_ACCEPTANCE.md').toString(),read,
    git('rev-parse','HEAD'),!!git('status','--porcelain')),null,2));
}
