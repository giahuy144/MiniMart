import { Component, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { environment } from '../../../environments/environment';
import { BackCustomer, BackofficeDataService } from '../../core/services/backoffice-data.service';
import {
  CustomerApiDto,
  CustomerApiService,
  CustomerOrderApiDto,
  mapCustomerTierMeta,
} from '../../core/services/customer-api.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { AppIconComponent } from '../../shared/components/app-icon/app-icon.component';
import { BadgeComponent } from '../../shared/components/badge/badge.component';
import { ModalComponent } from '../../shared/components/modal/modal.component';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';

interface CustomerOrderView {
  id: string;
  createdAt: string;
  total: number;
}

@Component({
  selector: 'app-customers',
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
  templateUrl: './customers.component.html',
  styleUrls: ['./customers.component.scss'],
})
export class CustomersComponent {
  readonly isDemoMode = environment.demoMode;
  readonly searchQuery = signal('');
  readonly page = signal(1);
  readonly pageSize = 10;

  readonly isAdmin = computed(() => this.auth.userRole() === 'Admin');
  readonly selectedCustomer = signal<BackCustomer | null>(null);
  readonly formOpen = signal(false);
  readonly editingId = signal<string | null>(null);
  readonly formError = signal('');
  readonly form = signal({
    name: '',
    phone: '',
    email: '',
    address: '',
    tier: 'Thành viên',
    discountRate: 0,
    points: 0,
  });

  readonly loading = signal(false);
  readonly loadError = signal('');
  readonly saving = signal(false);
  readonly apiCustomers = signal<BackCustomer[]>([]);
  readonly apiTotal = signal(0);
  readonly apiOrders = signal<CustomerOrderView[]>([]);
  readonly ordersLoading = signal(false);

  private searchTimer?: ReturnType<typeof setTimeout>;
  private readonly rawById = new Map<string, CustomerApiDto>();

  readonly filteredCustomers = computed(() => {
    if (!this.isDemoMode) return this.apiCustomers();
    const q = this.searchQuery().trim().toLocaleLowerCase('vi');
    return this.store.customers().filter((c) => {
      if (!q) return true;
      return `${c.name} ${c.phone} ${c.tier}`.toLocaleLowerCase('vi').includes(q);
    });
  });

  readonly totalCount = computed(() =>
    this.isDemoMode ? this.filteredCustomers().length : this.apiTotal(),
  );

  readonly pagedCustomers = computed(() => {
    if (!this.isDemoMode) return this.apiCustomers();
    const start = (this.page() - 1) * this.pageSize;
    return this.filteredCustomers().slice(start, start + this.pageSize);
  });

  readonly customerOrders = computed<CustomerOrderView[]>(() => {
    if (!this.isDemoMode) return this.apiOrders();
    const c = this.selectedCustomer();
    if (!c) return [];
    return this.store.orders()
      .filter((o) => o.customer === c.name)
      .map((o) => ({ id: o.id, createdAt: o.createdAt, total: o.total }));
  });

  constructor(
    readonly store: BackofficeDataService,
    private readonly auth: AuthService,
    private readonly toast: ToastService,
    private readonly customerApi: CustomerApiService,
  ) {
    if (!this.isDemoMode) {
      this.loadFromApi();
    }
  }

  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }

  loadFromApi(): void {
    this.loading.set(true);
    this.loadError.set('');
    this.customerApi
      .getCustomers({
        search: this.searchQuery(),
        page: this.page(),
        pageSize: this.pageSize,
      })
      .subscribe({
        next: (res) => {
          this.rawById.clear();
          const list = (res.data ?? []).map((dto) => {
            this.rawById.set(String(dto.id), dto);
            return this.mapDto(dto);
          });
          this.apiCustomers.set(list);
          this.apiTotal.set(res.totalItems ?? list.length);
          this.loading.set(false);
        },
        error: (err) => {
          this.loading.set(false);
          const msg = this.extractError(err, 'Không thể tải danh sách khách hàng từ máy chủ.');
          this.loadError.set(msg);
          this.toast.show(msg, 'danger');
        },
      });
  }

  onSearch(v: string): void {
    this.searchQuery.set(v);
    this.page.set(1);
    if (!this.isDemoMode) {
      if (this.searchTimer) clearTimeout(this.searchTimer);
      this.searchTimer = setTimeout(() => this.loadFromApi(), 250);
    }
  }

  onPageChange(p: number): void {
    this.page.set(p);
    if (!this.isDemoMode) {
      this.loadFromApi();
    }
  }

  openProfile(c: BackCustomer): void {
    this.selectedCustomer.set(c);
    if (this.isDemoMode) return;
    const numericId = Number(c.id);
    if (!Number.isFinite(numericId)) return;
    this.ordersLoading.set(true);
    this.apiOrders.set([]);
    this.customerApi.getCustomerOrders(numericId, 1, 20).subscribe({
      next: (res) => {
        this.apiOrders.set(
          (res.data ?? []).map((o: CustomerOrderApiDto) => ({
            id: o.orderNumber || o.id,
            createdAt: new Date(o.createdAt).toLocaleString('vi-VN', {
              dateStyle: 'short',
              timeStyle: 'short',
            }),
            total: o.totalAmount,
          })),
        );
        this.ordersLoading.set(false);
      },
      error: (err) => {
        this.ordersLoading.set(false);
        this.toast.show(this.extractError(err, 'Không thể tải lịch sử đơn hàng.'), 'danger');
      },
    });
  }

  openCreate(): void {
    this.editingId.set(null);
    this.formError.set('');
    this.form.set({
      name: '',
      phone: '',
      email: '',
      address: '',
      tier: 'Thành viên',
      discountRate: 0,
      points: 0,
    });
    this.formOpen.set(true);
  }

  openEdit(c: BackCustomer): void {
    this.editingId.set(c.id);
    this.formError.set('');
    const raw = this.rawById.get(c.id);
    this.form.set({
      name: c.name,
      phone: c.phone,
      email: raw?.email ?? '',
      address: raw?.address ?? '',
      tier: c.tier,
      discountRate: c.discountRate,
      points: c.points,
    });
    this.formOpen.set(true);
  }

  updateField<K extends keyof ReturnType<typeof this.form>>(
    field: K,
    value: ReturnType<typeof this.form>[K],
  ): void {
    this.form.update((f) => ({ ...f, [field]: value }));
  }

  saveCustomer(): void {
    const f = this.form();
    const name = f.name.trim();
    const phone = f.phone.replace(/\D/g, '');
    if (!name || !/^0\d{9}$/.test(phone)) {
      this.formError.set('Vui lòng nhập tên và số điện thoại 10 chữ số (bắt đầu bằng 0).');
      return;
    }

    if (!this.isDemoMode) {
      this.saveCustomerApi(name, phone, f.email.trim(), f.address.trim());
      return;
    }

    const editId = this.editingId();
    const dup = this.store.customers().some((c) => c.phone === phone && c.id !== editId);
    if (dup) {
      this.formError.set('Số điện thoại đã tồn tại trong hệ thống.');
      return;
    }
    const tierDiscount: Record<string, number> = {
      'Thành viên': 0,
      'Hạng Bạc (-2%)': 0.02,
      'Hạng Vàng (-5%)': 0.05,
      'Kim cương (-8%)': 0.08,
    };
    const rate = tierDiscount[f.tier] ?? Number(f.discountRate) ?? 0;

    if (editId) {
      this.store.updateCustomer(editId, {
        name,
        phone,
        tier: f.tier,
        discountRate: rate,
        points: Math.max(0, Number(f.points) || 0),
      });
      this.toast.show('Đã cập nhật thông tin khách hàng.', 'success');
    } else {
      this.store.addCustomer({
        name,
        phone,
        tier: f.tier,
        discountRate: rate,
        points: Math.max(0, Number(f.points) || 0),
        totalSpent: 0,
        active: true,
      });
      this.toast.show('Đã thêm khách hàng mới.', 'success');
    }
    this.formOpen.set(false);
  }

  private saveCustomerApi(fullName: string, phoneNumber: string, email: string, address: string): void {
    const editId = this.editingId();
    this.saving.set(true);
    this.formError.set('');

    const req$ = editId
      ? this.customerApi.updateCustomer(Number(editId), { fullName, phoneNumber, email, address })
      : this.customerApi.createCustomer({ fullName, phoneNumber, email, address });

    req$.subscribe({
      next: () => {
        this.saving.set(false);
        this.formOpen.set(false);
        this.toast.show(
          editId ? 'Đã cập nhật thông tin khách hàng.' : 'Đã thêm khách hàng mới.',
          'success',
        );
        this.loadFromApi();
      },
      error: (err) => {
        this.saving.set(false);
        const msg = this.extractError(err, 'Không thể lưu thông tin khách hàng.');
        this.formError.set(msg);
        this.toast.show(msg, 'danger');
      },
    });
  }

  deleteCustomer(id: string): void {
    if (this.isDemoMode) {
      this.store.deleteCustomer(id);
      this.toast.show('Đã xóa khách hàng.', 'info');
      return;
    }

    const numericId = Number(id);
    if (!Number.isFinite(numericId)) return;
    const current = this.apiCustomers().find((c) => c.id === id);
    const nextActive = !(current?.active ?? true);

    this.customerApi.updateStatus(numericId, nextActive).subscribe({
      next: () => {
        this.toast.show(
          nextActive ? 'Đã kích hoạt lại khách hàng.' : 'Đã ngưng hoạt động khách hàng.',
          'info',
        );
        this.loadFromApi();
      },
      error: (err) => {
        this.toast.show(this.extractError(err, 'Không thể cập nhật trạng thái khách hàng.'), 'danger');
      },
    });
  }

  private mapDto(dto: CustomerApiDto): BackCustomer {
    const tierMeta = mapCustomerTierMeta(dto.tier);
    return {
      id: String(dto.id),
      name: dto.fullName,
      phone: dto.phoneNumber ?? '',
      tier: tierMeta.label,
      discountRate: tierMeta.discountRate,
      points: dto.points,
      totalSpent: dto.totalSpent,
      active: dto.isActive,
    };
  }

  private extractError(err: any, fallback: string): string {
    if (err?.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    if (err?.status === 403) return 'Bạn không có quyền thực hiện thao tác này.';
    return err?.error?.errors?.[0] || err?.error?.message || fallback;
  }
}
