import {createRoot} from 'react-dom/client';
import {useState} from 'react';
import Scanner from '../app/stores/[tenantId]/[storeId]/studio/scanner';
import '../app/style.css';
import {bars} from './barcode-fixture.mjs';

const bits=bars('036000291452');
const label=document.createElement('canvas');
label.width=(bits.length+32)*6;
label.height=320;
const ctx=label.getContext('2d');
ctx.fillStyle='white';
ctx.fillRect(0,0,label.width,label.height);
ctx.fillStyle='black';
[...bits].forEach((bit,i)=>{if(bit==='1') ctx.fillRect((16+i)*6,20,6,280);});

function Fixture() {
  const [digits,setDigits]=useState('96385074');
  return <main className="studio">
    <h1>Scanner acceptance</h1>
    <p>Synthetic data only. Reload to reset.</p>
    <p>Editor <output>{digits}</output></p>
    <Scanner current={digits} locked={false} onUse={setDigits}/>
    <p>Test label · 036000291452</p>
    <a href={label.toDataURL()} download="studio-test.png">
      <img width="100%" src={label.toDataURL()} alt="Download test label"/>
    </a>
  </main>;
}
createRoot(document.getElementById('root')).render(<Fixture/>);
