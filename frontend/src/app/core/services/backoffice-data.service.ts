import { Injectable, signal } from '@angular/core';

export interface BackOrderItem {
  id: string;
  name: string;
  quantity: number;
  price: number;
}

export interface BackOrder {
  id: string;
  createdAt: string;
  customer: string;
  paymentLabel: string;
  subtotal: number;
  discount: number;
  total: number;
  cashGiven: number | null;
  change: number;
  status: 'Hoàn thành' | 'Đang xử lý' | 'Đã hủy';
  items: BackOrderItem[];
}

export interface BackCustomer {
  id: string;
  name: string;
  phone: string;
  tier: string;
  discountRate: number;
  points: number;
  totalSpent: number;
  active: boolean;
}

export interface BackPromotion {
  id: string;
  code: string;
  name: string;
  type: 'percent' | 'fixed';
  value: number;
  minimum: number;
  expiresAt: string;
  active: boolean;
}

const ORDERS_KEY = 'minimart_back_orders';
const CUSTOMERS_KEY = 'minimart_customers';
const PROMOS_KEY = 'minimart_promotions';

const SEED_CUSTOMERS: BackCustomer[] = [
  { id: 'cust-1', name: 'Phan Nguyễn Gia Huy', phone: '0912345678', tier: 'Hạng Vàng (-5%)', discountRate: 0.05, points: 1250, totalSpent: 4850000, active: true },
  { id: 'cust-2', name: 'Khách hàng Demo', phone: '0901000004', tier: 'Hạng Bạc (-2%)', discountRate: 0.02, points: 480, totalSpent: 1620000, active: true },
  { id: 'cust-3', name: 'Nguyễn Minh Anh', phone: '0901234567', tier: 'Thành viên', discountRate: 0, points: 320, totalSpent: 980000, active: true },
];

const SEED_PROMOTIONS: BackPromotion[] = [
  { id: 'promo-1', code: 'MINI10', name: 'Mua sắm vui, ưu đãi tới', type: 'percent', value: 10, minimum: 50000, expiresAt: '31/12/2026', active: true },
  { id: 'promo-2', code: 'CHAOBANMOI', name: 'Chào thành viên mới', type: 'percent', value: 5, minimum: 0, expiresAt: '31/12/2026', active: true },
];

/**
 * Kho dữ liệu dùng chung (lưu localStorage) cho POS, Đơn hàng, Khách hàng, Khuyến mãi
 * và Dashboard trong phạm vi giao diện nội bộ (Admin / Cashier).
 */
@Injectable({ providedIn: 'root' })
export class BackofficeDataService {
  readonly orders = signal<BackOrder[]>(this.read(ORDERS_KEY, []));
  readonly customers = signal<BackCustomer[]>(this.read(CUSTOMERS_KEY, SEED_CUSTOMERS));
  readonly promotions = signal<BackPromotion[]>(this.read(PROMOS_KEY, SEED_PROMOTIONS));

  // ─── Đơn hàng ──────────────────────────────────────────────────────────────
  addOrder(order: BackOrder): void {
    const updated = [order, ...this.orders()];
    this.orders.set(updated);
    this.write(ORDERS_KEY, updated);
  }

  nextOrderCode(): string {
    return `DH${String(this.orders().length + 1).padStart(5, '0')}`;
  }

  updateOrderStatus(id: string, status: BackOrder['status']): void {
    const updated = this.orders().map((o) => (o.id === id ? { ...o, status } : o));
    this.orders.set(updated);
    this.write(ORDERS_KEY, updated);
  }

  // ─── Khách hàng ────────────────────────────────────────────────────────────
  addCustomer(customer: Omit<BackCustomer, 'id'>): BackCustomer {
    const created: BackCustomer = { ...customer, id: `cust-${Date.now()}` };
    const updated = [created, ...this.customers()];
    this.customers.set(updated);
    this.write(CUSTOMERS_KEY, updated);
    return created;
  }

  updateCustomer(id: string, patch: Partial<BackCustomer>): void {
    const updated = this.customers().map((c) => (c.id === id ? { ...c, ...patch } : c));
    this.customers.set(updated);
    this.write(CUSTOMERS_KEY, updated);
  }

  deleteCustomer(id: string): void {
    const updated = this.customers().filter((c) => c.id !== id);
    this.customers.set(updated);
    this.write(CUSTOMERS_KEY, updated);
  }

  findCustomerByPhone(phone: string): BackCustomer | null {
    const normalized = phone.replace(/\D/g, '');
    return this.customers().find((c) => c.active && c.phone === normalized) ?? null;
  }

  // ─── Khuyến mãi ────────────────────────────────────────────────────────────
  addPromotion(promo: Omit<BackPromotion, 'id'>): BackPromotion {
    const created: BackPromotion = { ...promo, id: `promo-${Date.now()}` };
    const updated = [created, ...this.promotions()];
    this.promotions.set(updated);
    this.write(PROMOS_KEY, updated);
    return created;
  }

  updatePromotion(id: string, patch: Partial<BackPromotion>): void {
    const updated = this.promotions().map((p) => (p.id === id ? { ...p, ...patch } : p));
    this.promotions.set(updated);
    this.write(PROMOS_KEY, updated);
  }

  deletePromotion(id: string): void {
    const updated = this.promotions().filter((p) => p.id !== id);
    this.promotions.set(updated);
    this.write(PROMOS_KEY, updated);
  }

  findPromotionByCode(code: string): BackPromotion | null {
    const norm = code.trim().toUpperCase();
    return this.promotions().find((p) => p.active && p.code.toUpperCase() === norm) ?? null;
  }

  private read<T>(key: string, fallback: T): T {
    try {
      const raw = localStorage.getItem(key);
      return raw ? (JSON.parse(raw) as T) : fallback;
    } catch {
      return fallback;
    }
  }

  private write(key: string, value: unknown): void {
    try {
      localStorage.setItem(key, JSON.stringify(value));
    } catch {
      // Bỏ qua lỗi bộ nhớ trình duyệt
    }
  }
}
