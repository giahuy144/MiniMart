import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';

export interface ProductApiDto {
  id: number;
  barcode: string;
  sku: string;
  name: string;
  description: string;
  unit: string;
  costPrice: number;
  sellingPrice: number;
  imageUrl: string;
  categoryId: number;
  categoryName: string;
  supplierId?: number | null;
  supplierName?: string | null;
  status: string;
  createdAt: string;
  updatedAt?: string | null;
}

export interface CategoryApiDto {
  id: number;
  name: string;
  description: string;
  productCount: number;
}

export interface PagedApiResponse<T> extends ApiResponse<T[]> {
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export interface CreateProductApiRequest {
  barcode: string;
  sku: string;
  name: string;
  description: string;
  unit: string;
  costPrice: number;
  sellingPrice: number;
  imageUrl: string;
  categoryId: number;
  supplierId?: number | null;
}

/**
 * Service gọi API thật của ProductService qua API Gateway (`/api/products`).
 * Chỉ sử dụng khi `environment.demoMode === false`.
 */
@Injectable({ providedIn: 'root' })
export class ProductApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/products`;

  getProducts(page = 1, pageSize = 200, search = ''): Observable<PagedApiResponse<ProductApiDto>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (search.trim()) {
      params = params.set('search', search.trim());
    }
    return this.http.get<PagedApiResponse<ProductApiDto>>(this.baseUrl, { params });
  }

  getCategories(): Observable<CategoryApiDto[]> {
    return this.http
      .get<CategoryApiDto[] | ApiResponse<CategoryApiDto[]>>(`${this.baseUrl}/categories`)
      .pipe(
        map((res) => {
          if (Array.isArray(res)) return res;
          return res?.data ?? [];
        }),
      );
  }

  getProductById(id: number): Observable<ApiResponse<ProductApiDto>> {
    return this.http.get<ApiResponse<ProductApiDto>>(`${this.baseUrl}/${id}`);
  }

  createProduct(payload: CreateProductApiRequest): Observable<ApiResponse<ProductApiDto>> {
    return this.http.post<ApiResponse<ProductApiDto>>(this.baseUrl, payload);
  }
}
