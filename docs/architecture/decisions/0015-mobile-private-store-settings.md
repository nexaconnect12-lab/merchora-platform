# ADR 0015: Mobile private store settings and explicit conflict resolution

Accepted 2026-12-14 for the owner's recommended next implementation slice.

## Decision

Open **Edit private settings** from an authorized private store overview. Use the existing store configuration GET/PUT API, without backend, schema or client activation changes. Sign-in, store overview and discovery do not fetch policy text. The editor target is bound to the selected tenant/store; returned identity must match. Close the editor and discard snapshots, comparisons and form input on exit, sign-out, expiry or authorization loss. Policies remain plain text only in this editor and never enter logs or the session vault.

Editing supports description (2,000 characters), delivery/return/cancellation policies (4,000 each), and the backend's initial supported country/currency/language lists. Unconfigured revision zero starts empty and requires explicit code selections. Blank optional text clears the stored value: every save is full replacement. Match backend control-character, whitespace and newline normalization. Native revision numbers are constrained to an exactly representable range shared with the web client; reject unsupported/overflowing revisions rather than rounding.

Add a separate bounded JSON PUT transport while preserving existing POST limits, TLS/name validation, timeouts, response limits and redirect refusal. Send only seven setting fields and the exact integer expected revision. Accept success only for matching identity, normalized submitted values and the next revision. No owner ID, permission, verification, publication or secret fields are accepted by the client methods.

A stale revision or uncertain response retains the original revision and draft, disables Save and requires current-value readback. Loading current values never changes the draft or base automatically. Display the server comparison alongside the retained form. **Keep my edits using current revision** explicitly selects that base but does not send a PUT; Save remains a separate action. **Discard edits and load current settings** explicitly replaces the draft. Never retry automatically or silently overwrite newer facts. Busy/session guards suppress duplicate taps and late results after logout. HTTP 401 clears the session; 403/404 clear all settings data and remove the editor.

Only confirmed successful saves normalize the displayed submitted values. Cached discovery counts are refreshed through the existing store-list refresh action. Stores remain unpublished. The editor does not rename stores, alter ownership, approve verification or publish policies.

## Validation and remaining work

Controller/API/HTTP/widget checks cover revision-zero setup, full replacement, limits, malformed/wrong-store responses, stale revisions, uncertain completion, explicit choices, policy privacy, late reads/writes, revocation and native PUT redirect/body handling. Real backend configuration concurrency/isolation and host HTTPS denial are separate evidence. See implementation status for executed builds/tests and hosted failures; no physical-device or native settings UI pass is inferred.

Next recommended slice: disposable native seller setup validation across account/business/store creation and settings conflict handling, with browser/session reliability checked separately. Verification administration and release operations remain later work.
