import {retain} from './vault.mjs';
import {spawnSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {database,sql} from './stack.mjs';
import {verify} from './identity.mjs';

const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
export function pg(id,args,input){
  const r=spawnSync('docker',['exec','-i',id,...args],{input,windowsHide:true,
    timeout:90000,maxBuffer:64*1024*1024});
  verify(r.status===0,'Database archive command failed');
  return r.stdout;
}

function manifest(id){
  const tables=['__EFMigrationsHistory','UserProfiles','SellerProfiles','Tenants','TenantMembers','Stores',
    'StoreMembers','CommercialEvents','StudioDrafts','StudioEvidence','StudioFacts','StudioOriginals'];
  const query=tables.map(name=>`SELECT '${name}',count(*),
    coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)), '[]'::jsonb) FROM "${name}" t`
  ).join(' UNION ALL ')+' ORDER BY 1';
  return digest(sql(id,query));
}

export async function recover(stack,sales,health,verifyIdentity){
  const start=Date.now();
  const checkRole=id=>verify(sql(id,`SELECT
    has_table_privilege('staging_api','"CommercialEvents"','INSERT') AND
    NOT has_table_privilege('staging_api','"CommercialEvents"','UPDATE,DELETE,TRUNCATE') AND
    NOT has_table_privilege('staging_api','"SellerVerificationCases"','SELECT')`)==='t','Commercial role isolation');
  checkRole(stack.db);
  const expected=manifest(stack.db);
  // Quiesced generated data only. Capture the bound original with its database archive.
  const realmDb=stack.stopIdentity();
  const outage=await health.probe();
  verify(outage.live===200 && outage.ready===503 && outage.guest===401,'Unexpected identity outage boundary');
  const realms=pg(realmDb,['pg_dump','--format=custom','--no-acl','--no-owner','-U','postgres','merchora']);
  const archive=pg(stack.db,['pg_dump','--format=custom','--no-acl','--no-owner','-U','postgres','merchora']);
  const object=sql(stack.db,'SELECT "ObjectId" FROM "StudioOriginals"').replaceAll('-','');
  verify(/^[0-9a-f]{32}$/.test(object),'Source object reference');
  const key='private/originals/studio/originals/'+object;
  const media=stack.storage.objects.mc(['cat',key]);
  try{
    await retain({archive,media,realms},async ({archive,media,realms})=>{
      await stack.restoreIdentity(target=>{
        verify(target!==realmDb && realms.subarray(0,5).toString()==='PGDMP','Identity restore target');
        pg(target,['pg_restore','--exit-on-error','--single-transaction','--no-owner','--no-acl',
          '--role=realm_service','-U','postgres','-d','merchora'],realms);
      });
      await verifyIdentity();
      verify(archive.subarray(0,5).toString()==='PGDMP','Archive format');
      const check=digest(archive);
      const replica=await database('replica');
      verify(replica!==stack.db && sql(replica,"SELECT count(*) FROM pg_tables WHERE schemaname='public'")==='0','Restore target must be empty');
      verify(digest(archive.subarray(0,-1))!==check && digest(archive)===check,'Archive integrity');
      pg(replica,['pg_restore','--exit-on-error','--single-transaction','--no-owner','--no-acl','-U','postgres','-d','merchora'],archive);
      verify(manifest(replica)===expected,'Restored row comparison');
      verify(sql(replica,'SELECT "ObjectId" FROM "StudioOriginals"').replaceAll('-','')===object,'Restored object reference');
      verify(media.equals(sales.image),'Media archive mismatch');
      stack.storage.copy.mc(['pipe',key],media);
      await stack.openReplica(replica);
      checkRole(replica);
      await sales.checkMedia('/recovered');
      await sales.checkMedia();
      console.log('Restored private object binding, exact image bytes and foreign denial passed');
      verify(await sales.read('/recovered')===sales.before,'Recovered identity or billing drift');
      // Change the clone only, then prove that the original still has its old balance.
      const write=await sales.post('/recovered'+sales.root+'/hold',sales.action(sales.invoice));
      verify(write.status===200 && sql(replica,'SELECT count(*) FROM "CommercialEvents"')==='14','Replica write');
      verify(await sales.read()===sales.before && manifest(stack.db)===expected,'Source changed during recovery');
      console.log('Separate PostgreSQL restore, matching history, scoped replay and independent writes passed in '+(Date.now()-start)+' ms');
    });
  }finally{archive.fill(0);media.fill(0);realms.fill(0);}
}
