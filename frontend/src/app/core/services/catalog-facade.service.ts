import { Injectable, inject, signal } from '@angular/core';
import { Observable, catchError, forkJoin, map, of, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ProductApiDto, ProductApiService } from './product-api.service';
import { InventoryApiService, StockApiDto } from './inventory-api.service';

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
  minStockLevel: number;
  isLowStock: boolean;
  missingInInventory: boolean;
  missingInProduct: boolean;
}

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

/**
 * Facade duy nhất ghép dữ liệu `ProductService` và `InventoryService` theo `productId`
 * khi `environment.demoMode === false`, có cache nhẹ và hàm `refresh()`.
 */
@Injectable({ providedIn: 'root' })
export class CatalogFacadeService {
  private readonly productApi = inject(ProductApiService);
  private readonly inventoryApi = inject(InventoryApiService);

  readonly items = signal<CatalogItem[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');
  private loadedOnce = false;

  load(force = false, includeStock = true): Observable<CatalogItem[]> {
    if (!force && this.loadedOnce && this.items().length > 0) {
      return of(this.items());
    }

    this.loading.set(true);
    this.error.set('');

    return forkJoin({
      products: this.productApi.getProducts(1, 200).pipe(
        catchError((err) => {
          this.error.set(err?.error?.message || 'Không thể tải danh sách sản phẩm từ máy chủ.');
          return of(null);
        }),
      ),
      stock: includeStock
        ? this.inventoryApi.getStock().pipe(catchError(() => of(null)))
        : of(null),
    }).pipe(
      map(({ products, stock }) => {
        const prodList = products?.data ?? [];
        const stockList = stock?.data ?? [];
        if (!products && !stock) {
          return [];
        }
        return this.merge(prodList, stockList, !!stock);
      }),
      tap((merged) => {
        this.items.set(merged);
        this.loadedOnce = !this.error();
        this.loading.set(false);
      }),
    );
  }

  refresh(): Observable<CatalogItem[]> {
    return this.load(true);
  }

  invalidate(): void {
    this.loadedOnce = false;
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
        quantity: st ? st.quantity : (hasStockResponse ? 0 : null),
        minStockLevel: st?.minStockLevel ?? 10,
        isLowStock: st ? (st.isLowStock || st.quantity <= st.minStockLevel) : false,
        missingInInventory: hasStockResponse && !st,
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
        minStockLevel: st.minStockLevel,
        isLowStock: st.isLowStock || st.quantity <= st.minStockLevel,
        missingInInventory: false,
        missingInProduct: true,
      });
    }

    return merged;
  }
}
