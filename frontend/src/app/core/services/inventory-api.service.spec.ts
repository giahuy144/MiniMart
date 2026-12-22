import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { InventoryApiService } from './inventory-api.service';
import { environment } from '../../../environments/environment';

describe('InventoryApiService', () => {
  let service: InventoryApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(InventoryApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gọi GET /api/inventory/stock và POST adjust', () => {
    service.getStock(false, '').subscribe((res) => {
      expect(res.success).toBe(true);
      expect(res.data?.[0].productId).toBe(4);
    });
    const getReq = httpMock.expectOne(`${environment.apiUrl}/api/inventory/stock`);
    expect(getReq.request.method).toBe('GET');
    getReq.flush({
      success: true, message: 'OK', errors: null,
      data: [{ id: 4, productId: 4, productName: 'Bánh Chocopie', barcode: '893', quantity: 5, minStockLevel: 10, isLowStock: true, lastUpdated: '2026-01-01' }],
    });

    service.adjustStock(4, { quantity: 20, reason: 'Kiểm kê', performedBy: 'admin' }).subscribe((res) => {
      expect(res.data?.quantity).toBe(20);
    });
    const postReq = httpMock.expectOne(`${environment.apiUrl}/api/inventory/stock/4/adjust`);
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body).toEqual({ quantity: 20, reason: 'Kiểm kê', performedBy: 'admin' });
    postReq.flush({
      success: true, message: 'OK', errors: null,
      data: { id: 4, productId: 4, productName: 'Bánh Chocopie', barcode: '893', quantity: 20, minStockLevel: 10, isLowStock: false, lastUpdated: '2026-01-01' },
    });
  });

  it('gọi PUT threshold và GET /api/inventory/import-receipts', () => {
    service.updateThreshold(4, { minStockLevel: 15 }).subscribe((res) => {
      expect(res.data?.minStockLevel).toBe(15);
    });
    const putReq = httpMock.expectOne(`${environment.apiUrl}/api/inventory/stock/4/threshold`);
    expect(putReq.request.method).toBe('PUT');
    putReq.flush({
      success: true, message: 'OK', errors: null,
      data: { id: 4, productId: 4, productName: 'Bánh Chocopie', barcode: '893', quantity: 20, minStockLevel: 15, isLowStock: false, lastUpdated: '2026-01-01' },
    });

    service.getImportReceipts(1, 20).subscribe((res) => {
      expect(res.success).toBe(true);
    });
    const recReq = httpMock.expectOne(`${environment.apiUrl}/api/inventory/import-receipts?page=1&pageSize=20`);
    expect(recReq.request.method).toBe('GET');
    recReq.flush({ success: true, message: 'OK', errors: null, data: { page: 1, pageSize: 20, totalItems: 0, totalPages: 0, success: true, message: 'OK', data: [], errors: null } });
  });
});
