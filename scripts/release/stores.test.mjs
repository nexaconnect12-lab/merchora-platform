import {candidate} from './stores.mjs';
import {readFileSync} from 'node:fs';
import test from 'node:test';
import assert from 'node:assert/strict';

for(const role of ['seller','customer'])test(role+' store metadata agrees across platforms',()=>{
  assert.equal(candidate(role).distribution,'HOLD');
  for(const [from,to] of [
    ['android:allowBackup="false"','android:allowBackup="true"'],
    ['android:usesCleartextTraffic="false"','android:usesCleartextTraffic="true"'],
    ['applicationId =','wrong ='],['release {','release { signingConfig = signingConfigs.debug']
  ])assert.throws(()=>candidate(role,path=>readFileSync(path,'utf8').replace(from,to)));
});
