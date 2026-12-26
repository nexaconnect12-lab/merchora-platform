-- Read-only psql evidence for one isolated store. Set tenant, store, draft and head.
-- Limit only the test draft's versions and approvals to compare pre-existing rows.
\set ON_ERROR_STOP on
BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;
WITH inputs AS (
  SELECT :'tenant'::uuid AS tenant, :'store'::uuid AS store, :'draft'::uuid AS draft, :'head'::int AS head
), rows AS (
  SELECT 'drafts' AS label, to_jsonb(d) AS body FROM "StudioDrafts" d, inputs i
  WHERE d."TenantId"=i.tenant AND d."StoreId"=i.store
  UNION ALL SELECT 'facts', to_jsonb(f) FROM "StudioFacts" f, inputs i
  WHERE f."TenantId"=i.tenant AND f."StoreId"=i.store
  UNION ALL SELECT 'evidence', to_jsonb(e) FROM "StudioEvidence" e, inputs i
  WHERE e."TenantId"=i.tenant AND e."StoreId"=i.store
  UNION ALL SELECT 'originals', to_jsonb(o) FROM "StudioOriginals" o, inputs i
  WHERE o."TenantId"=i.tenant AND o."StoreId"=i.store
  UNION ALL SELECT 'angles', to_jsonb(a) FROM "StudioAngles" a, inputs i
  WHERE a."TenantId"=i.tenant AND a."StoreId"=i.store
  UNION ALL SELECT 'versions', to_jsonb(v) FROM "PhotoVersions" v, inputs i
  WHERE v."TenantId"=i.tenant AND v."StoreId"=i.store AND (v."DraftId"<>i.draft OR v."Number"<=i.head)
  UNION ALL SELECT 'approvals', to_jsonb(a) FROM "PhotoApprovals" a, inputs i
  WHERE a."TenantId"=i.tenant AND a."StoreId"=i.store AND (a."DraftId"<>i.draft OR a."Number"<=i.head)
), fingerprints AS (
  SELECT label, encode(sha256(convert_to(body::text,'UTF8')),'hex') AS h FROM rows
)
SELECT label,count(*),encode(sha256(convert_to(string_agg(h,'' ORDER BY h),'UTF8')),'hex')
FROM fingerprints GROUP BY label ORDER BY label;

SELECT 'invalid digests',count(*) FROM "PhotoVersions" v
LEFT JOIN "PhotoApprovals" a USING ("TenantId","StoreId","DraftId","Number")
WHERE v."TenantId"=:'tenant'::uuid AND v."StoreId"=:'store'::uuid
  AND (sha256(v."Bytes")<>v."Digest" OR a."Digest"<>v."Digest");
COMMIT;
