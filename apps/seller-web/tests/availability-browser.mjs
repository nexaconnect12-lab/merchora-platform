// Exercise stale saves and expiry without changing the system or API clocks.
import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';

const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import Availability from './app/stores/[tenantId]/[storeId]/studio/sourcing/availability/availability';
    const now=Math.floor(Date.now()/1000);
    const saved={mode:'ready-stock',purchaseStatus:'purchased',availability:'available',
      checkCurrent:true,eligibleForInventoryReview:true,lastCheckedAt:now-86340,expiresAt:now+60,revision:1};
    createRoot(document.querySelector('main')).render(<Availability initial={saved} save={async()=>409}/>);
  `
}});
const browser=await chromium.launch({headless:true});
try{
  const page=await browser.newPage({viewport:{width:390,height:844}});
  page.setDefaultTimeout(4000);
  await page.clock.install();
  await page.setContent('<main></main>');
  await page.addStyleTag({path:'app/style.css'});
  await page.addScriptTag({content:bundle.outputFiles[0].text});
  const mode=page.getByRole('combobox',{name:'Fulfilment mode'});
  const check=page.getByRole('combobox',{name:'Availability check'});
  const save=page.getByRole('button',{name:'Save availability'});
  await expect(page.getByText('Eligible for inventory review.')).toBeVisible();
  await expect(save).toBeDisabled();
  await page.clock.fastForward(61000);
  await expect(page.getByText('No confirmed inventory.')).toBeVisible();
  await expect(page.getByText('Physical availability · Unverified')).toBeVisible();
  await mode.selectOption('pre-order');
  await page.getByRole('combobox',{name:'Purchase status'}).selectOption('ordered');
  await check.selectOption('available');
  await expect(save).toBeDisabled();
  await page.getByLabel(/I checked availability at the source shop/).check();
  await save.click();
  await expect(page.getByRole('alert')).toContainText('Reload to review current details');
  await expect(check).toHaveValue('available');
  await mode.selectOption('ready-stock');
  await expect(check).toHaveValue('unknown');
  await expect(check.locator('option[value="available"]')).toBeDisabled();
  await expect(page.getByRole('checkbox')).toHaveCount(0);
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
  console.log('Availability expiry, stale save recovery and confirmation reset passed');
}finally{await browser.close();}
