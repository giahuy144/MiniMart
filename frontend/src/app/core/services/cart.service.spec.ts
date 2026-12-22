import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { CartService, StoreProduct } from './cart.service';

const product = (overrides: Partial<StoreProduct> = {}): StoreProduct => ({
  id: '5',
  productId: 5,
  barcode: '8934673123456',
  sku: 'SKU-MILK-01',
  name: 'Sữa tươi Vinamilk 1L',
  category: '',
  price: 36000,
  unit: 'Hộp 1L',
  mark: '',
  tone: 'mint',
  stockQuantity: 2,
  ...overrides,
});

describe('CartService POS scan', () => {
  let cart: CartService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({});
    cart = TestBed.inject(CartService);
    cart.clearPos();
  });

  it('addScannedToPos adds a new item', () => {
    const result = cart.addScannedToPos(product());
    expect(result.ok).toBe(true);
    expect(cart.posItems()).toHaveLength(1);
    expect(cart.posItems()[0].quantity).toBe(1);
    expect(cart.posSubtotal()).toBe(36000);
  });

  it('scanning the same barcode increments quantity up to stock', () => {
    cart.addScannedToPos(product());
    const second = cart.addScannedToPos(product());
    expect(second.ok).toBe(true);
    expect(cart.posItems()[0].quantity).toBe(2);

    const third = cart.addScannedToPos(product());
    expect(third.ok).toBe(false);
    expect(third.message).toContain('chỉ còn 2');
    expect(cart.posItems()[0].quantity).toBe(2);
  });

  it('rejects out-of-stock products', () => {
    const result = cart.addScannedToPos(product({ stockQuantity: 0 }));
    expect(result.ok).toBe(false);
    expect(result.message).toContain('hết hàng');
    expect(cart.posItems()).toHaveLength(0);
  });

  it('setPosQuantity validates stock and removes item when quantity < 1', () => {
    cart.addScannedToPos(product());
    const tooMany = cart.setPosQuantity('5', 5);
    expect(tooMany.ok).toBe(false);
    expect(cart.posItems()[0].quantity).toBe(1);

    const ok = cart.setPosQuantity('5', 2);
    expect(ok.ok).toBe(true);
    expect(cart.posItems()[0].quantity).toBe(2);

    cart.setPosQuantity('5', 0);
    expect(cart.posItems()).toHaveLength(0);
    expect(cart.posSubtotal()).toBe(0);
  });

  it('removeFromPos deletes the line and recomputes subtotal', () => {
    cart.addScannedToPos(product());
    cart.addScannedToPos(product({ id: '6', productId: 6, barcode: 'B6', name: 'SP 2', price: 10000 }));
    cart.removeFromPos('5');
    expect(cart.posItems()).toHaveLength(1);
    expect(cart.posSubtotal()).toBe(10000);
  });
});
