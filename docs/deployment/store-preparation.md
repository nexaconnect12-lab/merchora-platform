# Private distribution preparation

Run `node scripts/release/stores.mjs` for development identifiers and versions. This checks source conventions only. Inspect each eventual merged manifest, archive, signing certificate, entitlements and artifact digest independently. Do not upload either app.

| App | Internal listing draft | Review path |
| --- | --- | --- |
| Merchora Seller | Set up a private store and review store settings. | Generated Seller account, explicit setup, settings edit, sign out |
| Merchora Customer | Browse a test store and follow a simulated order. | Debug fixtures only. Block submission until a supported Customer service exists |

Prepare a separate submission packet per platform and app. Include a reviewed name, short description, support and privacy links, age review, deletion process, screenshots of actual supported screens with generated data, accessibility review, reviewer instructions and localized release notes. No claims of live checkout, seller payouts or public storefronts.

Inventory identity subjects, device session storage, store details, test addresses, order history, server logs and third-party SDK behavior. Document purpose, retention, deletion and sharing before completing Apple privacy and Play data safety disclosures. Do not copy private evidence into a listing.

For TestFlight record the authorized team, registered bundle ID, associated links, provisioning, signed archive digest, validation result, export review and internal group. For Play record the package reservation, app signing and upload-key custody, signed AAB digest, target compatibility and internal track. Leave all invitations, uploads, review submission and rollout on hold. Verify the candidate on a physical device before considering distribution.
