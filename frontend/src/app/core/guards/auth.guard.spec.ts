import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { authGuard, guestGuard, homeRedirectGuard, publicOrCustomerGuard, roleGuard } from './auth.guard';
import { AuthService } from '../services/auth.service';
import { routes } from '../../app.routes';

describe('Guards - ma trận phân quyền 28/28 và role chưa hỗ trợ', () => {
  const checkedPaths = ['reports', 'pos', 'products', 'inventory', 'back-orders', 'customers', 'promotions'];
  const matrix: Record<string, Record<string, true | string>> = {
    Admin: {
      reports: true, pos: true, products: true, inventory: true,
      'back-orders': true, customers: true, promotions: true,
    },
    Cashier: {
      reports: '/pos', pos: true, products: true, inventory: '/pos',
      'back-orders': true, customers: true, promotions: '/pos',
    },
    Stockkeeper: {
      reports: '/inventory', pos: '/inventory', products: '/inventory', inventory: true,
      'back-orders': '/inventory', customers: '/inventory', promotions: '/inventory',
    },
    Customer: {
      reports: '/products', pos: '/products', products: true, inventory: '/products',
      'back-orders': '/products', customers: '/products', promotions: '/products',
    },
  };

  function setupMockAuth(role: string, loggedIn = true) {
    const clearSession = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            isLoggedIn: () => loggedIn,
            userRole: () => role,
            isSupportedRole: (r = role) => ['Admin', 'Cashier', 'Stockkeeper', 'Customer'].includes(r),
            homePathForRole: (r = role) =>
              r === 'Admin' ? '/reports' : r === 'Cashier' ? '/pos' : r === 'Stockkeeper' ? '/inventory' : r === 'Customer' ? '/products' : '/login',
            clearSession,
          },
        },
      ],
    });
    return { router: TestBed.inject(Router), clearSession };
  }

  for (const role of Object.keys(matrix)) {
    for (const path of checkedPaths) {
      it(`role ${role} truy cập /${path}`, () => {
        const { router } = setupMockAuth(role, true);
        const routeDef = routes.find((r) => r.path === path)!;
        const snapshot = { data: routeDef.data ?? {} } as ActivatedRouteSnapshot;
        const result = TestBed.runInInjectionContext(() => roleGuard(snapshot, {} as RouterStateSnapshot));
        const expected = matrix[role][path];
        if (expected === true) {
          expect(result).toBe(true);
        } else {
          expect(result instanceof UrlTree).toBe(true);
          expect(router.serializeUrl(result as UrlTree)).toBe(expected);
        }
      });
    }
  }

  it('authGuard xoá phiên và chuyển /login?reason=unsupported-role với role PromotionManager', () => {
    const { router, clearSession } = setupMockAuth('PromotionManager', true);
    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/promotions' } as RouterStateSnapshot),
    );
    expect(clearSession).toHaveBeenCalledTimes(1);
    expect(router.serializeUrl(result as UrlTree)).toBe('/login?reason=unsupported-role');
  });

  it('guestGuard xoá phiên và cho phép mở /login (không vòng lặp) với role PromotionManager', () => {
    const { clearSession } = setupMockAuth('PromotionManager', true);
    const result = TestBed.runInInjectionContext(() =>
      guestGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );
    expect(clearSession).toHaveBeenCalledTimes(1);
    expect(result).toBe(true);
  });

  for (const role of ['Admin', 'Cashier', 'Stockkeeper', 'Customer']) {
    it(`authGuard cho phép ${role} truy cập /profile`, () => {
      setupMockAuth(role, true);
      const result = TestBed.runInInjectionContext(() =>
        authGuard({} as ActivatedRouteSnapshot, { url: '/profile' } as RouterStateSnapshot),
      );
      expect(result).toBe(true);
    });
  }

  it('authGuard chuyển guest từ /profile về /login?returnUrl=%2Fprofile', () => {
    const { router } = setupMockAuth('', false);
    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/profile' } as RouterStateSnapshot),
    );
    expect(router.serializeUrl(result as UrlTree)).toBe('/login?returnUrl=%2Fprofile');
  });

  it('authGuard xoá phiên và chuyển role lạ từ /profile về /login?reason=unsupported-role', () => {
    const { router, clearSession } = setupMockAuth('PromotionManager', true);
    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/profile' } as RouterStateSnapshot),
    );
    expect(clearSession).toHaveBeenCalledTimes(1);
    expect(router.serializeUrl(result as UrlTree)).toBe('/login?reason=unsupported-role');
  });

  it('guest vào "/" được chuyển về /products', () => {
    const { router } = setupMockAuth('', false);
    const result = TestBed.runInInjectionContext(() =>
      homeRedirectGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );
    expect(router.serializeUrl(result as UrlTree)).toBe('/products');
  });

  for (const path of ['products', 'cart']) {
    it(`guest được phép truy cập /${path}`, () => {
      setupMockAuth('', false);
      const routeDef = routes.find((r) => r.path === path)!;
      const result = TestBed.runInInjectionContext(() =>
        publicOrCustomerGuard({ data: routeDef.data ?? {} } as ActivatedRouteSnapshot, { url: `/${path}` } as RouterStateSnapshot),
      );
      expect(result).toBe(true);
    });
  }

  for (const path of ['orders', 'profile', 'reports', 'pos', 'inventory', 'back-orders', 'customers', 'promotions']) {
    it(`guest truy cập /${path} bị chuyển về /login?returnUrl=%2F${path}`, () => {
      const { router } = setupMockAuth('', false);
      const result = TestBed.runInInjectionContext(() =>
        authGuard({} as ActivatedRouteSnapshot, { url: `/${path}` } as RouterStateSnapshot),
      );
      expect(router.serializeUrl(result as UrlTree)).toBe(`/login?returnUrl=%2F${path}`);
    });
  }
});
