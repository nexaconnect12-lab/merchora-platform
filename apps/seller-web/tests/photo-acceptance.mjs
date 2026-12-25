// Explicitly staged, permanent writes to the synthetic Canvas pouch fixture only.
import {chromium,expect} from '@playwright/test';
import assert from 'node:assert/strict';
const [stage,port,url,base]=process.argv.slice(2);
assert.ok(['edit','approve','restore','verify'].includes(stage));
assert.match(port,/^\d+$/);
assert.match(url,/^http:\/\/127\.0\.0\.1:3000\/stores\/[a-f0-9-]{36}\/[a-f0-9-]{36}\/studio\/photos\?draft=[a-f0-9-]{36}$/);
const head=Number(base), edited=head+1, restored=head+2;
assert.ok(Number.isInteger(head) && head>=1 && head<=48);
const browser=await chromium.connectOverCDP('http://127.0.0.1:'+port);
try {
  const page=browser.contexts()[0].pages().find(p=>p.url()===url);
  assert.ok(page,'Open the exact test photo page in signed-in Chrome first');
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
  if(stage==='edit'){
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
} finally { await browser.close(); }
