// Optional isolated development browser. Never changes OS/browser-wide trust.
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { root, prepareCertificates } from './lib/development-tls.mjs';
import { verifyTransport, businessCounts } from './mobile-development.mjs';
let browser;
let phase = 'preflight';
try {
  const { chromium } = createRequire(join(root, 'apps/seller-web/package.json'))('@playwright/test');
  const before = businessCounts();
  const { spki } = prepareCertificates();
  await verifyTransport();
  const smoke = process.argv.includes('--smoke');
  const args = ['--ignore-certificate-errors-spki-list=' + spki];
  // The narrow leaf-key exception is confined to this process/profile; all other
  // certificates retain normal validation. Preflight checks the actual CA chain,
  // hostname and certificate dates before launching it. Never use this for release.
  phase = 'browser-launch';
  browser = await chromium.launchPersistentContext(join(root, '.artifacts/development/browser'), { headless: smoke, args });
  const page = await browser.newPage();
  phase = 'seller-home';
  await page.goto('http://127.0.0.1:3000');
  if (smoke) {
    phase = 'login-start';
    await page.getByRole('button', { name: 'Sign in to your workspace' }).click();
    phase = 'provider-form';
    await page.locator('input[name="username"]').waitFor({ timeout: 30000 });
    if (!await page.locator('input[name="password"]').isVisible() || new URL(page.url()).origin !== 'https://localhost:8443') throw Error('Expected the real HTTPS login form.');
    if (JSON.stringify(before) !== JSON.stringify(businessCounts())) throw Error('Business data changed.');
    console.log('Seller web HTTPS login form verified in isolated certificate-pinned browser; no credentials submitted or business records created.');
    await browser.close();
  } else {
    console.log('Opened isolated Seller development browser. Only the project localhost certificate key is trusted by this profile process.');
    await new Promise(resolve => browser.on('close', resolve));
  }
} catch { console.error('Seller development browser failed at ' + phase + '. Private browser diagnostics suppressed.'); await browser?.close(); process.exitCode = 1; }
