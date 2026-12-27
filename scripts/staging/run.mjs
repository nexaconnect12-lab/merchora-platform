import {announce} from './watch.mjs';
import {load} from './load.mjs';
import {monitor} from './monitor.mjs';
import {recover} from './recovery.mjs';
import {commerce} from './commerce.mjs';
import {profile,customerCheck} from './identity.mjs';
import {deploy,cleanup} from './stack.mjs';

let withdraw,health,metrics,success=false;
try{
  const seller=profile('seller'),customer=profile('customer');
  const stack=await deploy([seller,customer]);
  health=monitor(stack.http);
  health.start();
  withdraw=announce(stack);
  const {owner,customerSubject}=await customerCheck(stack,customer,seller);
  const sales=await commerce(stack,seller,owner);
  await recover(stack,sales,health,async()=>{
    const restored=await customerCheck(stack,customer,seller);
    if(restored.customerSubject!==customerSubject)throw Error('Customer subject changed');
    const result=await stack.http(sales.root+'/billing',{token:restored.owner});
    if(result.status!==200 || result.text!==sales.before)throw Error('Restored Seller access mismatch');
    metrics=await load(stack,sales,customer,customerSubject,restored.owner,process.argv.includes('--extended'));
    console.log('Fresh logins preserved Customer identity and Seller ownership after Keycloak replacement');
  });
  success=true;
} catch(error){
  console.error('Staging failed:',/^[a-zA-Z0-9 .-]{1,80}$/.test(error.message)?error.message:error.name);
  process.exitCode=1;
} finally {
  try{await health?.finish(success,metrics);}finally{try{withdraw?.();}finally{cleanup();}}
}
