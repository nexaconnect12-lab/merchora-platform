import {fileURLToPath} from 'node:url';
import {join,resolve} from 'node:path';
import {createHash} from 'node:crypto';
import {list,openBackup} from './vault.mjs';
import {cleanup,database,networkStart,sql} from './stack.mjs';
import {pg} from './recovery.mjs';
import {verify} from './identity.mjs';

if(process.argv[1]===fileURLToPath(import.meta.url)){
// No connection string, Docker ID or arbitrary restore path can be supplied.
const directory=resolve('.artifacts/operations/backups');
const retained=list(directory);
const name=process.argv[2]??retained[0];
verify(retained.includes(name),'Select a retained staging generation');
const parts=openBackup(join(directory,name),name);
  await verifyRecovery(parts);
  console.log("Cold restore passed for "+name);
}

export async function verifyRecovery(parts){
try{
  verify(parts.realms?.subarray(0,5).toString()==='PGDMP' &&
    parts.archive?.subarray(0,5).toString()==='PGDMP' && parts.media?.length,'Incomplete recovery set');
  networkStart();
  for(const [kind,bytes] of [['platform',parts.archive],['provider',parts.realms]]){
    const target=await database('cold-'+kind);
    verify(sql(target,"SELECT count(*) FROM pg_tables WHERE schemaname='public'")==='0','Nonempty target');
    pg(target,['pg_restore','--single-transaction','--exit-on-error','--no-owner','--no-acl','-U','postgres','-d','merchora'],bytes);
    if(kind==='platform'){
      verify(sql(target,'SELECT count(*) FROM "CommercialEvents"')==='13','Unexpected ledger count');
      verify(sql(target,'SELECT count(*) FROM "Stores" WHERE "PublicationStatus"=0')==='1','Store privacy');
      const digest=createHash('sha256').update(parts.media).digest('hex');
      verify(sql(target,`SELECT encode("Digest",'hex') FROM "StudioOriginals"`)===digest,'Original hash mismatch');
    }else{
      const count=sql(target,`SELECT count(*) FROM user_entity u JOIN realm r ON u.realm_id=r.id
        WHERE r.name IN ('customer','seller') AND u.username IN ('member','other')`);
      verify(count==='4','Incomplete restored identities');
      verify(sql(target,`SELECT count(*) FROM client WHERE client_id IN ('merchora-customer-mobile','merchora-seller-mobile')`)==='2','Missing OAuth client');
    }
  }
}finally{
  for(const value of Object.values(parts))value.fill(0);
  cleanup();
}
}
