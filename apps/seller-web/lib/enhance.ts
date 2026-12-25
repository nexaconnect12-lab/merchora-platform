import type { Enhancement } from './photo-edit.ts';

export const neutral:Enhancement={brightness:0,contrast:0,saturation:0,sharpen:0};

// Tone first, then unsharp mask from a frozen copy. Never sample across an alpha edge.
export function enhance(data:Uint8ClampedArray,width:number,a:Enhancement){
  for(let i=0;i<data.length;i+=4){
    if(!data[i+3]) continue;
    const gray=Math.round((299*data[i]+587*data[i+1]+114*data[i+2])/1000);
    for(let j=i;j<i+3;j++){
      const c=data[j];
      data[j]=Math.round(128+a.brightness+((c-128)*100+(c-gray)*a.saturation)*(100+a.contrast)/10000);
    }
  }
  if(!a.sharpen) return;
  const src=data.slice(),stride=width*4;
  for(let i=stride;i<src.length-stride;i+=4){
    if(i%stride===0 || i%stride===stride-4 || src[i+3]!==255 || src[i-1]!==255 ||
      src[i+7]!==255 || src[i+3-stride]!==255 || src[i+3+stride]!==255) continue;
    for(let j=i;j<i+3;j++){
      const sum=src[j-4]+src[j+4]+src[j-stride]+src[j+stride];
      data[j]=Math.round(src[j]+(4*src[j]-sum)*a.sharpen/400);
    }
  }
}
