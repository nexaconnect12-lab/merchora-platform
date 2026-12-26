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

export const stages = {
  mediaStatus:{title:'Capture',options:{none:'No capture',preview:'Preview only',photos:'Private photos'}},
  transferStatus:{title:'Transfer',options:{none:'No upload',partial:'Resume on device',pending:'Delivery pending',original:'Original unconfirmed',stored:'Stored'}},
  recognitionStatus:{title:'Recognition',options:{none:'No result',evidence:'Evidence saved',matched:'Mock match',unknown:'No match',conflict:'Conflict',error:'Failed'}},
  reviewStatus:{title:'Seller review',options:{missing:'Missing details',confirm:'Needs confirmation',complete:'Complete'}},
  processingStatus:{title:'Photo processing',options:{none:'No version',processed:'Sized or cropped',isolated:'Background edited',enhanced:'Enhanced',restored:'Restored'}},
  approvalStatus:{title:'Photo approval',options:{none:'No version',pending:'Awaiting approval',prior:'Earlier only',approved:'Latest approved'}}
} as const;
export type Stage=keyof typeof stages;
export const keys=Object.keys(stages) as Stage[];
export type Statuses={[K in Stage]:keyof (typeof stages)[K]['options']};
export type GalleryFilters = Record<Stage,string|null> & {
  search:string;
  order:'nameAsc'|'nameDesc';
  confirmed:boolean|null;
  hasPreview:boolean|null;
  ready:boolean|null;
};

export const defaults:GalleryFilters = {search:'',order:'nameAsc',confirmed:null,hasPreview:null,ready:null,mediaStatus:null,transferStatus:null,recognitionStatus:null,reviewStatus:null,processingStatus:null,approvalStatus:null};

export function galleryQuery(page:number, filters:GalleryFilters) {
  if (!filters || !Number.isSafeInteger(page) || page < 1 || page > Math.floor(2147483647 / 12))
    throw new Error('Invalid gallery page.');
  const {search,order,confirmed,hasPreview,ready} = filters;
  if (typeof search !== 'string' || search.length > 120 || /[\x00-\x1f\x7f-\x9f]/.test(search) ||
      (order !== 'nameAsc' && order !== 'nameDesc') ||
      (confirmed !== null && typeof confirmed !== 'boolean') ||
      (ready !== null && typeof ready !== 'boolean') ||
      (hasPreview !== null && typeof hasPreview !== 'boolean')) throw new Error('Invalid gallery filters.');
  for(const k of keys) {
    const v=filters[k];
    if(v!==null && (typeof v!=='string' || !Object.hasOwn(stages[k].options,v))) throw Error('Invalid status.');
  }
  const {mediaStatus,transferStatus,recognitionStatus,reviewStatus,processingStatus,approvalStatus}=filters;
  return {page,search:search.trim(),order,confirmed,hasPreview,ready,mediaStatus,transferStatus,recognitionStatus,reviewStatus,processingStatus,approvalStatus};
}
