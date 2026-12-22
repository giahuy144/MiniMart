import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProductApiService } from './product-api.service';
import { environment } from '../../../environments/environment';

describe('ProductApiService', () => {
  let service: ProductApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ProductApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gọi GET /api/products kèm phân trang và từ khóa', () => {
    service.getProducts(1, 50, 'Sữa').subscribe((res) => {
      expect(res.success).toBe(true);
      expect(res.data?.length).toBe(1);
      expect(res.data?.[0].id).toBe(1);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/products?page=1&pageSize=50&search=S%E1%BB%AFa`);
    expect(req.request.method).toBe('GET');
    req.flush({
      success: true,
      message: 'OK',
      page: 1,
      pageSize: 50,
      totalItems: 1,
      totalPages: 1,
      errors: null,
      data: [{
        id: 1, barcode: '8934673123456', sku: 'SUA-VNM-180', name: 'Sữa tươi',
        description: '', unit: 'Lốc', costPrice: 20000, sellingPrice: 28000,
        imageUrl: '', categoryId: 1, categoryName: 'Sữa', status: 'Active', createdAt: '2026-01-01',
      }],
    });
  });

  it('gọi GET /api/products/categories và xử lý mảng trực tiếp', () => {
    service.getCategories().subscribe((cats) => {
      expect(cats.length).toBe(1);
      expect(cats[0].name).toBe('Đồ uống');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/products/categories`);
    expect(req.request.method).toBe('GET');
    req.flush([{ id: 1, name: 'Đồ uống', description: '', productCount: 5 }]);
  });
});
