import { HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { of, delay } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponse, LoginRequest, RegisterRequest, UserInfo } from '../models/auth.model';

const DEMO_USERS_KEY = 'minimart_demo_users';

interface DemoUserRecord extends UserInfo {
  password: string;
}

const DEFAULT_DEMO_USERS: DemoUserRecord[] = [
  {
    id: 'demo-admin-1',
    username: 'admin',
    fullName: 'Quản trị viên MiniMart',
    email: 'admin@minimart.vn',
    phoneNumber: '0901000001',
    role: 'Admin',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
    password: 'demo',
  },
  {
    id: 'demo-cashier-1',
    username: 'cashier',
    fullName: 'Thu ngân MiniMart',
    email: 'cashier@minimart.vn',
    phoneNumber: '0901000002',
    role: 'Cashier',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
    password: 'demo',
  },
  {
    id: 'demo-stock-1',
    username: 'stock',
    fullName: 'Thủ kho MiniMart',
    email: 'stock@minimart.vn',
    phoneNumber: '0901000003',
    role: 'Stockkeeper',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
    password: 'demo',
  },
  {
    id: 'demo-customer-1',
    username: 'customer',
    fullName: 'Khách hàng Demo',
    email: 'customer@minimart.vn',
    phoneNumber: '0901000004',
    role: 'Customer',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
    password: 'demo',
  },
];

function getDemoUsers(): DemoUserRecord[] {
  try {
    const raw = localStorage.getItem(DEMO_USERS_KEY);
    const saved = raw ? (JSON.parse(raw) as DemoUserRecord[]) : [];
    return [...DEFAULT_DEMO_USERS, ...saved];
  } catch {
    return [...DEFAULT_DEMO_USERS];
  }
}

function saveDemoUser(user: DemoUserRecord): void {
  try {
    const raw = localStorage.getItem(DEMO_USERS_KEY);
    const saved = raw ? (JSON.parse(raw) as DemoUserRecord[]) : [];
    saved.push(user);
    localStorage.setItem(DEMO_USERS_KEY, JSON.stringify(saved));
  } catch {
    // Ignore storage errors in demo mode
  }
}

function inferRoleFromEmail(email: string): string {
  const lower = email.toLowerCase();
  if (lower.includes('admin')) return 'Admin';
  if (lower.includes('cashier') || lower.includes('thungan')) return 'Cashier';
  if (lower.includes('stock') || lower.includes('kho')) return 'Stockkeeper';
  return 'Customer';
}

export const demoMockInterceptor: HttpInterceptorFn = (req, next) => {
  if (!environment.demoMode || !req.url.includes('/api/') || !req.url.includes('localhost:5000')) {
    return next(req);
  }

  // POST /api/auth/login
  if (req.method === 'POST' && req.url.endsWith('/api/auth/login')) {
    const body = (req.body || {}) as LoginRequest;
    const email = (body.email || '').trim().toLowerCase();
    const matched = getDemoUsers().find((u) => u.email.toLowerCase() === email);

    const role = matched?.role ?? inferRoleFromEmail(email);
    const authData: AuthResponse = {
      token: `demo-jwt-token-${Date.now()}`,
      userId: matched?.id ?? `demo-user-${Date.now()}`,
      username: matched?.username ?? email.split('@')[0] ?? 'demo',
      fullName: matched?.fullName ?? (email.split('@')[0] || 'Người dùng Demo'),
      email,
      phoneNumber: matched?.phoneNumber ?? '0900000000',
      role,
      expiresAt: new Date(Date.now() + 24 * 60 * 60 * 1000).toISOString(),
    };

    return of(
      new HttpResponse({
        status: 200,
        body: { success: true, message: 'Đăng nhập thành công (Demo)', data: authData },
      }),
    ).pipe(delay(200));
  }

  // POST /api/auth/register
  if (req.method === 'POST' && req.url.endsWith('/api/auth/register')) {
    const body = (req.body || {}) as RegisterRequest;
    const email = (body.email || '').trim().toLowerCase();
    const phone = (body.phoneNumber || '').trim();

    if (!phone || !/^(\+84|0)[0-9]{8,10}$/.test(phone)) {
      return of(
        new HttpResponse({
          status: 200,
          body: {
            success: false,
            message: 'Số điện thoại không đúng định dạng (ví dụ: 0901234567 hoặc +84901234567).',
            data: null,
          },
        }),
      ).pipe(delay(200));
    }

    const users = getDemoUsers();
    const existing = users.find((u) => u.email.toLowerCase() === email);
    if (existing) {
      return of(
        new HttpResponse({
          status: 200,
          body: { success: false, message: 'Email này đã được đăng ký.', data: null },
        }),
      ).pipe(delay(200));
    }

    const duplicatePhone = users.find((u) => (u.phoneNumber || '').trim() === phone);
    if (duplicatePhone) {
      return of(
        new HttpResponse({
          status: 200,
          body: { success: false, message: 'Số điện thoại này đã được đăng ký.', data: null },
        }),
      ).pipe(delay(200));
    }

    const newUser: DemoUserRecord = {
      id: `demo-user-${Date.now()}`,
      username: body.username?.trim() || email.split('@')[0] || 'user',
      fullName: body.fullName?.trim() || 'Khách hàng mới',
      email,
      phoneNumber: phone,
      role: 'Customer',
      isActive: true,
      createdAt: new Date().toISOString(),
      password: body.password,
    };
    saveDemoUser(newUser);

    const { password: _, ...userInfo } = newUser;
    return of(
      new HttpResponse({
        status: 200,
        body: { success: true, message: 'Đăng ký thành công (Demo)', data: userInfo },
      }),
    ).pipe(delay(250));
  }

  // GET /api/customers/by-user/:userId
  if (req.method === 'GET' && req.url.includes('/api/customers/by-user/')) {
    return of(
      new HttpResponse({
        status: 200,
        body: { success: true, data: { id: 1 } },
      }),
    ).pipe(delay(150));
  }

  // GET /api/auth/me (profile demo)
  if (req.method === 'GET' && req.url.endsWith('/api/auth/me')) {
    const rawUser = localStorage.getItem('minimart_user');
    const u = rawUser ? JSON.parse(rawUser) : {};
    return of(
      new HttpResponse({
        status: 200,
        body: {
          success: true,
          message: 'OK (Demo)',
          data: {
            id: u.userId || 'demo-id',
            username: u.username || 'demo',
            fullName: u.fullName || 'Người dùng Demo',
            email: u.email || 'demo@minimart.vn',
            phoneNumber: u.phoneNumber || '0900000004',
            role: u.role || 'Customer',
            isActive: true,
            createdAt: '2026-01-01T00:00:00Z',
          },
        },
      }),
    ).pipe(delay(120));
  }

  // PUT /api/auth/profile & PUT /api/auth/change-password (demo)
  if (req.method === 'PUT' && (req.url.endsWith('/api/auth/profile') || req.url.endsWith('/api/auth/change-password'))) {
    return of(
      new HttpResponse({
        status: 200,
        body: { success: true, message: 'Đã cập nhật (Demo)', data: req.url.endsWith('/change-password') ? true : req.body },
      }),
    ).pipe(delay(120));
  }

  // GET/PUT /api/customers/me & history/orders (demo)
  if (req.url.endsWith('/api/customers/me')) {
    return of(
      new HttpResponse({
        status: 200,
        body: {
          success: true,
          message: 'OK (Demo)',
          data: {
            id: 1, userId: 'demo-cust', fullName: 'Nguyễn Văn Khách', phoneNumber: '0900000004',
            email: 'customer@gmail.com', address: 'TP. Quy Nhơn', points: 120, totalSpent: 1200000,
            tier: 'Bạc', isActive: true, createdAt: '2026-01-01T00:00:00Z',
          },
        },
      }),
    ).pipe(delay(120));
  }
  if (req.url.includes('/api/customers/me/points/history') || req.url.includes('/api/customers/me/orders')) {
    return of(
      new HttpResponse({
        status: 200,
        body: { success: true, page: 1, pageSize: 10, totalItems: 0, totalPages: 0, data: [] },
      }),
    ).pipe(delay(120));
  }

  // GET /api/orders
  if (req.method === 'GET' && req.url.includes('/api/orders')) {
    return of(
      new HttpResponse({
        status: 200,
        body: {
          success: true,
          data: [
            {
              id: 'ord-demo-1001',
              orderNumber: 'MM-20261128-001',
              status: 'Hoàn thành',
              paymentStatus: 'Đã thanh toán',
              totalAmount: 185000,
              createdAt: '2026-11-28T09:30:00Z',
              details: [
                { productName: 'Sữa tươi Vinamilk 1L', quantity: 2 },
                { productName: 'Bánh mì sandwich nguyên cám', quantity: 1 },
                { productName: 'Trứng gà ta (Hộp 10 quả)', quantity: 1 },
              ],
            },
            {
              id: 'ord-demo-1002',
              orderNumber: 'MM-20261125-014',
              status: 'Đang giao',
              paymentStatus: 'Thanh toán khi nhận hàng',
              totalAmount: 320000,
              createdAt: '2026-11-25T15:45:00Z',
              details: [
                { productName: 'Gạo ST25 Túi 5kg', quantity: 1 },
                { productName: 'Dầu ăn Neptune 1L', quantity: 2 },
              ],
            },
          ],
        },
      }),
    ).pipe(delay(200));
  }

  return next(req);
};
