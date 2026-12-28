import { Component, HostListener,OnDestroy, computed, signal } from '@angular/core';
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
import { CategoryApiDto, ProductApiDto, ProductApiService } from '../../../core/services/product-api.service';
import { CatalogFacadeService } from '../../../core/services/catalog-facade.service';
import { InventoryApiService, PublicProductAvailabilityApiDto } from '../../../core/services/inventory-api.service';
import { environment } from '../../../../environments/environment';
import { PromotionApiDto, PromotionApiService } from '../../../core/services/promotion-api.service';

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
export class ProductListComponent implements OnDestroy {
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

  isOutOfStock(product: StoreProduct): boolean {
    return product.stockQuantity !== undefined && product.stockQuantity <= 0;
  }

  daysUntilExpiry(expiryDate?: string | null): number | null {
    if (!expiryDate) return null;
    const diff = new Date(expiryDate).setHours(0, 0, 0, 0) - new Date().setHours(0, 0, 0, 0);
    return Math.ceil(diff / (1000 * 60 * 60 * 24));
  }

  changeDetailQty(delta: number): void {
    const selected = this.selectedProduct();
    const max =
      selected?.stockQuantity !== undefined && selected.stockQuantity > 0
        ? selected.stockQuantity
        : Number.POSITIVE_INFINITY;
    this.detailQty.update((q) => Math.min(max, Math.max(1, q + delta)));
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
  readonly apiError = signal('');
  readonly isSavingProduct = signal(false);
  readonly productFormError = signal('');
  readonly editingProductId = signal<number | null>(null);
  readonly showCategoryForm = signal(false);
  readonly isSavingCategory = signal(false);
  readonly categoryFormError = signal('');
  readonly categoriesList = signal<CategoryApiDto[]>([]);
  readonly debouncedSearch = signal('');
  private searchDebounceTimer: ReturnType<typeof setTimeout> | null = null;
  categoryForm = { name: '', description: '' };
  readonly apiProducts = signal<StoreProduct[]>([]);
  readonly expiryOffers = computed(() =>
    this.apiProducts()
      .filter((product) => (product.discountPercent ?? 0) > 0)
      .sort((a, b) => (b.discountPercent ?? 0) - (a.discountPercent ?? 0)),
  );
  readonly urgentExpiryOffers = computed(() =>
    this.expiryOffers().filter((product) => (product.discountPercent ?? 0) >= 50),
  );

  //signal khuyến mãi & bộ lọc cận date
  readonly activePromotions = signal<PromotionApiDto[]>([]);
  readonly copiedPromoCode = signal('');
  readonly onlyExpiryDeals = signal(false);

  readonly customerSortBy = signal<'default' | 'price-asc' | 'price-desc' | 'name' | 'deals'>('default');
  readonly heroSlide = signal(0);
  readonly heroPaused = signal(false);
  private readonly heroSlideCount = 3;
  private heroTimer?: ReturnType<typeof setInterval>;

  readonly hasActiveCustomerFilters = computed(
    () =>
      !!this.search().trim() ||
      this.selectedCategory() !== 'Tất cả' ||
      this.onlyExpiryDeals() ||
      this.customerSortBy() !== 'default',
  );


  readonly sortBy = signal<'default' | 'price' | 'name'>('default');
  readonly tableView = signal(false);
  newProduct: StoreProduct = this.emptyProduct();
  adminForm = this.emptyAdminForm();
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
    const q = this.normalizeCompare(this.debouncedSearch());
    const sel = this.normalizeCompare(this.selectedCategory());
    const onlyDeals = this.onlyExpiryDeals();
    const list = source.filter((p) => {
      if (p.status && p.status.toLowerCase() !== 'active') return false;
      if (onlyDeals && !(p.discountPercent && p.discountPercent > 0)) return false;
      const cat = this.normalizeCompare(p.category || 'Chưa phân loại');
      const catMatch = sel === this.normalizeCompare('Tất cả') || cat === sel;
      const qMatch = !q || this.normalizeCompare(`${p.name} ${p.category} ${p.sku ?? ''} ${p.barcode ?? ''}`).includes(q);
      return catMatch && qMatch;
    });
    const sort = this.customerSortBy();
    if (sort === 'price-asc') return [...list].sort((a, b) => (a.discountPrice ?? a.price) - (b.discountPrice ?? b.price));
    if (sort === 'price-desc') return [...list].sort((a, b) => (b.discountPrice ?? b.price) - (a.discountPrice ?? a.price));
    if (sort === 'name') return [...list].sort((a, b) => a.name.localeCompare(b.name, 'vi'));
    if (sort === 'deals') return [...list].sort((a, b) => (b.discountPercent ?? 0) - (a.discountPercent ?? 0));
    return list;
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
    const q = this.debouncedSearch().trim().toLocaleLowerCase('vi');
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
    private readonly promotionApi: PromotionApiService,
  ) {
    if (!this.isDemoMode) {
      this.loadBackofficeProducts();
      this.loadCategories();
      if (this.auth.isLoggedIn()) {
        this.loadActivePromotions();
      }
    }
    this.heroTimer = setInterval(() => {
      if (!this.heroPaused()) {
        this.heroSlide.update((v) => (v + 1) % this.heroSlideCount);
      }
    }, 5000);
  }

  retryLoadProducts(): void {
    this.catalogFacade.invalidate();
    this.loadBackofficeProducts();
  }

      private loadActivePromotions(): void {
    this.promotionApi.getPromotions(true).subscribe({
      next: (res) => {
        if (res.success && Array.isArray(res.data)) {
          this.activePromotions.set(res.data);
        }
      },
      error: () => {
        // Không làm phiền khách nếu dịch vụ khuyến mãi tạm gián đoạn
      },
    });
  }

  promoHeadline(promo: PromotionApiDto): string {
    const type = String(promo.discountType || '').toLowerCase();
    if (type.includes('percent')) {
      return `Giảm ${promo.discountValue}%`;
    }
    return `Giảm ${this.money(promo.discountValue)}`;
  }

  promoCondition(promo: PromotionApiDto): string {
    const min = promo.minOrderAmount > 0 ? `Đơn từ ${this.money(promo.minOrderAmount)}` : 'Mọi đơn hàng';
    const max = promo.maxDiscountAmount && promo.maxDiscountAmount > 0
      ? ` · tối đa ${this.money(promo.maxDiscountAmount)}`
      : '';
    return `${min}${max}`;
  }

  isPromoAlmostGone(promo: PromotionApiDto): boolean {
    return promo.usageLimit > 0 && promo.usageLimit - promo.usedCount <= 10;
  }

  copyPromoCode(code: string): void {
    const clean = code.trim().toUpperCase();
    navigator.clipboard?.writeText(clean).catch(() => undefined);
    this.copiedPromoCode.set(clean);
    this.toast.show(`Đã sao chép mã ${clean}.`, 'success', 2000);
    setTimeout(() => {
      if (this.copiedPromoCode() === clean) this.copiedPromoCode.set('');
    }, 2000);
  }

  toggleExpiryDealsFilter(): void {
    this.onlyExpiryDeals.update((v) => !v);
    if (this.onlyExpiryDeals()) {
      this.selectedCategory.set('Tất cả');
    }
  }

  toggleExpiryDealsFilterAndScroll(): void {
    this.toggleExpiryDealsFilter();
    this.scrollToCatalog();
  }

  private loadBackofficeProducts(): void {
    this.isLoadingApi.set(true);
    this.apiError.set('');
    this.catalogFacade.load(false, this.isBackoffice()).subscribe({
      next: (items) => {
        const facadeError = this.catalogFacade.error();
        if (facadeError) {
          this.apiError.set(facadeError);
          this.isLoadingApi.set(false);
          this.toast.show(facadeError, 'danger');
          return;
        }

        const mapped: StoreProduct[] = items
          .filter((p) => !p.missingInProduct)
          .map((p) => ({
            id: String(p.id),
            productId: p.id,
            sku: p.sku,
            barcode: p.barcode,
            categoryId: p.categoryId,
            status: p.status,
            stockQuantity: p.quantity ?? undefined,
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
        this.loadPublicAvailability();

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
        const msg = err?.error?.message || 'Không thể tải danh sách sản phẩm từ máy chủ.';
        this.apiError.set(msg);
        this.isLoadingApi.set(false);
        this.toast.show(msg, 'danger');
      },
    });
  }

  private loadPublicAvailability(): void {
    this.inventoryApi.getPublicAvailability().subscribe({
      next: (response) => {
        if (!response.success || !response.data) return;

        const mapById = new Map<number, PublicProductAvailabilityApiDto>(
          response.data.map((x) => [x.productId, x]),
        );

        this.apiProducts.update((products) =>
          products.map((product) => {
            const avail = mapById.get(Number(product.id));
            if (!avail) {
              return { ...product, stockQuantity: product.stockQuantity ?? 0 };
            }
            return {
              ...product,
              stockQuantity: avail.availableQuantity,
              discountPercent: avail.discountPercent > 0 ? avail.discountPercent : undefined,
              discountQuantity: avail.discountPercent > 0 ? avail.discountQuantity : undefined,
              discountPrice:
                avail.discountPercent > 0
                  ? Math.round((product.price * (100 - avail.discountPercent)) / 100)
                  : undefined,
              expiryDate: avail.earliestExpiryDate ?? undefined,
            };
          }),
        );
      },
      error: () => {
        // Không hiện toast lỗi cho khách; sản phẩm vẫn xem bình thường
      },
    });
  }
  categoryIcon(cat: string): string {
    return CATEGORY_ICON_MAP[cat] ?? 'box';
  }
  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }

    ngOnDestroy(): void {
    if (this.heroTimer) {
      clearInterval(this.heroTimer);
    }
    if (this.searchDebounceTimer) {
      clearTimeout(this.searchDebounceTimer);
    }
  }

  setHeroSlide(index: number): void {
    this.heroSlide.set((index + this.heroSlideCount) % this.heroSlideCount);
  }

  nextHeroSlide(): void {
    this.setHeroSlide(this.heroSlide() + 1);
  }

  prevHeroSlide(): void {
    this.setHeroSlide(this.heroSlide() - 1);
  }

  scrollToCatalog(elementId = 'store-catalog'): void {
    document.getElementById(elementId)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  filterByCategoryKeyword(keywords: string[]): void {
    const chips = this.customerCategoryChips();
    const matched = chips.find((chip) => {
      const normalized = this.normalizeCompare(chip.label);
      return keywords.some((kw) => normalized.includes(this.normalizeCompare(kw)));
    });
    this.onlyExpiryDeals.set(false);
    this.selectedCategory.set(matched ? matched.label : 'Tất cả');
    this.scrollToCatalog();
  }

  customerCategoryIcon(cat: string): string {
    const n = this.normalizeCompare(cat);
    if (n === 'tat ca') return 'grid';
    if (n.includes('sua') || n.includes('nuoc') || n.includes('do uong')) return 'store';
    if (n.includes('banh') || n.includes('keo') || n.includes('an vat')) return 'tag';
    if (n.includes('trai') || n.includes('rau') || n.includes('gia vi')) return 'leaf';
    return 'box';
  }

  clearCustomerFilters(): void {
    this.search.set('');
    this.debouncedSearch.set('');
    this.selectedCategory.set('Tất cả');
    this.onlyExpiryDeals.set(false);
    this.customerSortBy.set('default');
  }
  
  clearFilters(): void {
    this.search.set('');
    this.debouncedSearch.set('');
    this.selectedCategory.set('Tất cả');
    this.sortBy.set('default');
    this.onlyExpiryDeals.set(false);
  }
  addToCart(p: StoreProduct): void {
    if (this.isOutOfStock(p)) {
      this.toast.show(`Sản phẩm "${p.name}" hiện đã hết hàng.`, 'warning', 2500);
      return;
    }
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

  onSearchInput(value: string): void {
    this.search.set(value);
    if (this.searchDebounceTimer) {
      clearTimeout(this.searchDebounceTimer);
    }
    this.searchDebounceTimer = setTimeout(() => {
      this.debouncedSearch.set(value);
    }, 300);
  }

  openCategoryForm(): void {
    this.categoryForm = { name: '', description: '' };
    this.categoryFormError.set('');
    this.isSavingCategory.set(false);
    this.showCategoryForm.set(true);
  }

  saveCategory(): void {
    const name = this.categoryForm.name.trim();
    if (!name) {
      this.categoryFormError.set('Tên danh mục không được để trống hoặc chỉ có khoảng trắng.');
      return;
    }
    const duplicate = this.categoriesList().some(
      (c) => c.name.trim().toLocaleLowerCase('vi') === name.toLocaleLowerCase('vi'),
    );
    if (duplicate) {
      this.categoryFormError.set('Danh mục này đã tồn tại.');
      return;
    }
    if (this.isSavingCategory()) return;

    this.categoryFormError.set('');
    this.isSavingCategory.set(true);
    this.productApi
      .createCategory({ name, description: this.categoryForm.description.trim() })
      .subscribe({
        next: (res) => {
          this.isSavingCategory.set(false);
          if (!res?.success || !res.data) {
            const msg = res?.message || 'Thêm danh mục thất bại.';
            this.categoryFormError.set(msg);
            this.toast.show(msg, 'danger');
            return;
          }
          this.categoriesList.update((list) => [...list, res.data!]);
          if (this.showAddForm() && !this.adminForm.categoryId) {
            this.adminForm.categoryId = res.data.id;
          }
          this.showCategoryForm.set(false);
          this.toast.show(`Đã thêm danh mục "${res.data.name}".`, 'success');
        },
        error: (err) => {
          this.isSavingCategory.set(false);
          const msg = err?.error?.message || err?.message || 'Thêm danh mục thất bại.';
          this.categoryFormError.set(msg);
          this.toast.show(msg, 'danger');
        },
      });
  }

  private loadCategories(): void {
    this.productApi.getCategories().subscribe({
      next: (cats) => this.categoriesList.set(cats),
      error: () => {
        // Ignore silent category load failure; user will see empty select
      },
    });
  }

  openAddForm(): void {
    if (!this.isDemoMode) {
      this.editingProductId.set(null);
      this.productFormError.set('');
      this.adminForm = this.emptyAdminForm();
      const firstCat = this.categoriesList()[0];
      if (firstCat) {
        this.adminForm.categoryId = firstCat.id;
      }
      this.imagePreview.set('');
      this.imagePreviews.set([]);
      this.showAddForm.set(true);
      return;
    }
    this.newProduct = this.emptyProduct();
    this.imagePreview.set('');
    this.imagePreviews.set([]);
    this.showAddForm.set(true);
  }

  openEditForm(p: StoreProduct): void {
    const id = Number(p.id);
    if (!id) return;
    this.editingProductId.set(id);
    this.productFormError.set('');
    this.isSavingProduct.set(false);
    this.productApi.getProductById(id).subscribe({
      next: (res) => {
        const dto = res?.data;
        if (!dto) {
          this.toast.show(res?.message || 'Không tìm thấy thông tin sản phẩm.', 'danger');
          return;
        }
        this.adminForm = {
          barcode: dto.barcode ?? '',
          sku: dto.sku ?? '',
          name: dto.name ?? '',
          categoryId: dto.categoryId ?? null,
          unit: dto.unit ?? 'Cái',
          costPrice: dto.costPrice ?? 0,
          sellingPrice: dto.sellingPrice ?? 0,
          imageUrl: dto.imageUrl ?? '',
          description: dto.description ?? '',
          status: dto.status || 'Active',
          expiryDate: dto.expiryDate ? dto.expiryDate.slice(0, 10) : '',
        };
        this.showAddForm.set(true);
      },
      error: (err) => {
        this.toast.show(err?.error?.message || 'Không thể tải thông tin sản phẩm.', 'danger');
      },
    });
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
    if (!this.isDemoMode) {
      const f = this.adminForm;
      if (!f.name.trim() || !f.barcode.trim() || !f.categoryId || !f.unit.trim() || f.sellingPrice <= 0) {
        this.productFormError.set('Vui lòng nhập đầy đủ Tên, Barcode, Danh mục, Đơn vị và Giá bán > 0.');
        return;
      }
      this.productFormError.set('');
      this.isSavingProduct.set(true);
      const expiryDate = f.expiryDate ? f.expiryDate : null;
      const editId = this.editingProductId();

      if (editId !== null) {
        this.productApi
          .updateProduct(editId, {
            barcode: f.barcode.trim(),
            sku: f.sku.trim(),
            name: f.name.trim(),
            description: f.description ?? '',
            unit: f.unit.trim(),
            costPrice: Number(f.costPrice) || 0,
            sellingPrice: Number(f.sellingPrice),
            imageUrl: f.imageUrl ?? '',
            categoryId: Number(f.categoryId),
            status: f.status || 'Active',
            expiryDate,
          })
          .subscribe({
            next: (res) => {
              this.isSavingProduct.set(false);
              if (!res?.success) {
                const msg = res?.message || 'Cập nhật sản phẩm thất bại.';
                this.productFormError.set(msg);
                this.toast.show(msg, 'danger');
                return;
              }
              this.showAddForm.set(false);
              this.toast.show(`Đã cập nhật sản phẩm "${f.name.trim()}".`, 'success');
              this.catalogFacade.invalidate();
              this.loadBackofficeProducts();
            },
            error: (err) => {
              this.isSavingProduct.set(false);
              const msg = err?.error?.message || err?.message || 'Cập nhật sản phẩm thất bại.';
              this.productFormError.set(msg);
              this.toast.show(msg, 'danger');
            },
          });
      } else {
        this.productApi
          .createProduct({
            barcode: f.barcode.trim(),
            sku: f.sku.trim(),
            name: f.name.trim(),
            description: f.description ?? '',
            unit: f.unit.trim(),
            costPrice: Number(f.costPrice) || 0,
            sellingPrice: Number(f.sellingPrice),
            imageUrl: f.imageUrl ?? '',
            categoryId: Number(f.categoryId),
            expiryDate,
          })
          .subscribe({
            next: (res) => {
              this.isSavingProduct.set(false);
              if (!res?.success) {
                const msg = res?.message || 'Thêm sản phẩm thất bại.';
                this.productFormError.set(msg);
                this.toast.show(msg, 'danger');
                return;
              }
              this.showAddForm.set(false);
              this.toast.show(`Đã thêm sản phẩm "${f.name.trim()}".`, 'success');
              this.catalogFacade.invalidate();
              this.loadBackofficeProducts();
            },
            error: (err) => {
              this.isSavingProduct.set(false);
              const msg = err?.error?.message || err?.message || 'Thêm sản phẩm thất bại.';
              this.productFormError.set(msg);
              this.toast.show(msg, 'danger');
            },
          });
      }
      return;
    }

    const product = this.newProduct;
    if (!product.name.trim() || !product.category.trim() || !product.unit.trim() || product.price <= 0) return;
    const saved = { ...product, id: `custom-${Date.now()}`, mark: product.name.trim().slice(0, 12), tone: 'mint' };
    const updated = [saved, ...this.products()];
    this.products.set(updated);
    localStorage.setItem('minimart_products', JSON.stringify(updated));
    this.showAddForm.set(false);
    this.toast.show(`Đã thêm sản phẩm "${saved.name}".`, 'success');
  }

  private emptyAdminForm() {
    return {
      barcode: '',
      sku: '',
      name: '',
      categoryId: null as number | null,
      unit: 'Cái',
      costPrice: 0,
      sellingPrice: 0,
      imageUrl: '',
      description: '',
      status: 'Active',
      expiryDate: '',
    };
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