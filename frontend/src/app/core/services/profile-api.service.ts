import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { UserInfo } from '../models/auth.model';
import { CustomerApiDto, CustomerOrderApiDto } from './customer-api.service';
import { PagedApiResponse } from './product-api.service';

export interface UpdateAuthProfileRequest {
  fullName: string;
  phoneNumber: string;
}

export interface ChangePasswordRequest {
  oldPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export interface UpdateCustomerMeRequest {
  fullName: string;
  phoneNumber: string;
  email: string;
  address: string;
}

export interface PointHistoryApiDto {
  id: number;
  customerId: number;
  pointsChanged: number;
  pointsBalanceAfter: number;
  transactionType: string;
  referenceId: string;
  reason: string;
  createdAt: string;
}

export interface TierProgress {
  currentTier: string;
  nextTier: string | null;
  nextThreshold: number | null;
  progressPct: number;
  remaining: number;
}

/**
 * Tính tiến độ lên hạng kế tiếp theo đúng ngưỡng `Customer.UpdateTier()` ở backend:
 * Thường (< 1tr) → Bạc (1tr) → Vàng (5tr) → Kim Cương (10tr).
 */
export function computeTierProgress(totalSpent: number): TierProgress {
  const spent = Math.max(0, Number(totalSpent) || 0);
  if (spent >= 10_000_000) {
    return { currentTier: 'Kim Cương', nextTier: null, nextThreshold: null, progressPct: 100, remaining: 0 };
  }
  if (spent >= 5_000_000) {
    return {
      currentTier: 'Vàng',
      nextTier: 'Kim Cương',
      nextThreshold: 10_000_000,
      progressPct: Math.min(100, Math.round(((spent - 5_000_000) / 5_000_000) * 100)),
      remaining: 10_000_000 - spent,
    };
  }
  if (spent >= 1_000_000) {
    return {
      currentTier: 'Bạc',
      nextTier: 'Vàng',
      nextThreshold: 5_000_000,
      progressPct: Math.min(100, Math.round(((spent - 1_000_000) / 4_000_000) * 100)),
      remaining: 5_000_000 - spent,
    };
  }
  return {
    currentTier: 'Thường',
    nextTier: 'Bạc',
    nextThreshold: 1_000_000,
    progressPct: Math.min(100, Math.round((spent / 1_000_000) * 100)),
    remaining: 1_000_000 - spent,
  };
}

/**
 * Service gọi API hồ sơ cá nhân dùng chung cho cả 4 role (`Admin`, `Cashier`, `Stockkeeper`, `Customer`).
 */
@Injectable({ providedIn: 'root' })
export class ProfileApiService {
  private readonly http = inject(HttpClient);
  private readonly authUrl = `${environment.apiUrl}/api/auth`;
  private readonly customerUrl = `${environment.apiUrl}/api/customers`;

  getAuthMe(): Observable<ApiResponse<UserInfo>> {
    return this.http.get<ApiResponse<UserInfo>>(`${this.authUrl}/me`);
  }

  updateAuthProfile(payload: UpdateAuthProfileRequest): Observable<ApiResponse<UserInfo>> {
    return this.http.put<ApiResponse<UserInfo>>(`${this.authUrl}/profile`, payload);
  }

  changePassword(payload: ChangePasswordRequest): Observable<ApiResponse<boolean>> {
    return this.http.put<ApiResponse<boolean>>(`${this.authUrl}/change-password`, payload);
  }

  getCustomerMe(): Observable<ApiResponse<CustomerApiDto>> {
    return this.http.get<ApiResponse<CustomerApiDto>>(`${this.customerUrl}/me`);
  }

  updateCustomerMe(payload: UpdateCustomerMeRequest): Observable<ApiResponse<CustomerApiDto>> {
    return this.http.put<ApiResponse<CustomerApiDto>>(`${this.customerUrl}/me`, payload);
  }

  getMyPointsHistory(page = 1, pageSize = 10): Observable<PagedApiResponse<PointHistoryApiDto>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedApiResponse<PointHistoryApiDto>>(`${this.customerUrl}/me/points/history`, { params });
  }

  getMyOrders(page = 1, pageSize = 5): Observable<PagedApiResponse<CustomerOrderApiDto>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedApiResponse<CustomerOrderApiDto>>(`${this.customerUrl}/me/orders`, { params });
  }
}
