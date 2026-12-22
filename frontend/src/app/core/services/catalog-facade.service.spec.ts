import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { CatalogFacadeService, resolveProductImageUrl } from './catalog-facade.service';
import { environment } from '../../../environments/environment';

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

  it('ghép sản phẩm và tồn kho theo productId, giữ cả sản phẩm thiếu một phía', () => {
    service.load(true).subscribe((items) => {
      expect(items.length).toBe(3);
      const p1 = items.find((i) => i.id === 1)!;
      expect(p1.quantity).toBe(49);
      expect(p1.missingInInventory).toBe(false);
      const p2 = items.find((i) => i.id === 2)!;
      expect(p2.missingInInventory).toBe(true);
      const p9 = items.find((i) => i.id === 9)!;
      expect(p9.missingInProduct).toBe(true);
    });

    httpMock.expectOne(`${environment.apiUrl}/api/products?page=1&pageSize=200`).flush({
      success: true, message: 'OK', page: 1, pageSize: 200, totalItems: 2, totalPages: 1, errors: null,
      data: [
        { id: 1, barcode: '111', sku: 'S1', name: 'Sữa', description: '', unit: 'Hộp', costPrice: 7000, sellingPrice: 10000, imageUrl: 'https://example.com/a.jpg', categoryId: 1, categoryName: 'Sữa', status: 'Active', createdAt: '' },
        { id: 2, barcode: '222', sku: 'S2', name: 'Mì', description: '', unit: 'Gói', costPrice: 3000, sellingPrice: 5000, imageUrl: '', categoryId: 2, categoryName: 'Mì', status: 'Active', createdAt: '' },
      ],
    });
    httpMock.expectOne(`${environment.apiUrl}/api/inventory/stock`).flush({
      success: true, message: 'OK', errors: null,
      data: [
        { id: 1, productId: 1, productName: 'Sữa', barcode: '111', quantity: 49, minStockLevel: 10, isLowStock: false, lastUpdated: '' },
        { id: 2, productId: 9, productName: 'Kho mồ côi', barcode: '999', quantity: 3, minStockLevel: 10, isLowStock: true, lastUpdated: '' },
      ],
    });
  });

  it('resolveProductImageUrl chuẩn hoá đúng URL tương đối và tuyệt đối', () => {
    expect(resolveProductImageUrl('')).toBe('');
    expect(resolveProductImageUrl('https://images.unsplash.com/a.jpg')).toBe('https://images.unsplash.com/a.jpg');
    expect(resolveProductImageUrl('/uploads/p1.png')).toBe(`${environment.apiUrl}/uploads/p1.png`);
  });
});
