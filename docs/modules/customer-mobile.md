# Merchora Customer mobile

The development app uses its own platform identifiers. No public storefront, paid AI, payment, order dispatch or release signing. See [roadmap](../DEVELOPMENT_ROADMAP.md).

## Phase 7 · Slice 1 — Flutter foundation

Separate Android and iOS targets with Discover, Cart, Orders, Inbox and Account navigation. Flutter analysis and the signed-out navigation test passed.

## Phase 7 · Slice 2 — Shared identity protocol and private session

Customer uses its own AppAuth system-browser PKCE client, callbacks and secure vault. Only debug builds can target generated customer realms. The local test API checks issuer, audience, client, subject and expiry. Restore revalidates before exposing account state. The shared mobile client remains disabled. Three tests, Flutter analysis and the .NET fixture build passed.
