import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from '../services/auth.service';
import { ToastService } from '../services/toast.service';

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let handleAuthError: ReturnType<typeof vi.fn>;
  let clearSession: ReturnType<typeof vi.fn>;
  let toastShow: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    handleAuthError = vi.fn();
    clearSession = vi.fn();
    toastShow = vi.fn();

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        {
          provide: AuthService,
          useValue: {
            getToken: () => 'fake-token',
            handleAuthError,
            clearSession,
          },
        },
        {
          provide: ToastService,
          useValue: {
            show: toastShow,
          },
        },
      ],
    });

    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gắn Bearer token và gọi handleAuthError (đăng xuất) khi gặp 401', () => {
    let errStatus = 0;
    http.get('/api/test').subscribe({
      error: (err) => { errStatus = err.status; },
    });

    const req = httpMock.expectOne('/api/test');
    expect(req.request.headers.get('Authorization')).toBe('Bearer fake-token');
    req.flush({ message: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

    expect(errStatus).toBe(401);
    expect(handleAuthError).toHaveBeenCalledTimes(1);
    expect(toastShow).not.toHaveBeenCalled();
  });

  it('không đăng xuất, hiện toast tiếng Việt và trả lỗi về cho nơi gọi khi gặp 403', () => {
    let errStatus = 0;
    http.get('/api/forbidden').subscribe({
      error: (err) => { errStatus = err.status; },
    });

    const req = httpMock.expectOne('/api/forbidden');
    req.flush({ message: 'Forbidden' }, { status: 403, statusText: 'Forbidden' });

    expect(errStatus).toBe(403);
    expect(handleAuthError).not.toHaveBeenCalled();
    expect(toastShow).toHaveBeenCalledWith('Bạn không có quyền thực hiện thao tác này', 'warning');
  });

  it('trên trang công khai (/products), gặp 401 chỉ xoá phiên và hiện toast thay vì ép chuyển /login', () => {
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/products');

    http.get('/api/products').subscribe({ error: () => {} });
    const req = httpMock.expectOne('/api/products');
    req.flush({ message: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

    expect(clearSession).toHaveBeenCalledTimes(1);
    expect(handleAuthError).not.toHaveBeenCalled();
    expect(toastShow).toHaveBeenCalledWith('Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại', 'warning');
  });
});
