import {unzipSync,strFromU8} from 'fflate';
import assert from 'node:assert/strict';
import {expect} from '@playwright/test';

// Called only with the synthetic pouch and owned process restart from android-photos.
export async function androidCatalog(page,url,file,restart,mark){
  const windowEnd=Date.now()+61000;
  page.setDefaultTimeout(20000);
  // Keyboard activation avoids the Android IME covering a form button after entry.
  const activate=async name=>{
    await expect(button(name)).toBeEnabled({timeout:15000});
    await button(name).press('Enter');
  };
  const base=url.replace('/photos?','?');
  const button=name=>page.getByRole('button',{name,exact:true});
  const link=name=>page.getByRole('link',{name,exact:true});
  const follow=async name=>{
    await link(name).click();
    await page.waitForLoadState('networkidle');
  };
  const text=name=>page.getByText(name,{exact:true});
  const field=name=>page.getByLabel(name,{exact:true});
  const select=name=>page.getByRole('combobox',{name,exact:true});
  const width=async()=>assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  const submit=async name=>{
    const reload=page.waitForEvent('load',{timeout:30000});
    await activate(name);
    await reload;
    await page.waitForLoadState('networkidle');
  };
  mark('Android source shop');
  await page.goto(base);
  await follow('Manage sourcing');
  await activate('Add shop');
  await field('Shop name').fill('Pouch outlet');
  await field('Branch or outlet').fill('Central');
  await select('Source country').selectOption('TH');
  await select('Source currency').selectOption('THB');
  await activate('Create shop');
  await text('Shop created. Save sourcing to link it to this draft.').waitFor();
  await field('Supplier reference').fill('P-PRIVATE');
  await activate('Save sourcing');
  await text('Private sourcing saved.').waitFor();

  mark('Android purchase');
  await follow('Manage purchase costs');
  await page.getByRole('combobox').selectOption('THB');
  await field('Original retail price').fill('100');
  await field('Discounted purchase price').fill('60');
  await field('Discounted purchase price').blur();
  await activate('Use discounted price');
  await activate('Save purchase costs');
  await text('Saved purchase cost · THB 60.00').waitFor();
  await follow('← Return to sourcing');
  mark('Android receipt');
  await follow('Receipts and evidence');
  await field('Evidence file').setInputFiles(file);
  await activate('Upload private file');
  const href=await link('Download receipt').getAttribute('href');
  const size=await page.evaluate(async path=>(await (await fetch(path)).arrayBuffer()).byteLength,href);
  assert.equal(size,file.buffer.length);
  await follow('← Return to sourcing');

  mark('Android physical check');
  await follow('Configure availability');
  await select('Fulfilment mode').selectOption('ready-stock');
  await select('Purchase status').selectOption('purchased');
  await select('Availability check').selectOption('available');
  await page.getByLabel(/I confirm this item/).check();
  await page.getByLabel(/I checked physical/).check();
  await activate('Save availability');
  await text('Eligible for inventory review.').waitFor();
  await page.goto(base);
  await follow('Variants and catalog');
  await page.waitForLoadState('networkidle');
  const workspace=page.url();

  mark('Android variant');
  await text('New variant').click();
  await field('Size').fill('M');
  await field('Color').fill('Blue');
  await field('Variant SKU').fill('BLUE-M');
  await submit('Add variant');
  await text('BLUE-M · M / Blue').waitFor();
  await width();
  mark('Android stock');
  await text('Record physical count').click();
  await field('Units on hand').fill('4');
  await page.getByLabel(/I counted this exact variant/).check();
  await submit('Save stock count');
  await text('Verified units · 4').waitFor();

  mark('Android base price');
  await text('Calculate selling price').click();
  await field('Shipping').fill('10');
  await field('Selling fee (%)').fill('10');
  await field('Target (%)').fill('20');
  await submit('Calculate and save price');
  await text('Private price · THB 100.00').waitFor();
  mark('Android channel price');
  await text('Store and channel prices').click();
  await select('Destination currency').selectOption('USD');
  await field('Destination units per 1 THB').fill('0.03');
  await submit('Save private channel price');
  await text('Store and channel prices').click();
  await page.getByText(/store · USD 3.00/).waitFor();

  mark('Android conversion');
  await page.getByLabel(/I reviewed the confirmed facts/).check();
  await submit('Create private product');
  await page.getByText(/Canvas pouch .*Revision 1 · Current/).waitFor();
  await width();
  mark('Android catalog batch');
  await follow('Browse private catalog');
  await field('Name or SKU').fill('blue-m');
  await activate('Search catalog');
  const pick=field('Select Canvas pouch (Gallery sample)');
  await page.waitForLoadState('networkidle');
  await pick.check();
  await activate('Review selection');
  await activate('Confirm archive');
  await text('0 products · 0 selected').waitFor();
  await select('Catalog status').selectOption('archived');
  await activate('Search catalog');
  await pick.check();
  await activate('Review selection');
  await activate('Confirm restore');
  await text('0 products · 0 selected').waitFor();
  await width();
  await page.goto(workspace);
  await page.waitForLoadState('networkidle');

  mark('Android listing');
  await text('Edit listing draft').click();
  await page.getByLabel(/Save as a private draft/).check();
  await submit('Save listing draft');
  for(const action of ['Submit for private review','Approve privately']){
    mark('Android '+action);
    await text(action).click();
    await page.getByRole('checkbox',{name:/I reviewed this revision/}).filter({visible:true}).check();
    await submit('Confirm · '+action);
  }
  await text('Approved privately · Revision 3').waitFor();
  mark('Android catalog restart');
  await restart();
  await expect.poll(async()=>fetch(new URL('/health',url)).then(r=>r.ok).catch(()=>false),{timeout:15000}).toBe(true);
  await page.goto(workspace);
  await text('Approved privately · Revision 3').waitFor();
  await text('Verified units · 4').waitFor();
  const preview=page.getByRole('article',{name:'Listing preview'});
  await expect(preview).toContainText('USD 3.00');
  await expect(preview).toContainText('Approved photo v2');
  await expect(preview).not.toContainText(/Profit|P-PRIVATE|THB|60.00/);
  assert.equal(await button('Publish').count(),0);
  await width();

  // Start the independent export acceptance with a fresh per-subject rate window.
  await new Promise(resolve=>setTimeout(resolve,Math.max(0,windowEnd-Date.now())));
  mark('Android export readiness');
  await follow('Browse private catalog');
  if(!page.url().includes('/studio/catalog')) throw Error('Catalog session expired');
  await pick.check();
  await activate('Check export readiness');
  await field('Shipping service or instructions').fill('Parcel');
  await field('Packed weight (grams)').fill('400');
  await field('Packed weight (grams)').blur();
  await width();
  mark('Android private ZIP');
  // Capture only this generated fixture's blob before handing it to Android's downloads folder.
  await page.evaluate(()=>{
    const create=URL.createObjectURL;
    URL.createObjectURL=function(blob){
      const url=create.call(URL,blob);
      if(blob.type==='application/zip'){
        window.testPackage={blob,url};
        URL.createObjectURL=create;
      }
      return url;
    };
    const original=HTMLAnchorElement.prototype.click;
    HTMLAnchorElement.prototype.click=function(){
      if(this.download.startsWith('merchora-store-') && this.href.startsWith('blob:')){
        if(window.testPackage?.url!==this.href) throw Error('Unexpected download');
        HTMLAnchorElement.prototype.click=original;
      }else original.call(this);
    };
  });
  await activate('Download private ZIP');
  const success=text('Download requested. Keep your package private.');
  try{await success.waitFor({timeout:30000});}
  catch(error){
    const status=await page.getByRole('status').allTextContents();
    const phase=['Package unavailable','Check access','Check Shipping','Check Packed','Enter packed','Checking private'].find(s=>status.some(t=>t.includes(s)));
    mark('Android ZIP '+(phase??'not ready')+' blob '+await page.evaluate(()=>Boolean(window.testPackage)));
    throw error;
  }
  const bytes=await page.evaluate(async()=>{
    const file=window.testPackage.blob;
    return await new Promise(resolve=>{
      const reader=new FileReader();
      reader.onload=()=>resolve(reader.result.split(',')[1]);
      reader.readAsDataURL(file);
    });
  });
  const files=unzipSync(Buffer.from(bytes,'base64'));
  assert.deepEqual(Object.keys(files).sort(),['photo-1.png','products.json']);
  const json=strFromU8(files['products.json']);
  assert.doesNotMatch(json,/P-PRIVATE|THB|supplier|profit|purchase|receipt|draftId/i);
  const manifest=JSON.parse(json);
  assert.equal(manifest.validation.publication,'Disabled');
  assert.equal(manifest.products[0].photo,2);
  assert.equal(manifest.products[0].variants[0].stock,4);
  assert.equal(manifest.products[0].variants[0].price,'3.00');
  assert.equal(manifest.products[0].mapping.shipping.grams,400);
  assert.equal(files['photo-1.png'][0],137);
}
