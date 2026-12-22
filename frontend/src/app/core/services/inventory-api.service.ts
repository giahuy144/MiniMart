import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { PagedApiResponse } from './product-api.service';

export interface StockApiDto {
  id: number;
  productId: number;
  productName: string;
  barcode: string;
  quantity: number;
  minStockLevel: number;
  isLowStock: boolean;
  lastUpdated: string;
}

export interface AdjustStockApiRequest {
  quantity: number;
  reason: string;
  performedBy?: string;
}

export interface UpdateThresholdApiRequest {
  minStockLevel: number;
}

export interface ImportReceiptDetailApiDto {
  productId: number;
  productName: string;
  quantity: number;
  importPrice: number;
}

export interface ImportReceiptApiDto {
  id: number;
  receiptNumber: string;
  supplierId?: number | null;
  supplierName: string;
  createdBy: string;
  createdDate: string;
  totalAmount: number;
  status: string;
  note: string;
  details: ImportReceiptDetailApiDto[];
}

export interface CreateImportReceiptApiRequest {
  supplierId?: number | null;
  supplierName: string;
  createdBy: string;
  note: string;
  items: Array<{
    productId: number;
    productName: string;
    barcode: string;
    quantity: number;
    importPrice: number;
  }>;
}

/**
 * Service gọi API thật của InventoryService qua API Gateway (`/api/inventory`).
 * Chỉ sử dụng khi `environment.demoMode === false`.
 */
@Injectable({ providedIn: 'root' })
export class InventoryApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/inventory`;

  getStock(lowStockOnly = false, search = ''): Observable<ApiResponse<StockApiDto[]>> {
    let params = new HttpParams();
    if (lowStockOnly) params = params.set('lowStockOnly', 'true');
    if (search.trim()) params = params.set('search', search.trim());
    return this.http.get<ApiResponse<StockApiDto[]>>(`${this.baseUrl}/stock`, { params });
  }

  getStockByProductId(productId: number): Observable<ApiResponse<StockApiDto>> {
    return this.http.get<ApiResponse<StockApiDto>>(`${this.baseUrl}/stock/${productId}`);
  }

  adjustStock(productId: number, payload: AdjustStockApiRequest): Observable<ApiResponse<StockApiDto>> {
    return this.http.post<ApiResponse<StockApiDto>>(`${this.baseUrl}/stock/${productId}/adjust`, payload);
  }

  updateThreshold(productId: number, payload: UpdateThresholdApiRequest): Observable<ApiResponse<StockApiDto>> {
    return this.http.put<ApiResponse<StockApiDto>>(`${this.baseUrl}/stock/${productId}/threshold`, payload);
  }

  getImportReceipts(page = 1, pageSize = 20): Observable<ApiResponse<PagedApiResponse<ImportReceiptApiDto>>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<ApiResponse<PagedApiResponse<ImportReceiptApiDto>>>(`${this.baseUrl}/import-receipts`, { params });
  }

  createImportReceipt(payload: CreateImportReceiptApiRequest): Observable<ApiResponse<ImportReceiptApiDto>> {
    return this.http.post<ApiResponse<ImportReceiptApiDto>>(`${this.baseUrl}/import-receipts`, payload);
  }
}
