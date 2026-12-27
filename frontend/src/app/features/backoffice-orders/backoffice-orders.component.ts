import { Component, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { environment } from '../../../environments/environment';
import { BackOrder, BackofficeDataService } from '../../core/services/backoffice-data.service';
import {
  OrderApiDto,
  OrderApiService,
  QrPaymentInfoDto,
  mapOrderStatusLabel,
  mapPaymentMethodLabel,
} from '../../core/services/order-api.service';
import { ToastService } from '../../core/services/toast.service';
import { AppIconComponent } from '../../shared/components/app-icon/app-icon.component';
import { BadgeComponent } from '../../shared/components/badge/badge.component';
import { ModalComponent } from '../../shared/components/modal/modal.component';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';

@Component({
  selector: 'app-backoffice-orders',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    AppIconComponent,
    BadgeComponent,
    ModalComponent,
    EmptyStateComponent,
    PaginationComponent,
  ],
  templateUrl: './backoffice-orders.component.html',
  styleUrls: ['./backoffice-orders.component.scss'],
})
export class BackofficeOrdersComponent {
  readonly isDemoMode = environment.demoMode;
  readonly searchQuery = signal('');
  readonly paymentFilter = signal('all');
  readonly statusFilter = signal('all');
  readonly fromDate = signal('');
  readonly toDate = signal('');
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly selectedOrder = signal<BackOrder | null>(null);

  readonly loading = signal(false);
  readonly loadError = signal('');
  readonly apiOrders = signal<BackOrder[]>([]);
  readonly apiTotal = signal(0);
  readonly cancelTarget = signal<BackOrder | null>(null);
  readonly cancelReason = signal('Khách yêu cầu hủy đơn');
  readonly cancelling = signal(false);

  readonly confirmingId = signal<string | null>(null);
  readonly qrPreview = signal<QrPaymentInfoDto | null>(null);
  readonly confirmTxnRef = signal('');

  private readonly rawIdByCode = new Map<string, string>();
  private searchTimer?: ReturnType<typeof setTimeout>;

  readonly filteredOrders = computed(() => {
    const pay = this.paymentFilter();
    const st = this.statusFilter();
    if (!this.isDemoMode) {
      return this.apiOrders().filter((o) => {
        if (pay !== 'all' && o.paymentLabel !== pay) return false;
        if (st !== 'all' && o.status !== st) return false;
        return true;
      });
    }
    const q = this.searchQuery().trim().toLocaleLowerCase('vi');
    return this.store.orders().filter((o) => {
      if (pay !== 'all' && o.paymentLabel !== pay) return false;
      if (st !== 'all' && o.status !== st) return false;
      if (!q) return true;
      return `${o.id} ${o.customer} ${o.paymentLabel}`.toLocaleLowerCase('vi').includes(q);
    });
  });

  readonly totalCount = computed(() =>
    this.isDemoMode ? this.filteredOrders().length : this.apiTotal(),
  );

  readonly pagedOrders = computed(() => {
    if (!this.isDemoMode) return this.filteredOrders();
    const start = (this.page() - 1) * this.pageSize;
    return this.filteredOrders().slice(start, start + this.pageSize);
  });

  constructor(
    readonly store: BackofficeDataService,
    private readonly orderApi: OrderApiService,
    private readonly toast: ToastService,
  ) {
    if (!this.isDemoMode) {
      this.loadFromApi();
    }
  }

  loadFromApi(): void {
    this.loading.set(true);
    this.loadError.set('');
    const st = this.statusFilter();
    const apiStatus =
      st === 'Hoàn thành' ? 'Confirmed' : st === 'Đã hủy' ? 'Cancelled' : undefined;

    this.orderApi
      .getOrders({
        page: this.page(),
        pageSize: this.pageSize,
        search: this.searchQuery(),
        status: apiStatus,
        fromDate: this.fromDate() || undefined,
        toDate: this.toDate() || undefined,
      })
      .subscribe({
        next: (res) => {
          this.rawIdByCode.clear();
          const list = (res.data ?? []).map((dto) => {
            const view = this.mapDto(dto);
            this.rawIdByCode.set(view.id, dto.id);
            return view;
          });
          this.apiOrders.set(list);
          this.apiTotal.set(res.totalItems ?? list.length);
          this.loading.set(false);
        },
        error: (err) => {
          this.loading.set(false);
          const msg = this.extractError(err, 'Không thể tải danh sách đơn hàng từ máy chủ.');
          this.loadError.set(msg);
          this.toast.show(msg, 'danger');
        },
      });
  }

  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }

  onSearch(v: string): void {
    this.searchQuery.set(v);
    this.page.set(1);
    if (!this.isDemoMode) {
      if (this.searchTimer) clearTimeout(this.searchTimer);
      this.searchTimer = setTimeout(() => this.loadFromApi(), 250);
    }
  }

  onFilterChange(): void {
    this.page.set(1);
    if (!this.isDemoMode) {
      this.loadFromApi();
    }
  }

  onPageChange(p: number): void {
    this.page.set(p);
    if (!this.isDemoMode) {
      this.loadFromApi();
    }
  }

  clearFilters(): void {
    this.searchQuery.set('');
    this.paymentFilter.set('all');
    this.statusFilter.set('all');
    this.fromDate.set('');
    this.toDate.set('');
    this.page.set(1);
    if (!this.isDemoMode) {
      this.loadFromApi();
    }
  }

  openQrModal(order: BackOrder): void {
    if (this.isDemoMode) return;
    const rawId = this.rawIdByCode.get(order.id) ?? order.id;
    this.confirmTxnRef.set('');
    this.orderApi.getOrderQr(rawId).subscribe({
      next: (res) => {
        if (!res.success || !res.data) {
          this.toast.show(res.message || 'Không tải được mã QR.', 'warning');
          return;
        }
        this.qrPreview.set(res.data);
      },
      error: (err) => this.toast.show(this.extractError(err, 'Không tải được mã QR.'), 'danger'),
    });
  }

  confirmOrderPayment(order: BackOrder): void {
    if (this.isDemoMode) return;
    const rawId = this.rawIdByCode.get(order.id) ?? order.id;
    if (this.confirmingId() === rawId) return;

    this.confirmingId.set(rawId);
    this.orderApi
      .confirmPayment(rawId, {
        transactionReference: this.confirmTxnRef().trim() || undefined,
      })
      .subscribe({
        next: () => {
          this.confirmingId.set(null);
          this.qrPreview.set(null);
          this.confirmTxnRef.set('');
          this.toast.show(`Đã xác nhận thanh toán cho đơn ${order.id}.`, 'success');
          this.loadFromApi();
        },
        error: (err) => {
          this.confirmingId.set(null);
          this.toast.show(this.extractError(err, 'Không thể xác nhận thanh toán.'), 'danger');
        },
      });
  }

  confirmQrPreviewPayment(): void {
    const qr = this.qrPreview();
    if (!qr || this.confirmingId() === qr.orderId) return;

    this.confirmingId.set(qr.orderId);
    this.orderApi
      .confirmPayment(qr.orderId, {
        transactionReference: this.confirmTxnRef().trim() || undefined,
      })
      .subscribe({
        next: () => {
          this.confirmingId.set(null);
          this.qrPreview.set(null);
          this.confirmTxnRef.set('');
          this.toast.show(`Đã xác nhận thanh toán QR cho đơn ${qr.orderNumber}.`, 'success');
          this.loadFromApi();
        },
        error: (err) => {
          this.confirmingId.set(null);
          this.toast.show(this.extractError(err, 'Không thể xác nhận thanh toán QR.'), 'danger');
        },
      });
  }

  openCancel(order: BackOrder): void {
    this.cancelTarget.set(order);
    this.cancelReason.set('Khách yêu cầu hủy đơn');
  }

  confirmCancel(): void {
    const order = this.cancelTarget();
    if (!order || this.cancelling()) return;

    if (this.isDemoMode) {
      this.store.updateOrderStatus(order.id, 'Đã hủy');
      this.cancelTarget.set(null);
      this.selectedOrder.set(null);
      this.toast.show(`Đã hủy đơn ${order.id}.`, 'info');
      return;
    }

    const rawId = this.rawIdByCode.get(order.id) ?? order.id;
    this.cancelling.set(true);
    this.orderApi.cancelOrder(rawId, this.cancelReason().trim() || 'Hủy đơn từ giao diện').subscribe({
      next: () => {
        this.cancelling.set(false);
        this.cancelTarget.set(null);
        this.selectedOrder.set(null);
        this.toast.show(`Đã hủy đơn ${order.id} và hoàn kho/điểm.`, 'success');
        this.loadFromApi();
      },
      error: (err) => {
        this.cancelling.set(false);
        this.toast.show(this.extractError(err, 'Không thể hủy đơn hàng.'), 'danger');
      },
    });
  }

  printReceipt(): void {
    window.print();
  }

  private mapDto(dto: OrderApiDto): BackOrder {
    const primaryPayment = dto.payments?.[0]?.paymentMethod ?? 'Cash';
    return {
      id: dto.orderNumber || dto.id,
      createdAt: new Date(dto.createdAt).toLocaleString('vi-VN', {
        dateStyle: 'short',
        timeStyle: 'short',
      }),
      customer: dto.customerName || 'Khách lẻ',
      paymentLabel: mapPaymentMethodLabel(primaryPayment),
      subtotal: dto.subTotal,
      discount: dto.discountAmount,
      total: dto.totalAmount,
      cashGiven: null,
      change: 0,
      status: mapOrderStatusLabel(dto.status),
      items: (dto.details ?? []).map((d) => ({
        id: String(d.productId),
        name: d.productName,
        quantity: d.quantity,
        price: d.unitPrice,
      })),
    };
  }

  private extractError(err: any, fallback: string): string {
    if (err?.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    if (err?.status === 403) return 'Bạn không có quyền thực hiện thao tác này.';
    return err?.error?.errors?.[0] || err?.error?.message || fallback;
  }
}
