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

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207153020_SellerOnboarding') THEN
    CREATE TABLE "SellerProfiles" (
        "Id" uuid NOT NULL,
        "UserProfileId" uuid NOT NULL,
        "VerificationStatus" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_SellerProfiles" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_SellerProfiles_VerificationStatus" CHECK ("VerificationStatus" IN (0, 1, 2, 3)),
        CONSTRAINT "FK_SellerProfiles_UserProfiles_UserProfileId" FOREIGN KEY ("UserProfileId") REFERENCES "UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207153020_SellerOnboarding') THEN
    CREATE TABLE "Tenants" (
        "Id" uuid NOT NULL,
        "SellerProfileId" uuid NOT NULL,
        "BusinessName" character varying(160) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Tenants" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Tenants_SellerProfiles_SellerProfileId" FOREIGN KEY ("SellerProfileId") REFERENCES "SellerProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207153020_SellerOnboarding') THEN
    CREATE TABLE "TenantMembers" (
        "TenantId" uuid NOT NULL,
        "UserProfileId" uuid NOT NULL,
        "Role" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_TenantMembers" PRIMARY KEY ("TenantId", "UserProfileId"),
        CONSTRAINT "CK_TenantMembers_Role" CHECK ("Role" = 0),
        CONSTRAINT "FK_TenantMembers_Tenants_TenantId" FOREIGN KEY ("TenantId") REFERENCES "Tenants" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_TenantMembers_UserProfiles_UserProfileId" FOREIGN KEY ("UserProfileId") REFERENCES "UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207153020_SellerOnboarding') THEN
    CREATE UNIQUE INDEX "IX_SellerProfiles_UserProfileId" ON "SellerProfiles" ("UserProfileId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207153020_SellerOnboarding') THEN
    CREATE UNIQUE INDEX "IX_TenantMembers_OneOwner" ON "TenantMembers" ("TenantId") WHERE "Role" = 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207153020_SellerOnboarding') THEN
    CREATE INDEX "IX_TenantMembers_UserProfileId" ON "TenantMembers" ("UserProfileId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207153020_SellerOnboarding') THEN
    CREATE UNIQUE INDEX "IX_Tenants_SellerProfileId" ON "Tenants" ("SellerProfileId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207153020_SellerOnboarding') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261207153020_SellerOnboarding', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207201018_StoreCreation') THEN
    CREATE TABLE "Stores" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "Name" character varying(160) NOT NULL,
        "Slug" character varying(63) COLLATE "C" NOT NULL,
        "PublicationStatus" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Stores" PRIMARY KEY ("Id"),
        CONSTRAINT "AK_Stores_TenantId_Id" UNIQUE ("TenantId", "Id"),
        CONSTRAINT "CK_Stores_PublicationStatus" CHECK ("PublicationStatus" = 0),
        CONSTRAINT "CK_Stores_Slug" CHECK ("Slug" ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length("Slug") BETWEEN 3 AND 63),
        CONSTRAINT "FK_Stores_Tenants_TenantId" FOREIGN KEY ("TenantId") REFERENCES "Tenants" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207201018_StoreCreation') THEN
    CREATE TABLE "StoreMembers" (
        "TenantId" uuid NOT NULL,
        "StoreId" uuid NOT NULL,
        "UserProfileId" uuid NOT NULL,
        "CanEditProducts" boolean NOT NULL,
        "CanApproveProducts" boolean NOT NULL,
        CONSTRAINT "PK_StoreMembers" PRIMARY KEY ("TenantId", "StoreId", "UserProfileId"),
        CONSTRAINT "FK_StoreMembers_Stores_TenantId_StoreId" FOREIGN KEY ("TenantId", "StoreId") REFERENCES "Stores" ("TenantId", "Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_StoreMembers_UserProfiles_UserProfileId" FOREIGN KEY ("UserProfileId") REFERENCES "UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207201018_StoreCreation') THEN
    CREATE INDEX "IX_StoreMembers_UserProfileId" ON "StoreMembers" ("UserProfileId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207201018_StoreCreation') THEN
    CREATE UNIQUE INDEX "IX_Stores_Slug" ON "Stores" ("Slug");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261207201018_StoreCreation') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261207201018_StoreCreation', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261208073035_StoreConfiguration') THEN
    CREATE TABLE "StoreConfigurations" (
        "TenantId" uuid NOT NULL,
        "StoreId" uuid NOT NULL,
        "Description" character varying(2000) NOT NULL,
        "BusinessCountry" character varying(2) NOT NULL,
        "DefaultCurrency" character varying(3) NOT NULL,
        "PreferredLanguage" character varying(3) NOT NULL,
        "DeliveryPolicy" character varying(4000) NOT NULL,
        "ReturnPolicy" character varying(4000) NOT NULL,
        "CancellationPolicy" character varying(4000) NOT NULL,
        "Revision" bigint NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_StoreConfigurations" PRIMARY KEY ("TenantId", "StoreId"),
        CONSTRAINT "CK_StoreConfigurations_Country" CHECK ("BusinessCountry" IN ('SG','MY','TH','ID','PH','VN','AU','GB','JP','US','CN','HK')),
        CONSTRAINT "CK_StoreConfigurations_Currency" CHECK ("DefaultCurrency" IN ('SGD','MYR','THB','IDR','PHP','VND','AUD','GBP','JPY','USD','EUR','CNY','HKD')),
        CONSTRAINT "CK_StoreConfigurations_Language" CHECK ("PreferredLanguage" IN ('en','ms','th','id','fil','vi','zh','ja')),
        CONSTRAINT "CK_StoreConfigurations_Revision" CHECK ("Revision" > 0),
        CONSTRAINT "FK_StoreConfigurations_Stores_TenantId_StoreId" FOREIGN KEY ("TenantId", "StoreId") REFERENCES "Stores" ("TenantId", "Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261208073035_StoreConfiguration') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261208073035_StoreConfiguration', '10.0.15');
    END IF;
END $EF$;
COMMIT;
