export type Cutout = {background:string;corner:number;tolerance:number};
export type Enhancement={brightness:number;contrast:number;saturation:number;sharpen:number};
export type Edit = {x:number;y:number;width:number;height:number;rotation:number;longEdge:number;format:'png'|'jpeg'|'webp';quality?:number|null;cutout?:Cutout|null;enhance?:Enhancement|null};
export type Size = {width:number;height:number};

export const profiles=[
  {name:'Square listing',width:1024,height:1024,ratio:'1:1'},
  {name:'Portrait listing',width:800,height:1000,ratio:'4:5'},
  {name:'Landscape listing',width:960,height:720,ratio:'4:3'},
  {name:'Compact listing',width:640,height:640,ratio:'1:1'},
  {name:'Grid tile',width:256,height:256,ratio:'1:1'}
] as const;

// Fit inside the current crop so a preset cannot bring discarded content back.
export function fitProfile(edit:Edit,profile:typeof profiles[number]):Edit|null {
  if(edit.width<profile.width || edit.height<profile.height) return null;
  const [a,b]=profile.ratio.split(':').map(Number);
  const n=Math.floor(Math.min(edit.width/a,edit.height/b));
  const width=n*a,height=n*b;
  return {...edit,x:edit.x+Math.floor((edit.width-width)/2),y:edit.y+Math.floor((edit.height-height)/2),
    width,height,longEdge:Math.max(profile.width,profile.height)};
}

export function validEdit(e:Edit) {
  if (!e || typeof e!=='object' || Object.keys(e).length!==7+Number('cutout' in e)+Number('enhance' in e)+Number('quality' in e)) return false;
  if(e.quality!=null && (e.format==='png' || !Number.isInteger(e.quality) || e.quality<40 || e.quality>95)) return false;
  const a=e.enhance;
  if(a!=null && (typeof a!=='object' || Object.keys(a).length!==4 ||
    ![a.brightness,a.contrast,a.saturation,a.sharpen].every(Number.isInteger) ||
    Math.abs(a.brightness)>50 || Math.abs(a.contrast)>50 || a.saturation< -100 || a.saturation>50 ||
    a.sharpen<0 || a.sharpen>100)) return false;
  const m=e.cutout;
  if (m!=null && (typeof m!=='object' || Object.keys(m).length!==3 ||
    !Number.isInteger(m.corner) || m.corner<0 || m.corner>3 ||
    !Number.isInteger(m.tolerance) || m.tolerance<0 || m.tolerance>160 ||
    typeof m.background!=='string' || (m.background==='transparent'?e.format==='jpeg':!/^#[a-f0-9]{6}$/i.test(m.background)))) return false;
  return [e.x,e.y,e.width,e.height,e.rotation,e.longEdge].every(Number.isInteger) &&
    e.x>=0 && e.y>=0 && e.width>0 && e.height>0 && e.x+e.width<=8192 && e.y+e.height<=8192 &&
    [0,90,180,270].includes(e.rotation) && e.longEdge>0 && e.longEdge<=limit(e) &&
    ['png','jpeg','webp'].includes(e.format);
}

export const limit=({width,height}:Size)=>Math.min(1024,Math.max(width,height));
export const clamp=(v:number,min:number,max:number)=>Math.max(min,Math.min(max,Math.round(v)));
export function initial(size:Size):Edit {
  return {...size,x:0,y:0,rotation:0,format:'png',longEdge:limit(size)};
}
export function bounds(size:Size,rotation:number) {
  return rotation%180 ? {width:size.height,height:size.width} : size;
}
export function output(e:Edit) {
  const scale=e.longEdge/Math.max(e.width,e.height);
  return {width:Math.max(1,Math.round(e.width*scale)),height:Math.max(1,Math.round(e.height*scale))};
}
export function turn(e:Edit,size:Size,right:boolean):Edit {
  const b=bounds(size,e.rotation);
  return {...e,rotation:(e.rotation+(right?90:270))%360,width:e.height,height:e.width,
    x:right?b.height-e.y-e.height:e.y,y:right?e.x:b.width-e.x-e.width};
}
export function position(e:Edit,b:Size,x:number,y:number):Edit {
  return {...e,x:clamp(x,0,b.width-e.width),y:clamp(y,0,b.height-e.height)};
}
export function crop(e:Edit,b:Size,width:number,height:number):Edit {
  const size={width:clamp(width,1,b.width),height:clamp(height,1,b.height)};
  const longEdge=e.longEdge===limit(e)?limit(size):Math.min(e.longEdge,limit(size));
  return position({...e,...size,longEdge},b,e.x+(e.width-size.width)/2,e.y+(e.height-size.height)/2);
}
export function preset(e:Edit,b:Size,ratio:string,percent=100):Edit {
  const [a,c]=ratio==='original'?[b.width,b.height]:ratio.split(':').map(Number);
  const factor=Math.min(b.width/a,b.height/c)*percent/100;
  const count=ratio==='original'||factor<1 ? factor : Math.floor(factor);
  return crop(e,b,a*count,c*count);
}
