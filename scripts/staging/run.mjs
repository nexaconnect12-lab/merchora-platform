import {commerce} from './commerce.mjs';
import {profile,customerCheck} from './identity.mjs';
import {deploy,cleanup} from './stack.mjs';

try{
  const seller=profile('seller'),customer=profile('customer');
  const stack=await deploy([seller,customer]);
  const owner=await customerCheck(stack,customer,seller);
  await commerce(stack,seller,owner);
} catch(error){
  console.error('Staging failed:',/^[a-zA-Z0-9 .-]{1,80}$/.test(error.message)?error.message:error.name);
  process.exitCode=1;
} finally {
  cleanup();
}
