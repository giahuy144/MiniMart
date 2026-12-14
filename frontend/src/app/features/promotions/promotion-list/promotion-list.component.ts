import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { environment } from '../../../../environments/environment';

interface Promotion {
  id: number; code: string; name: string; description: string; discountType: 'Percentage' | 'FixedAmount';
  discountValue: number; maxDiscountAmount: number | null; minOrderAmount: number;
  startDate: string; endDate: string; usageLimit: number; usedCount: number; isActive: boolean;
}
interface ApiReply<T> { success: boolean; message: string; data: T; }
interface PromotionForm {
  code: string; name: string; description: string; discountType: 'Percentage' | 'FixedAmount';
  discountValue: number; maxDiscountAmount: number | null; minOrderAmount: number;
  startDate: string; endDate: string; usageLimit: number; isActive: boolean;
}

const STORE_KEY = 'minimart_promotions';
const DEFAULT_PROMOTIONS: Promotion[] = [
  { id: 1, code: 'CHAOMUNG', name: 'Ưu đãi chào mừng', description: 'Giảm 10% cho đơn hàng từ 50.000đ', discountType: 'Percentage', discountValue: 10, maxDiscountAmount: 50000, minOrderAmount: 50000, startDate: '2026-01-01T00:00:00Z', endDate: '2027-12-31T23:59:59Z', usageLimit: 500, usedCount: 0, isActive: true },
  { id: 2, code: 'GIAM20K', name: 'Giảm ngay 20.000đ', description: 'Giảm trực tiếp cho đơn từ 100.000đ', discountType: 'FixedAmount', discountValue: 20000, maxDiscountAmount: 20000, minOrderAmount: 100000, startDate: '2026-01-01T00:00:00Z', endDate: '2027-12-31T23:59:59Z', usageLimit: 200, usedCount: 0, isActive: true },
];
const EMPTY_FORM = (): PromotionForm => ({ code: '', name: '', description: '', discountType: 'Percentage', discountValue: 10, maxDiscountAmount: null, minOrderAmount: 0, startDate: new Date().toISOString().slice(0, 16), endDate: new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 16), usageLimit: 100, isActive: true });

@Component({
  selector: 'app-promotion-list', standalone: true, imports: [CommonModule, FormsModule],
  templateUrl: './promotion-list.component.html', styleUrl: './promotion-list.component.scss',
})
export class PromotionListComponent {
  readonly items = signal<Promotion[]>(this.loadLocal());
  readonly loading = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  readonly query = signal('');
  readonly activeOnly = signal(false);
  readonly modalOpen = signal(false);
  readonly editingId = signal<number | null>(null);
  readonly form = signal<PromotionForm>(EMPTY_FORM());
  readonly calculatorCode = signal('');
  readonly cartTotal = signal(100000);
  readonly calculation = signal<{ discount: number; final: number; message: string } | null>(null);
  readonly visibleItems = computed(() => {
    const q = this.query().trim().toLocaleLowerCase('vi');
    return this.items().filter(p => (!q || `${p.code} ${p.name} ${p.description}`.toLocaleLowerCase('vi').includes(q)) && (!this.activeOnly() || this.isAvailable(p)));
  });
  private readonly url = `${environment.apiUrl}/api/promotions`;

  constructor(private readonly http: HttpClient) { if (!environment.demoMode) this.refresh(); }

  refresh(): void {
    this.loading.set(true); this.error.set('');
    this.http.get<ApiReply<Promotion[]>>(this.url).subscribe({
      next: r => { this.items.set(r.data ?? []); this.loading.set(false); },
      error: e => { this.error.set(e.error?.message ?? 'Không tải được danh sách khuyến mãi. Hãy đăng nhập lại bằng tài khoản backend.'); this.loading.set(false); },
    });
  }

  openCreate(): void { this.editingId.set(null); this.form.set(EMPTY_FORM()); this.modalOpen.set(true); }
  openEdit(p: Promotion): void {
    this.editingId.set(p.id);
    this.form.set({ code: p.code, name: p.name, description: p.description, discountType: p.discountType, discountValue: p.discountValue, maxDiscountAmount: p.maxDiscountAmount, minOrderAmount: p.minOrderAmount, startDate: p.startDate.slice(0, 16), endDate: p.endDate.slice(0, 16), usageLimit: p.usageLimit, isActive: p.isActive });
    this.modalOpen.set(true);
  }
  setField<K extends keyof PromotionForm>(key: K, value: PromotionForm[K]): void { this.form.update(f => ({ ...f, [key]: value })); }

  save(): void {
    const f = this.form();
    if (!f.code.trim() || !f.name.trim() || f.discountValue <= 0 || f.usageLimit < 1 || new Date(f.endDate) <= new Date(f.startDate)) {
      this.error.set('Kiểm tra mã, tên, mức giảm, số lượt và thời hạn khuyến mãi.'); return;
    }
    if (f.discountType === 'Percentage' && f.discountValue > 100) { this.error.set('Mức giảm theo phần trăm tối đa là 100%.'); return; }
    const payload = { ...f, code: f.code.trim().toUpperCase(), name: f.name.trim(), description: f.description.trim(), startDate: new Date(f.startDate).toISOString(), endDate: new Date(f.endDate).toISOString() };
    if (environment.demoMode) {
      const id = this.editingId() ?? Math.max(0, ...this.items().map(p => p.id)) + 1;
      const current = this.items().find(p => p.id === id);
      const next = { ...payload, id, usedCount: current?.usedCount ?? 0 } as Promotion;
      if (this.items().some(p => p.code === next.code && p.id !== id)) { this.error.set('Mã khuyến mãi đã tồn tại.'); return; }
      this.persist(this.editingId() ? this.items().map(p => p.id === id ? next : p) : [next, ...this.items()]);
      this.finish(this.editingId() ? 'Đã cập nhật khuyến mãi.' : 'Đã tạo khuyến mãi.'); return;
    }
    const request = this.editingId() ? this.http.put<ApiReply<Promotion>>(`${this.url}/${this.editingId()}`, payload) : this.http.post<ApiReply<Promotion>>(this.url, payload);
    request.subscribe({ next: r => { if (!r.success) { this.error.set(r.message); return; } this.modalOpen.set(false); this.refresh(); this.showNotice(this.editingId() ? 'Đã cập nhật khuyến mãi.' : 'Đã tạo khuyến mãi.'); }, error: e => this.error.set(e.error?.message ?? 'Không lưu được khuyến mãi.') });
  }

  deactivate(p: Promotion): void {
    if (!window.confirm(`Ngừng áp dụng mã ${p.code}?`)) return;
    if (environment.demoMode) { this.persist(this.items().map(item => item.id === p.id ? { ...item, isActive: false } : item)); this.showNotice(`Đã ngừng áp dụng ${p.code}.`); return; }
    this.http.delete<ApiReply<boolean>>(`${this.url}/${p.id}`).subscribe({ next: () => { this.refresh(); this.showNotice(`Đã ngừng áp dụng ${p.code}.`); }, error: e => this.error.set(e.error?.message ?? 'Không thể ngừng khuyến mãi.') });
  }

  calculate(): void {
    const p = this.items().find(item => item.code.toLowerCase() === this.calculatorCode().trim().toLowerCase());
    const total = Number(this.cartTotal());
    if (!p || !this.isAvailable(p)) { this.calculation.set({ discount: 0, final: total, message: 'Mã không tồn tại, hết hạn hoặc đã hết lượt.' }); return; }
    if (total < p.minOrderAmount) { this.calculation.set({ discount: 0, final: total, message: `Đơn hàng tối thiểu ${this.money(p.minOrderAmount)}.` }); return; }
    let discount = p.discountType === 'Percentage' ? total * p.discountValue / 100 : p.discountValue;
    if (p.maxDiscountAmount != null) discount = Math.min(discount, p.maxDiscountAmount);
    discount = Math.min(total, discount);
    this.calculation.set({ discount, final: total - discount, message: `Áp dụng ${p.code} thành công.` });
  }

  status(p: Promotion): string {
    if (!p.isActive) return 'Đã ngừng';
    const now = Date.now();
    if (new Date(p.startDate).getTime() > now) return 'Sắp diễn ra';
    if (new Date(p.endDate).getTime() < now) return 'Hết hạn';
    if (p.usedCount >= p.usageLimit) return 'Hết lượt';
    return 'Đang áp dụng';
  }
  money(value: number): string { return `${Number(value).toLocaleString('vi-VN')} ₫`; }
  private isAvailable(p: Promotion): boolean { return p.isActive && Date.now() >= new Date(p.startDate).getTime() && Date.now() <= new Date(p.endDate).getTime() && p.usedCount < p.usageLimit; }
  private persist(items: Promotion[]): void { this.items.set(items); localStorage.setItem(STORE_KEY, JSON.stringify(items)); }
  private loadLocal(): Promotion[] { try { return JSON.parse(localStorage.getItem(STORE_KEY) ?? 'null') ?? DEFAULT_PROMOTIONS; } catch { return DEFAULT_PROMOTIONS; } }
  private finish(message: string): void { this.modalOpen.set(false); this.error.set(''); this.showNotice(message); }
  private showNotice(message: string): void { this.notice.set(message); window.setTimeout(() => { if (this.notice() === message) this.notice.set(''); }, 3500); }
}
