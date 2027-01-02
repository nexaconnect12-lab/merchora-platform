export function sequence(count=12){
  if(![12,24].includes(count))throw Error('Choose 12 or 24 views.');
  return Array(count).fill(null);
}
export const angle=(frames,index)=>index*360/frames.length;
export const complete=frames=>[12,24].includes(frames.length)&&frames.every(Boolean);
export const step=(frames,index,by)=>((index+by)%frames.length+frames.length)%frames.length;

export function place(frames,index,batch){
  if(!Number.isInteger(index)||index<0||!batch.length||index+batch.length>frames.length)
    throw Error('Choose fewer images or start at an earlier angle.');
  const next=frames.slice();
  if(batch.length>1&&next.slice(index,index+batch.length).some(Boolean))
    throw Error('Batch overlaps existing angles. Replace one view at a time.');
  next.splice(index,batch.length,...batch);
  const views=next.filter(Boolean);
  if(new Set(views.map(v=>v.preview)).size!==views.length)throw Error('Duplicate view. Rotate the product first.');
  if(views.some(v=>v.width!==views[0].width||v.height!==views[0].height))
    throw Error('Keep the same image dimensions and orientation for every angle.');
  return next;
}
