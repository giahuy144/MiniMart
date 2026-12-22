import { registerLocaleData } from '@angular/common';
import localeVi from '@angular/common/locales/vi';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ProfileComponent } from './profile.component';
import { AuthService } from '../../core/services/auth.service';
import { ProfileApiService } from '../../core/services/profile-api.service';
import { ToastService } from '../../core/services/toast.service';

registerLocaleData(localeVi, 'vi-VN');

describe('ProfileComponent', () => {
  const mockAuthUser = {
    id: 'u-1',
    username: 'admin',
    fullName: 'Quản Trị Viên',
    email: 'admin@gmail.com',
    phoneNumber: '0900000001',
    role: 'Admin',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
  };

  function setup(role: string, customerMe$ = of({ success: true, message: 'OK', errors: null, data: null as any })) {
    const profileApi = {
      getAuthMe: vi.fn().mockReturnValue(of({ success: true, message: 'OK', errors: null, data: { ...mockAuthUser, role } })),
      updateAuthProfile: vi.fn().mockReturnValue(of({ success: true, message: 'OK', errors: null, data: { ...mockAuthUser, role } })),
      changePassword: vi.fn().mockReturnValue(of({ success: true, message: 'OK', errors: null, data: true })),
      getCustomerMe: vi.fn().mockReturnValue(customerMe$),
      updateCustomerMe: vi.fn().mockReturnValue(of({ success: true, message: 'OK', errors: null, data: null })),
      getMyPointsHistory: vi.fn().mockReturnValue(of({ success: true, message: 'OK', page: 1, pageSize: 10, totalItems: 0, totalPages: 0, errors: null, data: [] })),
      getMyOrders: vi.fn().mockReturnValue(of({ success: true, message: 'OK', page: 1, pageSize: 5, totalItems: 0, totalPages: 0, errors: null, data: [] })),
    };
    const toast = { show: vi.fn() };

    TestBed.configureTestingModule({
      imports: [ProfileComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            userRole: () => role,
            fullName: () => mockAuthUser.fullName,
            logout: vi.fn(),
          },
        },
        { provide: ProfileApiService, useValue: profileApi },
        { provide: ToastService, useValue: toast },
      ],
    });

    const fixture = TestBed.createComponent(ProfileComponent);
    fixture.detectChanges();
    return { fixture, comp: fixture.componentInstance, profileApi, toast };
  }

  it('hiển thị hồ sơ backoffice cho Admin và từ chối SĐT rỗng/sai định dạng', () => {
    const { comp, profileApi } = setup('Admin');
    expect(comp.isCustomer()).toBe(false);
    expect(comp.authUser()?.email).toBe('admin@gmail.com');

    comp.updateProfileField('phoneNumber', '12345');
    comp.saveProfile();
    expect(comp.profileError()).toContain('Số điện thoại không đúng định dạng');
    expect(profileApi.updateAuthProfile).not.toHaveBeenCalled();

    comp.updateProfileField('phoneNumber', '0900000001');
    comp.saveProfile();
    expect(profileApi.updateAuthProfile).toHaveBeenCalled();
  });

  it('hiển thị thông báo rõ khi Customer cũ chưa có hồ sơ (HTTP 400)', () => {
    const { fixture, comp } = setup(
      'Customer',
      throwError(() => ({
        status: 400,
        error: { message: 'Hồ sơ khách hàng chưa có số điện thoại, vui lòng bổ sung.' },
      })),
    );
    fixture.detectChanges();
    expect(comp.missingCustomerProfile()).toContain('chưa có số điện thoại');
    expect(comp.loadError()).toBe('');
  });

  it('hiển thị thẻ thành viên cho Customer có hồ sơ thật', () => {
    const { comp } = setup(
      'Customer',
      of({
        success: true,
        message: 'OK',
        errors: null,
        data: {
          id: 1,
          userId: 'u-1',
          fullName: 'Nguyễn Văn Khách',
          phoneNumber: '0900000004',
          email: 'customer@gmail.com',
          address: 'Quy Nhơn',
          points: 120,
          totalSpent: 1200000,
          tier: 'Bạc',
          isActive: true,
          createdAt: '2026-01-01T00:00:00Z',
        },
      }),
    );
    expect(comp.isCustomer()).toBe(true);
    expect(comp.customerProfile()?.tier).toBe('Bạc');
    expect(comp.tierProgress().nextTier).toBe('Vàng');
  });
});
