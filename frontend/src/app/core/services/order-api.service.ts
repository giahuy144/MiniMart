import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { PagedApiResponse } from './product-api.service';

export type OrderPaymentMethod = 'Cash' | 'Banking' | 'Card';

export interface OrderDetailApiDto {
  id: number;
  productId: number;
  barcode: string;
  productName: string;
  unitPrice: number;
  quantity: number;
  totalPrice: number;
}

export interface OrderPaymentApiDto {
  id: number;
  paymentMethod: OrderPaymentMethod | string;
  amount: number;
  transactionReference: string;
  status: string;
  paymentTime: string;
}

export interface OrderApiDto {
  id: string;
  orderNumber: string;
  customerId?: number | null;
  customerName: string;
  customerPhone: string;
  createdBy: string;
  subTotal: number;
  discountAmount: number;
  totalAmount: number;
  promotionCode: string;
  status: string;
  paymentStatus: string;
  notes: string;
  createdAt: string;
  details: OrderDetailApiDto[];
  payments: OrderPaymentApiDto[];
}

export interface CreateOrderApiRequest {
  customerId?: number | null;
  customerName?: string | null;
  customerPhone?: string | null;
  promotionCode?: string | null;
  paymentMethod: OrderPaymentMethod;
  redeemPoints?: number | null;
  notes?: string;
  items: Array<{
    productId: number;
    quantity: number;
  }>;
}

export interface OrderQueryParams {
  status?: string;
  search?: string;
  customerId?: number;
  fromDate?: string;
  toDate?: string;
  page?: number;
  pageSize?: number;
}

export function mapPaymentMethodLabel(method: string): string {
  const norm = (method || '').toLowerCase();
  if (norm === 'banking' || norm === 'transfer') return 'Chuyển khoản';
  if (norm === 'card') return 'Thẻ';
  return 'Tiền mặt';
}

export function mapOrderStatusLabel(status: string): 'Hoàn thành' | 'Đang xử lý' | 'Đã hủy' {
  const norm = (status || '').toLowerCase();
  if (norm === 'cancelled' || norm === 'failed' || norm === 'đã hủy') return 'Đã hủy';
  if (norm === 'confirmed' || norm === 'completed' || norm === 'hoàn thành') return 'Hoàn thành';
  return 'Đang xử lý';
}

/**
 * Service gọi API thật của OrderService qua API Gateway (`/api/orders`).
 * Chỉ sử dụng khi `environment.demoMode === false`.
 *
 * Lưu ý quan trọng: `POST /api/orders` đã TỰ trừ kho, tính & ghi nhận mã khuyến mãi,
 * đổi/cộng điểm khách hàng và tạo payment. Frontend KHÔNG gọi thêm các endpoint đó.
 */
@Injectable({ providedIn: 'root' })
export class OrderApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/orders`;

  getOrders(query: OrderQueryParams = {}): Observable<PagedApiResponse<OrderApiDto>> {
    let params = new HttpParams()
      .set('page', query.page ?? 1)
      .set('pageSize', query.pageSize ?? 20);
    if (query.status?.trim()) params = params.set('status', query.status.trim());
    if (query.search?.trim()) params = params.set('search', query.search.trim());
    if (query.customerId && query.customerId > 0) params = params.set('customerId', query.customerId);
    if (query.fromDate?.trim()) params = params.set('fromDate', query.fromDate.trim());
    if (query.toDate?.trim()) params = params.set('toDate', query.toDate.trim());
    return this.http.get<PagedApiResponse<OrderApiDto>>(this.baseUrl, { params });
  }

  getOrderById(id: string): Observable<ApiResponse<OrderApiDto>> {
    return this.http.get<ApiResponse<OrderApiDto>>(`${this.baseUrl}/${encodeURIComponent(id)}`);
  }

  createOrder(payload: CreateOrderApiRequest): Observable<ApiResponse<OrderApiDto>> {
    return this.http.post<ApiResponse<OrderApiDto>>(this.baseUrl, payload);
  }

  cancelOrder(id: string, reason = 'Hủy đơn từ giao diện quản lý'): Observable<ApiResponse<OrderApiDto>> {
    return this.http.post<ApiResponse<OrderApiDto>>(
      `${this.baseUrl}/${encodeURIComponent(id)}/cancel`,
      { reason },
    );
  }
}
