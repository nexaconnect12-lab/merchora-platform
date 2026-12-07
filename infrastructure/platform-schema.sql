CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207102256_InitialStoreAuthorization') THEN
    CREATE TABLE "StoreMemberships" (
        "Id" uuid NOT NULL,
        "Issuer" character varying(500) NOT NULL,
        "Subject" character varying(200) NOT NULL,
        "TenantId" uuid NOT NULL,
        "StoreId" uuid NOT NULL,
        "CanEditProducts" boolean NOT NULL,
        "CanApproveProducts" boolean NOT NULL,
        CONSTRAINT "PK_StoreMemberships" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207102256_InitialStoreAuthorization') THEN
    CREATE UNIQUE INDEX "IX_StoreMemberships_Issuer_Subject_TenantId_StoreId" ON "StoreMemberships" ("Issuer", "Subject", "TenantId", "StoreId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207102256_InitialStoreAuthorization') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261207102256_InitialStoreAuthorization', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207123448_SharedUserProfiles') THEN
    CREATE TABLE "UserProfiles" (
        "Id" uuid NOT NULL,
        "Issuer" character varying(500) COLLATE "C" NOT NULL,
        "Subject" character varying(200) COLLATE "C" NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_UserProfiles" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207123448_SharedUserProfiles') THEN
    CREATE UNIQUE INDEX "IX_UserProfiles_Issuer_Subject" ON "UserProfiles" ("Issuer", "Subject");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207123448_SharedUserProfiles') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261207123448_SharedUserProfiles', '10.0.15');
    END IF;
END $EF$;
COMMIT;
