export interface StoreSummary { id: string; tenantId: string; name: string; slug: string; publicationStatus: string; createdAt: string; isConfigured: boolean; configurationRevision: number }
export interface StorePage { items: StoreSummary[]; nextAfterSlug: string | null }
export interface Dashboard { totalStores: number; configuredStores: number; unconfiguredStores: number }
export interface SellerProfile { sellerProfileId: string; tenantId: string; businessName: string; verificationStatus: string; createdAt: string }
export interface StoreConfiguration { tenantId:string; storeId:string; description:string; businessCountry:string; defaultCurrency:string; preferredLanguage:string; deliveryPolicy:string; returnPolicy:string; cancellationPolicy:string; revision:number; updatedAt:string|null }
