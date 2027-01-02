import {existsSync,mkdirSync,readFileSync,renameSync,writeFileSync} from 'node:fs';
import {join} from 'node:path';
import {wrap} from './vault.mjs';
import {docker,secret} from './stack.mjs';

const location=()=>join(process.env.LOCALAPPDATA,'Merchora','Manual','profile.dpapi');
export const stores=['Orchard Goods','Harbor Supply'];
export const users=['orchard','harbor','customer'];
export function load(){
  if(!existsSync(location()))return null;
  const data=JSON.parse(wrap(readFileSync(location()),true));
  if(data.version!==1||!/^merchora-manual-[a-f0-9]{16}$/.test(data.id))throw Error('Invalid manual profile');
  return data;
}
export function create(){
  return {version:1,id:'merchora-manual-'+secret().slice(0,16),ready:false,
    sessions:{seller:secret(),customer:secret(),web:secret()},
    passwords:users.map(()=>secret().slice(0,16)),apiPassword:secret(),realmPassword:secret(),
    mediaUser:secret().slice(0,18),mediaKey:secret()};
}
export function save(profile){
  const path=location();
  mkdirSync(join(path,'..'),{recursive:true});
  const temp=path+'.'+secret().slice(0,12);
  writeFileSync(temp,wrap(Buffer.from(JSON.stringify(profile))),{flag:'wx'});
  renameSync(temp,path);
}

const label='merchora.manual';
export function storage(profile,run=docker){
  const names=['db','realm-db','objects'];
  const known=run(['volume','ls','-q']).split(/\r?\n/);
  for(const name of names){
    const volume=profile.id+'-'+name;
    if(!known.includes(volume)){
      if(profile.ready)throw Error('Missing persistent volume '+name+'. Refusing to reseed.');
      run(['volume','create','--label',label+'='+profile.id,volume]);
    }
    if(run(['volume','inspect','--format','{{index .Labels "merchora.manual"}}',volume])!==profile.id)
      throw Error('Unowned persistent volume');
    if(run(['ps','-aq','--filter','volume='+volume]))throw Error('Manual volume already attached. Close the previous run first.');
  }
  return {...profile,mount(name){
    if(!names.includes(name))throw Error('Unexpected manual mount');
    return ['--mount','type=volume,source='+profile.id+'-'+name+',target='+
      (name==='objects'?'/data':'/var/lib/postgresql/data')];
  }};
}
