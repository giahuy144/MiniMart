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
  batchCode?: string | null;
  manufactureDate?: string | null;
  expiryDate?: string | null;
}

export type StockBatchStatus =
  | 'NORMAL'
  | 'NEAR_EXPIRY_20'
  | 'NEAR_EXPIRY_50'
  | 'EXPIRED'
  | 'RETURNED_TO_SUPPLIER'
  | 'DISPOSED';

export type DisposalRecordType = 'DISPOSAL' | 'RETURN_SUPPLIER';
export type DisposalRecordStatus = 'PENDING' | 'APPROVED';

export interface StockBatchApiDto {
  id: number;
  batchCode: string;
  productId: number;
  manufactureDate: string | null;
  expiryDate: string | null;
  initialQuantity: number;
  remainingQuantity: number;
  costPrice: number;
  discountPercent: number;
  status: StockBatchStatus;
  supplier: string;
  receivedAt: string;
}

export interface ImportStockBatchApiRequest {
  productId: number;
  batchCode?: string;
  manufactureDate?: string | null;
  expiryDate: string;
  quantity: number;
  costPrice: number;
  minStockLevel?: number;
  supplier?: string;
  referenceCode?: string;
  note?: string;
}

export interface DisposalRecordApiDto {
  id: number;
  recordCode: string;
  batchId: number;
  batchCode: string;
  productId: number;
  type: DisposalRecordType;
  quantity: number;
  costPrice: number;
  lossAmount: number;
  reason: string;
  createdBy: string;
  approvedBy: string | null;
  status: DisposalRecordStatus;
  createdAt: string;
  approvedAt: string | null;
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
    batchCode?: string;
    manufactureDate?: string | null;
    expiryDate?: string | null;
  }>;
}

export interface PublicProductAvailabilityApiDto {
  productId: number;
  availableQuantity: number;
  inStock: boolean;
  discountPercent: number;
  discountQuantity: number;
  earliestExpiryDate: string | null;
}

/**
 * Service gọi API thật của InventoryService qua API Gateway (`/api/inventory`).
 * Chỉ sử dụng khi `environment.demoMode === false`.
 */
@Injectable({ providedIn: 'root' })
export class InventoryApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/inventory`;

    getPublicAvailability(): Observable<ApiResponse<PublicProductAvailabilityApiDto[]>> {
    return this.http.get<ApiResponse<PublicProductAvailabilityApiDto[]>>(
      `${this.baseUrl}/public/availability`,
    );
  }
  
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

  importBatch(payload: ImportStockBatchApiRequest): Observable<ApiResponse<StockBatchApiDto>> {
    return this.http.post<ApiResponse<StockBatchApiDto>>(`${this.baseUrl}/import`, payload);
  }

  getBatches(productId?: number): Observable<ApiResponse<StockBatchApiDto[]>> {
    let params = new HttpParams();
    if (productId !== undefined) params = params.set('productId', productId);
    return this.http.get<ApiResponse<StockBatchApiDto[]>>(`${this.baseUrl}/batches`, { params });
  }

  getExpiringBatches(days = 30): Observable<ApiResponse<StockBatchApiDto[]>> {
    const params = new HttpParams().set('days', days);
    return this.http.get<ApiResponse<StockBatchApiDto[]>>(`${this.baseUrl}/batches/expiring`, { params });
  }

  disposeBatch(batchId: number, reason: string): Observable<ApiResponse<DisposalRecordApiDto>> {
    return this.http.post<ApiResponse<DisposalRecordApiDto>>(
      `${this.baseUrl}/batches/${batchId}/dispose`,
      { reason },
    );
  }

  returnBatchToSupplier(batchId: number, reason = 'Trả nhà cung cấp'): Observable<ApiResponse<DisposalRecordApiDto>> {
    return this.http.post<ApiResponse<DisposalRecordApiDto>>(
      `${this.baseUrl}/batches/${batchId}/return-supplier`,
      { reason },
    );
  }

  getDisposalRecords(
    status?: DisposalRecordStatus,
    from?: string,
    to?: string,
  ): Observable<ApiResponse<DisposalRecordApiDto[]>> {
    let params = new HttpParams();
    if (status) params = params.set('status', status);
    if (from) params = params.set('from', from);
    if (to) params = params.set('to', to);
    return this.http.get<ApiResponse<DisposalRecordApiDto[]>>(`${this.baseUrl}/disposals`, { params });
  }

  approveDisposalRecord(id: number): Observable<ApiResponse<DisposalRecordApiDto>> {
    return this.http.post<ApiResponse<DisposalRecordApiDto>>(`${this.baseUrl}/disposals/${id}/approve`, {});
  }
}
