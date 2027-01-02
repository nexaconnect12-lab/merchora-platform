import {readFileSync} from 'node:fs';
import {pathToFileURL} from 'node:url';

export function candidate(role, read=path=>readFileSync(path,'utf8')){
  if(!['seller','customer'].includes(role))throw Error('Unknown app');
  const root='apps/'+role+'-mobile/';
  const name='Merchora '+role[0].toUpperCase()+role.slice(1);
  const id='dev.merchora.'+role;
  const file=path=>read(root+path);
  const manifest=file('android/app/src/main/AndroidManifest.xml');
  const gradle=file('android/app/build.gradle.kts');
  const ios=file('ios/Runner/Info.plist');
  const project=file('ios/Runner.xcodeproj/project.pbxproj');
  const version=file('pubspec.yaml').match(/^version: (\d+\.\d+\.\d+\+\d+)\s*$/m)?.[1];
  if(!version || !gradle.includes('applicationId = "'+id+'"') ||
      !manifest.includes('android:label="'+name+'"') || !ios.includes('<string>'+name+'</string>') ||
      !project.includes('PRODUCT_BUNDLE_IDENTIFIER = '+id+';') || !ios.includes('<string>'+id+'</string>'))
    throw Error('Application identity mismatch');
  if(!manifest.includes('android:allowBackup="false"') || !manifest.includes('android:usesCleartextTraffic="false"') ||
      /signingConfigs.*debug/i.test(gradle) || /NSAllowsArbitraryLoads<\/key>\s*<true/.test(ios))
    throw Error('Unsafe release source settings');
  return {name,id,version,distribution:'HOLD',signedArtifactVerified:false};
}

if(process.argv[1] && import.meta.url===pathToFileURL(process.argv[1]).href)
  console.log(JSON.stringify(['seller','customer'].map(role=>candidate(role)),null,2));
