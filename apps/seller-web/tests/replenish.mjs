import {build} from 'esbuild';
import {chromium,expect} from '@playwright/test';

const bundle=await build({bundle:true,write:false,jsx:'automatic',stdin:{
  resolveDir:process.cwd(),loader:'tsx',contents:`
    import {createRoot} from 'react-dom/client';
    import {AvailabilityNotice} from './app/stores/[tenantId]/[storeId]/studio/products/products';
    const root=createRoot(document.querySelector('main'));
    window.show=seconds=>root.render(<AvailabilityNotice expiresAt={Date.now()/1000+seconds}/>);
    window.show(120);
  `
}});
const browser=await chromium.launch();
try{
  const page=await browser.newPage({viewport:{width:375,height:760}});
  await page.setContent('<main></main>');
  await page.addScriptTag({content:bundle.outputFiles[0].text});
  await expect(page.getByRole('status')).toContainText('within an hour');
  await page.evaluate(()=>window.show(-1));
  await expect(page.getByRole('status')).toContainText('expired');
}finally{await browser.close()}
