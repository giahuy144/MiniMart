import { AfterViewInit, Component, ElementRef, HostListener, OnDestroy, OnInit, ViewChild, computed, effect, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subject, catchError, debounceTime, distinctUntilChanged, forkJoin, map, of, switchMap, takeUntil } from 'rxjs';
import { CartService } from '../../../core/services/cart.service';
import { AuthService } from '../../../core/services/auth.service';
import {
  PosProductSummary,
  PosScanResult,
  PosScanService,
  normalizeBarcode,
} from '../../../core/services/pos-scan.service';
import { DEMO_CATALOG_PRODUCTS, DemoCatalogProduct, TOP_SELLING_PRODUCTS } from '../../../core/data/demo-catalog.data';
import { environment } from '../../../../environments/environment';
import { BarcodeCameraScannerComponent } from '../components/barcode-camera-scanner/barcode-camera-scanner.component';
import { AppIconComponent } from '../../../shared/components/app-icon/app-icon.component';
import { PackIllustrationComponent } from '../../../shared/components/pack-illustration/pack-illustration.component';
import { ModalComponent } from '../../../shared/components/modal/modal.component';
import { BadgeComponent } from '../../../shared/components/badge/badge.component';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { ToastService } from '../../../core/services/toast.service';
import { BackCustomer, BackPromotion, BackofficeDataService } from '../../../core/services/backoffice-data.service';
import { ProductApiService } from '../../../core/services/product-api.service';
import { CustomerApiDto, CustomerApiService, mapCustomerTierMeta } from '../../../core/services/customer-api.service';
import { PromotionApiService } from '../../../core/services/promotion-api.service';
import {
  OrderApiDto,
  OrderApiService,
  OrderPaymentMethod,
  QrPaymentInfoDto,
} from '../../../core/services/order-api.service';
import { CatalogFacadeService, CatalogItem, InventoryStockStatus } from '../../../core/services/catalog-facade.service';
import { InventoryApiService, StockBatchApiDto } from '../../../core/services/inventory-api.service';

interface PosCatalogProduct extends DemoCatalogProduct {
  stockQuantity?: number;
  stockStatus: InventoryStockStatus;
  discountPercent?: number;
  discountQuantity?: number;
  discountPrice?: number;
}

interface DemoMember {
  id?: number;
  phone: string;
  name: string;
  tier: string;
  discountRate: number;
}

interface PosSuggestion {
  key: string;
  barcode: string;
  sku: string;
  name: string;
  unit: string;
  price: number;
}

interface ScannedCard {
  name: string;
  barcode: string;
  price: number;
  unit: string;
  stockQuantity: number;
  expiryDate: string | null;
}

interface PosReceipt {
  id: string;
  orderId?: string;
  createdAt: string;
  customer: string;
  paymentLabel: string;
  paymentStatus?: string;
  orderStatus?: string;
  subtotal: number;
  discount: number;
  total: number;
  promotionCode?: string;
  notes?: string;
  cashGiven: number | null;
  change: number;
  qrInfo?: QrPaymentInfoDto | null;
  items: Array<{ id: string; name: string; quantity: number; price: number }>;
}

type PaymentMethod = 'cash' | 'transfer' | 'card';
type PosModal = '' | 'customer' | 'clear' | 'scan' | 'checkout' | 'receipt' | 'recent';

const USB_KEY_GAP_MS = 120;

const CATEGORY_ICON_MAP: Record<string, string> = {
  'Tất cả': 'grid',
  'Đồ uống': 'store',
  'Đồ ăn liền': 'box',
  'Gia vị': 'leaf',
  'Bánh tươi': 'tag',
  'Trái cây': 'leaf',
};

@Component({
  selector: 'app-pos-checkout',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BarcodeCameraScannerComponent,
    AppIconComponent,
    PackIllustrationComponent,
    ModalComponent,
    BadgeComponent,
    EmptyStateComponent,
  ],
  templateUrl: './pos-checkout.component.html',
  styleUrls: ['./pos-checkout.component.scss'],
})
export class PosCheckoutComponent implements OnInit, AfterViewInit, OnDestroy {
  @ViewChild('barcodeInput') barcodeInput?: ElementRef<HTMLInputElement>;
  @ViewChild('customerPhoneInput') customerPhoneInput?: ElementRef<HTMLInputElement>;

  private readonly auth = inject(AuthService);
  private readonly scanService = inject(PosScanService);
  private readonly inventoryApi = inject(InventoryApiService);

  readonly isDemoMode = environment.demoMode;
  readonly isLoadingCatalog = signal(false);
  readonly catalogError = signal('');
  readonly catalog = signal<PosCatalogProduct[]>(
    this.isDemoMode
      ? DEMO_CATALOG_PRODUCTS.map((p) => ({ ...p, stockQuantity: 99, stockStatus: 'IN_STOCK' as const }))
      : [],
  );
  readonly stockBatches = signal<StockBatchApiDto[]>([]);
  readonly automaticPromoDiscount = signal(0);
  readonly automaticPromoCode = signal('');
  readonly automaticPromoLoading = signal(false);
  readonly automaticPromoError = signal('');
  readonly cartHasBatchOffers = computed(() => {
    const offersById = new Map(this.catalog().map((product) => [product.id, product.discountQuantity ?? 0]));
    return this.cart.posItems().some((item) => (offersById.get(item.id) ?? 0) > 0);
  });
  readonly quickShelf = TOP_SELLING_PRODUCTS.slice(0, 6);
  readonly scanning = signal(false);
  readonly showCamera = signal(false);
  readonly lastScanned = signal<ScannedCard | null>(null);
  readonly categories = computed(() => [
    'Tất cả',
    ...Array.from(new Set(this.catalog().map((p) => p.category))),
  ]);
  readonly apiMembers = signal<DemoMember[]>([]);
  readonly demoMembers = computed<DemoMember[]>(() => {
    if (!this.isDemoMode) return this.apiMembers();
    return this.store.customers().filter((c: BackCustomer) => c.active).map((c: BackCustomer) => ({
      phone: c.phone,
      name: c.name,
      tier: c.tier,
      discountRate: c.discountRate,
    }));
  });

  readonly demoSearchResults = computed<PosSuggestion[]>(() => {
    if (!this.isDemoMode) return [];
    const raw = this.normalizeSearch(this.barcodeQuery());
    if (!raw) return [];
    return DEMO_CATALOG_PRODUCTS.filter((p) => {
      const name = this.normalizeSearch(p.name);
      return p.barcode.includes(raw) || p.sku.toLowerCase().includes(raw) || name.includes(raw);
    })
      .slice(0, 5)
      .map((p) => ({
        key: p.id,
        barcode: p.barcode,
        sku: p.sku,
        name: p.name,
        unit: p.unit,
        price: p.price,
      }));
  });

  private readonly apiSuggestions = signal<PosProductSummary[]>([]);
  readonly searchResults = computed<PosSuggestion[]>(() => {
    if (this.isDemoMode) return this.demoSearchResults();
    return this.apiSuggestions().map((p) => ({
      key: String(p.productId),
      barcode: p.barcode,
      sku: p.sku,
      name: p.name,
      unit: p.unit,
      price: p.price,
    }));
  });

  readonly barcodeQuery = signal('');
  readonly selectedCategory = signal('Tất cả');
  readonly sortBy = signal<'default' | 'price' | 'name'>('default');
  readonly tableView = signal(false);

  customerPhone = '';
  promoCode = '';
  scanInput = '';

  cardLast4 = '';
  cardBrand = 'Visa';
  cardAuthCode = '';
  confirmTxnRef = '';

  readonly matchedCustomer = signal<DemoMember | null>(null);
  readonly customerLookupMsg = signal('');
  readonly promoEnabled = signal(false);
  readonly appliedPromotion = signal<BackPromotion | null>(null);
  readonly apiPromoDiscount = signal<number | null>(null);
  readonly appliedPromoCode = signal('');
  readonly paymentMethod = signal<PaymentMethod>('cash');
  readonly cashGiven = signal<number | null>(null);
  readonly busy = signal(false);
  readonly confirmingQr = signal(false);
  readonly activeModal = signal<PosModal>('');
  readonly sessionReceipts = signal<PosReceipt[]>([]);
  readonly currentReceipt = signal<PosReceipt | null>(null);
  readonly posNotice = signal<{ type: 'success' | 'info' | 'warning' | 'error'; text: string } | null>(null);
  readonly todayLabel = new Date().toLocaleDateString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  });

  readonly filteredProducts = computed(() => {
    const raw = this.normalizeText(this.barcodeQuery());
    const cat = this.selectedCategory();
    const list = this.catalog().filter((p) => {
      if (cat !== 'Tất cả' && p.category !== cat) return false;
      if (!raw) return true;
      return (
        p.barcode.includes(raw) ||
        this.normalizeText(p.sku).includes(raw) ||
        this.normalizeText(p.name).includes(raw)
      );
    });
    const sort = this.sortBy();
    if (sort === 'price') return [...list].sort((a, b) => a.price - b.price);
    if (sort === 'name') return [...list].sort((a, b) => a.name.localeCompare(b.name, 'vi'));
    return list;
  });

  readonly discountAmount = computed(() => {
    const subtotal = this.cart.posSubtotal();
    if (subtotal <= 0) return 0;
    const memberDiscount = Math.round(subtotal * (this.matchedCustomer()?.discountRate ?? 0));
    const promo = this.appliedPromotion();
    const apiDiscount = this.apiPromoDiscount();
    let promoDiscount = 0;
    if (!this.isDemoMode) {
      promoDiscount = this.appliedPromoCode()
        ? apiDiscount ?? 0
        : this.automaticPromoDiscount();
    } else if (promo && subtotal >= promo.minimum) {
      promoDiscount = promo.type === 'percent' ? Math.round((subtotal * promo.value) / 100) : promo.value;
    } else if (this.promoEnabled()) {
      promoDiscount = Math.round(subtotal * 0.05);
    }
    const batchDiscount = this.isDemoMode ? 0 : this.estimateBatchDiscount();
    return Math.min(subtotal, memberDiscount + batchDiscount + promoDiscount);
  });

  readonly grandTotal = computed(() => Math.max(0, this.cart.posSubtotal() - this.discountAmount()));
  readonly changeAmount = computed(() => Math.max(0, (this.cashGiven() ?? 0) - this.grandTotal()));

  private noticeTimer?: ReturnType<typeof setTimeout>;
  private readonly searchTerms = new Subject<string>();
  private readonly promoPreviewTerms = new Subject<{ orderTotal: number; hasManualCode: boolean }>();
  private readonly destroy$ = new Subject<void>();
  private scannerBuffer = '';
  private scannerLastKeyAt = 0;
  private phoneBarcodeQueue: string[] = [];

  constructor(
    readonly cart: CartService,
    private readonly toast: ToastService,
    private readonly store: BackofficeDataService,
    private readonly productApi: ProductApiService,
    private readonly customerApi: CustomerApiService,
    private readonly promotionApi: PromotionApiService,
    private readonly orderApi: OrderApiService,
    private readonly catalogFacade: CatalogFacadeService,
  ) {
    if (!this.isDemoMode) {
      this.promoPreviewTerms
        .pipe(
          debounceTime(180),
          distinctUntilChanged((previous, current) =>
            previous.orderTotal === current.orderTotal &&
            previous.hasManualCode === current.hasManualCode,
          ),
          switchMap(({ orderTotal, hasManualCode }) => {
            this.automaticPromoLoading.set(false);
            this.automaticPromoError.set('');
            this.automaticPromoCode.set('');
            this.automaticPromoDiscount.set(0);
            if (hasManualCode || orderTotal <= 0 || !this.auth.getToken()) {
              return of({ promoCode: '', discountAmount: 0 });
            }

            this.automaticPromoLoading.set(true);
            return this.promotionApi.getPromotions(true).pipe(
              switchMap((response) => {
                if (!response.success || !response.data) {
                  throw new Error(response.message || 'Không thể tải danh sách khuyến mãi.');
                }

                const eligible = response.data.filter((promotion) => promotion.minOrderAmount <= orderTotal);
                if (eligible.length === 0) return of({ promoCode: '', discountAmount: 0 });

                return forkJoin(
                  eligible.map((promotion) =>
                    this.promotionApi
                      .calculate({ promoCode: promotion.code, orderTotal })
                      .pipe(
                        map((result) =>
                          result.success && result.data?.isValid
                            ? { promoCode: promotion.code, discountAmount: result.data.discountAmount }
                            : null,
                        ),
                        catchError((error) => {
                          this.automaticPromoError.set(
                            error?.error?.message || 'Không thể kiểm tra một số khuyến mãi.',
                          );
                          return of(null);
                        }),
                      ),
                  ),
                ).pipe(
                  map(
                    (results) =>
                      results
                        .filter((r): r is { promoCode: string; discountAmount: number } => r !== null && r.discountAmount > 0)
                        .sort((a, b) => b.discountAmount - a.discountAmount || a.promoCode.localeCompare(b.promoCode, 'vi'))[0] ?? {
                        promoCode: '',
                        discountAmount: 0,
                      },
                  ),
                );
              }),
              catchError((error) => {
                this.automaticPromoError.set(error?.error?.message || error?.message || 'Không thể kiểm tra khuyến mãi tự động.');
                return of({ promoCode: '', discountAmount: 0 });
              }),
            );
          }),
          takeUntil(this.destroy$),
        )
        .subscribe((preview) => {
          this.automaticPromoLoading.set(false);
          this.automaticPromoCode.set(preview.promoCode);
          this.automaticPromoDiscount.set(preview.discountAmount);
        });

      effect(() => {
        const subtotal = this.cart.posSubtotal();
        const batchDiscount = this.estimateBatchDiscount();
        this.promoPreviewTerms.next({
          orderTotal: Math.max(0, subtotal - batchDiscount),
          hasManualCode: !!this.appliedPromoCode().trim(),
        });
      });

      if (this.auth.getToken()) {
        this.loadCatalogFromApi();
        this.loadMembersFromApi();
      }
    }
  }

  private loadMembersFromApi(): void {
    if (!this.auth.getToken()) return;
    this.customerApi.getCustomers({ page: 1, pageSize: 100, isActive: true }).subscribe({
      next: (res) => {
        const list = (res.data ?? [])
          .filter((c: CustomerApiDto) => c.isActive)
          .map((c: CustomerApiDto) => this.mapApiMember(c));
        this.apiMembers.set(list);
      },
      error: (err) => {
        const msg = err?.status === 401
          ? 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'
          : err?.status === 403
            ? 'Bạn không có quyền tải danh sách khách hàng.'
            : 'Không thể tải danh sách khách hàng thành viên.';
        this.toast.show(msg, 'danger');
      },
    });
  }

  private mapApiMember(c: CustomerApiDto): DemoMember {
    const tierMeta = mapCustomerTierMeta(c.tier);
    return {
      id: c.id,
      phone: c.phoneNumber ?? '',
      name: c.fullName,
      tier: tierMeta.label,
      discountRate: tierMeta.discountRate,
    };
  }

  private loadCatalogFromApi(): void {
    if (!this.auth.getToken()) return;
    this.isLoadingCatalog.set(true);
    this.catalogError.set('');
    this.catalogFacade.load(true, true).subscribe({
      next: (items: CatalogItem[]) => {
        const mapped = items
          .filter((p) => !p.missingInProduct && (!p.status || p.status.toLowerCase() === 'active'))
          .map((p) => this.mapCatalogItem(p));
        this.catalog.set(mapped);
        this.loadExpiryOffers();
        this.isLoadingCatalog.set(false);
        const facadeErr = this.catalogFacade.error();
        if (facadeErr) {
          this.catalogError.set(facadeErr);
          this.toast.show(facadeErr, 'danger');
        }
      },
      error: (err) => {
        this.isLoadingCatalog.set(false);
        const msg = err?.error?.message || 'Không thể tải danh sách sản phẩm từ máy chủ.';
        this.catalogError.set(msg);
        this.toast.show(msg, 'danger');
      },
    });
  }

  private loadExpiryOffers(): void {
    if (!this.auth.getToken()) return;
    forkJoin({
      expiring: this.inventoryApi.getExpiringBatches(30),
      batches: this.inventoryApi.getBatches(),
    }).subscribe({
      next: ({ expiring, batches }) => {
        if (!expiring.success || !expiring.data || !batches.success || !batches.data) {
          this.toast.show(expiring.message || batches.message || 'Không thể tải ưu đãi cận date từ kho.', 'warning');
          return;
        }
        this.stockBatches.set(batches.data);
        const batchesByProduct = new Map<number, StockBatchApiDto[]>();
        for (const batch of expiring.data) {
          if (batch.remainingQuantity <= 0) continue;
          const list = batchesByProduct.get(batch.productId) ?? [];
          list.push(batch);
          batchesByProduct.set(batch.productId, list);
        }
        this.catalog.update((products) =>
          products.map((product) => {
            const list = batchesByProduct.get(Number(product.id)) ?? [];
            if (list.length === 0) return product;
            const highestDiscount = Math.max(...list.map((b) => b.discountPercent));
            const discountedBatches = list.filter((b) => b.discountPercent === highestDiscount);
            return {
              ...product,
              discountPercent: highestDiscount,
              discountQuantity: discountedBatches.reduce((sum, b) => sum + b.remainingQuantity, 0),
              discountPrice: Math.round((product.price * (100 - highestDiscount)) / 100),
            };
          }),
        );
      },
      error: () => this.toast.show('Không thể tải ưu đãi cận date từ kho.', 'warning'),
    });
  }

  private estimateBatchDiscount(): number {
    const batchesByProduct = new Map<number, StockBatchApiDto[]>();
    for (const batch of this.stockBatches()) {
      if (
        batch.remainingQuantity <= 0 ||
        batch.status === 'EXPIRED' ||
        batch.status === 'RETURNED_TO_SUPPLIER' ||
        batch.status === 'DISPOSED'
      ) {
        continue;
      }
      const list = batchesByProduct.get(batch.productId) ?? [];
      list.push(batch);
      batchesByProduct.set(batch.productId, list);
    }

    let totalDiscount = 0;
    for (const item of this.cart.posItems()) {
      let remainingQuantity = item.quantity;
      const list = (batchesByProduct.get(Number(item.id)) ?? []).sort(
        (a, b) =>
          (a.expiryDate ?? '9999-12-31').localeCompare(b.expiryDate ?? '9999-12-31') ||
          a.receivedAt.localeCompare(b.receivedAt) ||
          a.id - b.id,
      );
      for (const batch of list) {
        const quantity = Math.min(remainingQuantity, batch.remainingQuantity);
        if (quantity <= 0) continue;
        totalDiscount += Math.round((item.price * quantity * batch.discountPercent) / 100);
        remainingQuantity -= quantity;
        if (remainingQuantity === 0) break;
      }
    }
    return totalDiscount;
  }

  private mapCatalogItem(p: CatalogItem): PosCatalogProduct {
    return {
      id: String(p.id),
      sku: p.sku || `SP-${p.id}`,
      barcode: p.barcode || '',
      name: p.name,
      category: p.category || 'Khác',
      price: p.price,
      unit: p.unit || 'Cái',
      mark: p.name.slice(0, 6).toUpperCase(),
      tone: 'mint',
      imageUrl: p.imageUrl || undefined,
      description: p.description || '',
      soldToday: 0,
      sold7d: 0,
      sold30d: 0,
      stockQuantity: p.quantity ?? undefined,
      stockStatus: p.stockStatus,
    };
  }

  ngOnInit(): void {
    this.searchTerms.pipe(debounceTime(180), takeUntil(this.destroy$)).subscribe((term) => {
      if (this.isDemoMode || !this.auth.getToken()) return;
      if (!term) {
        this.apiSuggestions.set([]);
        return;
      }
      this.scanService.searchProducts(term).subscribe({
        next: (items) => {
          if (this.normalizeSearch(this.barcodeQuery()) === this.normalizeSearch(term)) {
            this.apiSuggestions.set(items);
          }
        },
        error: () => this.apiSuggestions.set([]),
      });
    });
  }

  isSellable(product: PosCatalogProduct): boolean {
    if (this.isDemoMode) return true;
    return product.stockStatus === 'IN_STOCK' && (product.stockQuantity ?? 0) > 0;
  }

  stockBadgeLabel(product: PosCatalogProduct): string {
    switch (product.stockStatus) {
      case 'IN_STOCK':
        return `Còn ${product.stockQuantity}`;
      case 'OUT_OF_STOCK':
        return 'Hết hàng';
      case 'NO_INVENTORY_RECORD':
        return 'Chưa nhập kho';
      case 'NEGATIVE_STOCK':
        return 'Tồn kho lỗi';
      default:
        return 'Không xác định tồn kho';
    }
  }

  ngAfterViewInit(): void {
    setTimeout(() => this.focusBarcode(), 50);
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    if (this.noticeTimer) clearTimeout(this.noticeTimer);
  }

  @HostListener('window:keydown', ['$event'])
  onWindowKeydown(event: KeyboardEvent): void {
    if (this.activeModal() || document.querySelector('[role="dialog"]')) return;

    switch (event.key) {
      case 'F2':
        event.preventDefault();
        this.focusBarcode();
        return;
      case 'F4':
        event.preventDefault();
        this.openCustomerModal();
        return;
      case 'F8':
        event.preventDefault();
        this.togglePromo();
        return;
      case 'F9':
        event.preventDefault();
        this.checkout();
        return;
    }

    if (event.ctrlKey || event.metaKey || event.altKey) return;
    if (this.isEditableTarget(event.target)) return;

    const now = Date.now();
    if (event.key === 'Enter') {
      if (this.scannerBuffer && now - this.scannerLastKeyAt <= 500) {
        event.preventDefault();
        const code = this.scannerBuffer;
        this.resetScannerBuffer();
        this.processBarcode(code);
      }
      return;
    }

    if (event.key.length !== 1) return;
    if (now - this.scannerLastKeyAt > USB_KEY_GAP_MS) {
      this.scannerBuffer = '';
    }
    this.scannerBuffer += event.key;
    this.scannerLastKeyAt = now;
  }

  categoryIcon(cat: string): string {
    return CATEGORY_ICON_MAP[cat] ?? 'box';
  }

  paymentLabel(method: PaymentMethod = this.paymentMethod()): string {
    switch (method) {
      case 'cash':
        return 'Tiền mặt';
      case 'transfer':
        return 'Chuyển khoản';
      case 'card':
        return 'Thẻ';
    }
  }

  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }

  focusBarcode(): void {
    this.barcodeInput?.nativeElement.focus();
    this.barcodeInput?.nativeElement.select();
  }

  focusCustomerPhone(): void {
    this.customerPhoneInput?.nativeElement.focus();
    this.customerPhoneInput?.nativeElement.select();
  }

  onBarcodeInput(value: string): void {
    this.barcodeQuery.set(value);
    if (this.isDemoMode) return;
    const term = value.trim();
    if (!term) {
      this.apiSuggestions.set([]);
      return;
    }
    this.searchTerms.next(term);
  }

  submitBarcode(): void {
    const raw = this.barcodeQuery().trim();
    if (!raw) {
      this.showNotice('warning', 'Vui lòng nhập hoặc quét mã vạch.');
      return;
    }
    const suggestions = this.searchResults();
    if (!this.isDemoMode && suggestions.length > 0) {
      this.pickSuggestion(suggestions[0]);
      return;
    }
    this.processBarcode(raw);
  }

  processBarcode(raw: string): void {
    const barcode = normalizeBarcode(raw);
    if (!barcode) {
      this.showNotice('warning', 'Vui lòng nhập hoặc quét mã vạch.');
      this.focusBarcode();
      return;
    }
    if (this.scanning()) return;

    if (this.isDemoMode) {
      this.handleDemoScan(barcode);
      return;
    }

    this.scanning.set(true);
    this.scanService.lookup(barcode).subscribe({
      next: (result) => {
        this.scanning.set(false);
        this.handleScanResult(result);
        this.processNextPhoneBarcode();
      },
      error: () => {
        this.scanning.set(false);
        this.showNotice('error', 'Không kết nối được máy chủ. Vui lòng thử lại.');
        this.focusBarcode();
        this.processNextPhoneBarcode();
      },
    });
  }

  private handleScanResult(result: PosScanResult): void {
    if (!result.ok) {
      this.showNotice('error', result.message);
      this.focusBarcode();
      return;
    }
    if (result.stockQuantity == null || result.stockQuantity <= 0) {
      this.showNotice('warning', `Không thể thêm "${result.product.name}": chưa có tồn kho khả dụng.`);
      this.focusBarcode();
      return;
    }
    const added = this.cart.addScannedToPos(result.cartProduct);
    if (!added.ok) {
      this.showNotice('warning', added.message ?? 'Không thể thêm sản phẩm vào đơn.');
      this.focusBarcode();
      return;
    }
    this.lastScanned.set({
      name: result.product.name,
      barcode: result.product.barcode,
      price: result.product.price,
      unit: result.product.unit,
      stockQuantity: result.stockQuantity,
      expiryDate: result.product.expiryDate,
    });
    this.barcodeQuery.set('');
    this.apiSuggestions.set([]);
    this.showNotice('success', `Đã thêm "${result.product.name}" (SL ${added.item?.quantity ?? 1}, tồn kho ${result.stockQuantity}).`);
    this.focusBarcode();
  }

  private handleDemoScan(barcode: string): void {
    const demo = this.catalog().find(
      (p) =>
        p.barcode === barcode ||
        p.sku.toLowerCase() === barcode.toLowerCase() ||
        this.normalizeSearch(p.name).includes(this.normalizeSearch(barcode)),
    );
    if (!demo) {
      this.showNotice('error', `Không tìm thấy sản phẩm với mã "${barcode}".`);
      this.focusBarcode();
      return;
    }
    this.addProductToPos(demo);
  }

  pickSuggestion(suggestion: PosSuggestion): void {
    if (this.isDemoMode) {
      const demo = this.catalog().find((p) => p.id === suggestion.key);
      if (demo) this.addProductToPos(demo);
      return;
    }
    this.processBarcode(suggestion.barcode);
  }

  openCamera(): void {
    if (this.isDemoMode) {
      this.showNotice('info', 'Quét camera dùng dữ liệu sản phẩm thật; hãy tắt chế độ demo để sử dụng.');
      return;
    }
    this.showCamera.set(true);
  }

  onCameraDetected(barcode: string): void {
    this.phoneBarcodeQueue = [];
    this.showCamera.set(false);
    this.processBarcode(barcode);
  }

  onPhoneDetected(barcode: string): void {
    this.phoneBarcodeQueue.push(barcode);
    this.processNextPhoneBarcode();
  }

  onCameraClosed(): void {
    this.phoneBarcodeQueue = [];
    this.showCamera.set(false);
  }

  private processNextPhoneBarcode(): void {
    if (!this.showCamera() || this.scanning() || this.phoneBarcodeQueue.length === 0) return;
    const next = this.phoneBarcodeQueue.shift()!;
    this.processBarcode(next);
    if (!this.scanning() && this.phoneBarcodeQueue.length > 0) {
      this.processNextPhoneBarcode();
    }
  }

  openModal(name: PosModal): void {
    this.activeModal.set(name);
  }

  closeModal(): void {
    this.activeModal.set('');
  }

  openCustomerModal(): void {
    this.customerLookupMsg.set('');
    this.activeModal.set('customer');
    setTimeout(() => this.focusCustomerPhone(), 50);
  }

  togglePromo(): void {
    this.promoEnabled.update((v) => !v);
    this.showNotice('info', this.promoEnabled() ? 'Đã bật ưu đãi khuyến mãi 5%.' : 'Đã tắt ưu đãi khuyến mãi.');
  }

  applyPromoInput(): void {
    const code = this.promoCode.trim().toUpperCase();
    if (!code) {
      this.appliedPromotion.set(null);
      this.apiPromoDiscount.set(null);
      this.appliedPromoCode.set('');
      if (!this.isDemoMode) {
        this.promoEnabled.set(false);
        this.showNotice('info', 'Mã khuyến mãi hợp lệ sẽ tự động được áp dụng khi thanh toán.');
        return;
      }
      this.togglePromo();
      return;
    }

    if (!this.isDemoMode) {
      const subtotal = this.cart.posSubtotal();
      const customerId = this.matchedCustomer()?.id;
      this.promotionApi
        .calculate({
          promoCode: code,
          orderTotal: subtotal,
          customerId: customerId != null ? String(customerId) : undefined,
        })
        .subscribe({
          next: (res) => {
            const data = res.data;
            if (!res.success || !data || !data.isValid) {
              this.apiPromoDiscount.set(null);
              this.appliedPromoCode.set('');
              this.showNotice('warning', data?.message || res.message || `Mã khuyến mãi "${code}" không hợp lệ.`);
              return;
            }
            this.apiPromoDiscount.set(data.discountAmount);
            this.appliedPromoCode.set(data.promoCode);
            this.promoEnabled.set(true);
            this.showNotice('success', data.message || `Đã áp dụng mã ${data.promoCode}.`);
          },
          error: (err) => {
            this.apiPromoDiscount.set(null);
            this.appliedPromoCode.set('');
            const msg = err?.status === 401
              ? 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'
              : err?.error?.message || `Mã khuyến mãi "${code}" không hợp lệ hoặc không thể kiểm tra.`;
            this.showNotice('warning', msg);
          },
        });
      return;
    }

    const found = this.store.findPromotionByCode(code);
    if (!found) {
      this.showNotice('warning', `Mã khuyến mãi "${code}" không hợp lệ hoặc đang tạm dừng.`);
      return;
    }
    if (this.cart.posSubtotal() < found.minimum) {
      this.showNotice('warning', `Đơn tối thiểu ${this.money(found.minimum)} để áp dụng mã ${found.code}.`);
      return;
    }
    this.appliedPromotion.set(found);
    this.promoEnabled.set(true);
    this.showNotice('success', `Đã áp dụng mã ${found.code}.`);
  }

  lookupCustomer(): void {
    const normalized = this.customerPhone.replace(/\D/g, '').trim();
    if (!normalized) {
      this.matchedCustomer.set(null);
      this.customerLookupMsg.set('Vui lòng nhập số điện thoại.');
      return;
    }

    if (!this.isDemoMode) {
      this.customerLookupMsg.set('Đang tìm kiếm thành viên...');
      this.customerApi.getByPhone(normalized).subscribe({
        next: (res) => {
          const dto = res.data;
          if (!dto || !dto.isActive) {
            this.matchedCustomer.set(null);
            this.customerLookupMsg.set('Chưa tìm thấy thành viên đang hoạt động với SĐT này.');
            return;
          }
          const found = this.mapApiMember(dto);
          this.matchedCustomer.set(found);
          this.customerLookupMsg.set('');
          this.toast.show(`Đã chọn thành viên: ${found.name}`, 'success');
          if (this.activeModal() === 'customer') this.closeModal();
        },
        error: (err) => {
          this.matchedCustomer.set(null);
          if (err?.status === 404) {
            this.customerLookupMsg.set('Chưa tìm thấy thành viên với SĐT này.');
            return;
          }
          const msg = err?.status === 401
            ? 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'
            : err?.status === 403
              ? 'Bạn không có quyền tra cứu khách hàng.'
              : 'Không thể tra cứu khách hàng lúc này.';
          this.customerLookupMsg.set(msg);
          this.toast.show(msg, 'danger');
        },
      });
      return;
    }

    const found = this.demoMembers().find((m) => m.phone === normalized) ?? null;
    this.matchedCustomer.set(found);
    if (found) {
      this.customerLookupMsg.set('');
      this.toast.show(`Đã chọn thành viên: ${found.name}`, 'success');
      if (this.activeModal() === 'customer') this.closeModal();
    } else {
      this.customerLookupMsg.set('Chưa tìm thấy thành viên với SĐT này.');
    }
  }

  selectMember(member: DemoMember): void {
    this.customerPhone = member.phone;
    this.matchedCustomer.set(member);
    this.customerLookupMsg.set('');
    this.closeModal();
    this.toast.show(`Đã chọn thành viên: ${member.name}`, 'success');
  }

  clearFilters(): void {
    this.barcodeQuery.set('');
    this.selectedCategory.set('Tất cả');
    this.sortBy.set('default');
  }

  addProductToPos(product: PosCatalogProduct): void {
    if (!this.isSellable(product)) {
      this.showNotice('warning', `Không thể thêm "${product.name}": ${this.stockBadgeLabel(product)}.`);
      this.focusBarcode();
      return;
    }
    const result = this.cart.addScannedToPos(product);
    if (!result.ok) {
      this.showNotice('warning', result.message ?? 'Không thể thêm sản phẩm vào đơn.');
      this.focusBarcode();
      return;
    }
    this.barcodeQuery.set('');
    this.apiSuggestions.set([]);
    this.showNotice('info', `Đã thêm "${product.name}" vào đơn.`);
    this.focusBarcode();
  }

  addFirstMatch(): void {
    this.submitBarcode();
  }

  submitScanModal(): void {
    const q = this.scanInput.trim();
    if (!q) return;
    this.barcodeQuery.set(q);
    this.addFirstMatch();
    this.scanInput = '';
    this.closeModal();
  }

  setQuantity(id: string, quantity: number): void {
    if (!this.isDemoMode && quantity > 0) {
      const product = this.catalog().find((p) => p.id === id);
      if (product) {
        if (!this.isSellable(product)) {
          this.showNotice('warning', `Không thể bán "${product.name}": ${this.stockBadgeLabel(product)}.`);
          return;
        }
        if (product.stockQuantity != null && quantity > product.stockQuantity) {
          this.showNotice('warning', `"${product.name}" chỉ còn ${product.stockQuantity} ${product.unit} trong kho.`);
          this.cart.setPosQuantity(id, product.stockQuantity);
          return;
        }
      }
    }
    const result = this.cart.setPosQuantity(id, quantity);
    if (!result.ok) {
      this.showNotice('warning', result.message ?? 'Không thể cập nhật số lượng.');
    }
  }

  remove(id: string): void {
    this.cart.removeFromPos(id);
    if (this.lastScanned() && this.cart.posItems().every((item) => item.id !== id)) {
      this.lastScanned.set(null);
    }
  }

  confirmClearCart(): void {
    this.cart.clearPos();
    this.matchedCustomer.set(null);
    this.customerPhone = '';
    this.promoCode = '';
    this.promoEnabled.set(false);
    this.lastScanned.set(null);
    this.appliedPromotion.set(null);
    this.cashGiven.set(null);
    this.cardLast4 = '';
    this.cardAuthCode = '';
    this.closeModal();
    this.showNotice('info', 'Đã xóa toàn bộ đơn hàng hiện tại.');
  }

  checkout(): void {
    if (this.busy()) return;
    if (this.cart.posItems().length === 0) {
      this.showNotice('warning', 'Vui lòng thêm sản phẩm vào giỏ hàng.');
      return;
    }
    if (this.paymentMethod() === 'cash' && this.cashGiven() !== null && (this.cashGiven() ?? 0) < this.grandTotal()) {
      this.showNotice('warning', 'Số tiền khách đưa chưa đủ tổng thanh toán.');
      return;
    }
    const trimmedLast4 = this.cardLast4.trim();
    if (this.paymentMethod() === 'card' && trimmedLast4 && !/^\d{4}$/.test(trimmedLast4)) {
      this.showNotice('warning', '4 số cuối thẻ phải gồm đúng 4 chữ số.');
      return;
    }
    this.activeModal.set('checkout');
  }

  completeCheckout(): void {
    if (this.busy() || this.cart.posItems().length === 0) return;
    this.busy.set(true);

    const method = this.paymentMethod();

    if (!this.isDemoMode) {
      const items = this.cart.posItems().map((i) => ({
        productId: Number(i.id),
        quantity: i.quantity,
      }));
      if (items.some((it) => !Number.isInteger(it.productId) || it.productId <= 0)) {
        this.busy.set(false);
        this.showNotice('warning', 'Có sản phẩm chưa có mã ID hợp lệ từ backend. Vui lòng tải lại trang.');
        return;
      }

      const apiMethod: OrderPaymentMethod =
        method === 'transfer' ? 'Banking' : method === 'card' ? 'Card' : 'Cash';
      const activeCust = this.matchedCustomer();
      const promoCodeToSend = this.appliedPromoCode().trim() || undefined;
      const trimmedLast4 = this.cardLast4.trim() || undefined;
      const trimmedAuth = this.cardAuthCode.trim() || undefined;

      this.orderApi
        .createOrder({
          customerId: activeCust?.id ?? null,
          customerName: activeCust?.name ?? 'Khách lẻ',
          customerPhone: activeCust?.phone || null,
          promotionCode: promoCodeToSend,
          paymentMethod: apiMethod,
          transactionReference: method === 'card' ? trimmedAuth : undefined,
          cardInfo:
            method === 'card'
              ? {
                  cardLast4: trimmedLast4,
                  cardBrand: this.cardBrand.trim() || undefined,
                  authCode: trimmedAuth,
                }
              : undefined,
          notes: '',
          items,
        })
        .subscribe({
          next: (res) => {
            const dto = res.data;
            if (!res.success || !dto) {
              this.busy.set(false);
              this.showNotice('warning', res.message || 'Không thể tạo đơn hàng.');
              return;
            }
            const receipt = this.mapOrderDtoToReceipt(dto, method);
            this.resetCheckoutForm();
            this.busy.set(false);
            this.catalogFacade.invalidate();
            this.loadCatalogFromApi();

            if (method === 'transfer') {
              this.orderApi.getOrderQr(dto.id).subscribe({
                next: (qrRes) => {
                  const updated = { ...receipt, qrInfo: qrRes.data ?? null };
                  this.currentReceipt.set(updated);
                  this.sessionReceipts.update((list) => [updated, ...list]);
                  this.activeModal.set('receipt');
                  this.showNotice('info', `Đã tạo QR chuyển khoản cho đơn ${dto.orderNumber}.`);
                },
                error: () => {
                  this.currentReceipt.set(receipt);
                  this.sessionReceipts.update((list) => [receipt, ...list]);
                  this.activeModal.set('receipt');
                  this.showNotice('warning', `Đã tạo đơn ${dto.orderNumber}, nhưng chưa tải được ảnh QR.`);
                },
              });
              return;
            }

            this.sessionReceipts.update((list) => [receipt, ...list]);
            this.currentReceipt.set(receipt);
            this.activeModal.set('receipt');
            this.showNotice('success', `Đã thanh toán đơn ${dto.orderNumber} (${this.money(dto.totalAmount)}).`);
          },
          error: (err) => {
            this.busy.set(false);
            const msg =
              err?.status === 401
                ? 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'
                : err?.error?.errors?.[0] || err?.error?.message || 'Thanh toán thất bại. Giỏ hàng vẫn được giữ nguyên.';
            this.toast.show(msg, 'danger', 5000);
          },
        });
      return;
    }

    const receipt: PosReceipt = {
      id: this.store.nextOrderCode(),
      createdAt: new Date().toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }),
      customer: this.matchedCustomer()?.name ?? 'Khách lẻ',
      paymentLabel: this.paymentLabel(method),
      paymentStatus: 'Paid',
      orderStatus: 'Confirmed',
      subtotal: this.cart.posSubtotal(),
      discount: this.discountAmount(),
      total: this.grandTotal(),
      cashGiven: method === 'cash' ? (this.cashGiven() ?? this.grandTotal()) : null,
      change: method === 'cash' ? this.changeAmount() : 0,
      items: this.cart.posItems().map((i) => ({
        id: i.id,
        name: i.name,
        quantity: i.quantity,
        price: i.price,
      })),
    };

    setTimeout(() => {
      this.store.addOrder({ ...receipt, status: 'Hoàn thành' });
      this.sessionReceipts.update((list) => [receipt, ...list]);
      this.currentReceipt.set(receipt);
      this.resetCheckoutForm();
      this.busy.set(false);
      this.activeModal.set('receipt');
      this.showNotice('success', `Đã thanh toán ${this.money(receipt.total)} (${receipt.paymentLabel}).`);
    }, 250);
  }

  refreshQrForReceipt(receipt: PosReceipt): void {
    if (this.isDemoMode || !receipt.orderId) return;
    this.orderApi.getOrderQr(receipt.orderId).subscribe({
      next: (res) => {
        if (!res.data) return;
        const updated: PosReceipt = { ...receipt, qrInfo: res.data, paymentStatus: res.data.paymentStatus };
        this.currentReceipt.set(updated);
        this.sessionReceipts.update((list) => list.map((x) => (x.orderId === receipt.orderId ? updated : x)));
      },
      error: () => this.toast.show('Không thể làm mới mã QR.', 'warning'),
    });
  }

  confirmQrPayment(receipt: PosReceipt): void {
    if (this.isDemoMode || !receipt.orderId || this.confirmingQr()) return;
    this.confirmingQr.set(true);
    this.orderApi
      .confirmPayment(receipt.orderId, {
        transactionReference: this.confirmTxnRef.trim() || undefined,
      })
      .subscribe({
        next: (res) => {
          this.confirmingQr.set(false);
          const dto = res.data;
          if (!dto) return;
          const updated: PosReceipt = {
            ...receipt,
            paymentStatus: dto.paymentStatus,
            orderStatus: dto.status,
            notes: dto.notes || receipt.notes,
            qrInfo: receipt.qrInfo ? { ...receipt.qrInfo, paymentStatus: dto.paymentStatus } : null,
          };
          this.confirmTxnRef = '';
          this.currentReceipt.set(updated);
          this.sessionReceipts.update((list) => list.map((x) => (x.orderId === receipt.orderId ? updated : x)));
          this.toast.show(`Đã xác nhận thanh toán QR cho đơn ${dto.orderNumber}.`, 'success');
        },
        error: (err) => {
          this.confirmingQr.set(false);
          this.toast.show(err?.error?.message || 'Không thể xác nhận thanh toán QR.', 'danger');
        },
      });
  }

  private resetCheckoutForm(): void {
    this.cart.clearPos();
    this.matchedCustomer.set(null);
    this.customerPhone = '';
    this.promoCode = '';
    this.promoEnabled.set(false);
    this.appliedPromotion.set(null);
    this.apiPromoDiscount.set(null);
    this.appliedPromoCode.set('');
    this.cashGiven.set(null);
    this.cardLast4 = '';
    this.cardAuthCode = '';
  }

  private mapOrderDtoToReceipt(dto: OrderApiDto, method: PaymentMethod): PosReceipt {
    const given = method === 'cash' ? (this.cashGiven() ?? dto.totalAmount) : null;
    return {
      id: dto.orderNumber || dto.id,
      orderId: dto.id,
      createdAt: new Date(dto.createdAt).toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }),
      customer: dto.customerName || 'Khách lẻ',
      paymentLabel: this.paymentLabel(method),
      paymentStatus: dto.paymentStatus,
      orderStatus: dto.status,
      subtotal: dto.subTotal,
      discount: dto.discountAmount,
      total: dto.totalAmount,
      promotionCode: dto.promotionCode || undefined,
      notes: dto.notes || undefined,
      cashGiven: given,
      change: method === 'cash' ? Math.max(0, (given ?? 0) - dto.totalAmount) : 0,
      items: (dto.details ?? []).map((d) => ({
        id: String(d.productId),
        name: d.productName,
        quantity: d.quantity,
        price: d.unitPrice,
      })),
    };
  }

  openReceipt(receipt: PosReceipt): void {
    this.currentReceipt.set(receipt);
    this.activeModal.set('receipt');
    if (!this.isDemoMode && receipt.orderId && receipt.paymentLabel === 'Chuyển khoản' && !receipt.qrInfo) {
      this.refreshQrForReceipt(receipt);
    }
  }

  printReceipt(): void {
    window.print();
  }

  private normalizeText(value: string): string {
    return value.trim().toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
  }

  private showNotice(type: 'success' | 'info' | 'warning' | 'error', text: string): void {
    this.posNotice.set({ type, text });
    this.toast.show(text, type === 'warning' ? 'warning' : type === 'success' ? 'success' : 'info', 3000);
    if (this.noticeTimer) clearTimeout(this.noticeTimer);
    this.noticeTimer = setTimeout(() => this.posNotice.set(null), 4000);
  }

  private resetScannerBuffer(): void {
    this.scannerBuffer = '';
    this.scannerLastKeyAt = 0;
  }

  private isEditableTarget(target: EventTarget | null): boolean {
    const el = target as HTMLElement | null;
    if (!el) return false;
    const tag = el.tagName?.toLowerCase();
    return tag === 'input' || tag === 'textarea' || tag === 'select' || el.isContentEditable === true;
  }

  private normalizeSearch(value: string): string {
    return value.trim().toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
  }
}