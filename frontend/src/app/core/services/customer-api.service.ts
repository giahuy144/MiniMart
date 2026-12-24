import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { PagedApiResponse } from './product-api.service';

export interface CustomerApiDto {
  id: number;
  userId?: string | null;
  fullName: string;
  phoneNumber?: string | null;
  email: string;
  address: string;
  points: number;
  totalSpent: number;
  tier: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateCustomerApiRequest {
  fullName: string;
  phoneNumber: string;
  email: string;
  address: string;
}

export interface UpdateCustomerApiRequest {
  fullName: string;
  phoneNumber: string;
  email: string;
  address: string;
}

export interface CustomerOrderApiDto {
  id: string;
  orderNumber: string;
  customerId?: number | null;
  subTotal: number;
  discountAmount: number;
  totalAmount: number;
  promotionCode: string;
  status: string;
  paymentStatus: string;
  createdAt: string;
}

export interface CustomerNotificationApiDto {
  id: number;
  batchId: number;
  productId: number;
  batchCode: string;
  expiryDate: string;
  discountPercent: number;
  title: string;
  message: string;
  isRead: boolean;
  createdAt: string;
}

export interface CustomerQueryParams {
  search?: string;
  tier?: string;
  isActive?: boolean;
  page?: number;
  pageSize?: number;
}

/**
 * Chuyển đổi hạng thẻ từ backend ("Thường" | "Bạc" | "Vàng" | "Kim Cương")
 * sang nhãn hiển thị và tỷ lệ chiết khấu dùng trên giao diện backoffice/POS.
 */
export function mapCustomerTierMeta(tier: string): { label: string; discountRate: number } {
  const norm = (tier || '').trim().toLowerCase();
  if (norm.includes('kim')) return { label: 'Kim cương (-8%)', discountRate: 0.08 };
  if (norm.includes('vàng') || norm.includes('gold')) return { label: 'Hạng Vàng (-5%)', discountRate: 0.05 };
  if (norm.includes('bạc') || norm.includes('silver')) return { label: 'Hạng Bạc (-2%)', discountRate: 0.02 };
  return { label: 'Thành viên', discountRate: 0 };
}

/**
 * Service gọi API thật của CustomerService qua API Gateway (`/api/customers`).
 * Chỉ sử dụng khi `environment.demoMode === false`.
 */
@Injectable({ providedIn: 'root' })
export class CustomerApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/customers`;

  getCustomers(query: CustomerQueryParams = {}): Observable<PagedApiResponse<CustomerApiDto>> {
    let params = new HttpParams()
      .set('page', query.page ?? 1)
      .set('pageSize', query.pageSize ?? 20);
    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.tier?.trim()) {
      params = params.set('tier', query.tier.trim());
    }
    if (typeof query.isActive === 'boolean') {
      params = params.set('isActive', String(query.isActive));
    }
    return this.http.get<PagedApiResponse<CustomerApiDto>>(this.baseUrl, { params });
  }

  getCustomerById(id: number): Observable<ApiResponse<CustomerApiDto>> {
    return this.http.get<ApiResponse<CustomerApiDto>>(`${this.baseUrl}/${id}`);
  }

  getByPhone(phone: string): Observable<ApiResponse<CustomerApiDto>> {
    const normalized = phone.replace(/\D/g, '');
    return this.http.get<ApiResponse<CustomerApiDto>>(
      `${this.baseUrl}/by-phone/${encodeURIComponent(normalized)}`,
    );
  }

  createCustomer(payload: CreateCustomerApiRequest): Observable<ApiResponse<CustomerApiDto>> {
    return this.http.post<ApiResponse<CustomerApiDto>>(this.baseUrl, payload);
  }

  updateCustomer(id: number, payload: UpdateCustomerApiRequest): Observable<ApiResponse<CustomerApiDto>> {
    return this.http.put<ApiResponse<CustomerApiDto>>(`${this.baseUrl}/${id}`, payload);
  }

  updateStatus(id: number, isActive: boolean): Observable<ApiResponse<CustomerApiDto>> {
    return this.http.patch<ApiResponse<CustomerApiDto>>(`${this.baseUrl}/${id}/status`, { isActive });
  }

  getCustomerOrders(id: number, page = 1, pageSize = 20): Observable<PagedApiResponse<CustomerOrderApiDto>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedApiResponse<CustomerOrderApiDto>>(`${this.baseUrl}/${id}/orders`, { params });
  }

  getMyNotifications(): Observable<ApiResponse<CustomerNotificationApiDto[]>> {
    return this.http.get<ApiResponse<CustomerNotificationApiDto[]>>(`${this.baseUrl}/me/notifications`);
  }

  markNotificationAsRead(id: number): Observable<ApiResponse<boolean>> {
    return this.http.post<ApiResponse<boolean>>(`${this.baseUrl}/me/notifications/${id}/read`, {});
  }

  sendInboxMessage(payload: SendInboxMessageApiRequest): Observable<ApiResponse<SendInboxMessageApiResponse>> {
    return this.http.post<ApiResponse<SendInboxMessageApiResponse>>(`${this.baseUrl}/inbox/send`, payload);
  }

  getInboxHistory(page = 1, pageSize = 20): Observable<ApiResponse<PagedInboxHistoryApiResponse>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<ApiResponse<PagedInboxHistoryApiResponse>>(`${this.baseUrl}/inbox/history`, { params });
  }

  getMyInbox(page = 1, pageSize = 20): Observable<ApiResponse<PagedInboxApiResponse>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<ApiResponse<PagedInboxApiResponse>>(`${this.baseUrl}/me/inbox`, { params });
  }

  markInboxAsRead(id: number): Observable<ApiResponse<boolean>> {
    return this.http.post<ApiResponse<boolean>>(`${this.baseUrl}/me/inbox/${id}/read`, {});
  }
}

export interface CustomerInboxMessageApiDto {
  id: number;
  customerId: number;
  type: string;
  title: string;
  content: string;
  promoCode?: string | null;
  referenceId?: string | null;
  senderName?: string | null;
  senderRole?: string | null;
  isRead: boolean;
  readAt?: string | null;
  createdAt: string;
}

export interface PagedInboxApiResponse {
  items: CustomerInboxMessageApiDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  unreadCount: number;
}

export interface SendInboxMessageApiRequest {
  targetType: 'Customer' | 'Tier' | 'All';
  customerId?: number | null;
  tier?: string | null;
  type: 'General' | 'Promotion' | 'Discount';
  title: string;
  content: string;
  promoCode?: string | null;
  referenceId?: string | null;
}

export interface SendInboxMessageApiResponse {
  sentCount: number;
}

export interface InboxSendHistoryApiDto {
  id: number;
  customerId: number;
  customerName: string;
  customerPhone: string;
  title: string;
  promoCode?: string | null;
  senderUserId?: string | null;
  senderName?: string | null;
  senderRole?: string | null;
  createdAt: string;
}

export interface PagedInboxHistoryApiResponse {
  items: InboxSendHistoryApiDto[];
  page: number;
  pageSize: number;
  totalCount: number;
}
