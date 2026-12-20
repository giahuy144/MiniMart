import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PromotionApiService } from './promotion-api.service';
import { environment } from '../../../environments/environment';

describe('PromotionApiService', () => {
  let service: PromotionApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(PromotionApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gọi GET /api/promotions kèm tham số activeOnly', () => {
    service.getPromotions(true).subscribe((res) => {
      expect(res.success).toBe(true);
      expect(res.data?.length).toBe(1);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/promotions?activeOnly=true`);
    expect(req.request.method).toBe('GET');
    req.flush({
      success: true,
      message: 'OK',
      errors: null,
      data: [{
        id: 1, code: 'MINI10', name: 'Giảm 10%', description: '', discountType: 'Percentage',
        discountValue: 10, minOrderAmount: 50000, startDate: '2026-01-01T00:00:00Z',
        endDate: '2026-12-31T23:59:59Z', usageLimit: 100, usedCount: 2, isActive: true,
      }],
    });
  });

  it('gọi POST, PUT và DELETE /api/promotions đúng contract SavePromotionRequestDto', () => {
    const payload = {
      code: 'TEST20',
      name: 'Ưu đãi 20%',
      description: 'Mô tả',
      discountType: 'Percentage' as const,
      discountValue: 20,
      maxDiscountAmount: 50000,
      minOrderAmount: 100000,
      startDate: '2026-01-01T00:00:00Z',
      endDate: '2026-12-31T23:59:59Z',
      usageLimit: 50,
      isActive: true,
    };

    service.createPromotion(payload).subscribe();
    const postReq = httpMock.expectOne(`${environment.apiUrl}/api/promotions`);
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body.code).toBe('TEST20');
    postReq.flush({ success: true, message: 'OK', errors: null, data: null });

    service.updatePromotion(7, payload).subscribe();
    const putReq = httpMock.expectOne(`${environment.apiUrl}/api/promotions/7`);
    expect(putReq.request.method).toBe('PUT');
    putReq.flush({ success: true, message: 'OK', errors: null, data: null });

    service.deletePromotion(7).subscribe();
    const delReq = httpMock.expectOne(`${environment.apiUrl}/api/promotions/7`);
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush({ success: true, message: 'OK', errors: null, data: true });
  });

  it('gọi POST /api/promotions/calculate dùng đúng field promoCode', () => {
    service.calculate({ promoCode: 'MINI10', orderTotal: 200000, customerId: '1' }).subscribe((res) => {
      expect(res.data?.isValid).toBe(true);
      expect(res.data?.discountAmount).toBe(20000);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/promotions/calculate`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ promoCode: 'MINI10', orderTotal: 200000, customerId: '1' });
    req.flush({
      success: true,
      message: 'OK',
      errors: null,
      data: {
        isValid: true, promotionId: 1, promoCode: 'MINI10', discountAmount: 20000,
        finalTotal: 180000, message: 'Áp dụng thành công, giảm 20,000đ',
      },
    });
  });
});
