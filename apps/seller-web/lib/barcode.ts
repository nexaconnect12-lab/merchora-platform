import { BarcodeFormat, BinaryBitmap, DecodeHintType, HybridBinarizer, MultiFormatOneDReader, QRCodeReader, RGBLuminanceSource } from '@zxing/library';
import { sameGtin, validGtin } from './draft-facts.ts';

const supported = new Map([
  [BarcodeFormat.EAN_8, {name:'EAN-8',length:8}],
  [BarcodeFormat.UPC_A, {name:'UPC-A',length:12}],
  [BarcodeFormat.EAN_13, {name:'EAN-13',length:13}],
  [BarcodeFormat.ITF, {name:'ITF-14',length:14}]
]);
const hints = new Map([
  [DecodeHintType.POSSIBLE_FORMATS, [...supported.keys()]],
  [DecodeHintType.ALLOWED_LENGTHS, [14]]
]);

export type Candidate = {digits:string; format:string};

// Treat QR payloads as untrusted text. Never parse arbitrary URLs or forward raw data.
export function qrCandidate(payload:string):Candidate|null {
  if (payload.length>64 || /[^\x21-\x7e]/.test(payload)) return null;
  const path=/^https:\/\/id\.gs1\.org\/01\/([0-9]{14})$/.exec(payload);
  const digits=path?.[1] ?? payload;
  return validGtin(digits) ? {digits,format:path?'QR · GS1 GTIN':'QR · GTIN'} : null;
}

// Sample both axes and both directions. Never choose between different detected products.
export function decodeBarcode(image:Pick<ImageData,'width'|'height'|'data'>):Candidate|null {
  const {width,height,data} = image;
  if (width < 1 || height < 1 || width > 1920 || height > 1920 || data.length !== width*height*4) return null;
  const reader = new MultiFormatOneDReader(hints);
  let found:Candidate|null = null;
  for (const vertical of [false,true]) {
    const w = vertical ? height : width, h = vertical ? width : height;
    const gray = new Uint8ClampedArray(w*h);
    for (let y=0; y<h; y++) for (let x=0; x<w; x++) {
      const i = 4*(vertical ? x*width+y : y*width+x);
      gray[y*w+x] = (data[i]+2*data[i+1]+data[i+2]) >> 2;
    }
    const bitmap = new BinaryBitmap(new HybridBinarizer(new RGBLuminanceSource(gray,w,h)));
    if (!vertical) {
      let qr;
      try { qr=new QRCodeReader().decode(bitmap); } catch { /* No readable QR in this frame. */ }
      if (qr) {
        found=qrCandidate(qr.getText());
        if (!found) return null;
      }
    }
    for (let n=1; n<32; n++) {
      const y = Math.floor(n*h/32);
      let row;
      try { row = bitmap.getBlackRow(y,null!); } catch { continue; }
      for (let pass=0; pass<2; pass++) {
        if (pass) row.reverse();
        let result;
        try { result = reader.decodeRow(y,row,hints); } catch { continue; }
        const format = supported.get(result.getBarcodeFormat());
        const digits = result.getText();
        if (!format || digits.length !== format.length || !validGtin(digits)) continue;
        if (found && !sameGtin(found.digits,digits)) return null;
        found ??= {digits, format:format.name};
      }
    }
  }
  return found;
}
