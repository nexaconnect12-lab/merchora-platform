import {locate} from './marker.mjs';
import {drawModel} from './reconstruct.mjs';

export function setupAR(getMesh){
  const $=id=>document.getElementById(id);
  const dialog=$('ar'),scene=$('scene'),ctx=scene.getContext('2d');
  const sprite=document.createElement('canvas');
  sprite.width=sprite.height=512;
  const sample=document.createElement('canvas');
  sample.width=160;
  sample.height=120;
  const scan=sample.getContext('2d',{willReadFrequently:true});
  const video=document.createElement('video');
  video.muted=true;
  video.playsInline=true;
  let manual,session=0,raf=0,starting=false;
  function stop(message='Generated tabletop'){
    session++;
    starting=false;
    cancelAnimationFrame(raf);
    const stream=video.srcObject;
    video.pause();
    video.srcObject=null;
    stream?.getTracks().forEach(track=>track.stop());
    $('videoAR').textContent='Start camera';
    $('source').textContent=message;
    $('demoLabel').hidden=false;
    if(dialog.open)render();
  }
  $('videoAR').onclick=async()=>{
    if(starting||video.srcObject)return stop();
    const token=++session;
    starting=true;
    $('videoAR').textContent='Cancel camera';
    $('source').textContent='Waiting for camera permission';
    try{
      const stream=await navigator.mediaDevices.getUserMedia({
        audio:false,video:{facingMode:{ideal:'environment'}}
      });
      if(token!==session||!dialog.open||document.hidden){
        stream.getTracks().forEach(track=>track.stop());
        return;
      }
      video.srcObject=stream;
      const track=stream.getVideoTracks()[0];
      const lost=()=>{if(token===session)stop('Camera interrupted · Generated tabletop');};
      track.onended=track.onmute=lost;
      if(track.readyState!=='live')return lost();
      await video.play();
      if(token!==session)return;
      starting=false;
      $('videoAR').textContent='Stop camera';
      $('source').textContent='Camera active · Local preview';
      $('demoLabel').hidden=true;
      function tick(){
        if(token!==session||!dialog.open)return;
        if(track.readyState!=='live'||video.readyState<2)return lost();
        render();
        raf=requestAnimationFrame(tick);
      }
      tick();
    }catch{
      if(token===session)stop('Camera unavailable or denied · Generated tabletop');
    }
  };
  document.addEventListener('visibilitychange',()=>{if(document.hidden)stop();});
  window.addEventListener('pagehide',()=>stop());
  function demo(){
    const offset=Number($('offset').value);
    ctx.fillStyle='#e0e6dc';
    ctx.fillRect(0,0,640,480);
    ctx.fillStyle='#d5b794';
    ctx.fillRect(0,168,640,312);
    ctx.fillStyle='#fffaf0';
    ctx.fillRect(144+offset,204,352,180);
    ctx.fillStyle='#ff00ff';
    ctx.fillRect(208+offset,276,32,32);
    ctx.fillStyle='#00ffff';
    ctx.fillRect(400+offset,276,32,32);
  }
  function render(){
    if(video.srcObject&&!starting&&video.videoWidth){
      const scale=Math.max(640/video.videoWidth,480/video.videoHeight);
      const w=video.videoWidth*scale,h=video.videoHeight*scale;
      ctx.drawImage(video,(640-w)/2,(480-h)/2,w,h);
    }else demo();
    const tracking=$('placement').value==='track';
    let pose=manual;
    if(tracking){
      scan.drawImage(scene,0,0,160,120);
      pose=locate(scan.getImageData(0,0,160,120));
    }
    const status=tracking?(pose?'Markers locked':'Find both markers'):'Tap or drag to place';
    if($('tracking').textContent!==status)$('tracking').textContent=status;
    if(!pose)return;
    ctx.save();
    ctx.translate(pose.x*640,pose.y*480);
    ctx.rotate(pose.roll);
    const side=pose.span*640*Number($('zoom').value)/50;
    ctx.drawImage(sprite,-side/2,-side/2,side,side);
    ctx.restore();
  }
  function redraw(){
    drawModel(sprite,getMesh(),Number($('turnAR').value),Number($('tilt').value),true);
    render();
  }
  function reset(){
    manual={x:0.5,y:0.5,roll:0,span:0.3};
    $('placement').value='track';
    $('zoom').value=100;
    $('turnAR').value=$('yaw').value;
    $('offset').value=0;
    redraw();
  }
  $('openAR').onclick=()=>{
    if(!getMesh())return;
    reset();
    dialog.showModal();
  };
  $('turnAR').oninput=redraw;
  $('zoom').oninput=$('offset').oninput=$('placement').onchange=render;
  $('resetAR').onclick=reset;
  $('closeAR').onclick=()=>dialog.close();
  dialog.onclose=()=>{
    stop();
    ctx.clearRect(0,0,640,480);
    scan.clearRect(0,0,160,120);
    sprite.getContext('2d').clearRect(0,0,512,512);
  };
  function place(event){
    if($('placement').value!=='manual')return;
    const bounds=scene.getBoundingClientRect();
    const clamp=n=>Math.max(0,Math.min(1,n));
    manual.x=clamp((event.clientX-bounds.left)/bounds.width);
    manual.y=clamp((event.clientY-bounds.top)/bounds.height);
    render();
  }
  scene.onpointerdown=e=>{scene.setPointerCapture(e.pointerId);place(e);};
  scene.onpointermove=e=>{if(scene.hasPointerCapture(e.pointerId))place(e);};
}
