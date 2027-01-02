// Portrait coordinates use a 480 by 540 drawing, with the eye line at y=210.
export function portrait(id){
  switch(id){
    case 'oval':return {width:1,skin:'#cf8865',shade:'#a55441',hair:'#36262c',shirt:'#20575a',background:'#f3dfc8'};
    case 'broad':return {width:1.12,skin:'#884e37',shade:'#623328',hair:'#211e26',shirt:'#984630',background:'#d1e5dc'};
    case 'narrow':return {width:0.88,skin:'#efb891',shade:'#cb795a',hair:'#69382e',shirt:'#474669',background:'#e2dfef'};
    default:throw Error('Unknown portrait.');
  }
}

export function anchors(id,kind,{scale=100,dx=0,dy=0,rotation=0}={}){
  const {width}=portrait(id);
  if(![scale,dx,dy,rotation].every(Number.isFinite)||scale<60||scale>150||
     Math.abs(dx)>40||Math.abs(dy)>40||Math.abs(rotation)>30)throw Error('Invalid adjustment.');
  function at(x,y,w,pivot){
    return {x:240+x*width+dx,y:y+dy,width:w*width*scale/100,pivot,radians:rotation*Math.PI/180};
  }
  switch(kind){
    case 'glasses':return [at(0,210,220,0.5)];
    case 'earrings':return [-1,1].map(side=>at(side*119,266,32,0.07));
    case 'necklace':return [at(0,373,154,0)];
    default:throw Error('Unknown accessory.');
  }
}
