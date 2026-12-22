import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { OrderApiService, mapOrderStatusLabel, mapPaymentMethodLabel } from './order-api.service';
import { environment } from '../../../environments/environment';

describe('OrderApiService', () => {
  let service: OrderApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(OrderApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gọi GET /api/orders kèm phân trang, trạng thái và ngày', () => {
    service.getOrders({ page: 2, pageSize: 10, status: 'Confirmed', search: 'ORD' }).subscribe((res) => {
      expect(res.success).toBe(true);
      expect(res.totalItems).toBe(1);
    });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/orders?page=2&pageSize=10&status=Confirmed&search=ORD`,
    );
    expect(req.request.method).toBe('GET');
    req.flush({
      success: true, message: 'OK', page: 2, pageSize: 10, totalItems: 1, totalPages: 1, errors: null, data: [],
    });
  });

  it('gọi POST /api/orders đúng contract CreateOrderRequestDto', () => {
    service.createOrder({
      customerId: 1,
      customerName: 'Gia Huy',
      customerPhone: '0900000004',
      promotionCode: 'MINI10',
      paymentMethod: 'Banking',
      redeemPoints: 10,
      items: [{ productId: 1, quantity: 2 }],
    }).subscribe((res) => {
      expect(res.data?.orderNumber).toBe('ORD-TEST');
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/orders`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body.paymentMethod).toBe('Banking');
    expect(req.request.body.items).toEqual([{ productId: 1, quantity: 2 }]);
    req.flush({
      success: true,
      message: 'OK',
      errors: null,
      data: {
        id: 'guid-1', orderNumber: 'ORD-TEST', customerId: 1, customerName: 'Gia Huy',
        customerPhone: '0900000004', createdBy: 'admin', subTotal: 56000, discountAmount: 5600,
        totalAmount: 50400, promotionCode: 'MINI10', status: 'Confirmed', paymentStatus: 'Paid',
        notes: '', createdAt: '2026-12-20T00:00:00Z', details: [], payments: [],
      },
    });
  });

  it('gọi POST /api/orders/{id}/cancel kèm lý do', () => {
    service.cancelOrder('guid-1', 'Khách đổi ý').subscribe();
    const req = httpMock.expectOne(`${environment.apiUrl}/api/orders/guid-1/cancel`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ reason: 'Khách đổi ý' });
    req.flush({ success: true, message: 'Cancelled', errors: null, data: null });
  });

  it('mapPaymentMethodLabel và mapOrderStatusLabel ánh xạ đúng', () => {
    expect(mapPaymentMethodLabel('Cash')).toBe('Tiền mặt');
    expect(mapPaymentMethodLabel('Banking')).toBe('Chuyển khoản');
    expect(mapPaymentMethodLabel('Card')).toBe('Thẻ');
    expect(mapOrderStatusLabel('Confirmed')).toBe('Hoàn thành');
    expect(mapOrderStatusLabel('Cancelled')).toBe('Đã hủy');
  });
});
