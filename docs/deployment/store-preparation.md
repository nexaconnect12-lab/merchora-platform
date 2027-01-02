# Private distribution preparation

## Phase 9 · P9-C5 local preparation

**HOLD.** These are internal planning materials for two apps across three channels. No store connection, signing, installation, upload, invitation or publication is authorized. No live checkout, seller payments or external services are in scope.

Run `node scripts/release/distribution.mjs <trusted-manifest-sha256>` from the repository root using the separately retained P9-C1 digest. Git must already contain the frozen source and the original local evidence must be available. The generator checks the archive and evidence, then reads only local Git objects for revision `554d08f660f87fc21378e7b08fadaeeb41ad2ea2`. Under `.artifacts/distribution/<revision>/` it refreshes preparation.json and template.json. Keep results and evidence separately. Ignore earlier outputs after any failure.

Both apps declare version 0.1.0+1. Their development identities are dev.merchora.seller and dev.merchora.customer. Identifier reservation, account ownership and signed builds remain unverified. Both source Android main manifests declare INTERNET. Check merged permissions, actual SDK behavior, Apple privacy declarations, entitlements and platform compatibility on signed builds. The two iOS marketing images match byte for byte, as do the two Android xxxhdpi launcher images. Resolve branding before approval. Header checks alone cannot establish image quality or rights.

## Listing and review drafts

Run `node scripts/release/stores.mjs` for development identifiers and versions. This checks source conventions only. Inspect each eventual merged manifest, archive, signing certificate, entitlements and artifact digest independently. Do not upload either app.

| App | Internal listing draft | Review path |
| --- | --- | --- |
| Merchora Seller | Set up a private store and review store settings. | Generated Seller account, explicit setup, settings edit, sign out |
| Merchora Customer | Review your Customer account and sign out. | Generated Customer account, sign-in, account view, sign-out, cancellation and retry. Shopping remains debug-only |

Prepare a separate submission packet per platform and app. Include a reviewed name, short description, support and privacy links, age review, deletion process, screenshots of actual supported screens with generated data, accessibility review, reviewer instructions and localized release notes. No claims of live checkout, seller payouts or public storefronts.

Inventory identity subjects, device session storage, store details, test addresses, order history, server logs and third-party SDK behavior. Document purpose, retention, deletion and sharing before completing Apple privacy and Play data safety disclosures. Do not copy private evidence into a listing.

For TestFlight record the authorized team, registered bundle ID, associated links, provisioning, signed archive digest, validation result, export review and internal group. For Play record the package reservation, app signing and upload-key custody, signed AAB digest, target compatibility and internal track. Leave all invitations, uploads, review submission and rollout on hold. Verify the candidate on a physical device before considering distribution.

## Private operator worksheet

1. After signing and separate device authorization, reconcile [physical-device records](../testing/release-devices.md) with the approved build manifest. Prepare redacted screenshots on the actual supported builds. For Seller capture setup and settings. For Customer capture account access and sign-out. Omit private fields, credentials and debug-only flows. Approve accessibility, localization, support and privacy URLs independently. Empty draft values are unresolved.
2. Review every data category in each packet against source, runtime and service behavior. Record collection, purpose, retention, sharing and deletion with the responsible reviewer. Reconcile findings separately for Apple privacy and Google Play data safety. Verify deletion and support routes. Do not invent declarations, screenshots, links or ratings.
3. TestFlight needs explicit authorization before any group assignment or delivery. Keep provisioning, export review, validation, invitation approval and installation evidence separate. App Store preparation requires a reviewed listing and Apple disclosures. Google Play preparation requires signed bundle, custody, compatibility and track review. No invitation or submission follows from generating files.
4. When authorized, copy template.json to results.json and retain its revision and planSha256. In build-pins.json use independently verified lowercase SHA-256 digests keyed by seller-ios, seller-android, customer-ios and customer-android. For each app the TestFlight and App Store entries refer to the same approved iOS archive. Android uses the signed AAB. Record each row's artifact digest and the digests of separate reviewed records in its evidence fields. Keep raw evidence, secrets and contact details out of these files.
5. Append `--check` to the preparation command to check local results. Exit 2 means missing or mismatched references. Invalid files, duplicate entries and scope drift are errors. Exit 0 confirms structural completeness only. The operator must verify the referenced records, signatures, store status, authorizations and actual installation independently. Changed builds require renewed review. Launch remains on HOLD.
