# Data protection and operational boundaries

Shared user profiles can now persist internal GUID, identity issuer, subject and UTC creation time. Treat these as personal identity data. No email, display name, address, password or other contact attribute is persisted by this slice; authenticated account APIs expose only the caller's ID and creation time. Test identity records remain in disposable schemas/realms. The existing development database receives only the additive schema migration, with no real user provisioning or client enablement performed during implementation.

Purpose is linking authenticated public applications to one stable Merchora account without automatic business permissions. Define retention, account deletion/identity unlinking, backup deletion and access policies before actual customer onboarding or production collection. Avoid recreating profiles for deleted identities until deletion/reprovisioning semantics are deliberately defined. Evaluate Singapore PDPA and target-country requirements with appropriate review before release; no legal compliance claim is made.

Never log tokens, passwords, receipts, private notes or unnecessary personal information. Local framework logs are enabled; durable audit trails and redaction tests remain required. Private media needs ownership checks, signed access, content validation and retention rules before upload endpoints ship.

Take encrypted database and object-store backups; store keys separately. Restore to an isolated environment and verify row counts, permissions and original-asset checksums. No backup/restore exercise has been executed. Production RPO/RTO and deletion/backup retention must be agreed before launch.
