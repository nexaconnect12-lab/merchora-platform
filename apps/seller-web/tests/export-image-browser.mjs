import {build} from 'esbuild';
import {chromium} from '@playwright/test';
import assert from 'node:assert/strict';
const bundle=await build({entryPoints:['lib/export-image.ts'],bundle:true,write:false,globalName:'images'});
const browser=await chromium.launch();
try{
  const page=await browser.newPage();
  await page.addScriptTag({content:bundle.outputFiles[0].text});
  const results=await page.evaluate(async()=>{
    const canvas=document.createElement('canvas');
    canvas.width=800;canvas.height=400;
    const ctx=canvas.getContext('2d');
    ctx.fillStyle='red';ctx.fillRect(0,0,800,400);
    ctx.fillStyle='blue';ctx.fillRect(760,0,40,400);
    const file=await new Promise(resolve=>canvas.toBlob(resolve));
    const out=[];
    for(const channel of Object.keys(images.edges)){
      const r=await images.formatPhoto(channel,file);
      const b=await createImageBitmap(new Blob([r.bytes]));
      canvas.width=b.width;canvas.height=b.height;ctx.drawImage(b,0,0);
      const pixel=(x,y)=>ctx.getImageData(x,y,1,1).data;
      out.push([b.width,b.height,r.extension,pixel(b.width-10,b.height/2)[2]>235,pixel(10,10)[1]>235]);
      b.close();
    }
    try{await images.formatPhoto('store',new Blob(['bad'],{type:'image/png'}));out.push('accepted');}catch{}
    return out;
  });
  assert.deepEqual(results,[[800,400,'png',true,false],[1200,1200,'jpg',true,true],[1000,1000,'jpg',true,true],[1600,1600,'jpg',true,true]]);
  console.log('Export image checks passed');
}finally{await browser.close();}
