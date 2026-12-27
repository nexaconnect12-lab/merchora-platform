import {recover} from './recovery.mjs';
import {commerce} from './commerce.mjs';
import {profile,customerCheck} from './identity.mjs';
import {deploy,cleanup} from './stack.mjs';

try{
  const seller=profile('seller'),customer=profile('customer');
  const stack=await deploy([seller,customer]);
  const {owner,customerSubject}=await customerCheck(stack,customer,seller);
  const sales=await commerce(stack,seller,owner);
  await recover(stack,sales,async()=>{
    const restored=await customerCheck(stack,customer,seller);
    if(restored.customerSubject!==customerSubject)throw Error('Customer subject changed');
    const result=await stack.http(sales.root+'/billing',{token:restored.owner});
    if(result.status!==200 || result.text!==sales.before)throw Error('Restored Seller access mismatch');
    console.log('Fresh logins preserved Customer identity and Seller ownership after Keycloak replacement');
  });
} catch(error){
  console.error('Staging failed:',/^[a-zA-Z0-9 .-]{1,80}$/.test(error.message)?error.message:error.name);
  process.exitCode=1;
} finally {
  cleanup();
}
