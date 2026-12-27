import {deploy,cleanup} from './stack.mjs';

try{
  await deploy(['seller','customer'].map(realm=>({realm,enabled:true,registrationAllowed:false})));
} catch(error){
  console.error('Staging failed:',error.message);
  process.exitCode=1;
} finally {
  cleanup();
}
