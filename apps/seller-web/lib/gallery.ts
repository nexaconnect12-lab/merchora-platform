export const selectionLimit = 48;
export type DraftReference = {id:string; revision:number};

export function reviewQuery(items:DraftReference[]) {
  const ids = new Set<string>();
  if (!Array.isArray(items) || !items.length || items.length > selectionLimit) throw new Error('Invalid selection.');
  return {items:items.map(item=>{
    if (!item || typeof item.id !== 'string' || !/^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/.test(item.id) ||
        ids.has(item.id) || !Number.isSafeInteger(item.revision) || item.revision < 1 || item.revision > 2147483647)
      throw new Error('Invalid selection.');
    ids.add(item.id);
    return {id:item.id,revision:item.revision};
  })};
}

export type GalleryFilters = {
  search:string;
  order:'nameAsc'|'nameDesc';
  confirmed:boolean|null;
  hasPreview:boolean|null;
  ready:boolean|null;
};

export const defaults:GalleryFilters = {search:'',order:'nameAsc',confirmed:null,hasPreview:null,ready:null};

export function galleryQuery(page:number, filters:GalleryFilters) {
  if (!filters || !Number.isSafeInteger(page) || page < 1 || page > Math.floor(2147483647 / 12))
    throw new Error('Invalid gallery page.');
  const {search,order,confirmed,hasPreview,ready} = filters;
  if (typeof search !== 'string' || search.length > 120 || /[\x00-\x1f\x7f-\x9f]/.test(search) ||
      (order !== 'nameAsc' && order !== 'nameDesc') ||
      (confirmed !== null && typeof confirmed !== 'boolean') ||
      (ready !== null && typeof ready !== 'boolean') ||
      (hasPreview !== null && typeof hasPreview !== 'boolean')) throw new Error('Invalid gallery filters.');
  return {page,search:search.trim(),order,confirmed,hasPreview,ready};
}
