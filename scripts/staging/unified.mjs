import {randomUUID} from 'node:crypto';
import {deploy,cleanup,secret,sql} from './stack.mjs';
import {profile,login,verify} from './identity.mjs';

export async function product(call,root,sample={}){
  const draft=root+'/'+randomUUID(),path=draft+'/merchandising',source=draft+'/sourcing';
  const post=(suffix,input)=>call(path+suffix,input);
  const base={draftRevision:1,expectedRevision:0};
  const id=randomUUID(),shopId=randomUUID();
  await call(draft,{expectedRevision:0,name:sample.name??'Canvas bag',confirmName:true,
    capture:(sample.capture??Buffer.alloc(256*256*3)).toString('base64'),
    changes:Object.entries({sellerSku:sample.sku??'BAG',category:'Bag',brand:sample.brand??'Demo',model:'M1',description:'Cotton'})
      .map(([field,value])=>({field,value,confirm:true}))},'PUT');
  await post('/variant',{...base,id,size:'M',color:sample.color??'Navy',sku:sample.sku?sample.sku+'-M':'NV-M',archived:false});
  await call(source+'/shops',{id:shopId,expectedRevision:0,name:sample.sku??'Shop',branch:'',country:'TH',currency:'THB'});
  const shop={...base,shopId,shopRevision:1};
  await call(source,{...shop,supplierReference:'',notes:''});
  await call(source+'/availability',{...shop,sourceRevision:1,mode:'ready-stock',purchaseStatus:'purchased',
    availability:'available',purchaseConfirmed:true,checkedNow:true});
  await call(source+'/purchase',{...shop,sourceRevision:1,currency:'THB',retail:'90',discounted:'60',cost:'60'});
  await post('/price',{...base,id,variantRevision:1,pin:(await call(path)).cost,
    inputs:{shipping:'5',handling:'2',packaging:'1',tax:'1',promotion:'1',feePercent:'10',basis:'margin',targetPercent:'20',override:''}});
  await call(draft+'/versions',{operation:randomUUID(),revision:1,head:0,source:'preview',
    edit:{x:0,y:0,width:256,height:256,rotation:0,longEdge:256,format:'png'}});
  await call(draft+'/photo-approvals',{operation:randomUUID(),revision:1,head:1,number:1,confirmed:true});
  const {variantRevision,approvedPhoto}=(await call(path)).conversion;
  await post('/convert',{...base,variantRevision,approvedPhoto,confirmed:true});
  await post('/quote',{...base,id,priceRevision:1,channel:'store',currency:'THB',rate:'1',override:''});
  await post('/stock',{...base,id,variantRevision:1,quantity:sample.quantity??3,counted:true,pin:(await call(path)).verification});
  for(const action of ['save','submit','approve']){
    const {revision,binding}=(await call(path)).listings.channels.find(c=>c.channel==='store');
    await post('/listing',{draftRevision:1,productRevision:1,channel:'store',expectedRevision:revision,
      binding,action,title:sample.name??'Bag',description:'Cotton',confirmed:true});
  }
  return path;
}

async function run(){
  const sessions={seller:secret(),customer:secret()};
  const realms=['seller','customer'].map(role=>{
    const realm=profile(role);
    realm.clients.push({clientId:role==='seller'?'merchora-api':'merchora-customer-api',
      protocol:'openid-connect',secret:sessions[role],publicClient:false,standardFlowEnabled:false,
      implicitFlowEnabled:false,directAccessGrantsEnabled:false,serviceAccountsEnabled:false});
    return realm;
  });
  const stack=await deploy(realms,sessions);
  const signin=role=>login(stack,realms[role],0,true);
  const owner=await signin(0),buyer=await signin(1);
  const api=session=>async(path,input,method=input===undefined?'GET':'POST')=>{
    const response=await stack.http(path,{token:session.token,method,body:JSON.stringify(input)});
    verify(response.status===200 && response.headers['cache-control']==='no-store',
      method+' '+path.split('/').at(-1)+' status '+response.status);
    return response.text?JSON.parse(response.text):null;
  };
  const seller=api(owner),customer=api(buyer);
  await seller('/api/account/profile',undefined,'POST');
  const {tenantId}=await seller('/api/seller/onboarding',{businessName:'Private Seller'});
  const stores='/api/tenants/'+tenantId+'/stores';
  const store=await seller(stores,{name:'Private rehearsal',slug:'private-stage'});
  verify(store.publicationStatus==='Unpublished','Publication fence');
  const root=stores+'/'+store.id+'/studio/drafts';
  const path=await product(seller,root);
  const restart=await stack.shopping(tenantId,store.id,owner.subject,buyer.subject);
  const orders='/api/customer/orders',desk=root+'/catalog/rehearsals';
  const denied=async(path,session)=>verify((await stack.http(path,{token:session.token})).status===401,'Expected denial '+path.split('/').at(-1));
  await denied(orders,owner);
  await denied(desk,buyer);
  const offer=(await customer('/api/customer/catalog')).products[0].options[0];
  const purchase={id:randomUUID(),address:'Demo home',confirmed:true,lines:[{id:offer.id,cents:offer.cents,quantity:2}]};
  await customer(orders,purchase);
  await restart();
  await customer(orders,purchase);
  await seller(desk+'/decision',{id:purchase.id,revision:1,action:'reserve',confirmed:true});
  stack.restartApi();
  await stack.ready();
  const check=async(left,right)=>{
    for(const view of [await api(left)(desk),await api(right)(orders)]){
      verify(view.orders.length===1 && view.orders[0].id===purchase.id && view.orders[0].status==='Accepted','Order recovery');
    }
    verify((await api(left)(path)).variants[0].available===1,'Stock reconciliation');
    verify(sql(stack.db,'SELECT count(*) FROM "PreviewOrders"')==='1','Duplicate order');
  };
  await check(owner,buyer);
  console.log('Independent API restarts, replay and stock reconciliation passed');
  const stranger=await login(stack,realms[0],1,true);
  const outsider=await login(stack,realms[1],1,true);
  verify((await stack.http(desk,{token:stranger.token})).status===404,'Foreign Seller read');
  verify((await stack.http(orders,{token:outsider.token})).status===403,'Unlisted Customer read');
  await stranger.end();
  await outsider.end();
  await owner.end();
  await denied(desk,owner);
  verify((await stack.http(desk+'/decision',{token:owner.token,method:'POST',
    body:JSON.stringify({id:purchase.id,revision:2,action:'cancel',confirmed:true})})).status===401,'Revoked Seller write');
  await customer(orders);
  await buyer.end();
  await denied(orders,buyer);
  verify((await stack.http(orders,{token:buyer.token,method:'POST',
    body:JSON.stringify(purchase)})).status===401,'Revoked Customer replay');
  const freshOwner=await signin(0),freshBuyer=await signin(1);
  await check(freshOwner,freshBuyer);
  await denied(desk,owner);
  await denied(orders,buyer);
  console.log('Revoked JWT denial and fresh-session ownership recovery passed');
  stack.stopIdentity();
  await denied(orders,freshBuyer);
  await denied(desk,freshOwner);
  console.log('Provider outage denied both previously active sessions');
}

import {fileURLToPath} from 'node:url';
if(process.argv[1]===fileURLToPath(import.meta.url)){
try{await run();}
catch(error){process.exitCode=1;console.error(error.message);}
finally{cleanup();}
}
