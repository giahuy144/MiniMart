import { Injectable, inject, signal } from '@angular/core';
import { EMPTY, Observable, catchError, expand, forkJoin, map, of, reduce, shareReplay, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PagedApiResponse, ProductApiDto, ProductApiService } from './product-api.service';
import { InventoryApiService, StockApiDto } from './inventory-api.service';

export type InventoryStockStatus =
  | 'IN_STOCK'
  | 'OUT_OF_STOCK'
  | 'NO_INVENTORY_RECORD'
  | 'NEGATIVE_STOCK'
  | 'UNKNOWN';

export interface CatalogItem {
  id: number;
  sku: string;
  barcode: string;
  name: string;
  category: string;
  categoryId?: number;
  unit: string;
  price: number;
  costPrice: number;
  imageUrl: string;
  description: string;
  status: string;
  quantity: number | null;
  stockStatus: InventoryStockStatus;
  minStockLevel: number;
  isLowStock: boolean;
  missingInInventory: boolean;
  missingInProduct: boolean;
}

const BACKEND_MAX_PAGE_SIZE = 100;

/**
 * Chuẩn hoá URL ảnh sản phẩm dùng chung:
 * - Giữ nguyên URL tuyệt đối (`http://`, `https://`, `data:`).
 * - Đường dẫn tương đối bắt đầu bằng `/` sẽ ghép với `environment.apiUrl`.
 * - Rỗng → trả `''` để template fallback sang `app-pack-illustration`.
 */
export function resolveProductImageUrl(url?: string | null): string {
  const raw = (url ?? '').trim();
  if (!raw) return '';
  if (/^(https?:|data:|blob:)/i.test(raw)) return raw;
  if (raw.startsWith('/')) return `${environment.apiUrl}${raw}`;
  return `${environment.apiUrl}/${raw}`;
}

export function computeStockStatus(
  stock: StockApiDto | undefined,
  hasStockResponse: boolean,
): InventoryStockStatus {
  if (!hasStockResponse) return 'UNKNOWN';
  if (!stock) return 'NO_INVENTORY_RECORD';
  if (stock.quantity < 0) return 'NEGATIVE_STOCK';
  if (stock.quantity === 0) return 'OUT_OF_STOCK';
  return 'IN_STOCK';
}

/**
 * Facade duy nhất ghép dữ liệu `ProductService` (phân trang đầy đủ, pageSize <= 100)
 * và `InventoryService` theo `productId` khi `environment.demoMode === false`.
 */
@Injectable({ providedIn: 'root' })
export class CatalogFacadeService {
  private readonly productApi = inject(ProductApiService);
  private readonly inventoryApi = inject(InventoryApiService);

  readonly items = signal<CatalogItem[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');
  private loadedOnce = false;
  private inflight$?: Observable<CatalogItem[]>;

  load(force = false, includeStock = true): Observable<CatalogItem[]> {
    if (!force && this.loadedOnce && this.items().length > 0) {
      return of(this.items());
    }
    if (!force && this.inflight$) {
      return this.inflight$;
    }

    this.loading.set(true);
    this.error.set('');

    const products$ = this.fetchAllProducts(BACKEND_MAX_PAGE_SIZE).pipe(
      catchError((err) => {
        this.error.set(err?.error?.message || 'Không thể tải danh sách sản phẩm từ máy chủ.');
        return of(null);
      }),
    );

    const stock$ = includeStock
      ? this.inventoryApi.getStock().pipe(
          catchError(() => of(null)),
        )
      : of(null);

    const req$ = forkJoin({ products: products$, stock: stock$ }).pipe(
      map(({ products, stock }) => {
        if (!products) {
          return [];
        }
        const hasStockResponse = includeStock && stock !== null && Array.isArray(stock.data);
        const stockList = hasStockResponse ? stock.data! : [];
        return this.merge(products, stockList, hasStockResponse);
      }),
      tap((merged) => {
        this.items.set(merged);
        this.loadedOnce = !this.error();
        this.loading.set(false);
        this.inflight$ = undefined;
      }),
      shareReplay(1),
    );

    this.inflight$ = req$;
    return req$;
  }

  refresh(): Observable<CatalogItem[]> {
    return this.load(true);
  }

  invalidate(): void {
    this.loadedOnce = false;
    this.inflight$ = undefined;
  }

  /**
   * Tải toàn bộ trang từ `GET /api/products?page={n}&pageSize=100`, khử trùng theo `id`.
   * Nếu một trang sau lỗi, lỗi được truyền lên để không hiển thị dữ liệu thiếu âm thầm.
   */
  fetchAllProducts(pageSize = BACKEND_MAX_PAGE_SIZE): Observable<ProductApiDto[]> {
    const safeSize = Math.min(Math.max(1, pageSize), BACKEND_MAX_PAGE_SIZE);

    return this.productApi.getProducts(1, safeSize).pipe(
      expand((res: PagedApiResponse<ProductApiDto>) => {
        const items = res.data ?? [];
        const currentPage = res.page ?? 1;
        const totalPages = res.totalPages;
        const totalItems = res.totalItems;

        if (items.length === 0) {
          return EMPTY;
        }
        if (typeof totalPages === 'number' && totalPages > 0) {
          return currentPage < totalPages ? this.productApi.getProducts(currentPage + 1, safeSize) : EMPTY;
        }
        if (typeof totalItems === 'number' && totalItems >= 0) {
          return currentPage * safeSize < totalItems
            ? this.productApi.getProducts(currentPage + 1, safeSize)
            : EMPTY;
        }
        return items.length === safeSize ? this.productApi.getProducts(currentPage + 1, safeSize) : EMPTY;
      }),
      reduce((acc, res) => {
        for (const p of res.data ?? []) {
          if (!acc.seen.has(p.id)) {
            acc.seen.add(p.id);
            acc.list.push(p);
          }
        }
        return acc;
      }, { seen: new Set<number>(), list: [] as ProductApiDto[] }),
      map((acc) => acc.list),
    );
  }

  private merge(products: ProductApiDto[], stocks: StockApiDto[], hasStockResponse: boolean): CatalogItem[] {
    const stockById = new Map<number, StockApiDto>();
    for (const s of stocks) {
      stockById.set(s.productId, s);
    }
    const seen = new Set<number>();
    const merged: CatalogItem[] = [];

    for (const p of products) {
      seen.add(p.id);
      const st = stockById.get(p.id);
      const stockStatus = computeStockStatus(st, hasStockResponse);
      merged.push({
        id: p.id,
        sku: p.sku || `SP-${p.id}`,
        barcode: p.barcode || st?.barcode || '',
        name: p.name,
        category: p.categoryName?.trim() || 'Chưa phân loại',
        categoryId: p.categoryId,
        unit: p.unit || 'Cái',
        price: p.sellingPrice,
        costPrice: p.costPrice,
        imageUrl: resolveProductImageUrl(p.imageUrl),
        description: p.description || '',
        status: p.status || 'Active',
        quantity: st ? st.quantity : null,
        stockStatus,
        minStockLevel: st?.minStockLevel ?? 10,
        isLowStock: st ? (st.isLowStock || st.quantity <= st.minStockLevel) : false,
        missingInInventory: stockStatus === 'NO_INVENTORY_RECORD',
        missingInProduct: false,
      });
    }

    for (const st of stocks) {
      if (seen.has(st.productId)) continue;
      merged.push({
        id: st.productId,
        sku: `SP-${st.productId}`,
        barcode: st.barcode || '',
        name: st.productName || `Sản phẩm #${st.productId}`,
        category: 'Chưa có danh mục',
        unit: 'Cái',
        price: 0,
        costPrice: 0,
        imageUrl: '',
        description: '',
        status: 'MissingProduct',
        quantity: st.quantity,
        stockStatus: computeStockStatus(st, true),
        minStockLevel: st.minStockLevel,
        isLowStock: st.isLowStock || st.quantity <= st.minStockLevel,
        missingInInventory: false,
        missingInProduct: true,
      });
    }

    return merged;
  }
}
