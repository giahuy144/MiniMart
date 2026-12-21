import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { ProductListComponent } from './product-list.component';
import { ToastService } from '../../../core/services/toast.service';
import { AuthService } from '../../../core/services/auth.service';
import { CatalogFacadeService } from '../../../core/services/catalog-facade.service';
import { of } from 'rxjs';

describe('ProductListComponent - fallback ảnh lỗi', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ProductListComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        { provide: ToastService, useValue: { show: vi.fn() } },
        { provide: AuthService, useValue: { userRole: () => 'Customer', fullName: () => 'Khách' } },
        { provide: CatalogFacadeService, useValue: { load: () => of([]), refresh: () => of([]) } },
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
});
