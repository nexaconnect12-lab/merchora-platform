import {deploy,cleanup,sql} from './stack.mjs';
import {login,verify} from './identity.mjs';
import {product} from './unified.mjs';
import {sellerWeb,origin,pin} from './apps-web.mjs';
import {android} from './apps-android.mjs';
import {appRealms} from './app-realms.mjs';
import {users,stores,storage,create,load,save} from './manual-state.mjs';

const verifyOnly=process.argv.includes('--verify');
const samples=[
  ['Orchard Market Tote','Peach',[227,110,72]],
  ['Orchard Garden Tote','Sage',[92,145,105]],
  ['Harbor Weekend Tote','Navy',[38,72,113]],
  ['Harbor Beach Tote','Sand',[193,149,82]]
];
function tote(rgb){
  const image=Buffer.alloc(256*256*3);
  for(let y=0;y<256;y++)for(let x=0;x<256;x++){
    const dx=Math.abs(x-128),r=Math.hypot(dx,y-79);
    const handle=y<=80&&r>31&&r<42;
    const bag=y>=77&&y<215&&dx<86-(y-77)*.085;
    const seam=bag&&(y<88||y>206||dx>70);
    const logo=bag&&Math.hypot(dx,y-143)<22;
    const color=logo?[248,239,216]:bag||handle?rgb:[247,244,237];
    for(let c=0;c<3;c++)image[(256*y+x)*3+c]=Math.floor(color[c]*((seam||handle) ? .81 : 1));
  }
  return image;
}

function accounts(profile){
  if(!profile?.ready)throw Error('Start the local environment first');
  users.forEach((user,i)=>console.log((stores[i]??'Customer')+' · '+user+' · '+profile.passwords[i]));
}
async function run(){
  const profile=load()??create();
  const [seller,customer]=appRealms(profile.sessions);
  customer.users.length=1;
  [...seller.users,...customer.users].forEach((user,i)=>{
    user.username=users[i];
    user.email=users[i]+'@example.invalid';
    user.credentials[0].value=profile.passwords[i];
  });
  const stack=await deploy([seller,customer],profile.sessions,storage(profile));
  const edgePin=pin((await stack.http('/health/ready')).cert.raw);
  async function setup(index){
    const session=await login(stack,seller,index,true);
    const call=async(path,input,method=input===undefined?'GET':'POST')=>{
      const response=await stack.http(path,{token:session.token,method,body:JSON.stringify(input)});
      verify(response.status===200,'Seller '+path.split('/').at(-1)+' status '+response.status);
      return response.text?JSON.parse(response.text):null;
    };
    try{
      if(profile.ready){
        const saved=profile.shops[index];
        verify(saved.subject===session.subject,'Unexpected Seller identity');
        const store=await call('/api/tenants/'+saved.tenant+'/stores/'+saved.store);
        verify(store.id===saved.store && store.publicationStatus==='Unpublished','Check saved store');
        return saved;
      }
      await call('/api/account/profile',undefined,'POST');
      const {tenantId:tenant}=await call('/api/seller/onboarding',{businessName:stores[index]});
      const path='/api/tenants/'+tenant+'/stores';
      const {id:store,publicationStatus}=await call(path,{name:stores[index],slug:users[index]+'-manual'});
      verify(publicationStatus==='Unpublished','Store privacy');
      for(const i of [2*index,2*index+1]){
        const [name,color,rgb]=samples[i];
        await product(call,path+'/'+store+'/studio/drafts',{name,color,sku:'TOTE-0'+(i+1),
          brand:stores[index],capture:tote(rgb),quantity:30});
      }
      return {tenant,store,subject:session.subject};
    }finally{await session.end();}
  }
  const left=await setup(0),right=await setup(1);
  const buyer=await login(stack,customer,0,true);
  if(profile.ready)verify(buyer.subject===profile.buyer,'Unexpected Customer identity');
  await stack.shopping(left.tenant,left.store,left.subject,buyer.subject,right);
  const result=await stack.http('/api/customer/split/catalog',{token:buyer.token});
  verify(result.status===200,'Customer catalog unavailable');
  const catalog=JSON.parse(result.text);
  verify(catalog.length===2 && (profile.ready||catalog.every(s=>s.products.length===2)),'Unexpected catalog');
  await buyer.end();
  if(!profile.ready){
    Object.assign(profile,{ready:true,shops:[left,right],buyer:buyer.subject});
    save(profile);
    console.log('Saved two private stores and four products');
  }else console.log('Reopened the saved identities and stores without seeding');
  console.log('Available products by store: '+catalog.map(s=>s.products.length).join(', '));
  const launch=()=>sellerWeb(stack,profile.sessions.web,seller.users,edgePin,async(pages,browser)=>{
    for(const [i,page] of pages.entries()){
      const {tenant,store}=profile.shops[i];
      await page.goto(origin+'/stores/'+tenant+'/'+store+'/studio#gallery',{waitUntil:'networkidle'});
      await page.getByRole('heading',{name:'New product draft'}).waitFor();
      verify(page.url().includes(store),'Store unavailable in Seller web');
    }
    console.log('Stored drafts: '+sql(stack.db,'SELECT count(*) FROM "StudioDrafts"'));
    if(verifyOnly)return;
    console.log('Seller windows ready for Orchard and Harbor. Keep this terminal open.');
    console.log('Close both browser windows to stop. For passwords use ./scripts/start-manual.ps1 -Accounts');
    await new Promise(resolve=>{
      let open=pages.length;
      for(const page of pages)page.once('close',()=>{if(!--open)resolve();});
      browser.once('disconnected',resolve);
      process.once('SIGINT',resolve);
    });
  },!verifyOnly);
  if(process.argv.includes('--web-only'))await launch();
  else await android(stack,customer.users[0],edgePin,launch,{verify:verifyOnly});
}
try{
  if(process.argv.includes('--accounts'))accounts(load());
  else await run();
}catch(error){
  process.exitCode=1;
  console.error(error.message.split('\n')[0].replace(/https?:\S+/g,'[private URL]').slice(0,140));
}finally{if(!process.argv.includes('--accounts'))cleanup();}
