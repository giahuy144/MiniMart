import { AfterViewInit, Component, ElementRef, HostListener, ViewChild, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { CartService } from '../../../core/services/cart.service';
import { DEMO_CATALOG_PRODUCTS, DemoCatalogProduct, TOP_SELLING_PRODUCTS } from '../../../core/data/demo-catalog.data';
import { environment } from '../../../../environments/environment';

interface DemoMember {
  phone: string;
  name: string;
  tier: string;
  discountRate: number;
}

const DEMO_MEMBERS: DemoMember[] = [
  { phone: '0912345678', name: 'Phan Nguyễn Gia Huy', tier: 'Hạng Vàng (-5%)', discountRate: 0.05 },
  { phone: '0901000004', name: 'Khách hàng Demo', tier: 'Hạng Bạc (-2%)', discountRate: 0.02 },
];

@Component({
  selector: 'app-pos-checkout',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './pos-checkout.component.html',
  styleUrls: ['./pos-checkout.component.scss'],
})
export class PosCheckoutComponent implements AfterViewInit {
  @ViewChild('barcodeInput') barcodeInput?: ElementRef<HTMLInputElement>;
  @ViewChild('customerPhoneInput') customerPhoneInput?: ElementRef<HTMLInputElement>;

  readonly isDemoMode = environment.demoMode;
  readonly quickShelf = TOP_SELLING_PRODUCTS.slice(0, 6);
  readonly barcodeQuery = signal('');
  customerPhone = '';

  readonly searchResults = computed(() => {
    const raw = this.barcodeQuery().trim().toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
    if (!raw) return [];
    return DEMO_CATALOG_PRODUCTS.filter((p) => {
      const name = p.name.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
      return (
        p.barcode.includes(raw) ||
        p.sku.toLowerCase().includes(raw) ||
        name.includes(raw)
      );
    }).slice(0, 5);
  });

  readonly matchedCustomer = signal<DemoMember | null>(null);
  readonly customerLookupMsg = signal('');
  readonly promoEnabled = signal(false);
  readonly paymentMethod = signal<'cash' | 'transfer'>('cash');
  readonly posNotice = signal<{ type: 'success' | 'info' | 'warning'; text: string } | null>(null);

  readonly discountAmount = computed(() => {
    const subtotal = this.cart.posSubtotal();
    if (subtotal <= 0) return 0;
    const memberRate = this.matchedCustomer()?.discountRate ?? 0;
    const promoRate = this.promoEnabled() ? 0.05 : 0;
    return Math.round(subtotal * (memberRate + promoRate));
  });

  readonly grandTotal = computed(() => Math.max(0, this.cart.posSubtotal() - this.discountAmount()));

  private noticeTimer?: ReturnType<typeof setTimeout>;

  constructor(readonly cart: CartService) {}

  ngAfterViewInit(): void {
    setTimeout(() => this.focusBarcode(), 50);
  }

  // Lắng nghe phím tắt POS; Angular tự động gỡ HostListener khi component bị hủy
  @HostListener('window:keydown', ['$event'])
  onWindowKeydown(event: KeyboardEvent): void {
    // Tạm ngưng phím tắt khi đang mở hộp thoại (chatbot, modal...)
    if (document.querySelector('[role="dialog"]')) return;

    switch (event.key) {
      case 'F2':
        event.preventDefault();
        this.focusBarcode();
        break;
      case 'F4':
        event.preventDefault();
        this.focusCustomerPhone();
        break;
      case 'F8':
        event.preventDefault();
        this.togglePromo();
        break;
      case 'F9':
        event.preventDefault();
        this.checkout();
        break;
    }
  }

  focusBarcode(): void {
    this.barcodeInput?.nativeElement.focus();
    this.barcodeInput?.nativeElement.select();
  }

  focusCustomerPhone(): void {
    this.customerPhoneInput?.nativeElement.focus();
    this.customerPhoneInput?.nativeElement.select();
  }

  togglePromo(): void {
    this.promoEnabled.update((v) => !v);
    this.showNotice('info', this.promoEnabled() ? 'Đã bật ưu đãi khuyến mãi 5%.' : 'Đã tắt ưu đãi khuyến mãi.');
  }

  lookupCustomer(): void {
    const normalized = this.customerPhone.replace(/\D/g, '');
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

  addProductToPos(product: DemoCatalogProduct): void {
    this.cart.addToPos(product);
    this.barcodeQuery.set('');
    this.showNotice('info', `Đã thêm "${product.name}" vào đơn.`);
    this.focusBarcode();
  }

  addFirstMatch(): void {
    const matches = this.searchResults();
    if (matches.length > 0) {
      this.addProductToPos(matches[0]);
      return;
    }
    if (this.barcodeQuery().trim()) {
      this.showNotice('warning', `Không tìm thấy sản phẩm khớp "${this.barcodeQuery().trim()}".`);
    }
  }

  setQuantity(id: string, quantity: number): void {
    this.cart.setPosQuantity(id, quantity);
  }

  remove(id: string): void {
    this.cart.removeFromPos(id);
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
    this.showNotice('success', `Đã thanh toán ${total}₫ (${method}). Sẵn sàng cho đơn tiếp theo.`);
    this.focusBarcode();
  }

  private showNotice(type: 'success' | 'info' | 'warning', text: string): void {
    this.posNotice.set({ type, text });
    if (this.noticeTimer) clearTimeout(this.noticeTimer);
    this.noticeTimer = setTimeout(() => this.posNotice.set(null), 3500);
  }
}
