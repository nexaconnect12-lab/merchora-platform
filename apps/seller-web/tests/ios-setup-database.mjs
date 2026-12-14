// Disposable database fixture and independent postconditions; never used by the application.
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

const literal = value => "'" + String(value).replaceAll("'", "''") + "'";
const tables = ['UserProfiles', 'SellerProfiles', 'Tenants', 'TenantMembers', 'Stores', 'StoreMembers', 'StoreConfigurations'];
export function countsSql() {
  return 'SELECT json_build_array(' + tables.map(t => `(SELECT count(*) FROM "${t}")`).join(',') + ');';
}
export function seedForeignSql({ issuer, foreignSubject, tenant, store }) {
  assert.match(issuer, /^https:\/\/localhost:(8443|18443)\/realms\/merchora-ios-integration-[a-f0-9]{32}$/);
  for (const id of [foreignSubject, tenant, store]) assert.match(id, /^[a-f0-9-]{36}$/);
  const profile = randomUUID(), seller = randomUUID();
  return `BEGIN;
INSERT INTO "UserProfiles" ("Id","Issuer","Subject","CreatedAt") VALUES (${literal(profile)},${literal(issuer)},${literal(foreignSubject)},now());
INSERT INTO "SellerProfiles" ("Id","UserProfileId","VerificationStatus","CreatedAt") VALUES (${literal(seller)},${literal(profile)},0,now());
INSERT INTO "Tenants" ("Id","SellerProfileId","BusinessName","CreatedAt") VALUES (${literal(tenant)},${literal(seller)},'Foreign fixture business',now());
INSERT INTO "TenantMembers" ("TenantId","UserProfileId","Role","CreatedAt") VALUES (${literal(tenant)},${literal(profile)},0,now());
INSERT INTO "Stores" ("Id","TenantId","Name","Slug","PublicationStatus","CreatedAt") VALUES (${literal(store)},${literal(tenant)},'Foreign fixture store','native-taken',0,now());
INSERT INTO "StoreMembers" ("TenantId","StoreId","UserProfileId","CanEditProducts","CanApproveProducts") VALUES (${literal(tenant)},${literal(store)},${literal(profile)},true,true);
COMMIT;`;
}
export function postconditionsSql({ issuer, subject, foreignSubject, tenant, store }) {
  // Return booleans only: SQL output must not disclose identity or private settings in CI.
  return `SELECT coalesce(bool_and(
    p."Issuer" = ${literal(issuer)} AND p."Subject" = ${literal(subject)} AND
    sp."VerificationStatus" = 0 AND t."BusinessName" = 'Native setup business' AND
    tm."Role" = 0 AND sm."CanEditProducts" AND sm."CanApproveProducts" AND
    s."Name" = 'Native setup store' AND s."Slug" = 'native-setup-store' AND s."PublicationStatus" = 0 AND
    c."Revision" = 3 AND c."BusinessCountry" = 'SG' AND c."DefaultCurrency" = 'SGD' AND c."PreferredLanguage" = 'en' AND
    c."Description" = 'Native initial description' AND c."DeliveryPolicy" = 'Native draft policy' AND
    c."ReturnPolicy" = '' AND c."CancellationPolicy" = ''),false) AND count(*) = 1 AND
    (SELECT count(*) FROM "StoreMemberships") = 0 AND
    (SELECT count(*) FROM "Stores" WHERE "Id" = ${literal(store)} AND "TenantId" = ${literal(tenant)} AND "Slug" = 'native-taken' AND "PublicationStatus" = 0) = 1 AND
    NOT EXISTS (SELECT 1 FROM "StoreConfigurations" WHERE "StoreId" = ${literal(store)}) AND
    (SELECT count(*) FROM "StoreMembers" fm JOIN "UserProfiles" fp ON fp."Id" = fm."UserProfileId"
      WHERE fm."StoreId" = ${literal(store)} AND fp."Issuer" = ${literal(issuer)} AND fp."Subject" = ${literal(foreignSubject)}) = 1
  FROM "UserProfiles" p
  JOIN "SellerProfiles" sp ON sp."UserProfileId" = p."Id"
  JOIN "Tenants" t ON t."SellerProfileId" = sp."Id"
  JOIN "TenantMembers" tm ON tm."TenantId" = t."Id" AND tm."UserProfileId" = p."Id"
  JOIN "Stores" s ON s."TenantId" = t."Id"
  JOIN "StoreMembers" sm ON sm."TenantId" = t."Id" AND sm."StoreId" = s."Id" AND sm."UserProfileId" = p."Id"
  JOIN "StoreConfigurations" c ON c."TenantId" = t."Id" AND c."StoreId" = s."Id"
  WHERE p."Issuer" = ${literal(issuer)} AND p."Subject" = ${literal(subject)};`;
}
export function verifyCounts(before, after) {
  assert.deepEqual(before, [1, 1, 1, 1, 1, 1, 0]);
  assert.deepEqual(after, before.map(n => n + 1));
}
