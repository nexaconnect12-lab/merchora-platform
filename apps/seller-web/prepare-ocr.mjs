import {mkdir,copyFile} from 'node:fs/promises';

// Ship only the offline English LSTM model and the portable WebAssembly build.
const dir='public/label-ocr';
await mkdir(dir,{recursive:true});
for (const path of [
  'tesseract.js/dist/worker.min.js',
  'tesseract.js/dist/worker.min.js.LICENSE.txt',
  'tesseract.js-core/tesseract-core-lstm.wasm.js',
  '@tesseract.js-data/eng/4.0.0_best_int/eng.traineddata.gz'
]) await copyFile('node_modules/'+path,dir+'/'+path.split('/').at(-1));
await copyFile('node_modules/tesseract.js-core/LICENSE',dir+'/LICENSE.txt');
