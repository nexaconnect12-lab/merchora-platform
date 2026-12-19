namespace Merchora.Infrastructure.Migrations;

public partial class SourceAdmissionPersistence
{
    private const string SourceGuardsSql="""
        ALTER TABLE "SourceEventHeads" ADD CONSTRAINT "SourceHeadParent" FOREIGN KEY ("SourceId","Generation","Kind","EventId","Version") REFERENCES "SourceAssertions" ("SourceId","Generation","Kind","EventId","Version") DEFERRABLE INITIALLY DEFERRED;
        CREATE FUNCTION "SourceImmutable"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
        BEGIN RAISE EXCEPTION 'Immutable source history' USING ERRCODE='23514'; END $$;
        REVOKE ALL ON FUNCTION "SourceImmutable"() FROM PUBLIC;
        CREATE FUNCTION "SourceAdmissionBudget"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
        DECLARE used bigint; BEGIN
          PERFORM pg_advisory_xact_lock(hashtextextended('source-admission-budget/'||TG_TABLE_SCHEMA,0));
          EXECUTE format('SELECT count(*) FROM %I."SourceAdmissions"',TG_TABLE_SCHEMA) INTO used;
          IF used>=128 THEN RAISE EXCEPTION 'Source fixture admission capacity reached' USING ERRCODE='23514'; END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "SourceAdmissionBudget"() FROM PUBLIC;
        CREATE TRIGGER "SourceAdmissionBudget" BEFORE INSERT ON "SourceAdmissions" FOR EACH ROW EXECUTE FUNCTION "SourceAdmissionBudget"();
        DO $$ DECLARE t text; BEGIN
          FOREACH t IN ARRAY ARRAY['SourceTrustRecords','SourceOperations','SourceAssertions','SourceDependencies','SourceAudit','SourceReceipts','SourceManifestMembers','SourceMaterializations'] LOOP
            EXECUTE format('CREATE TRIGGER "SourceImmutable" BEFORE UPDATE OR DELETE ON %I FOR EACH ROW EXECUTE FUNCTION "SourceImmutable"()',t);
          END LOOP;
        END $$;
        CREATE FUNCTION "SourceMonotonic"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
        DECLARE table_owner text;
        BEGIN
          IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Source history cannot be deleted' USING ERRCODE='23514'; END IF;
          IF TG_TABLE_NAME='SourceGuards' THEN
            IF TG_OP='INSERT' THEN
              SELECT pg_get_userbyid(relowner) INTO table_owner FROM pg_class WHERE oid=TG_RELID;
              IF NEW."Kind"<2 AND current_user<>table_owner THEN RAISE EXCEPTION 'Owner source root required' USING ERRCODE='23514'; END IF;
              RETURN NEW;
            END IF;
            IF (to_jsonb(NEW)-ARRAY['LockMarker'])=(to_jsonb(OLD)-ARRAY['LockMarker']) THEN RETURN NEW; END IF;
            IF OLD."Withdrawn" OR NOT NEW."Withdrawn" OR NEW."Epoch"<>OLD."Epoch"+1 OR NEW."Revision"<>OLD."Revision"+1 OR
              (to_jsonb(NEW)-ARRAY['LockMarker','Epoch','Revision','Withdrawn','Ciphertext','WithdrawalOperation'])<>(to_jsonb(OLD)-ARRAY['LockMarker','Epoch','Revision','Withdrawn','Ciphertext','WithdrawalOperation']) THEN
              RAISE EXCEPTION 'Monotonic source denial required' USING ERRCODE='23514'; END IF;
          ELSIF TG_TABLE_NAME='SourceAcquisitions' THEN
            IF OLD."ConsumedBy" IS NOT NULL OR NEW."ConsumedBy" IS NULL OR (to_jsonb(NEW)-'ConsumedBy')<>(to_jsonb(OLD)-'ConsumedBy') THEN RAISE EXCEPTION 'One shot acquisition' USING ERRCODE='23514'; END IF;
          ELSIF TG_TABLE_NAME='SourceEventHeads' THEN
            IF NEW."Version"<=OLD."Version" OR (to_jsonb(NEW)-ARRAY['Version','Ciphertext'])<>(to_jsonb(OLD)-ARRAY['Version','Ciphertext']) THEN RAISE EXCEPTION 'Monotonic source version' USING ERRCODE='23514'; END IF;
          ELSIF TG_TABLE_NAME='SourceAdmissions' THEN
            IF OLD."Invalidated" OR NOT NEW."Invalidated" OR (to_jsonb(NEW)-'Invalidated')<>(to_jsonb(OLD)-'Invalidated') THEN RAISE EXCEPTION 'Denial only materialization' USING ERRCODE='23514'; END IF;
          ELSIF TG_TABLE_NAME='SourceManifests' THEN
            IF OLD."LocalMaterialized" OR NEW."Version"<>OLD."Version"+1 OR NEW."Cursor"<OLD."Cursor" OR NEW."Cursor">OLD."Cursor"+16 OR
              (to_jsonb(NEW)-ARRAY['Cursor','Version','LocalMaterialized'])<>(to_jsonb(OLD)-ARRAY['Cursor','Version','LocalMaterialized']) THEN RAISE EXCEPTION 'Bounded manifest CAS' USING ERRCODE='23514'; END IF;
          END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "SourceMonotonic"() FROM PUBLIC;
        CREATE TRIGGER "SourceMonotonic" BEFORE INSERT OR UPDATE OR DELETE ON "SourceGuards" FOR EACH ROW EXECUTE FUNCTION "SourceMonotonic"();
        DO $$ DECLARE t text; BEGIN
          FOREACH t IN ARRAY ARRAY['SourceAcquisitions','SourceEventHeads','SourceAdmissions','SourceManifests'] LOOP
            EXECUTE format('CREATE TRIGGER "SourceMonotonic" BEFORE UPDATE OR DELETE ON %I FOR EACH ROW EXECUTE FUNCTION "SourceMonotonic"()',t);
          END LOOP;
        END $$;
        -- Both legacy/current review writers and new source writers participate in
        -- the same operation UUID advisory lock without acquiring cross-family SELECT.
        CREATE FUNCTION "SourceOperationFence"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
        DECLARE collision boolean; operation_id uuid; BEGIN
          IF TG_TABLE_NAME='SourceOperations' THEN operation_id=NEW."Id";
            PERFORM pg_advisory_xact_lock(hashtextextended(operation_id::text,0));
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewOperations" WHERE "OperationId"=$1)',TG_TABLE_SCHEMA) INTO collision USING operation_id;
          ELSIF TG_TABLE_NAME='ReviewOperations' THEN operation_id=NEW."OperationId";
            PERFORM pg_advisory_xact_lock(hashtextextended(operation_id::text,0));
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."SourceOperations" WHERE "Id"=$1)',TG_TABLE_SCHEMA) INTO collision USING operation_id;
          ELSE RAISE EXCEPTION 'Invalid source fence target' USING ERRCODE='23514'; END IF;
          IF collision THEN RAISE EXCEPTION 'Operation family conflict' USING ERRCODE='23505'; END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "SourceOperationFence"() FROM PUBLIC;
        CREATE TRIGGER "SourceOperationFence" BEFORE INSERT ON "SourceOperations" FOR EACH ROW EXECUTE FUNCTION "SourceOperationFence"();
        CREATE TRIGGER "SourceOperationFence" BEFORE INSERT ON "ReviewOperations" FOR EACH ROW EXECUTE FUNCTION "SourceOperationFence"();
        CREATE FUNCTION "SourceCommitCheck"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
        DECLARE ok boolean; BEGIN
          EXECUTE format('SELECT EXISTS(SELECT 1 FROM %1$I."SourceAudit" WHERE "OperationId"=$1 AND "EventId"=$2) AND EXISTS(SELECT 1 FROM %1$I."SourceReceipts" WHERE "OperationId"=$1 AND "EventId"=$2)',TG_TABLE_SCHEMA) INTO ok USING NEW."Id",NEW."EventId";
          IF NOT ok THEN RAISE EXCEPTION 'Source audit and receipt required' USING ERRCODE='23514'; END IF;
          IF NEW."Kind"=0 THEN
            EXECUTE format('SELECT (SELECT count(*) FROM %1$I."SourceAdmissions" WHERE "OperationId"=$1)=1 AND (SELECT count(*) FROM %1$I."SourceAcquisitions" WHERE "ConsumedBy"=$1)=1 AND (SELECT count(*) FROM %1$I."SourceAssertions" WHERE "OperationId"=$1)=2 AND (SELECT count(*) FROM %1$I."SourceDependencies" d JOIN %1$I."SourceAdmissions" a ON a."Id"=d."AdmissionId" WHERE a."OperationId"=$1) BETWEEN 4 AND 6',TG_TABLE_SCHEMA) INTO ok USING NEW."Id";
          ELSE
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %1$I."SourceManifests" m JOIN %1$I."SourceGuards" g ON g."Key"=m."RootKey" WHERE m."OperationId"=$1 AND g."Withdrawn" AND g."WithdrawalOperation"=$1 AND m."RecoveryBlocked" AND m."MemberCount"=(SELECT count(*) FROM %1$I."SourceManifestMembers" x WHERE x."OperationId"=m."OperationId"))',TG_TABLE_SCHEMA) INTO ok USING NEW."Id";
          END IF;
          IF NOT ok THEN RAISE EXCEPTION 'Incomplete source transaction' USING ERRCODE='23514'; END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "SourceCommitCheck"() FROM PUBLIC;
        CREATE CONSTRAINT TRIGGER "SourceCommitCheck" AFTER INSERT ON "SourceOperations" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "SourceCommitCheck"();
        CREATE FUNCTION "SourceStateCommit"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
        DECLARE ok boolean; BEGIN
          IF TG_TABLE_NAME='SourceGuards' THEN
            IF NOT NEW."Withdrawn" OR OLD."Withdrawn" THEN RETURN NEW; END IF;
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %1$I."SourceOperations" o JOIN %1$I."SourceManifests" m ON m."OperationId"=o."Id" WHERE o."Id"=$1 AND o."Kind"=1 AND o."TargetKey"=$2 AND m."RootKey"=$2)',TG_TABLE_SCHEMA) INTO ok USING NEW."WithdrawalOperation",NEW."Key";
          ELSIF TG_TABLE_NAME='SourceAcquisitions' THEN
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."SourceOperations" WHERE "Id"=$1 AND "Kind"=0)',TG_TABLE_SCHEMA) INTO ok USING NEW."ConsumedBy";
          ELSIF TG_TABLE_NAME='SourceAdmissions' THEN
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %1$I."SourceMaterializations" x JOIN %1$I."SourceManifestMembers" m ON m."OperationId"=x."OperationId" AND m."AdmissionId"=x."AdmissionId" JOIN %1$I."SourceManifests" f ON f."OperationId"=m."OperationId" JOIN %1$I."SourceGuards" g ON g."Key"=f."RootKey" WHERE x."AdmissionId"=$1 AND g."Withdrawn" AND f."RecoveryBlocked")',TG_TABLE_SCHEMA) INTO ok USING NEW."Id";
          ELSIF TG_TABLE_NAME='SourceMaterializations' THEN
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %1$I."SourceAdmissions" a JOIN %1$I."SourceManifestMembers" m ON m."AdmissionId"=a."Id" JOIN %1$I."SourceManifests" f ON f."OperationId"=m."OperationId" JOIN %1$I."SourceGuards" g ON g."Key"=f."RootKey" WHERE a."Id"=$1 AND m."OperationId"=$2 AND a."Invalidated" AND g."Withdrawn" AND f."RecoveryBlocked")',TG_TABLE_SCHEMA) INTO ok USING NEW."AdmissionId",NEW."OperationId";
          ELSE
            EXECUTE format('SELECT (SELECT count(*) FROM %1$I."SourceManifestMembers" m JOIN %1$I."SourceMaterializations" x ON x."OperationId"=m."OperationId" AND x."AdmissionId"=m."AdmissionId" JOIN %1$I."SourceAdmissions" a ON a."Id"=m."AdmissionId" WHERE m."OperationId"=$1 AND m."Ordinal"<$2 AND a."Invalidated")=$2',TG_TABLE_SCHEMA) INTO ok USING NEW."OperationId",NEW."Cursor";
            ok=ok AND NEW."LocalMaterialized"=(NEW."Cursor"=NEW."MemberCount");
          END IF;
          IF NOT ok THEN RAISE EXCEPTION 'Source state parent or child history missing' USING ERRCODE='23514'; END IF;
          RETURN NEW;
        END $$;
        REVOKE ALL ON FUNCTION "SourceStateCommit"() FROM PUBLIC;
        DO $$ DECLARE t text; BEGIN FOREACH t IN ARRAY ARRAY['SourceGuards','SourceAcquisitions','SourceManifests','SourceAdmissions'] LOOP
          EXECUTE format('CREATE CONSTRAINT TRIGGER "SourceStateCommit" AFTER UPDATE ON %I DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "SourceStateCommit"()',t);
        END LOOP; END $$;
        CREATE CONSTRAINT TRIGGER "SourceStateCommit" AFTER INSERT ON "SourceMaterializations" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "SourceStateCommit"();
        """;
    private const string SourceDownSql="""
        DO $$ DECLARE t text; populated boolean; BEGIN
          FOREACH t IN ARRAY ARRAY['SourceTrustRecords','SourceAcquisitions','SourceGuards','SourceOperations','SourceAdmissions','SourceDependencies','SourceAssertions','SourceEventHeads','SourceAudit','SourceReceipts','SourceManifests','SourceManifestMembers','SourceMaterializations'] LOOP
            EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I)',t) INTO populated;
            IF populated THEN RAISE EXCEPTION 'Populated source history cannot be downgraded' USING ERRCODE='23514'; END IF;
          END LOOP;
        END $$;
        DROP TRIGGER "SourceOperationFence" ON "ReviewOperations";
        ALTER TABLE "SourceEventHeads" DROP CONSTRAINT "SourceHeadParent";
        DROP FUNCTION "SourceOperationFence"() CASCADE;
        DROP FUNCTION "SourceCommitCheck"() CASCADE;
        DROP FUNCTION "SourceStateCommit"() CASCADE;
        DROP FUNCTION "SourceMonotonic"() CASCADE;
        DROP FUNCTION "SourceImmutable"() CASCADE;
        DROP FUNCTION "SourceAdmissionBudget"() CASCADE;
        """;
}
