import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';

export type PromotionDiscountType = 'Percentage' | 'FixedAmount';

export interface PromotionApiDto {
  id: number;
  code: string;
  name: string;
  description: string;
  discountType: PromotionDiscountType | string;
  discountValue: number;
  maxDiscountAmount?: number | null;
  minOrderAmount: number;
  startDate: string;
  endDate: string;
  usageLimit: number;
  usedCount: number;
  isActive: boolean;
  allowCashierSend?: boolean;
}

export interface SavePromotionApiRequest {
  code: string;
  name: string;
  description: string;
  discountType: PromotionDiscountType;
  discountValue: number;
  maxDiscountAmount?: number | null;
  minOrderAmount: number;
  startDate: string;
  endDate: string;
  usageLimit: number;
  isActive: boolean;
  allowCashierSend?: boolean;
}

export interface CalculatePromotionApiRequest {
  promoCode: string;
  orderTotal: number;
  customerId?: string | null;
}

export interface CalculatePromotionApiResult {
  isValid: boolean;
  promotionId?: number | null;
  promoCode: string;
  discountAmount: number;
  finalTotal: number;
  message: string;
}

/**
 * Service gọi API thật của PromotionService qua API Gateway (`/api/promotions`).
 * Chỉ sử dụng khi `environment.demoMode === false`.
 *
 * Lưu ý quan trọng: POS chỉ gọi `calculate()` để xem trước/áp dụng mức giảm giá.
 * KHÔNG gọi `record-usage` riêng từ POS vì `POST /api/orders` (OrderService) tự ghi nhận lượt dùng mã.
 */
@Injectable({ providedIn: 'root' })
export class PromotionApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/promotions`;

  getPromotions(activeOnly?: boolean, cashierSendableOnly?: boolean): Observable<ApiResponse<PromotionApiDto[]>> {
    let params = new HttpParams();
    if (typeof activeOnly === 'boolean') {
      params = params.set('activeOnly', String(activeOnly));
    }
    if (typeof cashierSendableOnly === 'boolean') {
      params = params.set('cashierSendableOnly', String(cashierSendableOnly));
    }
    return this.http.get<ApiResponse<PromotionApiDto[]>>(this.baseUrl, { params });
  }

  getByCode(code: string): Observable<ApiResponse<PromotionApiDto>> {
    return this.http.get<ApiResponse<PromotionApiDto>>(
      `${this.baseUrl}/code/${encodeURIComponent(code.trim().toUpperCase())}`,
    );
  }

  createPromotion(payload: SavePromotionApiRequest): Observable<ApiResponse<PromotionApiDto>> {
    return this.http.post<ApiResponse<PromotionApiDto>>(this.baseUrl, payload);
  }

  updatePromotion(id: number, payload: SavePromotionApiRequest): Observable<ApiResponse<PromotionApiDto>> {
    return this.http.put<ApiResponse<PromotionApiDto>>(`${this.baseUrl}/${id}`, payload);
  }

  deletePromotion(id: number): Observable<ApiResponse<boolean>> {
    return this.http.delete<ApiResponse<boolean>>(`${this.baseUrl}/${id}`);
  }

  calculate(payload: CalculatePromotionApiRequest): Observable<ApiResponse<CalculatePromotionApiResult>> {
    return this.http.post<ApiResponse<CalculatePromotionApiResult>>(`${this.baseUrl}/calculate`, payload);
  }
}
