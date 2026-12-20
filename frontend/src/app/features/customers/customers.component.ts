import { Component, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BackCustomer, BackofficeDataService } from '../../core/services/backoffice-data.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { AppIconComponent } from '../../shared/components/app-icon/app-icon.component';
import { BadgeComponent } from '../../shared/components/badge/badge.component';
import { ModalComponent } from '../../shared/components/modal/modal.component';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';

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
    tier: 'Thành viên',
    discountRate: 0,
    points: 0,
  });

  readonly filteredCustomers = computed(() => {
    const q = this.searchQuery().trim().toLocaleLowerCase('vi');
    return this.store.customers().filter((c) => {
      if (!q) return true;
      return `${c.name} ${c.phone} ${c.tier}`.toLocaleLowerCase('vi').includes(q);
    });
  });

  readonly pagedCustomers = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.filteredCustomers().slice(start, start + this.pageSize);
  });

  readonly customerOrders = computed(() => {
    const c = this.selectedCustomer();
    if (!c) return [];
    return this.store.orders().filter((o) => o.customer === c.name);
  });

  constructor(
    readonly store: BackofficeDataService,
    private readonly auth: AuthService,
    private readonly toast: ToastService,
  ) {}

  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }

  onSearch(v: string): void {
    this.searchQuery.set(v);
    this.page.set(1);
  }

  openCreate(): void {
    this.editingId.set(null);
    this.formError.set('');
    this.form.set({ name: '', phone: '', tier: 'Thành viên', discountRate: 0, points: 0 });
    this.formOpen.set(true);
  }

  openEdit(c: BackCustomer): void {
    this.editingId.set(c.id);
    this.formError.set('');
    this.form.set({
      name: c.name,
      phone: c.phone,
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

  deleteCustomer(id: string): void {
    this.store.deleteCustomer(id);
    this.toast.show('Đã xóa khách hàng.', 'info');
  }
}
