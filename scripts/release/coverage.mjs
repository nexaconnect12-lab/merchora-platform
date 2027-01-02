import {execFileSync} from 'node:child_process';
import {readFileSync as readInput,writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import {digest,evidence,head,hex,local} from './evidence.mjs';

export const families=['nuget','npm','pub','android','ios','images'];
export function coverage(audit,revision,record,read){
  if(audit.revision!==revision||audit.issues.length||audit.feeds.length!==2)
    throw Error('Require current local dependency audit without unresolved issues');
  const hashes=Object.entries(audit.inputs).sort(([a],[b])=>a.localeCompare(b,'en'));
  if(!hashes.length||hashes.some(([p,h])=>!hex(h.toLowerCase())||digest(read(p))!==h.toLowerCase()))
    throw Error('Local dependency inputs changed');
  const inventory=digest(JSON.stringify(hashes));
  const rows=families.map(family=>{
    const minimum=audit.counts[family]??1;
    const expected=audit.components[family];
    if(family in audit.counts&&Object.keys(expected).length!==minimum)throw Error('Incomplete component inventory');
    let verified=false;
    const item=record?.results?.[family];
    if(record?.inventory===inventory&&item&&item.unresolved===0&&item.unknown===0&&
      item.current===true&&hex(item.snapshot)&&hex(item.report)&&Number.isSafeInteger(minimum)&&minimum>0){
      const bytes=read('scan-'+family+'.json');
      const scan=JSON.parse(bytes);
      verified=digest(bytes)===item.report&&scan.family===family&&scan.snapshot===item.snapshot&&
        scan.artifact===record.artifact&&scan.transitive===true&&Array.isArray(scan.components)&&
        scan.components.length>=minimum&&(!expected||Object.entries(expected).every(([id,version])=>
          scan.components.some(c=>c.id===id&&c.version===version)))&&new Set(scan.components.map(c=>c.id)).size===scan.components.length&&
        scan.components.every(c=>typeof c.id==='string'&&c.id.trim()&&typeof c.version==='string'&&
          c.version.trim()&&c.status==='clear');
    }
    return {family,localEntries:audit.counts[family]??null,verified};
  });
  return {revision,inventory,rows,complete:rows.every(r=>r.verified),launch:'HOLD'};
}
if(process.argv[1]===fileURLToPath(import.meta.url)){
  const revision=head();
  execFileSync('pwsh',['-NoProfile','-NonInteractive','-File','scripts/audit-dependencies.ps1'],{windowsHide:true});
  const audit=JSON.parse(local('dependencies.json'));
  const result=coverage(audit,revision,evidence('advisories',revision),name=>
    name.startsWith('scan-')?local(name):readInput(name));
  writeFileSync('.artifacts/security/coverage.json',JSON.stringify(result,null,2));
  console.log(result.rows.filter(r=>!r.verified).map(r=>r.family).join(', ')||'All evidence verified','Launch HOLD');
  if(!result.complete)process.exitCode=2;
}
