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
  let manual;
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
    demo();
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
