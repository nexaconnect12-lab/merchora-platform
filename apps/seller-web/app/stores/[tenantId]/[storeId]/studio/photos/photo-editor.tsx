'use client';

import { useEffect,useRef,useState } from 'react';
import { isolate } from '../../../../../../lib/cutout.ts';
import { bounds,clamp,crop,initial,limit,output,position,preset,turn,type Edit } from '../../../../../../lib/photo-edit.ts';

function Pixels({title,value,max,update,min=1}:{title:string;value:number;max:number;min?:number;update:(v:number)=>void}) {
  const [text,setText]=useState(String(value));
  useEffect(()=>setText(String(value)),[value]);
  return <label>{title}
    <input type="number" inputMode="numeric" min={min} max={max} value={text}
      onChange={e=>{const v=e.target.value;setText(v);if(v && Number.isInteger(+v) && +v>=min && +v<=max) update(+v);}}
      onBlur={()=>{const v=text?clamp(+text,min,max):value;setText(String(v));update(v);}}/>
  </label>;
}

export default function PhotoEditor({src,edit,change,locked,onEmpty}:{
  onEmpty:(empty:boolean)=>void;
  src:string;edit?:Edit;change:(next:Edit)=>void;locked:boolean;
}) {
  const [photo,setPhoto]=useState<HTMLImageElement>();
  const [failed,setFailed]=useState(false);
  const [ratio,setRatio]=useState('original');
  const [percent,setPercent]=useState(100);
  const [empty,setEmpty]=useState(false);
  const source=useRef<HTMLCanvasElement>(null),result=useRef<HTMLCanvasElement>(null);
  const drag=useRef<{x:number;y:number;left:number;top:number;id:number}|null>(null);

  useEffect(()=>{
    const img=new Image();
    img.onload=()=>{
      const size={width:img.naturalWidth,height:img.naturalHeight};
      setPhoto(img);
      change(initial(size));
    };
    img.onerror=()=>setFailed(true);
    img.src=src;
    return ()=>{img.onload=null;img.onerror=null;};
  },[src,change]);

  useEffect(()=>{
    if (!photo || !edit || !source.current || !result.current) return;
    const b=bounds({width:photo.naturalWidth,height:photo.naturalHeight},edit.rotation);
    function paint(canvas:HTMLCanvasElement,frame:Edit,overview:boolean,img:HTMLImageElement) {
      const ctx=canvas.getContext('2d')!;
      ctx.save();
      ctx.clearRect(0,0,canvas.width,canvas.height);
      if (!overview && frame.format==='jpeg' && !frame.cutout) {
        ctx.fillStyle='white';
        ctx.fillRect(0,0,canvas.width,canvas.height);
      }
      ctx.scale(canvas.width/(overview?b.width:frame.width),canvas.height/(overview?b.height:frame.height));
      if (!overview) ctx.translate(-frame.x,-frame.y);
      ctx.translate(b.width/2,b.height/2);
      ctx.rotate(frame.rotation*Math.PI/180);
      ctx.drawImage(img,-img.naturalWidth/2,-img.naturalHeight/2);
      ctx.restore();
    }
    paint(source.current,edit,true,photo);
    paint(result.current,edit,false,photo);
    let blank=false;
    if(edit.cutout){
      const {width,height}=result.current;
      const ctx=result.current.getContext('2d')!;
      const image=ctx.getImageData(0,0,width,height);
      blank=!isolate(image.data,width,height,edit.cutout);
      ctx.putImageData(image,0,0);
      if(edit.cutout.background!=='transparent'){
        ctx.save();
        ctx.globalCompositeOperation='destination-over';
        ctx.fillStyle=edit.cutout.background;
        ctx.fillRect(0,0,width,height);
        ctx.restore();
      }
    }
    setEmpty(blank);
    onEmpty(blank);
  },[photo,edit,onEmpty]);

  if (failed) return <p role="alert">Photo unavailable. Check access and storage, then reload.</p>;
  if (!photo || !edit) return <p role="status">Loading photo…</p>;
  const size={width:photo.naturalWidth,height:photo.naturalHeight},b=bounds(size,edit.rotation);
  const out=output(edit);
  const mask=edit.cutout;
  const scale=Math.min(1,1024/Math.max(b.width,b.height));
  const custom=(next:Edit)=>{setRatio('custom');change(next);};
  const frame={left:100*edit.x/b.width+'%',top:100*edit.y/b.height+'%',
    width:100*edit.width/b.width+'%',height:100*edit.height/b.height+'%'};
  return <fieldset disabled={locked} className="photo-tools">
    <legend>Crop and rotate</legend>
    <div className="photo-stage" style={{maxWidth:Math.min(560,420*b.width/b.height)+'px'}}
      onPointerDown={event=>{
        if(locked || !event.isPrimary) return;
        event.currentTarget.setPointerCapture(event.pointerId);
        drag.current={id:event.pointerId,x:event.clientX,y:event.clientY,left:edit.x,top:edit.y};
      }}
      onLostPointerCapture={()=>{drag.current=null;}}
      onPointerMove={event=>{
        const d=drag.current;
        if(locked || !d || d.id!==event.pointerId) return;
        const rect=event.currentTarget.getBoundingClientRect();
        change(position(edit,b,d.left+(event.clientX-d.x)*b.width/rect.width,d.top+(event.clientY-d.y)*b.height/rect.height));
      }}>
      <canvas ref={source} aria-label="Crop area" width={Math.max(1,Math.round(b.width*scale))} height={Math.max(1,Math.round(b.height*scale))}/>
      <div className="photo-frame" style={frame}/>
    </div>
    <p className="help">Drag to move the frame or enter pixel coordinates. The full photo is {b.width} × {b.height} px.</p>
    <div className="photo-actions">
      <button type="button" className="secondary" onClick={()=>custom(turn(edit,size,false))}>↶ Left</button>
      <button type="button" className="secondary" onClick={()=>custom(turn(edit,size,true))}>↷ Right</button>
      <button type="button" className="secondary" onClick={()=>{change(initial(size));setRatio('original');setPercent(100);}}>Reset</button>
    </div>
    <label>Aspect ratio
      <select value={ratio} onChange={e=>{
        const value=e.target.value;setRatio(value);setPercent(100);
        if(value!=='custom') change(preset(edit,b,value));
      }}>
        <option value="original">Original proportions</option>
        {['1:1','4:5','3:4','4:3','16:9','9:16'].map(r=><option key={r}>{r}</option>)}
        <option value="custom">Custom</option>
      </select>
    </label>
    {ratio!=='custom' && <label>Crop size · {percent}%
      <input type="range" min="5" max="100" value={percent} onChange={e=>{
        const p=+e.target.value;setPercent(p);change(preset(edit,b,ratio,p));
      }}/>
    </label>}
    <div className="photo-grid">
      <Pixels title="Crop width" value={edit.width} max={b.width} update={v=>{if(v!==edit.width)custom(crop(edit,b,v,edit.height));}}/>
      <Pixels title="Crop height" value={edit.height} max={b.height} update={v=>{if(v!==edit.height)custom(crop(edit,b,edit.width,v));}}/>
      <Pixels title="Left offset" min={0} value={edit.x} max={b.width-edit.width} update={v=>change(position(edit,b,v,edit.y))}/>
      <Pixels title="Top offset" min={0} value={edit.y} max={b.height-edit.height} update={v=>change(position(edit,b,edit.x,v))}/>
      <Pixels title="Longest edge" value={edit.longEdge} max={limit(edit)} update={v=>change({...edit,longEdge:v})}/>
      <label>Format<select value={edit.format} onChange={e=>change({...edit,format:e.target.value as Edit['format']})}>
        <option value="png">PNG</option><option value="jpeg" disabled={mask?.background==='transparent'}>JPEG</option><option value="webp">WebP</option>
      </select></label>
    </div>
    <p className="help">Longest edge up to {limit(edit)} px. Compression is applied on save.</p>
    <h3>Isolate product</h3>
    <label>Background
      <select value={!mask?'keep':mask.background==='transparent'?'transparent':'solid'} onChange={event=>{
        const mode=event.target.value;
        change({...edit,format:mode==='transparent' && edit.format==='jpeg'?'png':edit.format,
          cutout:mode==='keep'?null:{corner:mask?.corner??0,tolerance:mask?.tolerance??32,
            background:mode==='transparent'?'transparent':'#ffffff'}});
      }}>
        <option value="keep">Keep original</option>
        <option value="transparent">Transparent · PNG or WebP</option>
        <option value="solid">Solid color</option>
      </select>
    </label>
    {mask && <>
      <p className="help">Choose a corner showing the backdrop. Similar colors connected to the edges disappear. Works best on plain backgrounds. Check product edges before saving.</p>
      <div className="photo-grid">
        <label>Sample corner<select value={mask.corner} onChange={e=>change({...edit,cutout:{...mask,corner:+e.target.value}})}>
          {['Top left','Top right','Bottom left','Bottom right'].map((name,i)=><option key={name} value={i}>{name}</option>)}
        </select></label>
        {mask.background!=='transparent' && <label>Background color<input type="color" value={mask.background}
          onChange={e=>change({...edit,cutout:{...mask,background:e.target.value}})}/></label>}
      </div>
      <label>Color tolerance · {mask.tolerance}<input type="range" min="0" max="160" value={mask.tolerance}
        onChange={e=>change({...edit,cutout:{...mask,tolerance:+e.target.value}})}/></label>
      {empty && <p role="alert">No foreground remains. Reduce tolerance, change the crop or keep the original background.</p>}
    </>}
    <h3>Output preview</h3>
    <canvas className="photo-result" aria-label="Edited photo" ref={result} width={out.width} height={out.height}/>
    <p aria-live="polite">{out.width} × {out.height} px · {edit.rotation}° · {edit.format.toUpperCase()}</p>
  </fieldset>;
}
