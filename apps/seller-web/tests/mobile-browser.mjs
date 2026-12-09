// Test-only CDP companion. Credentials never appear in process arguments or logs.
import { chromium } from 'playwright';
const issuer = process.env.MERCHORA_MOBILE_ISSUER;
const password = process.env.MERCHORA_MOBILE_PASSWORD;
delete process.env.MERCHORA_MOBILE_PASSWORD;
let browser;
let signedIn = false, signedOut = false;
const deadline = Date.now() + 20 * 60_000;
try {
  while (Date.now() < deadline && !signedOut) {
    try {
      if (!browser?.isConnected()) browser = await chromium.connectOverCDP('http://127.0.0.1:9223', { timeout: 1000 });
      for (const context of browser.contexts()) for (const page of context.pages()) {
        // Never manipulate a page outside the generated fixture issuer.
        if (!page.url().startsWith(`${issuer}/`)) continue;
        if (await page.locator('#username').isVisible()) {
          const url = new URL(page.url());
          if (url.searchParams.get('code_challenge_method') !== 'S256' || !url.searchParams.get('code_challenge') ||
              url.searchParams.get('redirect_uri') !== 'dev.merchora.seller:/oauthredirect' ||
              url.searchParams.get('client_id') !== 'merchora-seller-mobile' || !url.searchParams.get('state') ||
              !url.searchParams.get('nonce')) throw new Error('Invalid native PKCE request');
          await page.locator('#username').fill('mobile-owner');
          await page.locator('#password').fill(password);
          await page.locator('#kc-login').click();
          signedIn = true;
        }
        if (signedIn && await page.locator('#kc-logout').isVisible()) {
          const url = new URL(page.url());
          if (url.searchParams.has('id_token_hint') || url.searchParams.has('access_token') ||
              url.searchParams.get('client_id') !== 'merchora-seller-mobile' ||
              url.searchParams.get('post_logout_redirect_uri') !== 'dev.merchora.seller:/logout') {
            throw new Error('Invalid native logout request');
          }
          await page.locator('#kc-logout').click(); signedOut = true;
        }
      }
    } catch (error) {
      if (error.message?.startsWith('Invalid native')) throw error;
      // Browser/socket can disappear when Android returns to Flutter.
      // Keep a live connection across transient page/navigation failures.
    }
    await new Promise(resolve => setTimeout(resolve, 300));
  }
  if (!signedIn || !signedOut) throw new Error('Native browser flow timed out');
} catch { process.exitCode = 1; }
finally { await browser?.close().catch(() => {}); }
