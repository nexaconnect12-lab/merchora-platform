import {profile,customerCheck} from './identity.mjs';
import {deploy,cleanup} from './stack.mjs';

try{
  const seller=profile('seller'),customer=profile('customer');
  const stack=await deploy([seller,customer]);
  await customerCheck(stack,customer,seller);
} catch(error){
  console.error('Staging failed:',/^[a-zA-Z0-9 .-]{1,80}$/.test(error.message)?error.message:error.name);
  process.exitCode=1;
} finally {
  cleanup();
}
