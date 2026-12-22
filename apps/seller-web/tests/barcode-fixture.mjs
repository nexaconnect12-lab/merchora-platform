// Synthetic, checksum-independent patterns to exercise actual image decoding.
export function bars(code) {
  if (code.length === 14) {
    const widths = ['11331','31113','13113','33111','11313','31311','13311','11133','31131','13131'];
    let bits = '1010';
    for (let i=0;i<14;i+=2) for (let j=0;j<5;j++)
      bits += '1'.repeat(Number(widths[code[i]][j]))+'0'.repeat(Number(widths[code[i+1]][j]));
    return bits+'11101';
  }
  const left = ['0001101','0011001','0010011','0111101','0100011','0110001','0101111','0111011','0110111','0001011'];
  const reverse = bits => [...bits].map(b=>b==='0'?'1':'0').join('');
  const parity = ['LLLLLL','LLGLGG','LLGGLG','LLGGGL','LGLLGG','LGGLLG','LGGGLL','LGLGLG','LGLGGL','LGGLGL'];
  const pattern = code.length === 8 ? 'LLLL' : parity[code.length === 12 ? 0 : code[0]];
  const digits = code.slice(-2*pattern.length);
  return '101'+[...pattern].map((p,i)=>p==='L'?left[digits[i]]:[...reverse(left[digits[i]])].reverse().join('')).join('')+
    '01010'+[...digits.slice(pattern.length)].map(d=>reverse(left[d])).join('')+'101';
}
