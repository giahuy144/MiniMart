import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { CatalogFacadeService, computeStockStatus, resolveProductImageUrl } from './catalog-facade.service';
import { environment } from '../../../environments/environment';
import { ProductApiDto } from './product-api.service';
import { StockApiDto } from './inventory-api.service';

function makeProduct(id: number): ProductApiDto {
  return {
    id,
    barcode: String(8930000000000 + id),
    sku: `SP-${id}`,
    name: `Sản phẩm ${id}`,
    description: '',
    unit: 'Cái',
    costPrice: 0,
    sellingPrice: 10000,
    imageUrl: 'https://example.com/a.jpg',
    categoryId: 1,
    categoryName: 'Nước giải khát',
    status: 'Active',
    createdAt: '',
  };
}

function makeStock(productId: number, quantity: number): StockApiDto {
  return {
    id: productId,
    productId,
    productName: `Sản phẩm ${productId}`,
    barcode: String(8930000000000 + productId),
    quantity,
    minStockLevel: 10,
    isLowStock: quantity <= 10,
    lastUpdated: '',
  };
}

describe('CatalogFacadeService', () => {
  let service: CatalogFacadeService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(CatalogFacadeService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('ghép sản phẩm và tồn kho theo productId, phân loại rõ IN_STOCK / NO_INVENTORY_RECORD / OUT_OF_STOCK / NEGATIVE_STOCK', () => {
    service.load(true).subscribe((items) => {
      expect(items.length).toBe(5);
      expect(items.find((i) => i.id === 1)?.stockStatus).toBe('IN_STOCK');
      expect(items.find((i) => i.id === 2)?.stockStatus).toBe('NO_INVENTORY_RECORD');
      expect(items.find((i) => i.id === 2)?.quantity).toBeNull();
      expect(items.find((i) => i.id === 3)?.stockStatus).toBe('OUT_OF_STOCK');
      expect(items.find((i) => i.id === 4)?.stockStatus).toBe('NEGATIVE_STOCK');
      expect(items.find((i) => i.id === 9)?.missingInProduct).toBe(true);
    });

    httpMock.expectOne(`${environment.apiUrl}/api/products?page=1&pageSize=100`).flush({
      success: true, message: 'OK', page: 1, pageSize: 100, totalItems: 4, totalPages: 1, errors: null,
      data: [makeProduct(1), makeProduct(2), makeProduct(3), makeProduct(4)],
    });
    httpMock.expectOne(`${environment.apiUrl}/api/inventory/stock`).flush({
      success: true, message: 'OK', errors: null,
      data: [makeStock(1, 49), makeStock(3, 0), makeStock(4, -2), makeStock(9, 3)],
    });
  });

  it('tải đủ nhiều trang với pageSize=100 (332 sản phẩm) và khử trùng theo id', () => {
    service.load(true, false).subscribe((items) => {
      expect(items.length).toBe(332);
      expect(items.find((i) => i.id === 332)?.barcode).toBe(String(8930000000000 + 332));
    });

    const pages = [
      Array.from({ length: 100 }, (_, i) => makeProduct(i + 1)),
      Array.from({ length: 100 }, (_, i) => makeProduct(i + 101)),
      Array.from({ length: 100 }, (_, i) => makeProduct(i + 201)),
      [makeProduct(300), ...Array.from({ length: 32 }, (_, i) => makeProduct(i + 301))], // kèm 1 bản trùng id=300
    ];

    pages.forEach((data, idx) => {
      httpMock.expectOne(`${environment.apiUrl}/api/products?page=${idx + 1}&pageSize=100`).flush({
        success: true, message: 'OK', page: idx + 1, pageSize: 100, totalItems: 332, totalPages: 4, errors: null, data,
      });
    });
  });

  it('trả trạng thái UNKNOWN khi Inventory API lỗi (không coi là còn hàng)', () => {
    service.load(true, true).subscribe((items) => {
      expect(items.length).toBe(1);
      expect(items[0].stockStatus).toBe('UNKNOWN');
      expect(items[0].quantity).toBeNull();
    });

    httpMock.expectOne(`${environment.apiUrl}/api/products?page=1&pageSize=100`).flush({
      success: true, message: 'OK', page: 1, pageSize: 100, totalItems: 1, totalPages: 1, errors: null,
      data: [makeProduct(1)],
    });
    httpMock.expectOne(`${environment.apiUrl}/api/inventory/stock`).flush('Error', { status: 503, statusText: 'Unavailable' });
  });

  it('báo lỗi khi trang sau của GET /api/products thất bại', () => {
    service.load(true, false).subscribe((items) => {
      expect(items.length).toBe(0);
      expect(service.error()).toBeTruthy();
    });

    httpMock.expectOne(`${environment.apiUrl}/api/products?page=1&pageSize=100`).flush({
      success: true, message: 'OK', page: 1, pageSize: 100, totalItems: 101, totalPages: 2, errors: null,
      data: Array.from({ length: 100 }, (_, i) => makeProduct(i + 1)),
    });
    httpMock.expectOne(`${environment.apiUrl}/api/products?page=2&pageSize=100`).flush(
      { message: 'Lỗi máy chủ' },
      { status: 500, statusText: 'Server Error' },
    );
  });

  it('computeStockStatus & resolveProductImageUrl hoạt động đúng', () => {
    expect(computeStockStatus(undefined, false)).toBe('UNKNOWN');
    expect(computeStockStatus(undefined, true)).toBe('NO_INVENTORY_RECORD');
    expect(computeStockStatus(makeStock(1, 0), true)).toBe('OUT_OF_STOCK');
    expect(computeStockStatus(makeStock(1, -1), true)).toBe('NEGATIVE_STOCK');
    expect(computeStockStatus(makeStock(1, 5), true)).toBe('IN_STOCK');

    expect(resolveProductImageUrl('')).toBe('');
    expect(resolveProductImageUrl('https://images.unsplash.com/a.jpg')).toBe('https://images.unsplash.com/a.jpg');
    expect(resolveProductImageUrl('/uploads/p1.png')).toBe(`${environment.apiUrl}/uploads/p1.png`);
  });
});
