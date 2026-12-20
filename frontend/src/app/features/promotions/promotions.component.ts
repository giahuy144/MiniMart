import { Component, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BackPromotion, BackofficeDataService } from '../../core/services/backoffice-data.service';
import { ToastService } from '../../core/services/toast.service';
import { AppIconComponent } from '../../shared/components/app-icon/app-icon.component';
import { BadgeComponent } from '../../shared/components/badge/badge.component';
import { ModalComponent } from '../../shared/components/modal/modal.component';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';

@Component({
  selector: 'app-promotions',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    AppIconComponent,
    BadgeComponent,
    ModalComponent,
    EmptyStateComponent,
  ],
  templateUrl: './promotions.component.html',
  styleUrls: ['./promotions.component.scss'],
})
export class PromotionsComponent {
  readonly searchQuery = signal('');
  readonly statusFilter = signal<'all' | 'active' | 'inactive'>('all');
  readonly formOpen = signal(false);
  readonly editingId = signal<string | null>(null);
  readonly formError = signal('');
  readonly form = signal({
    name: '',
    code: '',
    type: 'percent' as 'percent' | 'fixed',
    value: 10,
    minimum: 0,
    expiresAt: '31/12/2026',
    active: true,
  });

  readonly filteredPromotions = computed(() => {
    const q = this.searchQuery().trim().toLocaleLowerCase('vi');
    const st = this.statusFilter();
    return this.store.promotions().filter((p) => {
      if (st === 'active' && !p.active) return false;
      if (st === 'inactive' && p.active) return false;
      if (!q) return true;
      return `${p.name} ${p.code}`.toLocaleLowerCase('vi').includes(q);
    });
  });

  constructor(
    readonly store: BackofficeDataService,
    private readonly toast: ToastService,
  ) {}

  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }

  discountLabel(p: BackPromotion): string {
    return p.type === 'percent' ? `Giảm ${p.value}%` : `Giảm ${this.money(p.value)}`;
  }

  openCreate(): void {
    this.editingId.set(null);
    this.formError.set('');
    this.form.set({ name: '', code: '', type: 'percent', value: 10, minimum: 0, expiresAt: '31/12/2026', active: true });
    this.formOpen.set(true);
  }

  openEdit(p: BackPromotion): void {
    this.editingId.set(p.id);
    this.formError.set('');
    this.form.set({
      name: p.name,
      code: p.code,
      type: p.type,
      value: p.value,
      minimum: p.minimum,
      expiresAt: p.expiresAt,
      active: p.active,
    });
    this.formOpen.set(true);
  }

  updateField<K extends keyof ReturnType<typeof this.form>>(
    field: K,
    value: ReturnType<typeof this.form>[K],
  ): void {
    this.form.update((f) => ({ ...f, [field]: value }));
  }

  savePromotion(): void {
    const f = this.form();
    const name = f.name.trim();
    const code = f.code.trim().toUpperCase();
    const value = Number(f.value);
    const minimum = Math.max(0, Number(f.minimum) || 0);
    if (!name || !code || value <= 0 || (f.type === 'percent' && value > 100)) {
      this.formError.set('Vui lòng nhập tên, mã khuyến mãi và mức giảm hợp lệ (1–100% hoặc > 0 ₫).');
      return;
    }
    const editId = this.editingId();
    const dup = this.store.promotions().some((p) => p.code.toUpperCase() === code && p.id !== editId);
    if (dup) {
      this.formError.set('Mã khuyến mãi đã tồn tại.');
      return;
    }

    if (editId) {
      this.store.updatePromotion(editId, {
        name,
        code,
        type: f.type,
        value,
        minimum,
        expiresAt: f.expiresAt.trim() || 'Không giới hạn',
        active: f.active,
      });
      this.toast.show('Đã cập nhật khuyến mãi.', 'success');
    } else {
      this.store.addPromotion({
        name,
        code,
        type: f.type,
        value,
        minimum,
        expiresAt: f.expiresAt.trim() || 'Không giới hạn',
        active: f.active,
      });
      this.toast.show('Đã tạo chương trình khuyến mãi mới.', 'success');
    }
    this.formOpen.set(false);
  }

  toggleActive(p: BackPromotion): void {
    this.store.updatePromotion(p.id, { active: !p.active });
    this.toast.show(p.active ? `Đã tạm dừng mã ${p.code}.` : `Đã bật lại mã ${p.code}.`, 'info');
  }

  deletePromotion(p: BackPromotion): void {
    this.store.deletePromotion(p.id);
    this.toast.show(`Đã xóa mã ${p.code}.`, 'info');
  }
}
