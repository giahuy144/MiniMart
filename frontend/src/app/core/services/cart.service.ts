import { Injectable, computed, signal } from '@angular/core';
export interface StoreProduct {
  id: string;
  name: string;
  category: string;
  price: number;
  unit: string;
  mark: string;
  tone: string;
  imageUrl?: string;
  description?: string;

  // Các trường lấy từ ProductService backend
  barcode?: string;
  sku?: string;
  costPrice?: number;
  categoryId?: number;
  supplierId?: number | null;
  status?: string;
  productId?: number;
  stockQuantity?: number;
  expiryDate?: string | null;
  discountPercent?: number;
  discountQuantity?: number;
  discountPrice?: number;
}
export interface CartItem extends StoreProduct {
  quantity: number;
}

export interface PosMutationResult {
  ok: boolean;
  message?: string;
  item?: CartItem;
}
const KEY = 'minimart_cart';
const POS_KEY = 'minimart_pos_cart';
@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly stored = signal<CartItem[]>(this.read());
  private readonly posStored = signal<CartItem[]>(this.read(POS_KEY));
  readonly items = this.stored.asReadonly();
  readonly posItems = this.posStored.asReadonly();
  readonly itemCount = computed(() => this.stored().reduce((sum, item) => sum + item.quantity, 0));
  readonly subtotal = computed(() =>
    this.stored().reduce((sum, item) => sum + item.price * item.quantity, 0),
  );
  readonly posItemCount = computed(() => this.posStored().reduce((sum, item) => sum + item.quantity, 0));
  readonly posSubtotal = computed(() => this.posStored().reduce((sum, item) => sum + item.price * item.quantity, 0));
  add(product: StoreProduct): void {
    const items = this.stored(),
      old = items.find((i) => i.id === product.id);
    this.save(
      old
        ? items.map((i) => (i.id === product.id ? { ...i, quantity: i.quantity + 1 } : i))
        : [...items, { ...product, quantity: 1 }],
    );
  }
  setQuantity(id: string, quantity: number): void {
    if (quantity < 1) return this.remove(id);
    this.save(this.stored().map((i) => (i.id === id ? { ...i, quantity } : i)));
  }
  remove(id: string): void {
    this.save(this.stored().filter((i) => i.id !== id));
  }
  clear(): void { this.save([]); }
  addToPos(product: StoreProduct): void {
    const old = this.posStored().find((item) => item.id === product.id);
    this.savePos(old
      ? this.posStored().map((item) => item.id === product.id ? { ...item, quantity: item.quantity + 1 } : item)
      : [...this.posStored(), { ...product, quantity: 1 }]);
  }
  /**
   * Thêm sản phẩm đã quét mã vạch vào giỏ POS.
   * - Quét trùng sản phẩm: tăng số lượng.
   * - Không cho vượt tồn kho (stockQuantity) nếu sản phẩm có thông tin tồn kho.
   */
  addScannedToPos(product: StoreProduct): PosMutationResult {
    const items = this.posStored();
    const existing = items.find((item) => item.id === product.id);
    const nextQuantity = (existing?.quantity ?? 0) + 1;
    const stock = product.stockQuantity ?? existing?.stockQuantity;

    if (stock != null && nextQuantity > stock) {
      return {
        ok: false,
        message:
          stock <= 0
            ? `Sản phẩm "${product.name}" đã hết hàng.`
            : `Sản phẩm "${product.name}" chỉ còn ${stock} trong kho, không thể thêm ${nextQuantity}.`,
      };
    }

    const updatedItem: CartItem = existing
      ? { ...existing, ...product, quantity: nextQuantity }
      : { ...product, quantity: 1 };
    const nextItems = existing
      ? items.map((item) => (item.id === product.id ? updatedItem : item))
      : [...items, updatedItem];
    this.savePos(nextItems);
    return { ok: true, item: updatedItem };
  }

  setPosQuantity(id: string, quantity: number): PosMutationResult {
    if (quantity < 1) {
      this.removeFromPos(id);
      return { ok: true };
    }
    const existing = this.posStored().find((item) => item.id === id);
    if (!existing) {
      return { ok: false, message: 'Không tìm thấy sản phẩm trong đơn hàng.' };
    }
    if (existing.stockQuantity != null && quantity > existing.stockQuantity) {
      return {
        ok: false,
        message: `Sản phẩm "${existing.name}" chỉ còn ${existing.stockQuantity} trong kho.`,
      };
    }
    this.savePos(this.posStored().map((item) => (item.id === id ? { ...item, quantity } : item)));
    return { ok: true, item: { ...existing, quantity } };
  }
  removeFromPos(id: string): void { this.savePos(this.posStored().filter((item) => item.id !== id)); }
  clearPos(): void { this.savePos([]); }

  /**
   * Đối chiếu giỏ hàng đã lưu trong localStorage với dữ liệu thật từ API:
   * - Bỏ sản phẩm không còn tồn tại / hết hàng.
   * - Cập nhật tên, đơn giá, ảnh mới nhất.
   * - Giới hạn số lượng theo tồn kho.
   * Trả về thông báo tiếng Việt nếu có thay đổi, ngược lại trả `null`.
   */
  reconcileWithCatalog(
    catalog: Array<{ id: number; name: string; category?: string; price: number; unit: string; imageUrl?: string; quantity: number | null }>,
    target: 'customer' | 'pos' = 'customer',
  ): string | null {
    const current = target === 'pos' ? this.posStored() : this.stored();
    if (current.length === 0 || catalog.length === 0) return null;

    const byId = new Map(catalog.map((c) => [String(c.id), c]));
    let adjusted = false;
    const next: CartItem[] = [];

    for (const item of current) {
      const live = byId.get(item.id);
      if (!live || (live.quantity !== null && live.quantity <= 0)) {
        adjusted = true;
        continue;
      }
      const maxQty = live.quantity !== null ? live.quantity : item.quantity;
      const qty = Math.min(item.quantity, maxQty);
      const nextCategory = live.category?.trim() || item.category;
      if (
        qty !== item.quantity ||
        live.price !== item.price ||
        live.name !== item.name ||
        nextCategory !== item.category
      ) {
        adjusted = true;
      }
      next.push({
        ...item,
        name: live.name,
        category: nextCategory,
        price: live.price,
        unit: live.unit,
        imageUrl: live.imageUrl || item.imageUrl,
        quantity: qty,
      });
    }

    if (!adjusted) return null;
    if (target === 'pos') this.savePos(next);
    else this.save(next);
    return 'Giỏ hàng đã được cập nhật theo giá và tồn kho mới nhất.';
  }
  private save(items: CartItem[]): void {
    this.stored.set(items);
    localStorage.setItem(KEY, JSON.stringify(items));
  }
  private savePos(items: CartItem[]): void {
    this.posStored.set(items);
    localStorage.setItem(POS_KEY, JSON.stringify(items));
  }
  private read(key = KEY): CartItem[] {
    try {
      const v = localStorage.getItem(key);
      return v ? (JSON.parse(v) as CartItem[]) : [];
    } catch {
      return [];
    }
  }
}
