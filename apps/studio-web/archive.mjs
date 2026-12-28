import {formatPhoto,edges} from './format.mjs';
import {originalBlob} from './photos.mjs';
import {zipSync,strToU8} from './fflate.mjs';

export async function archive(project,channel){
  if(!Object.hasOwn(edges,channel)||!project.name||!project.photos.length)throw Error('Save a named project with photos first.');
  const listing={name:project.name,description:project.description,photos:[]};
  const files={};
  let total=0;
  for(const [i,photo] of project.photos.entries()){
    const output=await formatPhoto(channel,originalBlob(photo));
    total+=output.bytes.length;
    if(total>32000000)throw Error('Export exceeds 32 MB. Choose a smaller output size.');
    const path='photos/'+String(i+1).padStart(2,'0')+'.'+output.extension;
    files[path]=output.bytes;
    listing.photos.push({path,primary:i===0,width:output.width,height:output.height,upscaled:output.upscaled});
  }
  files['product.json']=strToU8(JSON.stringify(listing,null,2)+'\n');
  return new Blob([zipSync(files,{level:0,mtime:new Date(2000,0,1)})],{type:'application/zip'});
}
