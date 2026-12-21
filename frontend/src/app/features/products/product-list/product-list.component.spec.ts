import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { of } from 'rxjs';
import { ProductListComponent } from './product-list.component';
import { ToastService } from '../../../core/services/toast.service';
import { AuthService } from '../../../core/services/auth.service';
import { CatalogFacadeService } from '../../../core/services/catalog-facade.service';

describe('ProductListComponent - Customer categories & fallback ảnh lỗi', () => {
  const sampleCatalog = [
    { id: 1, sku: 'S1', barcode: '111', name: 'Sữa tươi Vinamilk', category: 'Sữa & Sản phẩm từ sữa', unit: 'Hộp', price: 10000, costPrice: 7000, imageUrl: '', description: '', status: 'Active', quantity: null, minStockLevel: 10, isLowStock: false, missingInInventory: false, missingInProduct: false },
    { id: 3, sku: 'C1', barcode: '333', name: 'Coca-Cola 330ml', category: 'Nước giải khát', unit: 'Lon', price: 11000, costPrice: 7000, imageUrl: '', description: '', status: 'Active', quantity: null, minStockLevel: 15, isLowStock: false, missingInInventory: false, missingInProduct: false },
    { id: 5, sku: 'A1', barcode: '555', name: 'Aquafina 500ml', category: 'Nước giải khát', unit: 'Chai', price: 6000, costPrice: 3000, imageUrl: '', description: '', status: 'Active', quantity: null, minStockLevel: 15, isLowStock: false, missingInInventory: false, missingInProduct: false },
    { id: 6, sku: 'X1', barcode: '666', name: 'Sản phẩm thiếu danh mục', category: 'Chưa phân loại', unit: 'Gói', price: 5000, costPrice: 2000, imageUrl: '', description: '', status: 'Active', quantity: null, minStockLevel: 5, isLowStock: false, missingInInventory: false, missingInProduct: false },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ProductListComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        { provide: ToastService, useValue: { show: vi.fn() } },
        { provide: AuthService, useValue: { isLoggedIn: () => true, userRole: () => 'Customer', fullName: () => 'Khách' } },
        { provide: CatalogFacadeService, useValue: { load: () => of(sampleCatalog), refresh: () => of(sampleCatalog) } },
      ],
    }).compileComponents();
  });

  it('onImageError đánh dấu URL lỗi và hasWorkingImage trả false', () => {
    const fixture = TestBed.createComponent(ProductListComponent);
    const comp = fixture.componentInstance;
    const url = 'https://images.unsplash.com/broken.jpg';

    expect(comp.hasWorkingImage(url)).toBe(true);
    comp.onImageError(url);
    expect(comp.hasWorkingImage(url)).toBe(false);
    expect(comp.hasWorkingImage('')).toBe(false);
  });

  it('hiển thị chip danh mục thật kèm số đếm đúng và nhãn Chưa phân loại', () => {
    const fixture = TestBed.createComponent(ProductListComponent);
    const comp = fixture.componentInstance;
    const chips = comp.customerCategoryChips();

    expect(chips[0]).toEqual({ label: 'Tất cả', count: 4 });
    expect(chips.find((c) => c.label === 'Nước giải khát')?.count).toBe(2);
    expect(chips.find((c) => c.label === 'Sữa & Sản phẩm từ sữa')?.count).toBe(1);
    expect(chips.find((c) => c.label === 'Chưa phân loại')?.count).toBe(1);
    expect(chips.find((c) => c.label === 'Gia vị & Đồ hộp')).toBeUndefined();
  });

  it('lọc sản phẩm theo danh mục chuẩn hoá không phân biệt hoa thường/dấu', () => {
    const fixture = TestBed.createComponent(ProductListComponent);
    const comp = fixture.componentInstance;
    comp.selectedCategory.set('nuoc giai khat');
    expect(comp.filteredProducts().length).toBe(2);
    comp.selectedCategory.set('Tất cả');
    expect(comp.filteredProducts().length).toBe(4);
  });
});
