namespace Merchora.Infrastructure.Migrations;

public partial class ReviewV2LifecyclePersistence
{
    private const string SchemaGuards = """
        CREATE FUNCTION "GuardReviewV2Private"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
        BEGIN
          IF TG_TABLE_NAME='ReviewV2Sessions' THEN
            IF NEW."Epoch"<OLD."Epoch" OR (OLD."Revoked" AND NOT NEW."Revoked") OR
              (to_jsonb(NEW)-ARRAY['Epoch','Revoked','LockMarker'])<>(to_jsonb(OLD)-ARRAY['Epoch','Revoked','LockMarker']) THEN
              RAISE EXCEPTION 'Invalid session change' USING ERRCODE='23514'; END IF;
          ELSIF TG_TABLE_NAME='ReviewV2LifecycleSources' THEN
            IF NEW."Version"<OLD."Version" OR NEW."WithdrawalEpoch"<OLD."WithdrawalEpoch" OR (OLD."Withdrawn" AND NOT NEW."Withdrawn") OR
              (NEW."PinPayload"<>OLD."PinPayload" AND NEW."Version"<=OLD."Version") OR
              (to_jsonb(NEW)-ARRAY['Version','WithdrawalEpoch','Withdrawn','PinPayload','LockMarker'])<>(to_jsonb(OLD)-ARRAY['Version','WithdrawalEpoch','Withdrawn','PinPayload','LockMarker']) THEN
              RAISE EXCEPTION 'Invalid source change' USING ERRCODE='23514'; END IF;
          ELSIF TG_TABLE_NAME='ReviewV2Challenges' THEN
            IF NEW."Attempts"<OLD."Attempts" OR (OLD."Withdrawn" AND NOT NEW."Withdrawn") OR
              (to_jsonb(NEW)-ARRAY['Attempts','Withdrawn'])<>(to_jsonb(OLD)-ARRAY['Attempts','Withdrawn']) THEN
              RAISE EXCEPTION 'Invalid challenge change' USING ERRCODE='23514'; END IF;
          ELSE
            IF (OLD."Withdrawn" AND NOT NEW."Withdrawn") OR (to_jsonb(NEW)-'Withdrawn')<>(to_jsonb(OLD)-'Withdrawn') THEN
              RAISE EXCEPTION 'Immutable proof binding' USING ERRCODE='23514'; END IF;
          END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "GuardReviewV2Private"() FROM PUBLIC;
        CREATE TRIGGER "GuardV2Session" BEFORE UPDATE ON "ReviewV2Sessions" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Private"();
        CREATE TRIGGER "GuardV2Source" BEFORE UPDATE ON "ReviewV2LifecycleSources" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Private"();
        CREATE TRIGGER "GuardV2Challenge" BEFORE UPDATE ON "ReviewV2Challenges" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Private"();
        CREATE TRIGGER "GuardV2Root" BEFORE UPDATE ON "ReviewV2ProofRoots" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Private"();
        CREATE TRIGGER "GuardV2Step" BEFORE UPDATE ON "ReviewV2ProofSteps" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Private"();
        CREATE TRIGGER "ImmutableV2SessionSecret" BEFORE UPDATE OR DELETE ON "ReviewV2SessionSecrets" FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();
        CREATE TRIGGER "ImmutableV2LifecycleReceipt" BEFORE UPDATE OR DELETE ON "ReviewV2LifecycleReceipts" FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();
        CREATE TRIGGER "ImmutableV2Consumption" BEFORE UPDATE OR DELETE ON "ReviewV2Consumptions" FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();

        CREATE FUNCTION "GuardReviewV2Effect"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
        DECLARE s jsonb; t jsonb; oldstate jsonb; valid boolean;
        BEGIN
          s:=NEW."StatePayload"->'Value'; t:=NEW."TargetPayload"->'Value';
          IF s IS NULL OR t IS NULL OR s->'Target' IS DISTINCT FROM t OR (t->>'ObligationId')::uuid IS DISTINCT FROM NEW."Id" OR (t->>'OperationId')::uuid IS DISTINCT FROM NEW."OperationId" OR
             (t->>'EnrollmentId')::uuid IS DISTINCT FROM NEW."EnrollmentId" OR (t->>'Generation')::bigint IS DISTINCT FROM NEW."Generation" OR
             (t->>'DenialRevision')::bigint IS DISTINCT FROM NEW."DenialRevision" OR (t->>'Effect')::int IS DISTINCT FROM NEW."Effect" OR
             t->>'DestinationCode' IS DISTINCT FROM NEW."DestinationCode" OR t->>'IdempotencyDigest' IS DISTINCT FROM NEW."IdempotencyDigest" OR
             NOT (s ?& ARRAY['State','Attempts','Probes','UnsafeDelivery','PostconditionVerified','Target']) OR
             jsonb_typeof(s->'State')<>'number' OR jsonb_typeof(s->'Attempts')<>'number' OR jsonb_typeof(s->'Probes')<>'number' OR
             jsonb_typeof(s->'UnsafeDelivery')<>'boolean' OR jsonb_typeof(s->'PostconditionVerified')<>'boolean' OR
             (s->>'State')::int NOT BETWEEN 0 AND 4 OR (s->>'Attempts')::int NOT BETWEEN 0 AND 5 OR (s->>'Probes')::int NOT BETWEEN 0 AND 5 THEN
             RAISE EXCEPTION 'Invalid effect binding' USING ERRCODE='23514'; END IF;
          EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewEnrollments" e JOIN %I."ReviewV2LifecycleReceipts" r ON r."EnrollmentId"=e."Id"
              JOIN %I."ReviewV2Containments" c ON c."EnrollmentId"=e."Id" CROSS JOIN LATERAL jsonb_array_elements(c."PlanPayload"->''Value''->''Effects'') p
              WHERE e."Id"=$1 AND e."Generation"=$2 AND e."Issuer"=$3 AND e."Subject"=$4 AND r."OperationId"=$5 AND r."EventId"=$6
              AND r."Generation"=$2 AND r."Revision"=$7 AND r."Action" IN (4,5) AND c."Id"=$8 AND c."Generation"=$2 AND c."PlanDigest"=$9
              AND (p->>''Effect'')::int=$10 AND p->>''DestinationCode''=$11)',TG_TABLE_SCHEMA,TG_TABLE_SCHEMA,TG_TABLE_SCHEMA)
              INTO valid USING NEW."EnrollmentId",NEW."Generation",t->'Target'->>'Issuer',t->'Target'->>'Subject',NEW."OperationId",(t->>'EventId')::uuid,
                NEW."DenialRevision",(t->>'ContainmentId')::uuid,t->>'PlanDigest',NEW."Effect",NEW."DestinationCode";
          IF NOT valid THEN RAISE EXCEPTION 'Foreign effect target or plan' USING ERRCODE='23514'; END IF;
          IF TG_OP='UPDATE' THEN
             oldstate:=OLD."StatePayload"->'Value';
             IF NEW."Version"<>OLD."Version"+1 OR (to_jsonb(NEW)-ARRAY['Version','StatePayload'])<>(to_jsonb(OLD)-ARRAY['Version','StatePayload']) OR
                (s->>'Attempts')::int<(oldstate->>'Attempts')::int OR (s->>'Probes')::int<(oldstate->>'Probes')::int OR
                ((oldstate->>'State')::int=4 AND NEW."StatePayload"<>OLD."StatePayload") THEN
                RAISE EXCEPTION 'Invalid effect revision' USING ERRCODE='23514'; END IF;
          ELSE
             IF NEW."Version"<>0 OR (s->>'State')::int NOT IN (0,4) OR (s->>'Attempts')::int<>0 OR (s->>'Probes')::int<>0 THEN
               RAISE EXCEPTION 'Invalid initial effect' USING ERRCODE='23514'; END IF;
          END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "GuardReviewV2Effect"() FROM PUBLIC;
        CREATE TRIGGER "GuardV2Effect" BEFORE INSERT OR UPDATE ON "ReviewV2DenialEffects" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Effect"();
        CREATE TRIGGER "ImmutableV2EffectHistory" BEFORE DELETE ON "ReviewV2DenialEffects" FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();

        -- Read-only definer checks: no PUBLIC EXECUTE; no credential/provider mutation or caller-selected SQL identifiers.
        CREATE FUNCTION "ValidateReviewV2Lifecycle"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
        DECLARE r record; valid boolean; n int; expected int;
        BEGIN
          IF TG_TABLE_NAME='ReviewEnrollments' THEN
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewV2LifecycleStates" WHERE "EnrollmentId"=$1)',TG_TABLE_SCHEMA) INTO valid USING NEW."Id";
            IF NOT valid THEN RETURN NULL; END IF;
            EXECUTE format('SELECT * FROM %I."ReviewV2LifecycleReceipts" WHERE "EnrollmentId"=$1 AND "Generation"=$2 AND "Revision"=$3',TG_TABLE_SCHEMA)
                INTO r USING NEW."Id",NEW."Generation",NEW."Revision";
            IF r IS NULL THEN RAISE EXCEPTION 'Managed enrollment requires v2 history' USING ERRCODE='23514'; END IF;
          ELSE r:=NEW; END IF;
          EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewOperations" o JOIN %I."ReviewAudit" a ON a."EventId"=o."EventId" AND a."OperationId"=o."OperationId"
            JOIN %I."ReviewEnrollments" e ON e."Id"=o."TargetId" JOIN %I."ReviewAuthorities" g ON g."EnrollmentId"=e."Id" AND g."Generation"=e."Generation"
            WHERE o."OperationId"=$1 AND o."EventId"=$2 AND o."Kind"=3 AND o."ScopeId"=$3 AND o."TargetId"=$4 AND o."Revision"=$5 AND o."BindingDigest"=$6
            AND e."ScopeId"=$3 AND g."ScopeId"=$3 AND e."Generation"=$7 AND e."Revision"=$5 AND g."LifecycleRevision"=$5 AND g."State"=e."State" AND g."Active"=(e."State"=4)
            AND e."State"=CASE $8 WHEN 0 THEN 1 WHEN 1 THEN 2 WHEN 2 THEN 3 WHEN 3 THEN 4 WHEN 4 THEN 5 WHEN 5 THEN 6 END)',
            TG_TABLE_SCHEMA,TG_TABLE_SCHEMA,TG_TABLE_SCHEMA,TG_TABLE_SCHEMA)
            INTO valid USING r."OperationId",r."EventId",r."ScopeId",r."EnrollmentId",r."Revision",r."CommandDigest",r."Generation",r."Action";
          IF NOT valid THEN RAISE EXCEPTION 'Invalid lifecycle parent' USING ERRCODE='23514'; END IF;
          EXECUTE format('SELECT count(*) FROM %I."ReviewV2Consumptions" c JOIN %I."ReviewV2ProofSteps" p ON p."ReferenceDigest"=c."ReferenceDigest"
              WHERE c."OperationId"=$1 AND p."EnrollmentId"=$2 AND p."Generation"=$3 AND p."Kind"=CASE WHEN $4=0 THEN 0 ELSE 1 END
              AND c."Payload"->''Value''->>''CommandDigest''=$5 AND c."Payload"->''Value''->>''SessionDigest''=$6',TG_TABLE_SCHEMA,TG_TABLE_SCHEMA)
              INTO n USING r."OperationId",r."EnrollmentId",r."Generation",r."Action",r."CommandDigest",r."SessionDigest";
          IF n<>(CASE WHEN r."Action" IN (4,5) THEN 0 ELSE 1 END) THEN RAISE EXCEPTION 'Missing proof consumption' USING ERRCODE='23514'; END IF;
          EXECUTE format('SELECT count(*) FROM %I."ReviewV2Consumptions" WHERE "OperationId"=$1',TG_TABLE_SCHEMA) INTO n USING r."OperationId";
          IF n<>(CASE WHEN r."Action" IN (4,5) THEN 0 ELSE 1 END) THEN RAISE EXCEPTION 'Unexpected proof consumption' USING ERRCODE='23514'; END IF;
          IF r."Action" IN (4,5) THEN
             EXECUTE format('SELECT jsonb_array_length("PlanPayload"->''Value''->''Effects'') FROM %I."ReviewV2Containments" WHERE "EnrollmentId"=$1 AND "RecoveryBlocked"',TG_TABLE_SCHEMA)
                INTO expected USING r."EnrollmentId";
             EXECUTE format('SELECT count(*) FROM %I."ReviewV2DenialEffects" d JOIN %I."ReviewV2Containments" c ON c."EnrollmentId"=d."EnrollmentId"
                WHERE d."OperationId"=$1 AND d."EnrollmentId"=$2 AND d."Generation"=$3 AND d."DenialRevision"=$4
                AND (d."TargetPayload"->''Value''->>''ContainmentVersion'')::bigint=c."Version" AND c."RecoveryBlocked"',TG_TABLE_SCHEMA,TG_TABLE_SCHEMA)
                INTO n USING r."OperationId",r."EnrollmentId",r."Generation",r."Revision";
             IF expected IS NULL OR expected<1 OR n<>expected THEN RAISE EXCEPTION 'Missing denial obligations' USING ERRCODE='23514'; END IF;
             EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewV2SubjectFences" f JOIN %I."ReviewEnrollments" e ON f."Issuer"=e."Issuer" AND f."Subject"=e."Subject"
                WHERE e."Id"=$1 AND f."RecoveryBlocked")',TG_TABLE_SCHEMA,TG_TABLE_SCHEMA) INTO valid USING r."EnrollmentId";
             IF NOT valid THEN RAISE EXCEPTION 'Missing subject fence' USING ERRCODE='23514'; END IF;
          END IF;
          RETURN NULL;
        END $$;
        REVOKE ALL ON FUNCTION "ValidateReviewV2Lifecycle"() FROM PUBLIC;
        CREATE CONSTRAINT TRIGGER "ValidateV2LifecycleReceipt" AFTER INSERT ON "ReviewV2LifecycleReceipts" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "ValidateReviewV2Lifecycle"();
        CREATE CONSTRAINT TRIGGER "FenceV2LifecycleEnrollment" AFTER UPDATE ON "ReviewEnrollments" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "ValidateReviewV2Lifecycle"();

        CREATE FUNCTION "GuardReviewV2Recovery"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
        DECLARE valid boolean;
        BEGIN
          IF TG_TABLE_NAME='ReviewV2SubjectFences' THEN
            IF NEW."Epoch"<OLD."Epoch" OR (to_jsonb(NEW)-ARRAY['Epoch','RecoveryBlocked','LockMarker'])<>(to_jsonb(OLD)-ARRAY['Epoch','RecoveryBlocked','LockMarker']) THEN
              RAISE EXCEPTION 'Invalid subject fence' USING ERRCODE='23514'; END IF;
            IF NOT OLD."RecoveryBlocked" OR NEW."RecoveryBlocked" THEN RETURN NEW; END IF;
            EXECUTE format('SELECT NOT EXISTS(SELECT 1 FROM %I."ReviewV2DenialEffects" d WHERE d."TargetPayload"->''Value''->''Target''->>''Issuer''=$1
                AND d."TargetPayload"->''Value''->''Target''->>''Subject''=$2 AND ((d."StatePayload"->''Value''->>''State'')::int<>3
                OR (d."StatePayload"->''Value''->>''UnsafeDelivery'')::boolean OR NOT (d."StatePayload"->''Value''->>''PostconditionVerified'')::boolean))',TG_TABLE_SCHEMA)
                INTO valid USING NEW."Issuer",NEW."Subject";
          ELSE
            EXECUTE format('SELECT NOT EXISTS(SELECT 1 FROM %I."ReviewEnrollments" e JOIN %I."ReviewV2SubjectFences" f ON f."Issuer"=e."Issuer" AND f."Subject"=e."Subject"
                WHERE e."Id"=$1 AND f."RecoveryBlocked")',TG_TABLE_SCHEMA,TG_TABLE_SCHEMA) INTO valid USING NEW."EnrollmentId";
          END IF;
          IF NOT valid THEN RAISE EXCEPTION 'Unresolved provider-subject fence' USING ERRCODE='23514'; END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "GuardReviewV2Recovery"() FROM PUBLIC;
        CREATE TRIGGER "GuardV2SubjectFence" BEFORE UPDATE ON "ReviewV2SubjectFences" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Recovery"();
        CREATE TRIGGER "GuardV2ManagedRoot" BEFORE INSERT ON "ReviewV2LifecycleStates" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Recovery"();

        CREATE FUNCTION "GuardReviewV2PrivateInsert"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
        DECLARE blocked boolean; valid boolean; parenthash text;
        BEGIN
          -- The subject root is preprovisioned for managed targets, so minting and denial share a real lock even for absent proof rows.
          EXECUTE format('SELECT f."RecoveryBlocked" FROM %I."ReviewV2SubjectFences" f JOIN %I."ReviewEnrollments" e ON e."Issuer"=f."Issuer" AND e."Subject"=f."Subject"
              WHERE e."Id"=$1 FOR SHARE OF f',TG_TABLE_SCHEMA,TG_TABLE_SCHEMA) INTO blocked USING NEW."EnrollmentId";
          IF blocked THEN RAISE EXCEPTION 'Subject remains contained' USING ERRCODE='23514'; END IF;
          IF TG_TABLE_NAME='ReviewV2Sessions' THEN RETURN NEW; END IF;
          parenthash:=CASE WHEN TG_TABLE_NAME='ReviewV2ProofRoots' THEN to_jsonb(NEW)->>'CandidateSessionHash' ELSE to_jsonb(NEW)->>'OperatorSessionHash' END;
          EXECUTE format('SELECT NOT "Revoked" FROM %I."ReviewV2Sessions" WHERE "SessionHash"=$1 FOR SHARE',TG_TABLE_SCHEMA) INTO valid USING parenthash;
          IF valid IS DISTINCT FROM true THEN RAISE EXCEPTION 'Unavailable parent session' USING ERRCODE='23514'; END IF;
          EXECUTE format('SELECT NOT "Withdrawn" FROM %I."ReviewV2LifecycleSources" WHERE "EnrollmentId"=$1 AND "Generation"=$2 FOR SHARE',TG_TABLE_SCHEMA)
              INTO valid USING NEW."EnrollmentId",NEW."Generation";
          IF valid IS DISTINCT FROM true THEN RAISE EXCEPTION 'Unavailable identity source' USING ERRCODE='23514'; END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "GuardReviewV2PrivateInsert"() FROM PUBLIC;
        CREATE TRIGGER "GuardV2SessionInsert" BEFORE INSERT ON "ReviewV2Sessions" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2PrivateInsert"();
        CREATE TRIGGER "GuardV2ChallengeInsert" BEFORE INSERT ON "ReviewV2Challenges" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2PrivateInsert"();
        CREATE TRIGGER "GuardV2RootInsert" BEFORE INSERT ON "ReviewV2ProofRoots" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2PrivateInsert"();
        CREATE TRIGGER "GuardV2StepInsert" BEFORE INSERT ON "ReviewV2ProofSteps" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2PrivateInsert"();
        DO $$ DECLARE v record; BEGIN
          FOR v IN SELECT * FROM (VALUES ('ReviewV2Sessions','PinPayload'),('ReviewV2LifecycleSources','PinPayload'),('ReviewV2Containments','PlanPayload'),
            ('ReviewV2LifecycleStates','ReviewPinPayload'),('ReviewV2LifecycleReceipts','ReviewPinPayload'),('ReviewV2Consumptions','Payload'),
            ('ReviewV2DenialEffects','TargetPayload'),('ReviewV2DenialEffects','StatePayload')) AS fields(t,c) LOOP
            EXECUTE format('ALTER TABLE %I ADD CONSTRAINT %I CHECK(octet_length(%I::text)<=32768)',v.t,'CK_PrivateBound_'||v.t||v.c,v.c);
          END LOOP;
        END $$;
        """;
}
