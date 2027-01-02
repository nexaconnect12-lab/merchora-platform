'use client';

import { useEffect,useRef,useState } from 'react';
import { isolate } from '../../../../../../lib/cutout.ts';
import { foreground,risks,suggest,type Box } from '../../../../../../lib/framing.ts';
import { fitProfile,profiles } from '../../../../../../lib/photo-edit.ts';
import { enhance,neutral } from '../../../../../../lib/enhance.ts';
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

export default function PhotoEditor({src,edit,change,locked,onReady}:{
  onReady:(ready:Edit|undefined)=>void;
  src:string;edit?:Edit;change:(next:Edit)=>void;locked:boolean;
}) {
  const [photo,setPhoto]=useState<HTMLImageElement>();
  const [failed,setFailed]=useState(false);
  const [ratio,setRatio]=useState('original');
  const [percent,setPercent]=useState(100);
  const [empty,setEmpty]=useState(false);
  const [padding,setPadding]=useState(10);
  const [showSource,setShowSource]=useState(false);
  const [reviewed,setReviewed]=useState<Edit>();
  const [rendered,setRendered]=useState<Edit>();
  const [box,setBox]=useState<Box|null>(null);
  const source=useRef<HTMLCanvasElement>(null),result=useRef<HTMLCanvasElement>(null);
  const before=useRef<HTMLCanvasElement>(null);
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
      if (!overview && frame.format==='jpeg' && !frame.cutout && !frame.enhance) {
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
    if(edit.cutout || edit.enhance){
      const {width,height}=result.current;
      const ctx=result.current.getContext('2d')!;
      const image=ctx.getImageData(0,0,width,height);
      if(edit.cutout) blank=!isolate(image.data,width,height,edit.cutout);
      const fill=edit.cutout?.background ?? (edit.format==='jpeg'?'#ffffff':'transparent');
      function display(target:CanvasRenderingContext2D){
        target.putImageData(image,0,0);
        if(fill==='transparent') return;
        target.save();
        target.globalCompositeOperation='destination-over';
        target.fillStyle=fill;
        target.fillRect(0,0,width,height);
        target.restore();
      }
      if(before.current) display(before.current.getContext('2d')!);
      if(edit.enhance) enhance(image.data,width,edit.enhance);
      display(ctx);
    }
    setEmpty(blank);
    setRendered(edit);
  },[photo,edit]);

  useEffect(()=>{
    const canvas=source.current;
    if(!photo || !canvas || edit?.rotation===undefined) return;
    const {width,height}=canvas;
    const pixels=canvas.getContext('2d')!.getImageData(0,0,width,height);
    setBox(foreground(pixels.data,width,height,bounds({width:photo.naturalWidth,height:photo.naturalHeight},edit.rotation)));
  },[photo,edit?.rotation]);

  const warnings=photo && edit?risks(edit,bounds({width:photo.naturalWidth,height:photo.naturalHeight},edit.rotation),box):[];
  const ready=!empty && rendered===edit && (!warnings.length || reviewed===edit);
  useEffect(()=>onReady(ready?edit:undefined),[ready,edit,onReady]);

  if (failed) return <p role="alert">Photo unavailable. Check access and storage, then reload.</p>;
  if (!photo || !edit) return <p role="status">Loading photo…</p>;
  const size={width:photo.naturalWidth,height:photo.naturalHeight},b=bounds(size,edit.rotation);
  const out=output(edit);
  const proposal=box && suggest(edit,b,box,padding,ratio);
  const mask=edit.cutout;
  const tones=edit.enhance??neutral;
  const scale=Math.min(1,1024/Math.max(b.width,b.height));
  const custom=(next:Edit)=>{setRatio('custom');change(next);};
  const frame={left:100*edit.x/b.width+'%',top:100*edit.y/b.height+'%',
    width:100*edit.width/b.width+'%',height:100*edit.height/b.height+'%'};
  return <fieldset disabled={locked} className="photo-tools">
    <legend>Crop and rotate</legend>
    <div className="photo-stage" style={{maxWidth:Math.min(560,420*b.width/b.height)+'px'}}
      onPointerDown={event=>{
        if(locked || showSource || !event.isPrimary) return;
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
      {!showSource && <div className="photo-frame" style={frame}/>}
      {!showSource && box && <div aria-hidden="true" style={{position:'absolute',pointerEvents:'none',outline:'2px dashed #00dac0',
        left:100*box.x/b.width+'%',top:100*box.y/b.height+'%',width:100*box.width/b.width+'%',height:100*box.height/b.height+'%'}}/>}
    </div>
    <p className="help">Drag to move the frame or enter pixel coordinates. The full photo is {b.width} × {b.height} px.</p>
    <div className="photo-actions">
      <button type="button" className="secondary" aria-pressed={showSource}
        onClick={()=>setShowSource(!showSource)}>{showSource?'Show guides':'Hide guides'}</button>
      <button type="button" className="secondary" onClick={()=>custom(turn(edit,size,false))}>↶ Left</button>
      <button type="button" className="secondary" onClick={()=>custom(turn(edit,size,true))}>↷ Right</button>
      <button type="button" className="secondary" onClick={()=>{change(initial(size));setRatio('original');setPercent(100);setPadding(10);setShowSource(false);}}>Reset</button>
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
    <h3>Guided framing</h3>
    <p className="help" aria-live="polite">{!box?'No reliable outline. Frame manually and check all edges.':
      !proposal?'Padding or proportions do not fit. Reduce padding, choose Custom or adjust manually.':
      'Dashed outline shows the estimated product. Suggested crop '+proposal.width+' × '+proposal.height+' px. Centering is limited by photo edges.'}</p>
    <label>Padding per side · {padding}% of product length
      <input type="range" min="0" max="50" value={padding} onChange={e=>setPadding(+e.target.value)}/>
    </label>
    <button type="button" className="secondary" disabled={!proposal} onClick={()=>{
      if(proposal){
        setShowSource(false);
        change(proposal);
        const max=ratio==='custom'?b:preset(edit,b,ratio);
        setPercent(Math.round(100*proposal.width/max.width));
      }
    }}>Apply suggested crop</button>
    <p className="help">Apply again after changing padding. Drag or edit coordinates to override. Reset restores the source.</p>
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
      <label>Format<select value={edit.format} onChange={e=>{
        const format=e.target.value as Edit['format'];
        change({...edit,format,quality:format==='png'?null:edit.quality??90});
      }}>
        <option value="png">PNG</option><option value="jpeg" disabled={mask?.background==='transparent'}>JPEG</option><option value="webp">WebP</option>
      </select></label>
    </div>
    <h3>Marketplace output</h3>
    <label>Size preset
      <select value={profiles.find(p=>p.width===out.width && p.height===out.height)?.name??''}
        onChange={e=>{
          const profile=profiles.find(p=>p.name===e.target.value);
          if(!profile) return;
          const next=fitProfile(edit,profile);
          if(next){
            setRatio(profile.ratio);
            setPercent(Math.round(100*next.width/preset(edit,b,profile.ratio).width));
            setShowSource(false);
            change(next);
          }
        }}>
        <option value="" disabled>Custom dimensions</option>
        {profiles.map(p=><option key={p.name} value={p.name} disabled={!fitProfile(edit,p)}>
          {p.name} · {p.width} × {p.height}{!fitProfile(edit,p)?' · crop too small':''}
        </option>)}
      </select>
    </label>
    <p className="help">Presets center a crop inside your frame. Reset or enlarge it for larger sizes. No upscaling. Check the destination’s requirements separately.</p>
    {edit.format==='png'?<p>PNG · lossless compression</p>:
      <label>Compression quality · {edit.quality??90}
        <input type="range" min="40" max="95" value={edit.quality??90}
          onChange={e=>change({...edit,quality:+e.target.value})}/>
      </label>}
    <p className="help">Longest edge up to {limit(edit)} px. Lower quality trades detail for a smaller file. The preview is uncompressed. Check the saved version for final quality and file size (5 MB maximum).</p>
    <h3>Isolate product</h3>
    <label>Background
      <select value={!mask?'keep':mask.background==='transparent'?'transparent':'solid'} onChange={event=>{
        const mode=event.target.value;
        const format=mode==='transparent' && edit.format==='jpeg'?'png':edit.format;
        change({...edit,format,quality:format==='png'?null:edit.quality,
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
    <h3>Enhance photo</h3>
    <p className="help">Compare the product color and detail before saving. Adjustments apply to all visible pixels before adding a new background.</p>
    {([['brightness','Brightness',-50,50],['contrast','Contrast',-50,50],
      ['saturation','Saturation',-100,50],['sharpen','Sharpening',0,100]] as const).map(([key,title,min,max])=>
      <label key={key}>{title} · {tones[key]}
        <input type="range" min={min} max={max} value={tones[key]} onChange={e=>{
          const next={...tones,[key]:+e.target.value};
          change({...edit,enhance:Object.values(next).some(Boolean)?next:null});
        }}/>
      </label>)}
    <button type="button" className="secondary" disabled={!edit.enhance}
      onClick={()=>change({...edit,enhance:null})}>Reset enhancements</button>
    <h3>Output preview</h3>
    <div className={edit.enhance?'photo-grid':''}>
      {edit.enhance && <div>Before
        <canvas className="photo-result" aria-label="Before enhancement" ref={before} width={out.width} height={out.height}/>
      </div>}
      <div>{edit.enhance && 'After'}
        <canvas className="photo-result" aria-label="Edited photo" ref={result} width={out.width} height={out.height}/>
      </div>
    </div>
    <p aria-live="polite">{out.width} × {out.height} px · {edit.rotation}° · {edit.format.toUpperCase()}</p>
    {!!warnings.length && <section>
      <h3>Protect product details</h3>
      <ul aria-live="polite">{warnings.map(message=><li key={message}>{message}</li>)}</ul>
      <p>Compare the preview with the full photo above. Check colors, logos, texture, stitching, labels and watermarks. Reset if anything is missing or misleading.</p>
      <button type="button" className="secondary" disabled={empty || rendered!==edit || reviewed===edit}
        onClick={()=>setReviewed(edit)}>{reviewed===edit?'Details checked':'I checked product details'}</button>
    </section>}
  </fieldset>;
}
