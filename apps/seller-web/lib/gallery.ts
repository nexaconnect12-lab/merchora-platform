export type GalleryFilters = {
  search:string;
  order:'nameAsc'|'nameDesc';
  confirmed:boolean|null;
  hasPreview:boolean|null;
};

export const defaults:GalleryFilters = {search:'',order:'nameAsc',confirmed:null,hasPreview:null};

export function galleryQuery(page:number, filters:GalleryFilters) {
  if (!filters || !Number.isSafeInteger(page) || page < 1 || page > Math.floor(2147483647 / 12))
    throw new Error('Invalid gallery page.');
  const {search,order,confirmed,hasPreview} = filters;
  if (typeof search !== 'string' || search.length > 120 || /[\x00-\x1f\x7f-\x9f]/.test(search) ||
      (order !== 'nameAsc' && order !== 'nameDesc') ||
      (confirmed !== null && typeof confirmed !== 'boolean') ||
      (hasPreview !== null && typeof hasPreview !== 'boolean')) throw new Error('Invalid gallery filters.');
  return {page,search:search.trim(),order,confirmed,hasPreview};
}
