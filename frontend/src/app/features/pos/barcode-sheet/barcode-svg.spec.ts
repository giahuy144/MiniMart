import { describe, expect, it } from 'vitest';
import { buildBarcodeData, isValidEan13 } from './barcode-svg';

describe('barcode-svg generator', () => {
  it('validates EAN-13 check digits accurately', () => {
    expect(isValidEan13('8935001700012')).toBe(true); // Coca-Cola seed
    expect(isValidEan13('8934673123456')).toBe(false); // Vinamilk seed (invalid checksum)
    expect(isValidEan13('8934822010101')).toBe(false); // Chocopie seed (invalid checksum)
    expect(isValidEan13('8935049500010')).toBe(false); // Aquafina seed (invalid checksum)
  });

  it('uses EAN-13 for valid check digit and CODE 128 for invalid EAN-13 check digit', () => {
    const valid = buildBarcodeData('8935001700012');
    expect(valid?.format).toBe('EAN-13');
    expect(valid?.bits.length).toBe(95);
    expect(valid?.bars.length).toBeGreaterThan(20);

    const invalid = buildBarcodeData('8934673123456');
    expect(invalid?.format).toBe('CODE 128');
    expect(invalid?.bars.length).toBeGreaterThan(20);
  });
});
