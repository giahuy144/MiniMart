import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { CustomerApiService, mapCustomerTierMeta } from './customer-api.service';
import { environment } from '../../../environments/environment';

describe('CustomerApiService', () => {
  let service: CustomerApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(CustomerApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gọi GET /api/customers kèm tham số tìm kiếm và phân trang', () => {
    service.getCustomers({ search: 'Huy', page: 1, pageSize: 10, isActive: true }).subscribe((res) => {
      expect(res.success).toBe(true);
      expect(res.data?.length).toBe(1);
      expect(res.data?.[0].id).toBe(1);
    });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/customers?page=1&pageSize=10&search=Huy&isActive=true`,
    );
    expect(req.request.method).toBe('GET');
    req.flush({
      success: true,
      message: 'OK',
      page: 1,
      pageSize: 10,
      totalItems: 1,
      totalPages: 1,
      errors: null,
      data: [{
        id: 1, fullName: 'Gia Huy', phoneNumber: '0912345678', email: 'huy@example.com',
        address: '', points: 100, totalSpent: 2000000, tier: 'Bạc', isActive: true, createdAt: '2026-01-01',
      }],
    });
  });

  it('gọi GET /api/customers/by-phone với số điện thoại đã chuẩn hoá', () => {
    service.getByPhone('0912 345 678').subscribe((res) => {
      expect(res.data?.fullName).toBe('Gia Huy');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/customers/by-phone/0912345678`);
    expect(req.request.method).toBe('GET');
    req.flush({
      success: true,
      message: 'OK',
      errors: null,
      data: {
        id: 1, fullName: 'Gia Huy', phoneNumber: '0912345678', email: '',
        address: '', points: 100, totalSpent: 2000000, tier: 'Vàng', isActive: true, createdAt: '2026-01-01',
      },
    });
  });

  it('gọi POST, PUT và PATCH /status đúng endpoint và payload', () => {
    service.createCustomer({
      fullName: 'Khách mới', phoneNumber: '0909123456', email: '', address: '',
    }).subscribe();
    const postReq = httpMock.expectOne(`${environment.apiUrl}/api/customers`);
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body.phoneNumber).toBe('0909123456');
    postReq.flush({ success: true, message: 'Created', errors: null, data: null });

    service.updateCustomer(5, {
      fullName: 'Khách sửa', phoneNumber: '0909123456', email: 'a@b.com', address: 'HN',
    }).subscribe();
    const putReq = httpMock.expectOne(`${environment.apiUrl}/api/customers/5`);
    expect(putReq.request.method).toBe('PUT');
    putReq.flush({ success: true, message: 'Updated', errors: null, data: null });

    service.updateStatus(5, false).subscribe();
    const patchReq = httpMock.expectOne(`${environment.apiUrl}/api/customers/5/status`);
    expect(patchReq.request.method).toBe('PATCH');
    expect(patchReq.request.body).toEqual({ isActive: false });
    patchReq.flush({ success: true, message: 'Updated', errors: null, data: null });
  });

  it('gọi GET /api/customers/{id}/orders', () => {
    service.getCustomerOrders(2, 1, 10).subscribe((res) => {
      expect(res.data?.length).toBe(0);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/customers/2/orders?page=1&pageSize=10`);
    expect(req.request.method).toBe('GET');
    req.flush({
      success: true, message: 'OK', page: 1, pageSize: 10, totalItems: 0, totalPages: 0, errors: null, data: [],
    });
  });

  it('mapCustomerTierMeta ánh xạ đúng hạng backend', () => {
    expect(mapCustomerTierMeta('Kim Cương').discountRate).toBe(0.08);
    expect(mapCustomerTierMeta('Vàng').discountRate).toBe(0.05);
    expect(mapCustomerTierMeta('Bạc').discountRate).toBe(0.02);
    expect(mapCustomerTierMeta('Thường').discountRate).toBe(0);
  });
});
