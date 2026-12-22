import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeVi from '@angular/common/locales/vi';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { of } from 'rxjs';

registerLocaleData(localeVi);
import { PosCheckoutComponent } from './pos-checkout.component';
import { CartService, StoreProduct } from '../../../core/services/cart.service';
import { PosScanResult, PosScanService } from '../../../core/services/pos-scan.service';

const cartProduct: StoreProduct = {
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
  expiryDate: '2027-06-30T00:00:00Z',
};

const successResult: PosScanResult = {
  ok: true,
  product: {
    productId: 5,
    barcode: '8934673123456',
    sku: 'SKU-MILK-01',
    name: 'Sữa tươi Vinamilk 1L',
    unit: 'Hộp 1L',
    price: 36000,
    status: 'Active',
    expiryDate: '2027-06-30T00:00:00Z',
  },
  stockQuantity: 2,
  cartProduct,
};

describe('PosCheckoutComponent barcode scanning', () => {
  let fixture: ComponentFixture<PosCheckoutComponent>;
  let component: PosCheckoutComponent;
  let cart: CartService;
  let lookupMock: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    localStorage.clear();
    lookupMock = vi.fn().mockReturnValue(of(successResult));
    const scanMock = {
      lookup: lookupMock,
      searchProducts: vi.fn().mockReturnValue(of([])),
      getQuickShelf: vi.fn().mockReturnValue(of([])),
    };

    await TestBed.configureTestingModule({
      imports: [PosCheckoutComponent],
      providers: [
        { provide: PosScanService, useValue: scanMock },
        { provide: LOCALE_ID, useValue: 'vi-VN' },
      ],
    }).compileComponents();

    cart = TestBed.inject(CartService);
    cart.clearPos();
    fixture = TestBed.createComponent(PosCheckoutComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('shows scanned product info (name, price, stock) and adds to cart', () => {
    component.processBarcode(' 8934673123456 ');

    expect(lookupMock).toHaveBeenCalledWith('8934673123456');
    expect(cart.posItems()).toHaveLength(1);
    expect(component.lastScanned()).toMatchObject({
      name: 'Sữa tươi Vinamilk 1L',
      price: 36000,
      stockQuantity: 2,
    });

    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Sữa tươi Vinamilk 1L');
    expect(text).toContain('Tồn kho');
    expect(text).toContain('2');
  });

  it('duplicate scan increments quantity and respects stock limit', () => {
    component.processBarcode('8934673123456');
    component.processBarcode('8934673123456');
    expect(cart.posItems()[0].quantity).toBe(2);

    component.processBarcode('8934673123456');
    expect(cart.posItems()[0].quantity).toBe(2);
    expect(component.posNotice()).toMatchObject({ type: 'warning' });
  });

  it('shows error message when barcode is unknown', () => {
    lookupMock.mockReturnValue(
      of({ ok: false, code: 'NOT_FOUND', message: 'Không tìm thấy sản phẩm với mã "999".' } as PosScanResult),
    );
    component.processBarcode('999');

    expect(cart.posItems()).toHaveLength(0);
    expect(component.posNotice()).toEqual({
      type: 'error',
      text: 'Không tìm thấy sản phẩm với mã "999".',
    });
  });

  it('shows error for expired and out-of-stock products', () => {
    lookupMock.mockReturnValue(
      of({ ok: false, code: 'EXPIRED', message: 'Sản phẩm đã hết hạn sử dụng.' } as PosScanResult),
    );
    component.processBarcode('8935049500010');
    expect(component.posNotice()?.type).toBe('error');
    expect(cart.posItems()).toHaveLength(0);

    lookupMock.mockReturnValue(
      of({ ok: false, code: 'OUT_OF_STOCK', message: 'Sản phẩm đã hết hàng.' } as PosScanResult),
    );
    component.processBarcode('8934673123456');
    expect(component.posNotice()?.text).toContain('hết hàng');
  });

  it('updates quantity, removes line and computes total', () => {
    component.processBarcode('8934673123456');
    component.setQuantity('5', 2);
    expect(cart.posSubtotal()).toBe(72000);

    component.setQuantity('5', 9);
    expect(cart.posItems()[0].quantity).toBe(2);

    component.remove('5');
    expect(cart.posItems()).toHaveLength(0);
    expect(cart.posSubtotal()).toBe(0);
  });

  it('submits barcode via Enter handling (submitBarcode)', () => {
    component.onBarcodeInput('8934673123456');
    component.submitBarcode();
    expect(lookupMock).toHaveBeenCalledWith('8934673123456');
    expect(cart.posItems()).toHaveLength(1);
  });

  it('keeps camera modal open and queues consecutive barcodes from phone', () => {
    component.showCamera.set(true);

    component.onPhoneDetected('8934673123456');
    component.onPhoneDetected('8934673123456');

    expect(component.showCamera()).toBe(true);
    expect(lookupMock).toHaveBeenCalledTimes(2);
    expect(cart.posItems()).toHaveLength(1);
    expect(cart.posItems()[0].quantity).toBe(2);
  });
});
