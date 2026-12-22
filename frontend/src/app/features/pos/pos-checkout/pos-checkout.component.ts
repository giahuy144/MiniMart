import { AfterViewInit, Component, ElementRef, HostListener, OnDestroy, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subject, debounceTime, takeUntil } from 'rxjs';
import { CartService, StoreProduct } from '../../../core/services/cart.service';
import {
  PosProductSummary,
  PosScanResult,
  PosScanService,
  normalizeBarcode,
} from '../../../core/services/pos-scan.service';
import { DEMO_CATALOG_PRODUCTS, DemoCatalogProduct, TOP_SELLING_PRODUCTS } from '../../../core/data/demo-catalog.data';
import { environment } from '../../../../environments/environment';
import { BarcodeCameraScannerComponent } from '../components/barcode-camera-scanner/barcode-camera-scanner.component';

interface DemoMember {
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

const DEMO_MEMBERS: DemoMember[] = [
  { phone: '0912345678', name: 'Phan Nguyễn Gia Huy', tier: 'Hạng Vàng (-5%)', discountRate: 0.05 },
  { phone: '0901000004', name: 'Khách hàng Demo', tier: 'Hạng Bạc (-2%)', discountRate: 0.02 },
];

/** Khoảng cách tối đa (ms) giữa 2 ký tự để coi là đầu đọc mã vạch USB. */
const USB_KEY_GAP_MS = 120;

@Component({
  selector: 'app-pos-checkout',
  standalone: true,
  imports: [CommonModule, FormsModule, BarcodeCameraScannerComponent],
  templateUrl: './pos-checkout.component.html',
  styleUrls: ['./pos-checkout.component.scss'],
})
export class PosCheckoutComponent implements OnInit, AfterViewInit, OnDestroy {
  @ViewChild('barcodeInput') barcodeInput?: ElementRef<HTMLInputElement>;
  @ViewChild('customerPhoneInput') customerPhoneInput?: ElementRef<HTMLInputElement>;

  private readonly scanService = inject(PosScanService);

  readonly isDemoMode = environment.demoMode;
  readonly quickShelf = signal<StoreProduct[]>(
    environment.demoMode ? TOP_SELLING_PRODUCTS.slice(0, 6) : [],
  );
  readonly barcodeQuery = signal('');
  readonly scanning = signal(false);
  readonly showCamera = signal(false);
  readonly lastScanned = signal<ScannedCard | null>(null);
  customerPhone = '';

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

  readonly matchedCustomer = signal<DemoMember | null>(null);
  readonly customerLookupMsg = signal('');
  readonly promoEnabled = signal(false);
  readonly paymentMethod = signal<'cash' | 'transfer'>('cash');
  readonly posNotice = signal<{ type: 'success' | 'info' | 'warning' | 'error'; text: string } | null>(null);

  readonly discountAmount = computed(() => {
    const subtotal = this.cart.posSubtotal();
    if (subtotal <= 0) return 0;
    const memberRate = this.matchedCustomer()?.discountRate ?? 0;
    const promoRate = this.promoEnabled() ? 0.05 : 0;
    return Math.round(subtotal * (memberRate + promoRate));
  });

  readonly grandTotal = computed(() => Math.max(0, this.cart.posSubtotal() - this.discountAmount()));

  private noticeTimer?: ReturnType<typeof setTimeout>;
  private readonly searchTerms = new Subject<string>();
  private readonly destroy$ = new Subject<void>();
  private scannerBuffer = '';
  private scannerLastKeyAt = 0;
  private phoneBarcodeQueue: string[] = [];

  constructor(readonly cart: CartService) {}

  ngOnInit(): void {
    this.searchTerms.pipe(debounceTime(180), takeUntil(this.destroy$)).subscribe((term) => {
      if (this.isDemoMode) return;
      if (!term) {
        this.apiSuggestions.set([]);
        return;
      }
      this.scanService.searchProducts(term).subscribe({
        next: (items) => {
          // Bỏ kết quả cũ nếu người dùng đã thay đổi ô nhập
          if (this.normalizeSearch(this.barcodeQuery()) === this.normalizeSearch(term)) {
            this.apiSuggestions.set(items);
          }
        },
        error: () => this.apiSuggestions.set([]),
      });
    });

    if (!this.isDemoMode) {
      this.scanService.getQuickShelf(6).subscribe({
        next: (items) => this.quickShelf.set(items),
        error: () => this.quickShelf.set([]),
      });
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

  // Lắng nghe phím tắt POS và bộ đệm đầu đọc mã vạch USB khi focus không nằm trong ô nhập
  @HostListener('window:keydown', ['$event'])
  onWindowKeydown(event: KeyboardEvent): void {
    // Tạm ngưng phím tắt khi đang mở hộp thoại (chatbot, modal...)
    if (document.querySelector('[role="dialog"]')) return;

    switch (event.key) {
      case 'F2':
        event.preventDefault();
        this.focusBarcode();
        return;
      case 'F4':
        event.preventDefault();
        this.focusCustomerPhone();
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

  /** Enter trong ô quét: ưu tiên gợi ý đang hiển thị, nếu không có thì coi là mã vạch. */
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

  /** Tra cứu sản phẩm theo mã vạch (USB / camera / nhập tay) rồi thêm vào giỏ POS. */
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
    this.showNotice(
      'success',
      `Đã thêm "${result.product.name}" (SL ${added.item?.quantity ?? 1}, tồn kho ${result.stockQuantity}).`,
    );
    this.focusBarcode();
  }

  private handleDemoScan(barcode: string): void {
    const demo = DEMO_CATALOG_PRODUCTS.find(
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
      const demo = DEMO_CATALOG_PRODUCTS.find((p) => p.id === suggestion.key);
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

  /** Mã vạch điện thoại gửi về: giữ modal mở để quét tiếp và xếp hàng các mã đến liền nhau. */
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

  togglePromo(): void {
    this.promoEnabled.update((v) => !v);
    this.showNotice('info', this.promoEnabled() ? 'Đã bật ưu đãi khuyến mãi 5%.' : 'Đã tắt ưu đãi khuyến mãi.');
  }

  lookupCustomer(): void {
    const normalized = this.customerPhone.replace(/\D/g, '').trim();
    if (!normalized) {
      this.matchedCustomer.set(null);
      this.customerLookupMsg.set('Vui lòng nhập số điện thoại.');
      return;
    }
    if (!this.isDemoMode) {
      this.matchedCustomer.set(null);
      this.customerLookupMsg.set('Chức năng tra cứu thành viên cần kết nối API khách hàng.');
      return;
    }
    const found = DEMO_MEMBERS.find((m) => m.phone === normalized) ?? null;
    this.matchedCustomer.set(found);
    this.customerLookupMsg.set(found ? '' : 'Chưa tìm thấy thành viên với SĐT này.');
  }

  addProductToPos(product: StoreProduct): void {
    const result = this.cart.addScannedToPos(product);
    if (!result.ok) {
      this.showNotice('warning', result.message ?? 'Không thể thêm sản phẩm vào đơn.');
      this.focusBarcode();
      return;
    }
    this.barcodeQuery.set('');
    this.apiSuggestions.set([]);
    this.showNotice(
      'info',
      `Đã thêm "${product.name}" vào đơn${product.stockQuantity != null ? ` (tồn kho ${product.stockQuantity})` : ''}.`,
    );
    this.focusBarcode();
  }

  addFirstMatch(): void {
    this.submitBarcode();
  }

  setQuantity(id: string, quantity: number): void {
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

  checkout(): void {
    if (this.cart.posItems().length === 0) {
      this.showNotice('warning', 'Đơn hàng chưa có sản phẩm để thanh toán.');
      return;
    }
    const total = this.grandTotal().toLocaleString('vi-VN');
    const method = this.paymentMethod() === 'cash' ? 'Tiền mặt' : 'Chuyển khoản';
    this.cart.clearPos();
    this.matchedCustomer.set(null);
    this.customerPhone = '';
    this.promoEnabled.set(false);
    this.lastScanned.set(null);
    this.showNotice('success', `Đã thanh toán ${total}₫ (${method}). Sẵn sàng cho đơn tiếp theo.`);
    this.focusBarcode();
  }

  private showNotice(type: 'success' | 'info' | 'warning' | 'error', text: string): void {
    this.posNotice.set({ type, text });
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
    return value
      .trim()
      .toLowerCase()
      .normalize('NFD')
      .replace(/[\u0300-\u036f]/g, '');
  }
}
