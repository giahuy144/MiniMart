import { Component, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { environment } from '../../../environments/environment';
import { BackPromotion, BackofficeDataService } from '../../core/services/backoffice-data.service';
import {
  PromotionApiDto,
  PromotionApiService,
  SavePromotionApiRequest,
} from '../../core/services/promotion-api.service';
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
  readonly isDemoMode = environment.demoMode;
  readonly searchQuery = signal('');
  readonly statusFilter = signal<'all' | 'active' | 'inactive'>('all');
  readonly formOpen = signal(false);
  readonly editingId = signal<string | null>(null);
  readonly formError = signal('');
  readonly loading = signal(false);
  readonly loadError = signal('');
  readonly saving = signal(false);
  readonly apiPromotions = signal<BackPromotion[]>([]);
  private readonly rawById = new Map<string, PromotionApiDto>();

  readonly form = signal({
    name: '',
    code: '',
    description: '',
    type: 'percent' as 'percent' | 'fixed',
    value: 10,
    minimum: 0,
    maxDiscount: null as number | null,
    usageLimit: 100,
    startDate: new Date().toISOString().slice(0, 10),
    endDate: '2026-12-31',
    expiresAt: '31/12/2026',
    active: true,
  });

  readonly filteredPromotions = computed(() => {
    const q = this.searchQuery().trim().toLocaleLowerCase('vi');
    const st = this.statusFilter();
    const source = this.isDemoMode ? this.store.promotions() : this.apiPromotions();
    return source.filter((p) => {
      if (st === 'active' && !p.active) return false;
      if (st === 'inactive' && p.active) return false;
      if (!q) return true;
      return `${p.name} ${p.code}`.toLocaleLowerCase('vi').includes(q);
    });
  });

  constructor(
    readonly store: BackofficeDataService,
    private readonly toast: ToastService,
    private readonly promotionApi: PromotionApiService,
  ) {
    if (!this.isDemoMode) {
      this.loadFromApi();
    }
  }

  loadFromApi(): void {
    this.loading.set(true);
    this.loadError.set('');
    this.promotionApi.getPromotions().subscribe({
      next: (res) => {
        this.rawById.clear();
        const mapped = (res.data ?? []).map((dto) => {
          this.rawById.set(String(dto.id), dto);
          return this.mapDto(dto);
        });
        this.apiPromotions.set(mapped);
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);
        const msg = this.extractError(err, 'Không thể tải danh sách khuyến mãi từ máy chủ.');
        this.loadError.set(msg);
        this.toast.show(msg, 'danger');
      },
    });
  }

  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }

  discountLabel(p: BackPromotion): string {
    return p.type === 'percent' ? `Giảm ${p.value}%` : `Giảm ${this.money(p.value)}`;
  }

  openCreate(): void {
    this.editingId.set(null);
    this.formError.set('');
    const today = new Date().toISOString().slice(0, 10);
    this.form.set({
      name: '',
      code: '',
      description: '',
      type: 'percent',
      value: 10,
      minimum: 0,
      maxDiscount: null,
      usageLimit: 100,
      startDate: today,
      endDate: '2026-12-31',
      expiresAt: '31/12/2026',
      active: true,
    });
    this.formOpen.set(true);
  }

  openEdit(p: BackPromotion): void {
    this.editingId.set(p.id);
    this.formError.set('');
    const raw = this.rawById.get(p.id);
    this.form.set({
      name: p.name,
      code: p.code,
      description: raw?.description ?? '',
      type: p.type,
      value: p.value,
      minimum: p.minimum,
      maxDiscount: raw?.maxDiscountAmount ?? null,
      usageLimit: raw?.usageLimit ?? 100,
      startDate: raw?.startDate ? raw.startDate.slice(0, 10) : new Date().toISOString().slice(0, 10),
      endDate: raw?.endDate ? raw.endDate.slice(0, 10) : '2026-12-31',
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

    if (!this.isDemoMode) {
      const usageLimit = Math.max(1, Math.floor(Number(f.usageLimit) || 1));
      const startIso = `${f.startDate || new Date().toISOString().slice(0, 10)}T00:00:00Z`;
      const endIso = `${f.endDate || '2026-12-31'}T23:59:59Z`;
      if (new Date(endIso).getTime() <= new Date(startIso).getTime()) {
        this.formError.set('Ngày kết thúc phải sau ngày bắt đầu.');
        return;
      }
      const payload: SavePromotionApiRequest = {
        code,
        name,
        description: f.description.trim(),
        discountType: f.type === 'percent' ? 'Percentage' : 'FixedAmount',
        discountValue: value,
        maxDiscountAmount: f.maxDiscount != null && Number(f.maxDiscount) > 0 ? Number(f.maxDiscount) : null,
        minOrderAmount: minimum,
        startDate: startIso,
        endDate: endIso,
        usageLimit,
        isActive: f.active,
      };
      this.savePromotionApi(payload);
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

  private savePromotionApi(payload: SavePromotionApiRequest): void {
    const editId = this.editingId();
    this.saving.set(true);
    this.formError.set('');

    const req$ = editId
      ? this.promotionApi.updatePromotion(Number(editId), payload)
      : this.promotionApi.createPromotion(payload);

    req$.subscribe({
      next: () => {
        this.saving.set(false);
        this.formOpen.set(false);
        this.toast.show(
          editId ? 'Đã cập nhật khuyến mãi.' : 'Đã tạo chương trình khuyến mãi mới.',
          'success',
        );
        this.loadFromApi();
      },
      error: (err) => {
        this.saving.set(false);
        const msg = this.extractError(err, 'Không thể lưu chương trình khuyến mãi.');
        this.formError.set(msg);
        this.toast.show(msg, 'danger');
      },
    });
  }

  toggleActive(p: BackPromotion): void {
    if (this.isDemoMode) {
      this.store.updatePromotion(p.id, { active: !p.active });
      this.toast.show(p.active ? `Đã tạm dừng mã ${p.code}.` : `Đã bật lại mã ${p.code}.`, 'info');
      return;
    }

    const raw = this.rawById.get(p.id);
    if (!raw) return;
    const payload: SavePromotionApiRequest = {
      code: raw.code,
      name: raw.name,
      description: raw.description,
      discountType: raw.discountType === 'FixedAmount' ? 'FixedAmount' : 'Percentage',
      discountValue: raw.discountValue,
      maxDiscountAmount: raw.maxDiscountAmount ?? null,
      minOrderAmount: raw.minOrderAmount,
      startDate: raw.startDate,
      endDate: raw.endDate,
      usageLimit: raw.usageLimit,
      isActive: !raw.isActive,
    };

    this.promotionApi.updatePromotion(raw.id, payload).subscribe({
      next: () => {
        this.toast.show(raw.isActive ? `Đã tạm dừng mã ${p.code}.` : `Đã bật lại mã ${p.code}.`, 'info');
        this.loadFromApi();
      },
      error: (err) => {
        this.toast.show(this.extractError(err, 'Không thể cập nhật trạng thái khuyến mãi.'), 'danger');
      },
    });
  }

  deletePromotion(p: BackPromotion): void {
    if (this.isDemoMode) {
      this.store.deletePromotion(p.id);
      this.toast.show(`Đã xóa mã ${p.code}.`, 'info');
      return;
    }

    this.promotionApi.deletePromotion(Number(p.id)).subscribe({
      next: () => {
        this.toast.show(`Đã ngừng áp dụng/xóa mã ${p.code}.`, 'info');
        this.loadFromApi();
      },
      error: (err) => {
        this.toast.show(this.extractError(err, 'Không thể xóa chương trình khuyến mãi.'), 'danger');
      },
    });
  }

  private mapDto(dto: PromotionApiDto): BackPromotion {
    const isPercent = dto.discountType !== 'FixedAmount';
    return {
      id: String(dto.id),
      code: dto.code,
      name: dto.name,
      type: isPercent ? 'percent' : 'fixed',
      value: dto.discountValue,
      minimum: dto.minOrderAmount,
      expiresAt: dto.endDate
        ? new Date(dto.endDate).toLocaleDateString('vi-VN')
        : 'Không giới hạn',
      active: dto.isActive,
    };
  }

  private extractError(err: any, fallback: string): string {
    if (err?.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    if (err?.status === 403) return 'Bạn không có quyền quản lý khuyến mãi.';
    return err?.error?.errors?.[0] || err?.error?.message || fallback;
  }
}
