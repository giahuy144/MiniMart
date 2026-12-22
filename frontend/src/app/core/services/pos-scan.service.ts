import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Observable, catchError, forkJoin, map, of, switchMap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { StoreProduct } from './cart.service';

/** Dữ liệu sản phẩm trả về từ ProductService (GET /api/products/barcode/{barcode}). */
export interface PosProductDto {
  id: number;
  barcode: string;
  sku: string;
  name: string;
  description?: string;
  unit: string;
  costPrice?: number;
  sellingPrice: number;
  imageUrl?: string;
  categoryId?: number;
  categoryName?: string;
  supplierId?: number | null;
  status: string;
  expiryDate?: string | null;
}

/** Dữ liệu tồn kho trả về từ InventoryService (GET /api/inventory/stock/{productId}). */
export interface PosStockDto {
  id?: number;
  productId: number;
  productName?: string;
  barcode?: string;
  quantity: number;
  minStockLevel?: number;
  isLowStock?: boolean;
}

export interface PosScanProduct {
  productId: number;
  barcode: string;
  sku: string;
  name: string;
  unit: string;
  price: number;
  status: string;
  expiryDate: string | null;
}

export interface PosProductSummary {
  productId: number;
  barcode: string;
  sku: string;
  name: string;
  unit: string;
  price: number;
}

export type ScanErrorCode =
  | 'EMPTY'
  | 'NOT_FOUND'
  | 'INACTIVE'
  | 'EXPIRED'
  | 'OUT_OF_STOCK'
  | 'STOCK_UNAVAILABLE'
  | 'NETWORK_ERROR';

export interface PosScanSuccess {
  ok: true;
  product: PosScanProduct;
  stockQuantity: number;
  cartProduct: StoreProduct;
}

export interface PosScanFailure {
  ok: false;
  code: ScanErrorCode;
  message: string;
  product?: PosScanProduct;
}

export type PosScanResult = PosScanSuccess | PosScanFailure;

/** Chuẩn hóa mã vạch: bỏ khoảng trắng, giữ nguyên ký tự còn lại (mã vạch có thể phân biệt hoa/thường). */
export function normalizeBarcode(raw: string | null | undefined): string {
  return (raw ?? '').replace(/\s+/g, '').trim();
}

/**
 * Kiểm tra hạn sử dụng theo ngày (YYYY-MM-DD, múi giờ địa phương của máy POS).
 * Sản phẩm còn hạn trong suốt ngày hết hạn; hết hạn khi ngày hiện tại > ngày hết hạn.
 */
export function isProductExpired(expiryDate: string | null | undefined, now: Date = new Date()): boolean {
  if (!expiryDate) return false;
  const expDatePart = expiryDate.slice(0, 10);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(expDatePart)) return false;
  const nowDatePart = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(
    now.getDate(),
  ).padStart(2, '0')}`;
  return expDatePart < nowDatePart;
}

@Injectable({ providedIn: 'root' })
export class PosScanService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = `${environment.apiUrl}/api`;

  /**
   * Tra cứu sản phẩm theo mã vạch và kiểm tra điều kiện bán:
   * tồn tại → đang kinh doanh → chưa hết hạn → còn tồn kho.
   * Luôn trả về PosScanResult (không throw) để UI hiển thị thông báo thân thiện.
   */
  lookup(rawBarcode: string): Observable<PosScanResult> {
    const barcode = normalizeBarcode(rawBarcode);
    if (!barcode) {
      return of({ ok: false, code: 'EMPTY', message: 'Vui lòng nhập hoặc quét mã vạch.' });
    }

    const notFound: ApiResponse<PosProductDto> = {
      success: false,
      message: '',
      data: null,
      errors: null,
    };
    const stockNotFound: ApiResponse<PosStockDto> = {
      success: false,
      message: '',
      data: null,
      errors: null,
    };

    return this.http
      .get<ApiResponse<PosProductDto>>(`${this.apiBase}/products/barcode/${encodeURIComponent(barcode)}`)
      .pipe(
        catchError((err: HttpErrorResponse) =>
          of<ApiResponse<PosProductDto> | null>(err.status === 404 ? notFound : null),
        ),
        switchMap((response): Observable<PosScanResult> => {
          if (response === null) {
            return of({
              ok: false,
              code: 'NETWORK_ERROR',
              message: 'Không kết nối được máy chủ sản phẩm. Vui lòng thử lại.',
            });
          }
          if (!response.success || !response.data) {
            return of({
              ok: false,
              code: 'NOT_FOUND',
              message: response.message || `Không tìm thấy sản phẩm với mã "${barcode}".`,
            });
          }

          const product = this.mapProduct(response.data);

          if (product.status !== 'Active') {
            return of<PosScanResult>({
              ok: false,
              code: 'INACTIVE',
              message: `Sản phẩm "${product.name}" đã ngừng kinh doanh.`,
              product,
            });
          }

          if (isProductExpired(product.expiryDate)) {
            const expiryLabel = product.expiryDate ? product.expiryDate.slice(0, 10).split('-').reverse().join('/') : '';
            return of<PosScanResult>({
              ok: false,
              code: 'EXPIRED',
              message: `Sản phẩm "${product.name}" đã hết hạn sử dụng (${expiryLabel}).`,
              product,
            });
          }

          return this.http
            .get<ApiResponse<PosStockDto>>(`${this.apiBase}/inventory/stock/${product.productId}`)
            .pipe(
              catchError((err: HttpErrorResponse) =>
                of<ApiResponse<PosStockDto> | null>(err.status === 404 ? stockNotFound : null),
              ),
              map((stockResponse): PosScanResult => {
                if (stockResponse === null) {
                  return {
                    ok: false,
                    code: 'STOCK_UNAVAILABLE',
                    message: 'Không kiểm tra được tồn kho. Vui lòng thử lại.',
                    product,
                  };
                }
                if (!stockResponse.success || !stockResponse.data) {
                  return {
                    ok: false,
                    code: 'OUT_OF_STOCK',
                    message: `Sản phẩm "${product.name}" chưa có dữ liệu tồn kho (hết hàng).`,
                    product,
                  };
                }
                const stockQuantity = stockResponse.data.quantity ?? 0;
                if (stockQuantity <= 0) {
                  return {
                    ok: false,
                    code: 'OUT_OF_STOCK',
                    message: `Sản phẩm "${product.name}" đã hết hàng.`,
                    product,
                  };
                }
                return {
                  ok: true,
                  product,
                  stockQuantity,
                  cartProduct: this.toCartProduct(product, stockQuantity),
                };
              }),
            );
        }),
      );
  }

  /** Gợi ý sản phẩm theo tên/SKU/mã vạch khi thu ngân nhập tay. */
  searchProducts(term: string): Observable<PosProductSummary[]> {
    const keyword = term.trim();
    if (!keyword) return of([]);

    return this.http
      .get<ApiResponse<PosProductDto[]>>(`${this.apiBase}/products`, {
        params: { search: keyword, status: 'Active', page: 1, pageSize: 5 },
      })
      .pipe(
        map((res) => (res?.success && Array.isArray(res.data) ? res.data.map((p) => this.toSummary(p)) : [])),
        catchError(() => of([])),
      );
  }

  /** Tải danh sách mặt hàng bán nhanh (còn tồn, chưa hết hạn) từ ProductService + InventoryService. */
  getQuickShelf(limit = 6): Observable<StoreProduct[]> {
    const products$ = this.http
      .get<ApiResponse<PosProductDto[]>>(`${this.apiBase}/products`, {
        params: { status: 'Active', page: 1, pageSize: 50 },
      })
      .pipe(
        map((res) => (res?.success && Array.isArray(res.data) ? res.data : [])),
        catchError(() => of<PosProductDto[]>([])),
      );
    const stock$ = this.http
      .get<ApiResponse<PosStockDto[]>>(`${this.apiBase}/inventory/stock`)
      .pipe(
        map((res) => (res?.success && Array.isArray(res.data) ? res.data : [])),
        catchError(() => of<PosStockDto[]>([])),
      );

    return forkJoin([products$, stock$]).pipe(
      map(([products, stocks]) => {
        const stockByProduct = new Map<number, number>();
        for (const s of stocks) stockByProduct.set(s.productId, s.quantity);

        return products
          .filter((p) => p.status === 'Active' && !isProductExpired(p.expiryDate))
          .map((p) => ({ product: p, stock: stockByProduct.get(p.id) ?? 0 }))
          .filter((entry) => entry.stock > 0)
          .slice(0, limit)
          .map((entry) => this.toCartProduct(this.mapProduct(entry.product), entry.stock));
      }),
    );
  }

  private mapProduct(dto: PosProductDto): PosScanProduct {
    return {
      productId: dto.id,
      barcode: dto.barcode,
      sku: dto.sku,
      name: dto.name,
      unit: dto.unit,
      price: dto.sellingPrice,
      status: dto.status,
      expiryDate: dto.expiryDate ?? null,
    };
  }

  private toSummary(dto: PosProductDto): PosProductSummary {
    const product = this.mapProduct(dto);
    return {
      productId: product.productId,
      barcode: product.barcode,
      sku: product.sku,
      name: product.name,
      unit: product.unit,
      price: product.price,
    };
  }

  private toCartProduct(product: PosScanProduct, stockQuantity: number): StoreProduct {
    return {
      id: String(product.productId),
      productId: product.productId,
      barcode: product.barcode,
      sku: product.sku,
      name: product.name,
      category: '',
      price: product.price,
      unit: product.unit,
      mark: '',
      tone: 'mint',
      status: product.status,
      stockQuantity,
      expiryDate: product.expiryDate,
    };
  }
}
