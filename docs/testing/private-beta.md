# Moderated beta rehearsal

Run `node --test scripts/release/beta.test.mjs` using synthetic participants only. No external invitations, recording, analytics or real feedback collection are authorized.

Before a human trial, obtain approval for the cohort, facilitator, scope, retention, deletion and withdrawal contact. Explain that participation is voluntary, there is no purchase, and the participant can stop. Confirm consent before sign-in. Use test identities and generated merchandise. Never collect names, credentials, photos of people, order IDs or free-text logs in the rehearsal.

- Seller facilitator asks the tester to find their private store, create a test draft, review saved facts and sign out. Record the first step where help was needed.
- Customer facilitator asks the tester to locate the item, review stock and price, place a test order, find tracking and sign out. Ask which step felt unclear.
- Classify observations by access, privacy, accuracy, usability or reliability. Stop immediately for an access or privacy issue. Stop on a blocker and arrange a private review. Route major issues to the owning app team before the next cohort. Retest with a clean session and record affected build and outcome in the approved tracker.
- On withdrawal clear observations, end the test session and follow the approved deletion procedure. The helper keeps in-memory counts only. No real participants or feedback are represented by its tests.
