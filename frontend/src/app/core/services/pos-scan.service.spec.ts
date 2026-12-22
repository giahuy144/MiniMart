import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { describe, expect, it, afterEach, beforeEach } from 'vitest';
import { PosScanService, isProductExpired, normalizeBarcode } from './pos-scan.service';

const productDto = (overrides: Record<string, unknown> = {}) => ({
  id: 5,
  barcode: '8934673123456',
  sku: 'SKU-MILK-01',
  name: 'Sữa tươi Vinamilk 1L',
  unit: 'Hộp 1L',
  sellingPrice: 36000,
  status: 'Active',
  expiryDate: '2027-06-30T00:00:00Z',
  ...overrides,
});

describe('PosScanService', () => {
  let service: PosScanService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(PosScanService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('normalizeBarcode removes whitespace', () => {
    expect(normalizeBarcode('  893 467 312 3456 \n')).toBe('8934673123456');
    expect(normalizeBarcode(null)).toBe('');
  });

  it('isProductExpired compares calendar dates', () => {
    const now = new Date(2026, 11, 22, 10, 0, 0);
    expect(isProductExpired(null, now)).toBe(false);
    expect(isProductExpired('2026-12-22', now)).toBe(false);
    expect(isProductExpired('2026-12-21', now)).toBe(true);
    expect(isProductExpired('2027-01-01', now)).toBe(false);
  });

  it('lookup returns EMPTY for blank barcode without HTTP call', () => {
    let result: unknown;
    service.lookup('   ').subscribe((r) => (result = r));
    expect(result).toMatchObject({ ok: false, code: 'EMPTY' });
    httpMock.expectNone(() => true);
  });

  it('lookup returns success with stock quantity from InventoryService', () => {
    let result: any;
    service.lookup(' 8934673123456 ').subscribe((r) => (result = r));

    const productReq = httpMock.expectOne(
      (req) => req.url.endsWith('/api/products/barcode/8934673123456'),
    );
    productReq.flush({ success: true, message: 'ok', data: productDto(), errors: null });

    const stockReq = httpMock.expectOne((req) => req.url.endsWith('/api/inventory/stock/5'));
    stockReq.flush({
      success: true,
      message: 'ok',
      data: { productId: 5, quantity: 12 },
      errors: null,
    });

    expect(result.ok).toBe(true);
    expect(result.stockQuantity).toBe(12);
    expect(result.product.name).toBe('Sữa tươi Vinamilk 1L');
    expect(result.cartProduct).toMatchObject({
      id: '5',
      productId: 5,
      barcode: '8934673123456',
      price: 36000,
      stockQuantity: 12,
      expiryDate: '2027-06-30T00:00:00Z',
    });
  });

  it('lookup maps 404 to NOT_FOUND', () => {
    let result: any;
    service.lookup('0000000000000').subscribe((r) => (result = r));

    const req = httpMock.expectOne((r) => r.url.includes('/api/products/barcode/0000000000000'));
    req.flush(
      { success: false, message: 'Not found', data: null, errors: null },
      { status: 404, statusText: 'Not Found' },
    );

    expect(result).toMatchObject({ ok: false, code: 'NOT_FOUND' });
  });

  it('lookup rejects discontinued products (INACTIVE)', () => {
    let result: any;
    service.lookup('8934673123456').subscribe((r) => (result = r));

    httpMock
      .expectOne((r) => r.url.includes('/api/products/barcode/'))
      .flush({ success: true, data: productDto({ status: 'Discontinued' }) });

    expect(result).toMatchObject({ ok: false, code: 'INACTIVE' });
  });

  it('lookup rejects expired products before checking stock', () => {
    let result: any;
    service.lookup('8934673123456').subscribe((r) => (result = r));

    httpMock
      .expectOne((r) => r.url.includes('/api/products/barcode/'))
      .flush({ success: true, data: productDto({ expiryDate: '2020-01-01T00:00:00Z' }) });

    expect(result).toMatchObject({ ok: false, code: 'EXPIRED' });
    httpMock.expectNone((r) => r.url.includes('/api/inventory'));
  });

  it('lookup reports OUT_OF_STOCK when stock is zero', () => {
    let result: any;
    service.lookup('8934673123456').subscribe((r) => (result = r));

    httpMock
      .expectOne((r) => r.url.includes('/api/products/barcode/'))
      .flush({ success: true, data: productDto() });
    httpMock
      .expectOne((r) => r.url.includes('/api/inventory/stock/5'))
      .flush({ success: true, data: { productId: 5, quantity: 0 } });

    expect(result).toMatchObject({ ok: false, code: 'OUT_OF_STOCK' });
  });

  it('lookup maps missing stock record (404) to OUT_OF_STOCK', () => {
    let result: any;
    service.lookup('8934673123456').subscribe((r) => (result = r));

    httpMock
      .expectOne((r) => r.url.includes('/api/products/barcode/'))
      .flush({ success: true, data: productDto() });
    httpMock
      .expectOne((r) => r.url.includes('/api/inventory/stock/5'))
      .flush({ success: false, message: 'not found' }, { status: 404, statusText: 'Not Found' });

    expect(result).toMatchObject({ ok: false, code: 'OUT_OF_STOCK' });
  });

  it('lookup maps network failure on product lookup to NETWORK_ERROR', () => {
    let result: any;
    service.lookup('8934673123456').subscribe((r) => (result = r));

    httpMock
      .expectOne((r) => r.url.includes('/api/products/barcode/'))
      .error(new ProgressEvent('error'));

    expect(result).toMatchObject({ ok: false, code: 'NETWORK_ERROR' });
  });

  it('searchProducts queries active products and maps summaries', () => {
    let result: any;
    service.searchProducts('sữa').subscribe((r) => (result = r));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/products'));
    expect(req.request.params.get('search')).toBe('sữa');
    expect(req.request.params.get('status')).toBe('Active');
    req.flush({ success: true, data: [productDto()] });

    expect(result).toEqual([
      {
        productId: 5,
        barcode: '8934673123456',
        sku: 'SKU-MILK-01',
        name: 'Sữa tươi Vinamilk 1L',
        unit: 'Hộp 1L',
        price: 36000,
      },
    ]);
  });

  it('getQuickShelf joins products with stock and filters out expired / out of stock', () => {
    let result: any;
    service.getQuickShelf(6).subscribe((r) => (result = r));

    const productsReq = httpMock.expectOne((r) => r.url.endsWith('/api/products'));
    const stockReq = httpMock.expectOne((r) => r.url.endsWith('/api/inventory/stock'));

    productsReq.flush({
      success: true,
      data: [
        productDto({ id: 1 }),
        productDto({ id: 2, barcode: 'B2', expiryDate: '2020-01-01T00:00:00Z' }),
        productDto({ id: 3, barcode: 'B3', expiryDate: null }),
      ],
    });
    stockReq.flush({
      success: true,
      data: [
        { productId: 1, quantity: 5 },
        { productId: 2, quantity: 9 },
        { productId: 3, quantity: 0 },
      ],
    });

    expect(result).toHaveLength(1);
    expect(result[0]).toMatchObject({ productId: 1, stockQuantity: 5 });
  });
});
