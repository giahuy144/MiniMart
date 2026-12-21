import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from './auth.service';
import { environment } from '../../../environments/environment';

describe('AuthService - role chưa hỗ trợ', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('chỉ hỗ trợ 4 role Admin, Cashier, Stockkeeper, Customer', () => {
    expect(service.isSupportedRole('Admin')).toBe(true);
    expect(service.isSupportedRole('Cashier')).toBe(true);
    expect(service.isSupportedRole('Stockkeeper')).toBe(true);
    expect(service.isSupportedRole('Customer')).toBe(true);
    expect(service.isSupportedRole('PromotionManager')).toBe(false);
    expect(service.isSupportedRole('UnknownRole')).toBe(false);
    expect(service.homePathForRole('PromotionManager')).toBe('/login');
  });

  it('đăng nhập role PromotionManager không lưu phiên và xoá token', () => {
    service.login({ email: 'promo@gmail.com', password: '123456' }).subscribe();
    const req = httpMock.expectOne(`${environment.apiUrl}/api/auth/login`);
    req.flush({
      success: true,
      message: 'OK',
      errors: null,
      data: {
        token: 'jwt-promo',
        userId: '55555555-5555-5555-5555-555555555555',
        username: 'promotionmanager',
        fullName: 'Quản lý khuyến mãi',
        email: 'promo@gmail.com',
        phoneNumber: '0900000005',
        role: 'PromotionManager',
        expiresAt: '2026-12-31T00:00:00Z',
      },
    });

    expect(service.isLoggedIn()).toBe(false);
    expect(service.getToken()).toBeNull();
    expect(localStorage.getItem('minimart_user')).toBeNull();
  });

  it('khởi tạo lại (F5) với token của role lạ trong localStorage sẽ tự xoá phiên', () => {
    localStorage.setItem('minimart_token', 'jwt-weird');
    localStorage.setItem('minimart_user', JSON.stringify({ role: 'PromotionManager', fullName: 'Test' }));

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const reloaded = TestBed.inject(AuthService);

    expect(reloaded.isLoggedIn()).toBe(false);
    expect(reloaded.getToken()).toBeNull();
    expect(localStorage.getItem('minimart_user')).toBeNull();
  });
});
