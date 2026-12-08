export interface StoreSummary { id: string; tenantId: string; name: string; slug: string; publicationStatus: string; createdAt: string; isConfigured: boolean; configurationRevision: number }
export interface StorePage { items: StoreSummary[]; nextAfterSlug: string | null }
export interface Dashboard { totalStores: number; configuredStores: number; unconfiguredStores: number }
