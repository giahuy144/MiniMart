import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeVi from '@angular/common/locales/vi';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { BarcodeSheetComponent } from './barcode-sheet.component';

registerLocaleData(localeVi);

describe('BarcodeSheetComponent', () => {
  let fixture: ComponentFixture<BarcodeSheetComponent>;
  let component: BarcodeSheetComponent;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BarcodeSheetComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'vi-VN' },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BarcodeSheetComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('loads products from /api/products and picks EAN-13 vs CODE 128 by check digit', () => {
    fixture.detectChanges();

    const req = httpMock.expectOne((r) => r.url === '/api/products' && r.params.get('pageSize') === '200');
    req.flush({
      success: true,
      message: 'Lấy dữ liệu thành công',
      data: [
        {
          id: 3,
          barcode: '8935001700012',
          sku: 'NG-COCA-330',
          name: 'Nước ngọt Coca-Cola lon 330ml',
          unit: 'Lon',
          sellingPrice: 11000,
          status: 'Active',
          expiryDate: '2027-01-31T00:00:00',
        },
        {
          id: 5,
          barcode: '8935049500010',
          sku: 'NS-AQUAFINA-500',
          name: 'Nước tinh khiết Aquafina chai 500ml',
          unit: 'Chai',
          sellingPrice: 6000,
          status: 'Active',
          expiryDate: '2025-12-31T00:00:00',
        },
      ],
      totalItems: 2,
      page: 1,
      pageSize: 200,
      totalPages: 1,
      errors: null,
    });

    fixture.detectChanges();
    expect(component.cards()).toHaveLength(2);
    expect(component.cards()[0].generated?.format).toBe('EAN-13');
    expect(component.cards()[0].expired).toBe(false);
    expect(component.cards()[1].generated?.format).toBe('CODE 128');
    expect(component.cards()[1].expired).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Đã hết hạn');
  });
});
