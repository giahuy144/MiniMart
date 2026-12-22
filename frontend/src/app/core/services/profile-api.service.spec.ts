import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProfileApiService, computeTierProgress } from './profile-api.service';
import { environment } from '../../../environments/environment';

describe('ProfileApiService', () => {
  let service: ProfileApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ProfileApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gọi GET /api/auth/me, PUT /api/auth/profile và PUT /api/auth/change-password', () => {
    service.getAuthMe().subscribe();
    httpMock.expectOne(`${environment.apiUrl}/api/auth/me`).flush({ success: true, data: null });

    service.updateAuthProfile({ fullName: 'Admin Mới', phoneNumber: '0900000001' }).subscribe();
    const putReq = httpMock.expectOne(`${environment.apiUrl}/api/auth/profile`);
    expect(putReq.request.method).toBe('PUT');
    putReq.flush({ success: true, data: null });

    service.changePassword({ oldPassword: 'a', newPassword: 'Password1', confirmPassword: 'Password1' }).subscribe();
    const pwdReq = httpMock.expectOne(`${environment.apiUrl}/api/auth/change-password`);
    expect(pwdReq.request.method).toBe('PUT');
    pwdReq.flush({ success: true, data: true });
  });

  it('gọi các endpoint /api/customers/me cho Customer', () => {
    service.getCustomerMe().subscribe();
    httpMock.expectOne(`${environment.apiUrl}/api/customers/me`).flush({ success: true, data: null });

    service.getMyPointsHistory(1, 10).subscribe();
    httpMock.expectOne(`${environment.apiUrl}/api/customers/me/points/history?page=1&pageSize=10`).flush({
      success: true, page: 1, pageSize: 10, totalItems: 0, totalPages: 0, data: [],
    });

    service.getMyOrders(1, 5).subscribe();
    httpMock.expectOne(`${environment.apiUrl}/api/customers/me/orders?page=1&pageSize=5`).flush({
      success: true, page: 1, pageSize: 5, totalItems: 0, totalPages: 0, data: [],
    });
  });

  it('computeTierProgress tính đúng ngưỡng Thường / Bạc / Vàng / Kim Cương', () => {
    expect(computeTierProgress(500_000).currentTier).toBe('Thường');
    expect(computeTierProgress(500_000).nextTier).toBe('Bạc');
    expect(computeTierProgress(1_000_000).currentTier).toBe('Bạc');
    expect(computeTierProgress(5_000_000).currentTier).toBe('Vàng');
    expect(computeTierProgress(10_000_000).currentTier).toBe('Kim Cương');
    expect(computeTierProgress(10_000_000).progressPct).toBe(100);
  });
});
