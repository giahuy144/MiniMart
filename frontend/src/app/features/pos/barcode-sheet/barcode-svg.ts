const EAN13_PARITY = [
  'LLLLLL',
  'LLGLGG',
  'LLGGLG',
  'LLGGGL',
  'LGLLGG',
  'LGGLLG',
  'LGGGLL',
  'LGLGLG',
  'LGLGGL',
  'LGGLGL',
];

const EAN_L = [
  '0001101',
  '0011001',
  '0010011',
  '0111101',
  '0100011',
  '0110001',
  '0101111',
  '0111011',
  '0110111',
  '0001011',
];

const EAN_G = [
  '0100111',
  '0110011',
  '0011011',
  '0100001',
  '0011101',
  '0111001',
  '0000101',
  '0010001',
  '0001001',
  '0010111',
];

const EAN_R = [
  '1110010',
  '1100110',
  '1101100',
  '1000010',
  '1011100',
  '1001110',
  '1010000',
  '1000100',
  '1001000',
  '1110100',
];

/** Bảng bit chuẩn ISO/IEC 15417 cho Code 128 (giá trị 0..106). */
const CODE128_PATTERNS = [
  '11011001100', '11001101100', '11001100110', '10010011000', '10010001100',
  '10001001100', '10011001000', '10011000100', '10001100100', '11001001000',
  '11001000100', '11000100100', '10110011100', '10011011100', '10011001110',
  '10111001100', '10011101100', '10011100110', '11001110010', '11001011100',
  '11001001110', '11011100100', '11001110100', '11101101110', '11101001100',
  '11100101100', '11100100110', '11101100100', '11100110100', '11100110010',
  '11011011000', '11011000110', '11000110110', '10100011000', '10001011000',
  '10001000110', '10110001000', '10001101000', '10001100010', '11010001000',
  '11000101000', '11000100010', '10110111000', '10110001110', '10001101110',
  '10111011000', '10111000110', '10001110110', '11101110110', '11010001110',
  '11000101110', '11011101000', '11011100010', '11011101110', '11101011000',
  '11101000110', '11100010110', '11101101000', '11101100010', '11100011010',
  '11101111010', '11001000010', '11110001010', '10100110000', '10100001100',
  '10010110000', '10010000110', '10000101100', '10000100110', '10110010000',
  '10110000100', '10011010000', '10011000010', '10000110100', '10000110010',
  '11000010010', '11001010000', '11110111010', '11000010100', '10001111010',
  '10100111100', '10010111100', '10010011110', '10111100100', '10011110100',
  '10011110010', '11110100100', '11110010100', '11110010010', '11011011110',
  '11011110110', '11110110110', '10101111000', '10100011110', '10001011110',
  '10111101000', '10111100010', '11110101000', '11110100010', '10111011110',
  '10111101110', '11101011110', '11110101110', '11010000100', '11010010000',
  '11010011100', '1100011101011',
];

export interface GeneratedBarcode {
  format: 'EAN-13' | 'CODE 128';
  bits: string;
  viewBox: string;
  bars: Array<{ x: number; width: number }>;
}

/** Kiểm tra chuỗi 13 chữ số có đúng số kiểm tra chuẩn EAN-13 hay không. */
export function isValidEan13(raw: string): boolean {
  const code = raw.trim();
  if (!/^\d{13}$/.test(code)) return false;
  let sum = 0;
  for (let i = 0; i < 12; i++) {
    sum += Number(code[i]) * (i % 2 === 0 ? 1 : 3);
  }
  const expected = (10 - (sum % 10)) % 10;
  return expected === Number(code[12]);
}

export function encodeEan13Bits(code: string): string | null {
  if (!isValidEan13(code)) return null;
  const firstDigit = Number(code[0]);
  const parity = EAN13_PARITY[firstDigit];

  let bits = '101';
  for (let i = 1; i <= 6; i++) {
    const digit = Number(code[i]);
    bits += parity[i - 1] === 'L' ? EAN_L[digit] : EAN_G[digit];
  }
  bits += '01010';
  for (let i = 7; i <= 12; i++) {
    bits += EAN_R[Number(code[i])];
  }
  bits += '101';
  return bits;
}

export function encodeCode128BBits(raw: string): string | null {
  const text = raw.trim();
  if (!text) return null;
  const values: number[] = [];
  for (let i = 0; i < text.length; i++) {
    const code = text.charCodeAt(i);
    if (code < 32 || code > 126) return null;
    values.push(code - 32);
  }

  let checksum = 104;
  for (let i = 0; i < values.length; i++) {
    checksum += (i + 1) * values[i];
  }
  checksum %= 103;

  const sequence = [104, ...values, checksum, 106];
  return sequence.map((v) => CODE128_PATTERNS[v]).join('');
}

/**
 * Tạo dữ liệu thanh mã vạch có khoảng trống hai bên (quiet zone) để vẽ SVG nền trắng.
 * EAN-13 hợp lệ sẽ dùng chuẩn EAN-13; các mã còn lại (kể cả EAN-13 sai checksum) dùng CODE 128.
 */
export function buildBarcodeData(raw: string): GeneratedBarcode | null {
  const code = (raw ?? '').trim();
  if (!code) return null;

  let format: 'EAN-13' | 'CODE 128' = 'EAN-13';
  let bits = encodeEan13Bits(code);
  if (!bits) {
    format = 'CODE 128';
    bits = encodeCode128BBits(code);
  }
  if (!bits) return null;

  const quietZone = 11;
  const totalWidth = bits.length + quietZone * 2;
  const height = 64;
  const bars: Array<{ x: number; width: number }> = [];

  let i = 0;
  while (i < bits.length) {
    if (bits[i] === '1') {
      const start = i;
      while (i < bits.length && bits[i] === '1') {
        i++;
      }
      bars.push({ x: quietZone + start, width: i - start });
    } else {
      i++;
    }
  }

  return {
    format,
    bits,
    viewBox: `0 0 ${totalWidth} ${height}`,
    bars,
  };
}
