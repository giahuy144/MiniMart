import { Component, HostListener, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { CartService, StoreProduct } from '../../../core/services/cart.service';
import { AuthService } from '../../../core/services/auth.service';
import { AppIconComponent } from '../../../shared/components/app-icon/app-icon.component';
import { PackIllustrationComponent } from '../../../shared/components/pack-illustration/pack-illustration.component';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { ModalComponent } from '../../../shared/components/modal/modal.component';
import { ToastService } from '../../../core/services/toast.service';
import { ProductApiDto, ProductApiService } from '../../../core/services/product-api.service';
import { CatalogFacadeService } from '../../../core/services/catalog-facade.service';
import { InventoryApiService, StockBatchApiDto } from '../../../core/services/inventory-api.service';
import { environment } from '../../../../environments/environment';

const CATEGORY_ICON_MAP: Record<string, string> = {
  'Tất cả': 'grid',
  'Đồ uống': 'store',
  'Bánh tươi': 'tag',
  'Đồ ăn liền': 'box',
  'Gia vị': 'leaf',
  'Trái cây': 'leaf',
};

@Component({
  selector: 'app-product-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    AppIconComponent,
    PackIllustrationComponent,
    EmptyStateComponent,
    ModalComponent,
  ],
  templateUrl: './product-list.component.html',
  styleUrls: ['./product-list.component.scss'],
})
export class ProductListComponent {
  readonly search = signal('');
  readonly selectedCategory = signal('Tất cả');
  readonly addedProduct = signal('');
  readonly categories = ['Tất cả', 'Đồ uống', 'Bánh tươi', 'Đồ ăn liền', 'Gia vị', 'Trái cây'];
  private readonly defaultProducts: StoreProduct[] = [
    {
      id: 'milk-1l',
      name: 'Sữa tươi tiệt trùng Vinamilk 100% 1L',
      category: 'Đồ uống',
      price: 36000,
      unit: 'Hộp 1L',
      mark: 'SỮA',
      tone: 'mint',
      description: 'Sữa tươi tiệt trùng nguyên chất, thơm ngon và tiện lợi cho cả gia đình.',
    },
    {
      id: 'bread',
      name: 'Bánh mì hoa cúc Harrys Pháp 500g',
      category: 'Bánh tươi',
      price: 125000,
      unit: 'Ổ 500g',
      mark: 'BÁNH',
      tone: 'peach',
      description: 'Bánh mì hoa cúc mềm thơm, thích hợp dùng cho bữa sáng hoặc bữa phụ.',
    },
    {
      id: 'noodle',
      name: 'Mì Hảo Hảo tôm chua cay',
      category: 'Đồ ăn liền',
      price: 118000,
      unit: 'Thùng 30 gói',
      mark: 'MÌ',
      tone: 'rose',
      description: 'Mì ăn liền Hảo Hảo vị tôm chua cay, đóng thùng tiết kiệm.',
    },
    {
      id: 'cola',
      name: 'Coca-Cola Không Đường 320ml',
      category: 'Đồ uống',
      price: 10500,
      unit: 'Lon 320ml',
      mark: 'COLA',
      tone: 'blue',
      description: 'Coca-Cola không đường lon 320ml, giải khát mát lạnh.',
    },
    {
      id: 'sauce',
      name: 'Nước mắm cá cơm truyền thống 500ml',
      category: 'Gia vị',
      price: 42000,
      unit: 'Chai 500ml',
      mark: 'MẮM',
      tone: 'sand',
      description: 'Nước mắm cá cơm truyền thống đậm đà, chai 500ml.',
    },
    {
      id: 'oat',
      name: 'Sữa yến mạch nguyên chất 1L',
      category: 'Đồ uống',
      price: 39000,
      unit: 'Hộp 1L',
      mark: 'YẾN MẠCH',
      tone: 'sage',
      description: 'Sữa yến mạch nguyên chất, lựa chọn nhẹ nhàng cho mỗi ngày.',
    },
    {
      id: 'fruit-apple', name: 'Táo đỏ nhập khẩu', category: 'Trái cây', price: 68000,
      unit: 'Kg', mark: 'TÁO', tone: 'rose', description: 'Táo đỏ giòn ngọt, phù hợp ăn tươi hoặc dùng trong món tráng miệng.',
    },
    {
      id: 'fruit-orange', name: 'Cam vàng mọng nước', category: 'Trái cây', price: 42000,
      unit: 'Kg', mark: 'CAM', tone: 'peach', description: 'Cam tươi vị ngọt dịu, giàu vitamin C.',
    },
    {
      id: 'fruit-grape', name: 'Nho xanh không hạt', category: 'Trái cây', price: 99000,
      unit: 'Hộp 500g', mark: 'NHO', tone: 'sage', description: 'Nho xanh không hạt, ngọt thanh và dễ dùng.',
    },
  ];
  readonly products = signal<StoreProduct[]>(this.loadProducts());
  readonly selectedProduct = signal<StoreProduct | null>(null);
  readonly detailQty = signal(1);
  readonly failedImages = signal<Set<string>>(new Set());

  hasWorkingImage(url?: string): boolean {
    const clean = (url ?? '').trim();
    return !!clean && !this.failedImages().has(clean);
  }

  onImageError(url?: string): void {
    const clean = (url ?? '').trim();
    if (!clean) return;
    this.failedImages.update((prev) => {
      const next = new Set(prev);
      next.add(clean);
      return next;
    });
  }
  readonly showAddForm = signal(false);

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.selectedProduct.set(null);
    this.showAddForm.set(false);
  }

  openProductDetail(product: StoreProduct): void {
    this.selectedProduct.set(product);
    this.detailQty.set(1);
    this.activeImageIndex.set(0);
  }

  getProductImages(product: StoreProduct): string[] {
    const imgs = (product as StoreProduct & { images?: string[] }).images;
    if (imgs && imgs.length > 0) return imgs;
    return product.imageUrl ? [product.imageUrl] : [];
  }

  changeDetailQty(delta: number): void {
    this.detailQty.update((q) => Math.max(1, q + delta));
  }

  addDetailToCart(product: StoreProduct): void {
    const qty = this.detailQty();
    for (let i = 0; i < qty; i++) {
      this.addToCart(product);
    }
    this.selectedProduct.set(null);
  }
  readonly imagePreview = signal('');
  readonly imagePreviews = signal<string[]>([]);
  readonly activeImageIndex = signal(0);
  readonly isAdmin = computed(() => this.auth.userRole() === 'Admin');
  readonly isBackoffice = computed(() => ['Admin', 'Cashier'].includes(this.auth.userRole()));
  readonly isDemoMode = environment.demoMode;
  readonly isLoadingApi = signal(false);
  readonly apiProducts = signal<StoreProduct[]>([]);
  readonly urgentExpiryOffers = computed(() => this.apiProducts().filter((product) => (product.discountPercent ?? 0) >= 50));
  readonly sortBy = signal<'default' | 'price' | 'name'>('default');
  readonly tableView = signal(false);
  newProduct: StoreProduct = this.emptyProduct();
  readonly customerCategoryChips = computed<Array<{ label: string; count: number }>>(() => {
    const source = !this.isDemoMode ? this.apiProducts() : this.products();
    if (this.isDemoMode) {
      return this.categories.map((label) => ({
        label,
        count: label === 'Tất cả' ? source.length : source.filter((p) => p.category === label).length,
      }));
    }
    const counts = new Map<string, number>();
    for (const p of source) {
      const label = p.category?.trim() || 'Chưa phân loại';
      counts.set(label, (counts.get(label) ?? 0) + 1);
    }
    const chips: Array<{ label: string; count: number }> = [{ label: 'Tất cả', count: source.length }];
    for (const [label, count] of counts.entries()) {
      if (count > 0) chips.push({ label, count });
    }
    return chips;
  });

  readonly filteredProducts = computed(() => {
    const source = !this.isDemoMode ? this.apiProducts() : this.products();
    const q = this.normalizeCompare(this.search());
    const sel = this.normalizeCompare(this.selectedCategory());
    return source.filter((p) => {
      const cat = this.normalizeCompare(p.category || 'Chưa phân loại');
      const catMatch = sel === this.normalizeCompare('Tất cả') || cat === sel;
      const qMatch = !q || this.normalizeCompare(`${p.name} ${p.category}`).includes(q);
      return catMatch && qMatch;
    });
  });

  private normalizeCompare(value: string): string {
    return (value || '')
      .trim()
      .toLocaleLowerCase('vi')
      .normalize('NFD')
      .replace(/[\u0300-\u036f]/g, '');
  }
  readonly boCategories = computed(() => {
    if (!this.isDemoMode) {
      return ['Tất cả', ...Array.from(new Set(this.apiProducts().map((p) => p.category)))];
    }
    return this.categories;
  });
  readonly boFilteredProducts = computed(() => {
    const source = !this.isDemoMode && this.isBackoffice() ? this.apiProducts() : this.products();
    const q = this.search().trim().toLocaleLowerCase('vi');
    const list = source.filter(
      (p) =>
        (this.selectedCategory() === 'Tất cả' || p.category === this.selectedCategory()) &&
        (!q || `${p.name} ${p.category}`.toLocaleLowerCase('vi').includes(q)),
    );
    const sort = this.sortBy();
    if (sort === 'price') return [...list].sort((a, b) => a.price - b.price);
    if (sort === 'name') return [...list].sort((a, b) => a.name.localeCompare(b.name, 'vi'));
    return list;
  });
  constructor(
    readonly cart: CartService,
    readonly auth: AuthService,
    private readonly toast: ToastService,
    private readonly productApi: ProductApiService,
    private readonly catalogFacade: CatalogFacadeService,
    private readonly inventoryApi: InventoryApiService,
  ) {
    if (!this.isDemoMode) {
      this.loadBackofficeProducts();
    }
  }
  private loadBackofficeProducts(): void {
    this.isLoadingApi.set(true);
    this.catalogFacade.load(false, this.isBackoffice()).subscribe({
      next: (items) => {
        const mapped: StoreProduct[] = items
          .filter((p) => !p.missingInProduct)
          .map((p) => ({
            id: String(p.id),
            name: p.name,
            category: p.category,
            price: p.price,
            unit: p.unit,
            mark: p.name.slice(0, 6).toUpperCase(),
            tone: 'mint',
            imageUrl: p.imageUrl || undefined,
            description: p.description || '',
          }));
        this.apiProducts.set(mapped);
        if (this.auth.isLoggedIn()) {
          this.loadExpiryOffers();
        }
        // Nếu danh mục đang chọn không còn tồn tại trong dữ liệu thật thì tự quay về "Tất cả"
        if (this.selectedCategory() !== 'Tất cả') {
          const sel = this.normalizeCompare(this.selectedCategory());
          const exists = mapped.some((p) => this.normalizeCompare(p.category) === sel);
          if (!exists) this.selectedCategory.set('Tất cả');
        }
        if (!this.isBackoffice()) {
          const msg = this.cart.reconcileWithCatalog(items, 'customer');
          if (msg) this.toast.show(msg, 'info');
        }
        this.isLoadingApi.set(false);
      },
      error: (err) => {
        this.isLoadingApi.set(false);
        this.toast.show(err?.error?.message || 'Không thể tải danh sách sản phẩm từ máy chủ.', 'danger');
      },
    });
  }

  private loadExpiryOffers(): void {
    this.inventoryApi.getExpiringBatches(30).subscribe({
      next: (response) => {
        if (!response.success || !response.data) {
          this.toast.show(response.message || 'Không thể tải ưu đãi cận hạn sử dụng.', 'warning');
          return;
        }

        const offers = new Map<number, StockBatchApiDto[]>();
        for (const batch of response.data) {
          if (batch.remainingQuantity <= 0 || !batch.expiryDate) continue;
          const productBatches = offers.get(batch.productId) ?? [];
          productBatches.push(batch);
          offers.set(batch.productId, productBatches);
        }

        this.apiProducts.update((products) => products.map((product) => {
          const batches = offers.get(Number(product.id)) ?? [];
          if (batches.length === 0) return product;
          const highestDiscount = Math.max(...batches.map((batch) => batch.discountPercent));
          const discountedBatches = batches.filter((batch) => batch.discountPercent === highestDiscount);
          const earliestExpiry = discountedBatches
            .map((batch) => batch.expiryDate!)
            .sort()[0];
          return {
            ...product,
            discountPercent: highestDiscount,
            discountQuantity: discountedBatches.reduce((total, batch) => total + batch.remainingQuantity, 0),
            discountPrice: Math.round(product.price * (100 - highestDiscount) / 100),
            expiryDate: earliestExpiry,
          };
        }));
      },
      error: () => this.toast.show('Không thể tải ưu đãi cận hạn sử dụng từ kho.', 'warning'),
    });
  }
  categoryIcon(cat: string): string {
    return CATEGORY_ICON_MAP[cat] ?? 'box';
  }
  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }
  clearFilters(): void {
    this.search.set('');
    this.selectedCategory.set('Tất cả');
    this.sortBy.set('default');
  }
  addToCart(p: StoreProduct): void {
    if (this.auth.userRole() === 'Cashier') {
      this.cart.addToPos(p);
      this.toast.show(`Đã thêm "${p.name}" vào đơn POS.`, 'success', 2500);
    } else {
      this.cart.add(p);
    }
    this.addedProduct.set(p.id);
    setTimeout(() => {
      if (this.addedProduct() === p.id) this.addedProduct.set('');
    }, 1300);
  }

  openAddForm(): void {
    this.newProduct = this.emptyProduct();
    this.imagePreview.set('');
    this.imagePreviews.set([]);
    this.showAddForm.set(true);
  }

  removePreviewImage(index: number): void {
    this.imagePreviews.update((list) => list.filter((_, i) => i !== index));
    const updated = this.imagePreviews();
    this.imagePreview.set(updated[0] ?? '');
    this.newProduct = { ...this.newProduct, imageUrl: updated[0] ?? '', images: updated } as StoreProduct;
  }

  onImageSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files ?? []).filter((f) => f.type.startsWith('image/'));
    if (files.length === 0) return;
    for (const file of files) {
      const reader = new FileReader();
      reader.onload = () => {
        const image = String(reader.result ?? '');
        if (!image) return;
        this.imagePreviews.update((list) => [...list, image]);
        const updated = this.imagePreviews();
        this.imagePreview.set(updated[0] ?? '');
        this.newProduct = { ...this.newProduct, imageUrl: updated[0] ?? '', images: updated } as StoreProduct;
      };
      reader.readAsDataURL(file);
    }
    input.value = '';
  }

  saveProduct(): void {
    const product = this.newProduct;
    if (!product.name.trim() || !product.category.trim() || !product.unit.trim() || product.price <= 0) return;
    const saved = { ...product, id: `custom-${Date.now()}`, mark: product.name.trim().slice(0, 12), tone: 'mint' };
    const updated = [saved, ...this.products()];
    this.products.set(updated);
    localStorage.setItem('minimart_products', JSON.stringify(updated));
    this.showAddForm.set(false);
    this.toast.show(`Đã thêm sản phẩm "${saved.name}".`, 'success');
  }

  private emptyProduct(): StoreProduct {
    return { id: '', name: '', category: '', price: 0, unit: '', mark: '', tone: 'mint', description: '' };
  }

  private loadProducts(): StoreProduct[] {
    try {
      const saved = localStorage.getItem('minimart_products');
      return saved ? [...JSON.parse(saved) as StoreProduct[], ...this.defaultProducts] : this.defaultProducts;
    } catch { return this.defaultProducts; }
  }
}
