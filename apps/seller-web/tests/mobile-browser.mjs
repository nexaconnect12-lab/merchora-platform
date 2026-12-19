// Test-only CDP companion. Credentials never appear in process arguments or logs.
import { chromium } from 'playwright';
const issuer = process.env.MERCHORA_MOBILE_ISSUER;
const password = process.env.MERCHORA_MOBILE_PASSWORD;
const cdpPort = process.env.MERCHORA_MOBILE_CDP_PORT ?? '9223';
const scenario = process.env.MERCHORA_MOBILE_SCENARIO ?? 'discovery';
const username = scenario === 'setup' ? 'mobile-setup' : 'mobile-owner';
delete process.env.MERCHORA_MOBILE_PASSWORD;
let browser;
let signedIn = false, signedOut = false;
let phase = 'waiting-for-browser';
let reported = false;
const report = next => { if (phase !== next || !reported) { phase = next; reported = true; console.log('MOBILE_BROWSER_PHASE: ' + phase); } };
const deadline = Date.now() + 20 * 60_000;
try {
  if (!['discovery', 'setup'].includes(scenario)) throw new Error('Invalid native scenario');
  if (typeof password !== 'string' || password.length < 32) {
    report('fixture-unavailable');
    throw new Error('Invalid native fixture');
  }
  if (!/^\d{4,5}$/.test(cdpPort) || +cdpPort > 65535 || +cdpPort < 1024) throw new Error('Invalid native debug port');
  while (Date.now() < deadline && !signedOut) {
    try {
      if (!browser?.isConnected()) {
        browser = await chromium.connectOverCDP(`http://127.0.0.1:${cdpPort}`, { timeout: 1000 });
        report('connected');
      }
      for (const context of browser.contexts()) for (const page of context.pages()) {
        // Never manipulate a page outside the generated fixture issuer.
        if (!page.url().startsWith(`${issuer}/`)) continue;
        if (!signedIn && await page.locator('#username').isVisible()) {
          report('login-visible');
          const url = new URL(page.url());
          const checks = [
            ['request-pkce-invalid', url.searchParams.get('code_challenge_method') === 'S256' && !!url.searchParams.get('code_challenge')],
            ['request-redirect-invalid', url.searchParams.get('redirect_uri') === 'dev.merchora.seller:/oauthredirect'],
            ['request-client-invalid', url.searchParams.get('client_id') === 'merchora-seller-mobile'],
            ['request-state-invalid', !!url.searchParams.get('state')],
            ['request-nonce-invalid', !!url.searchParams.get('nonce')],
          ];
          const failed = checks.find(([, valid]) => !valid);
          if (failed) {
            report(failed[0]);
            throw new Error('Invalid native PKCE request');
          }
          report('pkce-checked');
          // Android Custom Tabs do not expose every desktop input command reliably.
          // Fill only the validated fixture page; credentials remain in browser/process memory.
          report('form-submit-attempted');
          await page.evaluate(({ username, password, issuer }) => {
            const user = document.querySelector('#username');
            const pass = document.querySelector('#password');
            const button = document.querySelector('#kc-login');
            const form = button?.form;
            if (!user || !pass || !form || !form.action.startsWith(`${issuer}/login-actions/`)) {
              throw new Error('Fixture form unavailable');
            }
            user.value = username; pass.value = password;
            for (const field of [user, pass]) {
              field.dispatchEvent(new Event('input', { bubbles: true }));
              field.dispatchEvent(new Event('change', { bubbles: true }));
            }
            form.requestSubmit(button);
          }, { username, password, issuer });
          signedIn = true;
          report('credentials-submitted');
        }
        if (signedIn && await page.locator('#kc-logout').isVisible()) {
          report('logout-visible');
          const url = new URL(page.url());
          if (url.searchParams.has('id_token_hint') || url.searchParams.has('access_token') ||
              url.searchParams.get('client_id') !== 'merchora-seller-mobile' ||
              url.searchParams.get('post_logout_redirect_uri') !== 'dev.merchora.seller:/logout') {
            throw new Error('Invalid native logout request');
          }
          await page.evaluate(() => {
            const button = document.querySelector('#kc-logout');
            if (!button?.form) throw new Error('Fixture logout form unavailable');
            button.form.requestSubmit(button);
          });
          signedOut = true;
          report('logout-submitted');
        }
      }
    } catch (error) {
      if (error.message?.startsWith('Invalid native')) throw error;
      if (phase === 'form-submit-attempted') {
        report('form-interaction-failed');
        throw new Error('Invalid native fixture form interaction');
      }
      // Browser/socket can disappear when Android returns to Flutter.
      // Keep a live connection across transient page/navigation failures.
    }
    await new Promise(resolve => setTimeout(resolve, 300));
  }
  if (!signedIn || !signedOut) throw new Error('Native browser flow timed out');
} catch { process.exitCode = 1; }
finally {
  if (!reported) console.log(`MOBILE_BROWSER_PHASE: ${phase}`);
  await browser?.close().catch(() => {});
}
