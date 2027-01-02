import {writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {assess} from './assessment.mjs';
import {validate} from './plan.mjs';
import {head,local} from './evidence.mjs';

export function consolidate(revision,run,internal,coverage,infra){
  if([run,internal,coverage,infra].some(r=>r.revision!==revision)||
    run.local!=='passed'||internal.state!=='passed'||infra.localVerified!==true||
    !(Date.parse(run.started)<=Date.parse(internal.started)&&Date.parse(internal.finished)<=Date.parse(run.finished))||
    typeof run.evidence.evidence!=='boolean'||run.evidence.coverage!==coverage.complete||
    run.evidence.infrastructure!==infra.productionVerified||
    [run.decision,internal.decision,coverage.launch,infra.launch].some(d=>d!=='HOLD'))
    throw Error('Inconsistent acceptance evidence');
  return {...run,release:assess(revision,false),checkpoints:validate(),next:'P9-C1',
    missingScans:coverage.rows.filter(r=>!r.verified).map(r=>r.family),
    authorityChecks:internal.authorityChecks,externalTransfers:false,managedScopes:false};
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
  const report=consolidate(head(),...['phase9-input','internal','coverage','infrastructure'].map(n=>JSON.parse(local(n+'.json'))));
  writeFileSync('.artifacts/security/phase9.json',JSON.stringify(report,null,2));
  console.log('Phase 9 local acceptance passed.',report.release.pending.length,'commercial requirements pending. HOLD');
}
