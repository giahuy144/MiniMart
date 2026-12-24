import { Component, HostListener, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/services/auth.service';
import {
  CustomerApiDto,
  CustomerApiService,
  InboxSendHistoryApiDto,
} from '../../core/services/customer-api.service';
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
    private readonly customerApi: CustomerApiService,
    private readonly auth: AuthService,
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

  readonly isAdmin = computed(() => this.auth.userRole() === 'Admin');
  readonly isCashier = computed(() => this.auth.userRole() === 'Cashier');

  readonly sendOpen = signal(false);
  readonly sendPreviewMode = signal(false);
  readonly sending = signal(false);
  readonly sendError = signal('');
  readonly sendTargetType = signal<'Customer' | 'Tier' | 'All'>('Customer');
  readonly sendTier = signal('Vàng');
  readonly customerSearch = signal('');
  readonly customerSearching = signal(false);
  readonly customerResults = signal<CustomerApiDto[]>([]);
  readonly selectedCustomer = signal<CustomerApiDto | null>(null);
  readonly sendPromoCode = signal('');
  readonly sendTitle = signal('');
  readonly sendContent = signal('');

  readonly historyOpen = signal(false);
  readonly historyLoading = signal(false);
  readonly historyItems = signal<InboxSendHistoryApiDto[]>([]);

  readonly promoDropdownOpen = signal(false);
  readonly promoLoadError = signal('');

  readonly allPromotionsForDropdown = computed(() => {
    const now = Date.now();
    const cashierOnly = this.isCashier() && !this.isAdmin();
    return Array.from(this.rawById.values()).map((p) => {
      const reasons: string[] = [];
      if (!p.isActive) reasons.push('Đã tắt');
      if (new Date(p.endDate).getTime() < now) reasons.push('Hết hạn');
      else if (new Date(p.startDate).getTime() > now) reasons.push('Chưa tới hạn');
      if (p.usedCount >= p.usageLimit) reasons.push('Hết lượt');
      if (cashierOnly && p.allowCashierSend !== true) reasons.push('Thu ngân chưa được phép gửi');
      return {
        promo: p,
        disabled: reasons.length > 0,
        disabledReason: reasons.join(', '),
      };
    });
  });

  togglePromoDropdown(): void {
    this.promoDropdownOpen.update((v) => !v);
  }

  closePromoDropdown(): void {
    this.promoDropdownOpen.set(false);
  }

  selectPromoFromDropdown(item: { promo: PromotionApiDto; disabled: boolean }): void {
    if (item.disabled) return;
    this.onSendPromoChange(item.promo.code);
    this.promoDropdownOpen.set(false);
  }

  retryLoadPromotions(): void {
    this.promoLoadError.set('');
    this.promotionApi.getPromotions().subscribe({
      next: (res) => {
        for (const p of res.data ?? []) {
          this.rawById.set(String(p.id), p);
        }
      },
      error: (err) => {
        this.promoLoadError.set(err?.error?.message || 'Không thể tải danh sách mã giảm giá.');
      },
    });
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.promoDropdownOpen()) {
      this.promoDropdownOpen.set(false);
    }
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.promoDropdownOpen()) return;
    const target = event.target as HTMLElement | null;
    if (target && !target.closest('.promo-dropdown-wrapper')) {
      this.promoDropdownOpen.set(false);
    }
  }

  readonly sendablePromotions = computed(() => {
    const now = Date.now();
    const cashierOnly = this.isCashier() && !this.isAdmin();
    return Array.from(this.rawById.values()).filter((p) => {
      const validTime = p.isActive && new Date(p.startDate).getTime() <= now && new Date(p.endDate).getTime() >= now;
      const hasQuota = p.usedCount < p.usageLimit;
      const allowed = !cashierOnly || p.allowCashierSend === true;
      return validTime && hasQuota && allowed;
    });
  });

  readonly selectedSendPromotion = computed(() => {
    const code = this.sendPromoCode();
    if (!code) return null;
    return this.sendablePromotions().find((p) => p.code === code) ?? null;
  });

  readonly canPreviewSend = computed(() => {
    if (!this.sendPromoCode()) return false;
    if (this.sendTargetType() === 'Customer') {
      const cust = this.selectedCustomer();
      if (!cust || !cust.userId) return false;
    }
    return true;
  });

  formatPromoDiscount(p: PromotionApiDto): string {
    return p.discountType === 'Percentage'
      ? `${p.discountValue}%`
      : `${p.discountValue.toLocaleString('vi-VN')}đ`;
  }

  clearSelectedCustomer(): void {
    this.selectedCustomer.set(null);
    this.sendError.set('');
  }

  openSendModal(preselectedCode?: string): void {
    this.sendError.set('');
    this.sendPreviewMode.set(false);
    this.sendTargetType.set('Customer');
    this.selectedCustomer.set(null);
    this.customerSearch.set('');
    this.customerResults.set([]);
    this.promoDropdownOpen.set(false);
    const list = this.sendablePromotions();
    const code = preselectedCode && list.some((p) => p.code === preselectedCode)
      ? preselectedCode
      : '';
    this.sendPromoCode.set(code);
    this.applyDefaultTemplate(code);
    this.sendOpen.set(true);
  }

  searchCustomers(): void {
    const q = this.customerSearch().trim();
    if (!q) {
      this.customerResults.set([]);
      return;
    }
    this.customerSearching.set(true);
    this.customerApi.getCustomers({ search: q, page: 1, pageSize: 10 }).subscribe({
      next: (res) => {
        this.customerSearching.set(false);
        this.customerResults.set(res.data ?? []);
      },
      error: () => {
        this.customerSearching.set(false);
        this.customerResults.set([]);
      },
    });
  }

  selectCustomer(c: CustomerApiDto): void {
    this.selectedCustomer.set(c);
    this.sendError.set('');
  }

  onSendPromoChange(code: string): void {
    this.sendPromoCode.set(code);
    this.applyDefaultTemplate(code);
  }

  private applyDefaultTemplate(code: string): void {
    const promo = Array.from(this.rawById.values()).find((p) => p.code === code);
    if (!promo) {
      this.sendTitle.set('Ưu đãi dành riêng cho bạn tại MiniMart');
      this.sendContent.set('MiniMart gửi tặng bạn mã giảm giá đặc biệt cho đơn hàng tiếp theo.');
      return;
    }
    const discountText = promo.discountType === 'Percentage'
      ? `${promo.discountValue}%`
      : `${promo.discountValue.toLocaleString('vi-VN')}đ`;
    const endDateText = new Date(promo.endDate).toLocaleDateString('vi-VN');
    this.sendTitle.set(`Tặng bạn mã ${promo.code} giảm ${discountText}`);
    this.sendContent.set(
      `MiniMart gửi tặng bạn mã ${promo.code} giảm ${discountText} cho đơn từ ${promo.minOrderAmount.toLocaleString('vi-VN')}đ (hạn dùng đến ${endDateText}).`,
    );
  }

  goToPreview(): void {
    this.sendError.set('');
    if (this.sendTargetType() === 'Customer') {
      const cust = this.selectedCustomer();
      if (!cust) {
        this.sendError.set('Vui lòng tìm và chọn một khách hàng.');
        return;
      }
      if (!cust.userId) {
        this.sendError.set('Khách hàng chưa có tài khoản (UserId NULL), không thể gửi vào hộp thư. Gợi ý: hãy in phiếu giảm giá cho khách.');
        return;
      }
    }
    if (!this.sendPromoCode()) {
      this.sendError.set('Vui lòng chọn mã giảm giá hợp lệ.');
      return;
    }
    if (!this.sendTitle().trim() || !this.sendContent().trim()) {
      this.sendError.set('Vui lòng nhập đầy đủ tiêu đề và nội dung.');
      return;
    }
    this.sendPreviewMode.set(true);
  }

  confirmSendInbox(): void {
    this.sending.set(true);
    this.sendError.set('');
    this.customerApi.sendInboxMessage({
      targetType: this.sendTargetType(),
      customerId: this.sendTargetType() === 'Customer' ? this.selectedCustomer()?.id : null,
      tier: this.sendTargetType() === 'Tier' ? this.sendTier() : null,
      type: 'Promotion',
      title: this.sendTitle().trim(),
      content: this.sendContent().trim(),
      promoCode: this.sendPromoCode(),
    }).subscribe({
      next: (res) => {
        this.sending.set(false);
        this.sendOpen.set(false);
        this.toast.show(res.message || `Đã gửi mã ${this.sendPromoCode()} vào hộp thư.`, 'success');
      },
      error: (err) => {
        this.sending.set(false);
        this.sendPreviewMode.set(false);
        this.sendError.set(this.extractError(err, 'Không thể gửi tin nhắn kèm mã.'));
      },
    });
  }

  printVoucherHint(): void {
    this.toast.show(`Gợi ý: In phiếu mã ${this.sendPromoCode() || 'khuyến mãi'} trực tiếp tại quầy cho khách vãng lai.`, 'info');
  }

  openHistory(): void {
    this.historyOpen.set(true);
    this.historyLoading.set(true);
    this.customerApi.getInboxHistory(1, 30).subscribe({
      next: (res) => {
        this.historyLoading.set(false);
        this.historyItems.set(res.data?.items ?? []);
      },
      error: () => {
        this.historyLoading.set(false);
        this.historyItems.set([]);
      },
    });
  }

  private extractError(err: any, fallback: string): string {
    if (err?.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    if (err?.status === 403) return 'Bạn không có quyền quản lý khuyến mãi.';
    return err?.error?.errors?.[0] || err?.error?.message || fallback;
  }
}
