import {isolate} from './cutout.ts';
import {crop,position,type Size,type Edit} from './photo-edit.ts';

export type Box=Size & {x:number;y:number};

// Work only on the bounded, rotated overview. Never apply the analysis mask to output.
export function foreground(data:Uint8ClampedArray,w:number,h:number,full:Size):Box|null {
  if(w<8 || h<8 || w>1024 || h>1024 || data.length!==4*w*h) return null;
  const mask=(tolerance:number)=>{
    const pixels=data.slice();
    isolate(pixels,w,h,{corner:0,tolerance,background:'transparent'});
    return pixels;
  };
  const fine=mask(5),strong=mask(32);
  let left=w,right=-1,top=h,bottom=-1,count=0,stable=0,start=0;
  for(let i=0;i<w*h;i++){
    if(!fine[4*i+3]) continue;
    const x=i%w,y=Math.floor(i/w);
    if(!x || !y || x===w-1 || y===h-1) return null;
    left=Math.min(left,x);right=Math.max(right,x);
    top=Math.min(top,y);bottom=Math.max(bottom,y);
    if(strong[4*i+3]) stable++;
    start=i;count++;
  }
  if(count<w*h*0.01 || count>w*h*0.9 || stable<count*0.9) return null;
  // A separate mark might be a logo, watermark or another product. Never discard it.
  const queue=new Uint32Array(count);
  let end=0;
  function visit(i:number){
    if(!fine[4*i+3]) return;
    fine[4*i+3]=0;
    queue[end++]=i;
  }
  visit(start);
  for(let n=0;n<end;n++){
    const i=queue[n];
    visit(i-1);visit(i+1);visit(i-w);visit(i+w);
  }
  if(end!==count) return null;
  const x=Math.floor(left*full.width/w),y=Math.floor(top*full.height/h);
  return {x,y,width:Math.ceil((right+1)*full.width/w)-x,height:Math.ceil((bottom+1)*full.height/h)-y};
}

export function contains(frame:Box,box:Box){
  return frame.x<=box.x && frame.y<=box.y &&
    frame.x+frame.width>=box.x+box.width && frame.y+frame.height>=box.y+box.height;
}

export function suggest(edit:Edit,b:Size,box:Box,padding:number,ratio:string){
  const margin=Math.ceil(Math.max(box.width,box.height)*padding/100);
  let width=box.width+2*margin,height=box.height+2*margin;
  if(ratio!=='custom'){
    const [a,c]=ratio==='original'?[b.width,b.height]:ratio.split(':').map(Number);
    const factor=Math.max(width/a,height/c);
    const multiple=ratio==='original'?factor:Math.ceil(factor);
    width=Math.max(width,Math.round(a*multiple));
    height=Math.max(height,Math.round(c*multiple));
  }
  if(width>b.width || height>b.height || box.x<margin || box.y<margin ||
    box.x+box.width+margin>b.width || box.y+box.height+margin>b.height) return null;
  const next=position(crop(edit,b,width,height),b,box.x+(box.width-width)/2,box.y+(box.height-height)/2);
  return next;
}

export function risks(edit:Edit,b:Size,box:Box|null){
  const messages:string[]=[];
  if(edit.width<b.width || edit.height<b.height){
    if(!box) messages.push('Uncertain outline. Check every cropped edge manually.');
    else if(!contains(edit,box)) messages.push('This crop cuts into the detected product.');
    messages.push('Check that the crop keeps all marks, text and watermarks.');
  }
  if(edit.cutout) messages.push('Isolation can erase edges, stitching or logos that match the backdrop.');
  if(edit.enhance) messages.push('Enhancement can change product colors and texture.');
  if(edit.longEdge<Math.max(edit.width,edit.height) || edit.format!=='png')
    messages.push('Resizing or compression can soften fine print and identifying details.');
  return messages;
}
