// Explicitly staged, permanent writes to the synthetic Canvas pouch fixture only.
import {chromium,expect} from '@playwright/test';
import assert from 'node:assert/strict';
import {pathToFileURL} from 'node:url';
if(process.argv[1] && import.meta.url===pathToFileURL(process.argv[1]).href){
  const [stage,port,url,base]=process.argv.slice(2);
  assert.ok(['profile','edit','approve','restore','verify','gallery'].includes(stage));
  assert.match(port,/^\d+$/);
  assert.match(url,/^http:\/\/127\.0\.0\.1:3000\/stores\/[a-f0-9-]{36}\/[a-f0-9-]{36}\/studio\/photos\?draft=[a-f0-9-]{36}$/);
  const browser=await chromium.connectOverCDP('http://127.0.0.1:'+port);
  try {
    const page=browser.contexts()[0].pages().find(p=>p.url()===url);
    assert.ok(page,'Open the exact test photo page in signed-in Chrome first');
    await photoStage(page,stage,url,base);
  } finally { await browser.close(); }
}

export async function photoStage(page,stage,url,base){
  const head=Number(base), edited=head+1, restored=head+2;
  assert.ok(Number.isInteger(head) && head>=1 && head<=48);
  page.setDefaultTimeout(10000);
  await page.reload();
  await expect(page.getByRole('heading',{name:'Canvas pouch (Gallery sample)',exact:true})).toBeVisible();
  const button=name=>page.getByRole('button',{name,exact:typeof name==='string'});
  const label=name=>page.getByLabel(name);
  const version=n=>button(new RegExp('^Version '+n+' ·'));
  const count=n=>expect(page.getByRole('heading',{name:'Version history · '+n,exact:true})).toBeVisible();
  const loaded=async n=>{
    await version(n).click();
    const image=page.getByAltText('Version '+n,{exact:true});
    await image.evaluate(img=>img.decode());
    return image.evaluate(async img=>{
      const response=await fetch(img.src,{cache:'no-store'});
      if(!response.ok || !response.headers.get('cache-control')?.includes('no-store')) throw Error('Private read failed');
      const bytes=await response.arrayBuffer();
      const canvas=document.createElement('canvas');
      canvas.width=img.naturalWidth;canvas.height=img.naturalHeight;
      const ctx=canvas.getContext('2d');
      ctx.drawImage(img,0,0);
      const pixels=ctx.getImageData(0,0,canvas.width,canvas.height).data;
      const clear=pixels.filter((v,i)=>i%4===3 && !v).length;
      return {width:canvas.width,height:canvas.height,clear,type:response.headers.get('content-type'),
        digest:Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes)))};
    });
  };
  const checkEdit=async()=>{
    const image=await loaded(edited);
    assert.equal(image.type,'image/png');
    assert.deepEqual([image.width,image.height],[400,320]);
    assert.ok(image.clear>0 && image.clear<400*320);
    return image;
  };
  if(stage==='profile'){
    // For exit validation the profile occupies the head used by all later stages.
    await count(head-1);
    await label('Source photo').selectOption('original');
    await page.getByLabel('Edited photo').waitFor();
    const apply=button('Apply suggested crop');
    await label(/Padding per side/).fill('5');
    if(await apply.isEnabled()){
      await apply.click();
      await expect(button('Create private version')).toBeDisabled();
      await button('Hide guides').click();
      await button('Show guides').click();
      console.log('Automatic framing applied');
    } else {
      await expect(page.getByText(/No reliable outline|Padding or proportions/)).toBeVisible();
      console.log('Ambiguous source required manual framing');
    }
    await button('Reset').click();
    await label('Size preset').selectOption('Compact listing');
    await label('Format').selectOption('webp');
    await button('I checked product details').click();
    await label(/Compression quality/).fill('76');
    await expect(button('Create private version')).toBeDisabled();
    await button('I checked product details').click();
    await button('Create private version').click();
    await count(head);
    await page.reload();
    const profile=await loaded(head);
    assert.deepEqual([profile.width,profile.height,profile.type],[640,640,'image/webp']);
    await expect(page.getByText(/bytes · WEBP quality 76/).first()).toBeVisible();
  } else if(stage==='gallery'){
    await count(restored);
    const profile=await loaded(head);
    assert.deepEqual([profile.width,profile.height,profile.type],[640,640,'image/webp']);
    await page.goto(url.replace('/photos?draft=','?draft=')+'#gallery');
    const gallery=page.locator('#gallery');
    await gallery.getByLabel('Search drafts').fill('Canvas pouch');
    await gallery.getByLabel('Photo processing').selectOption('restored');
    await gallery.getByLabel('Photo approval').selectOption('prior');
    await button('Search').click();
    await expect(gallery.getByText('Saved drafts (1)')).toBeVisible();
    const name='Canvas pouch (Gallery sample)';
    const thumb=button('Preview '+name).locator('img');
    await thumb.scrollIntoViewIfNeeded();
    await expect(thumb).toHaveAttribute('src',new RegExp('version='+restored+'&size=thumbnail$'));
    const info=await thumb.evaluate(async img=>{
      await img.decode();
      const read=await fetch(img.src,{cache:'no-store'});
      const denied=await fetch(img.src,{credentials:'omit',cache:'no-store',redirect:'manual'});
      return [Math.max(img.naturalWidth,img.naturalHeight),read.headers.get('content-type'),
        read.headers.get('cache-control')?.includes('no-store'),denied.status,(await denied.arrayBuffer()).byteLength];
    });
    assert.deepEqual(info.slice(0,3),[160,'image/png',true]);
    assert.ok([401,403,404].includes(info[3]) && info[4]===0);
    await button('Photo history ('+restored+')').click();
    const dialog=page.getByRole('dialog',{name:'Photo preview'});
    await expect(dialog).toContainText('Awaiting approval');
    await dialog.getByLabel('Photo version').selectOption(String(edited));
    await expect(dialog).toContainText('Approved privately');
    await expect(dialog).toContainText('Enhanced');
    await dialog.locator('img').evaluate(img=>img.decode());
    await dialog.getByLabel('Photo version').selectOption('0');
    await expect(dialog.locator('img')).not.toHaveAttribute('src',/version=/);
    await dialog.locator('img').evaluate(img=>img.decode());
    await button('Close').click();
    await gallery.getByLabel('Select '+name,{exact:true}).check();
    await button('Review selected').click();
    const batch=page.getByRole('dialog',{name:'Selected draft review'});
    await expect(batch).toContainText('1 ready');
    await expect(batch).toContainText('0 latest approved');
    await expect(batch).toContainText('Approved v'+edited);
    await button('Close review').click();
    assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
    await page.goto(url);
    await count(restored);
  } else if(stage==='edit'){
    await count(head);
    await label('Source photo').selectOption('original');
    const menu=name=>page.getByRole('combobox',{name});
    await menu('Aspect ratio').selectOption('4:5');
    await button('↷ Right').click();
    await label('Longest edge').fill('400');
    await label('Longest edge').blur();
    await menu('Background').selectOption('solid');
    await label('Background color').fill('#123456');
    const pixel=()=>label('Edited photo').evaluate(c=>Array.from(c.getContext('2d').getImageData(0,0,1,1).data));
    await expect.poll(pixel).toEqual([18,52,86,255]);
    await menu('Background').selectOption('transparent');
    await expect.poll(pixel).toEqual([0,0,0,0]);
    for(const [name,value] of [['Brightness','12'],['Contrast','10'],['Saturation','8'],['Sharpening','25']])
      await label(new RegExp(name)).fill(value);
    await expect.poll(()=>page.locator('.photo-result').evaluateAll(cs=>cs.length===2 && cs[0].toDataURL()!==cs[1].toDataURL())).toBe(true);
    await button('I checked product details').click();
    await button('Create private version').click();
    await count(edited);
    await page.reload();
    await checkEdit();
  } else if(stage==='approve'){
    await count(edited);
    await checkEdit();
    await label('Compare with').selectOption(String(head));
    await page.getByAltText('Comparison version '+head).evaluate(img=>img.decode());
    const approve=button('Approve version '+edited);
    await expect(approve).toBeDisabled();
    await label(/I reviewed version/).check();
    await approve.click();
    await expect(page.getByText('Version '+edited+' approved privately.')).toBeVisible();
    await page.reload();
    await expect(version(edited)).toContainText('Approved');
  } else {
    if(stage==='restore'){
      await count(edited);
      await expect(version(edited)).toContainText('Approved');
      await loaded(head);
      await button('Restore version '+head).click();
      await expect(button('Confirm restoration')).toBeDisabled();
      await label(/I want to restore/).check();
      await button('Cancel restoration').click();
      await button('Restore version '+head).click();
      await expect(label(/I want to restore/)).not.toBeChecked();
      await label(/I want to restore/).check();
      await button('Confirm restoration').click();
      await count(restored);
      await page.reload();
    }
    await count(restored);
    await checkEdit();
    await expect(version(edited)).toContainText('Approved');
    await expect(version(restored)).toContainText('Restored from version '+head);
    assert.deepEqual(await loaded(restored),await loaded(head));
    await version(restored).click();
    await expect(button('Approve version '+restored)).toBeDisabled();
    const denied=await page.getByAltText('Version '+restored,{exact:true}).evaluate(async img=>{
      const response=await fetch(img.src,{credentials:'omit',cache:'no-store',redirect:'manual'});
      return [response.status,(await response.arrayBuffer()).byteLength];
    });
    assert.ok([401,403,404].includes(denied[0]) && denied[1]===0,'Anonymous version access must fail closed');
  }
  const size=await page.evaluate(()=>[innerWidth,document.documentElement.scrollWidth]);
  assert.equal(size[0],size[1]);
  console.log(stage,'passed at',size[0],'CSS px');
}
