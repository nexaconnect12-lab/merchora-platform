import {randomUUID} from 'node:crypto';
import {deploy,cleanup,secret,sql} from './stack.mjs';
import {profile,login,verify} from './identity.mjs';
import {product} from './unified.mjs';
import {sellerWeb,origin,pin} from './apps-web.mjs';
import {android} from './apps-android.mjs';
import {fulfillment} from '../../apps/seller-web/tests/fulfillment-steps.mjs';

async function run(){
  const sessions={seller:secret(),customer:secret(),web:secret()};
  const [seller,customer]=['seller','customer'].map(role=>{
    const realm=profile(role);
    realm.accessTokenLifespan=600;
    realm.clients.push({clientId:role==='seller'?'merchora-api':'merchora-customer-api',
      protocol:'openid-connect',secret:sessions[role],publicClient:false,standardFlowEnabled:false,
      implicitFlowEnabled:false,directAccessGrantsEnabled:false,serviceAccountsEnabled:false});
    return realm;
  });
  seller.clients.push({...seller.clients[0],clientId:'merchora-seller-web',publicClient:false,
    secret:sessions.web,redirectUris:[origin+'/auth/callback'],attributes:{'pkce.code.challenge.method':'S256'}});
  const stack=await deploy([seller,customer],sessions);
  const edgePin=pin((await stack.http('/health/ready')).cert.raw);
  async function setup(index){
    const session=await login(stack,seller,index,true);
    const call=async(path,input,method=input===undefined?'GET':'POST')=>{
      const result=await stack.http(path,{token:session.token,method,body:JSON.stringify(input)});
      verify(result.status===200,method+' '+path.split('/').at(-1)+' status '+result.status);
      return result.text?JSON.parse(result.text):null;
    };
    await call('/api/account/profile',undefined,'POST');
    const {tenantId:tenant}=await call('/api/seller/onboarding',{businessName:'Private Seller '+index});
    const stores='/api/tenants/'+tenant+'/stores';
    const {id:store,publicationStatus}=await call(stores,{name:'Shop '+index,slug:'private-stage-'+index});
    verify(publicationStatus==='Unpublished','Publication fence');
    const root=stores+'/'+store+'/studio/drafts';
    const path=await product(call,root);
    const desk=root+'/catalog/rehearsals';
    const ledger='/api/commerce/simulation/'+tenant+'/stores/'+store+'/split-payments';
    return {tenant,store,subject:session.subject,call,ledger,path,end:session.end,
      orders:async()=> (await call(desk)).orders,
      step:(id,revision,action)=>call(desk+'/decision',{id,revision,action,confirmed:true,tracking:action==='ship'?'TEST-SIBLING':''})};
  }
  const left=await setup(0),right=await setup(1);
  const buyer=await login(stack,customer,0,true);
  await buyer.end();
  const restart=await stack.shopping(left.tenant,left.store,left.subject,buyer.subject,right);
  console.log('Two private stores provisioned');
  await sellerWeb(stack,sessions.web,seller.users[0],edgePin,async page=>{
    await android(stack,customer.users[0],edgePin,async({start,pause,wait,done})=>{
      await wait('placed');
      pause();
      const prior=(await left.orders())[0].id;
      verify((await right.orders())[0].status==='Cancelled','Partial cancellation');
      await restart();
      start();
      await wait('accept-fixture');
      const first=(await left.orders()).find(o=>o.id!==prior).id;
      const second=(await right.orders()).find(o=>o.status==='Requested').id;
      await left.step(first,1,'reserve');
      await right.step(second,1,'reserve');
      done('accept-fixture');
      await wait('adjust-fixture');
      await right.step(second,3,'pack');
      await right.step(second,4,'ship');
      await right.step(second,5,'deliver');
      const settlement={operation:randomUUID(),child:second,revision:6,action:'settle',cents:9800,confirmed:true};
      await right.call(right.ledger,settlement);
      await fulfillment(page,origin,left.tenant,left.store,first,async phase=>{
        if(phase==='/delivered'){
          done('adjust-fixture');
          await wait('return-fixture');
        }else if(phase==='/refunded')done('return-fixture');
        return {returns:1};
      });
      await wait('paid');
      pause();
      stack.restartApi();
      await stack.ready();
      await restart(true);
      start();
      await wait('recovered');
      await right.call(right.ledger,settlement);
      const a=await left.call(left.ledger),b=await right.call(right.ledger);
      verify(a.matched&&a.refunded===10000&&a.net===0&&b.matched&&b.net===9800&&b.pending===0,'Ledger reconciliation');
      verify((await left.call(left.path)).variants[0].available===1&&(await right.call(right.path)).variants[0].available===2,'Stock recovery');
      verify(sql(stack.db,'SELECT count(*) FROM "PreviewOrders"')==='4','Duplicate checkout');
      await page.reload({waitUntil:'networkidle'});
      verify(await page.getByText('Commerce dashboard',{exact:true}).first().isVisible(),'Dashboard recovery');
      console.log('Four orders, both ledgers, stock and app sessions recovered');
    });
  });
  await left.end();
  await right.end();
}
try{await run();}
catch(error){
  process.exitCode=1;
  console.error(error.message.split('\n')[0].replace(/https?:\S+/g,'[private URL]').slice(0,120));
  console.error([...error.stack.matchAll(/apps(?:-web|-android)?\.mjs:\d+:\d+/g)].map(m=>m[0]).join(' '));
}finally{cleanup();}
