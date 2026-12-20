import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { RegisterComponent } from './register.component';
import { AuthService } from '../../../core/services/auth.service';

describe('RegisterComponent', () => {
  const registerSpy = vi.fn().mockReturnValue(of({ success: true, message: 'OK', data: null }));

  beforeEach(async () => {
    registerSpy.mockClear();
    await TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { register: registerSpy } },
      ],
    }).compileComponents();
  });

  it('từ chối đăng ký khi số điện thoại trống', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const comp = fixture.componentInstance;
    comp.form = {
      fullName: 'Khách A',
      email: 'khacha@example.com',
      phoneNumber: '   ',
      password: 'Password1',
      confirmPassword: 'Password1',
    };
    comp.onSubmit();
    expect(comp.errorMsg()).toContain('đầy đủ thông tin');
    expect(registerSpy).not.toHaveBeenCalled();
  });

  it('từ chối đăng ký khi số điện thoại sai định dạng', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const comp = fixture.componentInstance;
    comp.form = {
      fullName: 'Khách A',
      email: 'khacha@example.com',
      phoneNumber: '12345',
      password: 'Password1',
      confirmPassword: 'Password1',
    };
    comp.onSubmit();
    expect(comp.errorMsg()).toContain('Số điện thoại không đúng định dạng');
    expect(registerSpy).not.toHaveBeenCalled();
  });

  it('gửi phoneNumber khi thông tin hợp lệ', () => {
    const fixture = TestBed.createComponent(RegisterComponent);
    const comp = fixture.componentInstance;
    comp.form = {
      fullName: 'Khách A',
      email: 'khacha@example.com',
      phoneNumber: '0901234567',
      password: 'Password1',
      confirmPassword: 'Password1',
    };
    comp.onSubmit();
    expect(registerSpy).toHaveBeenCalledWith(
      expect.objectContaining({ phoneNumber: '0901234567', email: 'khacha@example.com' }),
    );
  });
});
