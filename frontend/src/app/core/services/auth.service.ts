import { Injectable, inject, signal, computed } from '@angular/core';
import { CartService } from './cart.service';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { Observable, tap, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { AuthResponse, LoginRequest, RegisterRequest, UserInfo } from '../models/auth.model';

const TOKEN_KEY = 'minimart_token';
const USER_KEY  = 'minimart_user';

export const SUPPORTED_ROLES = ['Admin', 'Cashier', 'Stockkeeper', 'Customer'] as const;
export const UNSUPPORTED_ROLE_MESSAGE = 'Tài khoản này chưa được hỗ trợ trên giao diện hiện tại.';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly baseUrl = `${environment.apiUrl}/api/auth`;
  private readonly cart = inject(CartService);

  // Reactive state bằng Angular Signals
  private _user = signal<AuthResponse | null>(this.loadUser());
  readonly currentUser = this._user.asReadonly();
  readonly isLoggedIn = computed(() => !!this._user());
  readonly userRole   = computed(() => this._user()?.role ?? '');
  readonly fullName   = computed(() => this._user()?.fullName ?? '');

  isSupportedRole(role: string = this.userRole()): boolean {
    return (SUPPORTED_ROLES as readonly string[]).includes(role);
  }

  /** Role-specific landing page used by login, the brand link, and the root route. */
  homePathForRole(role: string = this.userRole()): string {
    switch (role) {
      case 'Admin': return '/reports';
      case 'Cashier': return '/pos';
      case 'Stockkeeper': return '/inventory';
      case 'Customer': return '/products';
      default: return '/login';
    }
  }

  constructor(private http: HttpClient, private router: Router) {}

  // ─── Đăng nhập ───────────────────────────────────────────────
  login(payload: LoginRequest): Observable<ApiResponse<AuthResponse>> {
    return this.http
      .post<ApiResponse<AuthResponse>>(`${this.baseUrl}/login`, payload)
      .pipe(
        tap(res => {
          if (res.success && res.data) {
            if (!this.isSupportedRole(res.data.role)) {
              this.clearSession();
              return;
            }
            this.saveSession(res.data);
          }
        })
      );
  }

  // ─── Đăng ký ─────────────────────────────────────────────────
  register(payload: RegisterRequest): Observable<ApiResponse<UserInfo>> {
    const username = payload.username?.trim() || payload.email.trim().split('@')[0];
    return this.http.post<ApiResponse<UserInfo>>(`${this.baseUrl}/register`, { ...payload, username });
  }

  me(): Observable<ApiResponse<UserInfo>> {
    return this.http.get<ApiResponse<UserInfo>>(`${this.baseUrl}/me`);
  }

  refreshToken(): Observable<ApiResponse<AuthResponse>> {
    // AuthService does not currently expose a refresh-token endpoint.
    return throwError(() => new Error('AuthService does not provide a refresh-token endpoint.'));
  }

  handleAuthError(error: HttpErrorResponse): void {
    if (error.status === 401) {
      this.logout();
    }
  }

  clearSession(): void {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this._user.set(null);
  }

  // ─── Đăng xuất ───────────────────────────────────────────────
  logout(): void {
    this.clearSession();
    // Đăng xuất chủ động: xoá giỏ storefront & giỏ POS để bảo vệ riêng tư trên máy dùng chung
    this.cart.clear();
    this.cart.clearPos();
    this.router.navigate(['/login']);
  }

  // ─── Lấy JWT token (dùng cho Interceptor) ────────────────────
  getToken(): string | null {
    return localStorage.getItem(TOKEN_KEY);
  }

  // ─── Helpers ─────────────────────────────────────────────────
  private saveSession(user: AuthResponse): void {
    const token = user.accessToken || user.token;
    if (!token) {
      throw new Error('Login response did not include a token.');
    }
    localStorage.setItem(TOKEN_KEY, token);
    user = { ...user, token };
    localStorage.setItem(USER_KEY, JSON.stringify(user));
    this._user.set(user);
  }

  private loadUser(): AuthResponse | null {
    try {
      const raw = localStorage.getItem(USER_KEY);
      if (!raw) return null;
      const parsed = JSON.parse(raw) as AuthResponse;
      // Khi tải lại trang (F5) với token của role chưa hỗ trợ, tự xoá phiên tránh vòng lặp chuyển hướng
      if (!parsed || !this.isSupportedRole(parsed.role)) {
        localStorage.removeItem(TOKEN_KEY);
        localStorage.removeItem(USER_KEY);
        return null;
      }
      return parsed;
    } catch {
      return null;
    }
  }
}
