import { CommonModule, CurrencyPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TOP_SELLING_PRODUCTS } from '../../../core/data/demo-catalog.data';
import { environment } from '../../../../environments/environment';
import { AppIconComponent } from '../../../shared/components/app-icon/app-icon.component';
import { BadgeComponent } from '../../../shared/components/badge/badge.component';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { LoadingComponent } from '../../../shared/components/loading/loading.component';
import { PackIllustrationComponent } from '../../../shared/components/pack-illustration/pack-illustration.component';
import { ToastService } from '../../../core/services/toast.service';
import { BackofficeDataService } from '../../../core/services/backoffice-data.service';
import { AuthService } from '../../../core/services/auth.service';
import { HttpClient, HttpParams } from '@angular/common/http';
import {
  OrderApiService,
  RevenueBreakdownStatDto,
  mapPaymentMethodLabel,
} from '../../../core/services/order-api.service';
import { CatalogFacadeService } from '../../../core/services/catalog-facade.service';

type ReportRange = 'today' | '7d' | '30d';

interface KpiItem {
  label: string;
  value: string;
  trend: string;
  positive: boolean;
  tone: 'primary' | 'neutral' | 'warning' | 'info';
}

interface RevenuePoint {
  label: string;
  value: number;
}

interface RecentOrderRow {
  code: string;
  time: string;
  customer: string;
  method: string;
  status: 'Hoàn thành' | 'Đang giao';
  total: number;
}

interface RevenueSummary {
  totalRevenue: number;
  disposalLossAmount: number | null;
  estimatedProfit: number | null;
}

const FIXED_SERIES: Record<ReportRange, RevenuePoint[]> = {
  today: [
    { label: '08h', value: 1850000 },
    { label: '10h', value: 2640000 },
    { label: '12h', value: 3120000 },
    { label: '14h', value: 1980000 },
    { label: '16h', value: 2450000 },
    { label: '18h', value: 2810000 },
  ],
  '7d': [
    { label: 'T2', value: 12400000 },
    { label: 'T3', value: 13800000 },
    { label: 'T4', value: 11950000 },
    { label: 'T5', value: 14200000 },
    { label: 'T6', value: 16500000 },
    { label: 'T7', value: 19200000 },
    { label: 'CN', value: 14850000 },
  ],
  '30d': [
    { label: 'Tuần 1', value: 84200000 },
    { label: 'Tuần 2', value: 91500000 },
    { label: 'Tuần 3', value: 88700000 },
    { label: 'Tuần 4', value: 102900000 },
  ],
};

const FIXED_KPI: Record<ReportRange, KpiItem[]> = {
  today: [
    { label: 'Doanh thu thực tế', value: '14.850.000₫', trend: '▲ +12,4% so với hôm qua', positive: true, tone: 'primary' },
    { label: 'Tổng hóa đơn', value: '184 đơn', trend: '▲ +8 đơn (hủy: 2)', positive: true, tone: 'neutral' },
    { label: 'Chiết khấu khuyến mãi', value: '1.240.000₫', trend: '▼ -4,2% so với hôm qua', positive: false, tone: 'warning' },
    { label: 'Khách hàng mới', value: '+23 khách', trend: '▲ +18,0% hạng Bạc & Vàng', positive: true, tone: 'info' },
  ],
  '7d': [
    { label: 'Doanh thu thực tế', value: '102.900.000₫', trend: '▲ +9,8% so với tuần trước', positive: true, tone: 'primary' },
    { label: 'Tổng hóa đơn', value: '1.264 đơn', trend: '▲ +64 đơn (hủy: 9)', positive: true, tone: 'neutral' },
    { label: 'Chiết khấu khuyến mãi', value: '8.450.000₫', trend: '▲ +3,1% so với tuần trước', positive: true, tone: 'warning' },
    { label: 'Khách hàng mới', value: '+142 khách', trend: '▲ +14,5% thành viên mới', positive: true, tone: 'info' },
  ],
  '30d': [
    { label: 'Doanh thu thực tế', value: '367.300.000₫', trend: '▲ +15,2% so với tháng trước', positive: true, tone: 'primary' },
    { label: 'Tổng hóa đơn', value: '4.580 đơn', trend: '▲ +310 đơn (hủy: 28)', positive: true, tone: 'neutral' },
    { label: 'Chiết khấu khuyến mãi', value: '29.600.000₫', trend: '▼ -2,0% tối ưu ngân sách', positive: false, tone: 'warning' },
    { label: 'Khách hàng mới', value: '+518 khách', trend: '▲ +21,0% thành viên mới', positive: true, tone: 'info' },
  ],
};

const FIXED_PAYMENT_SPLIT: Record<ReportRange, { cashPct: number; transferPct: number }> = {
  today: { cashPct: 68, transferPct: 32 },
  '7d': { cashPct: 64, transferPct: 36 },
  '30d': { cashPct: 61, transferPct: 39 },
};

interface LowStockAlert {
  sku: string;
  name: string;
  qty: string;
  status: string;
  danger: boolean;
}

const LOW_STOCK_ALERTS: LowStockAlert[] = [
  { sku: 'SKU-WATER-02', name: 'Nước khoáng Lavie 500ml', qty: '0 chai', status: 'Hết hàng', danger: true },
  { sku: 'SKU-MILK-01', name: 'Sữa tươi Vinamilk 100% 1L', qty: '18 hộp', status: 'Sắp hết', danger: false },
  { sku: 'SKU-FRUIT-01', name: 'Táo đỏ nhập khẩu', qty: '12 kg', status: 'Sắp hết', danger: false },
];

const RECENT_ORDERS: RecentOrderRow[] = [
  { code: 'MM-20261129-018', time: '09:42', customer: 'Phan Nguyễn Gia Huy', method: 'Tiền mặt', status: 'Hoàn thành', total: 245000 },
  { code: 'MM-20261129-017', time: '09:15', customer: 'Khách lẻ tại quầy', method: 'Chuyển khoản', status: 'Hoàn thành', total: 118000 },
  { code: 'MM-20261129-016', time: '08:50', customer: 'Khách hàng Demo', method: 'Tiền mặt', status: 'Đang giao', total: 320000 },
  { code: 'MM-20261129-015', time: '08:18', customer: 'Nguyễn Minh Anh', method: 'Chuyển khoản', status: 'Hoàn thành', total: 164000 },
];

function toLocalOffsetIsoString(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  const offsetMin = -date.getTimezoneOffset();
  const sign = offsetMin >= 0 ? '+' : '-';
  const absMin = Math.abs(offsetMin);
  const offH = pad(Math.floor(absMin / 60));
  const offM = pad(absMin % 60);
  return (
    `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}` +
    `T${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}${sign}${offH}:${offM}`
  );
}

function toLocalDateKey(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    CurrencyPipe,
    RouterLink,
    AppIconComponent,
    BadgeComponent,
    EmptyStateComponent,
    LoadingComponent,
    PackIllustrationComponent,
  ],
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.scss'],
})
export class DashboardComponent {
  private readonly auth = inject(AuthService);

  readonly isDemoMode = environment.demoMode;
  readonly isAdmin = this.auth.userRole().toLowerCase() === 'admin';
  readonly isLoading = signal(false);
  readonly errorMsg = signal('');
  readonly range = signal<ReportRange>('today');
  readonly lowStockAlerts = LOW_STOCK_ALERTS;
  readonly recentOrders = RECENT_ORDERS;
  readonly exportMsg = signal('');
  readonly kpiIcons = ['cash', 'receipt', 'tag', 'users'];

  readonly apiLowStockAlerts = signal<LowStockAlert[]>([]);
  readonly apiBestSelling = signal<Array<{ name: string; unit: string; qty: number; revenue: number; pct: number }>>([]);
  readonly apiRecentOrders = signal<RecentOrderRow[]>([]);
  readonly recentOrdersLoading = signal(false);
  readonly recentOrdersError = signal('');
  readonly revenueSummary = signal<RevenueSummary | null>(null);
  readonly revenueSummaryLoading = signal(false);
  readonly revenueSummaryError = signal('');

  readonly statsGroupBy = signal<'day' | 'month'>('day');
  readonly statsCashier = signal('');
  readonly revenueBreakdown = signal<RevenueBreakdownStatDto[]>([]);
  readonly revenueBreakdownLoading = signal(false);
  readonly revenueBreakdownError = signal('');

  constructor(
    private readonly toast: ToastService,
    private readonly store: BackofficeDataService,
    private readonly orderApi: OrderApiService,
    private readonly catalogFacade: CatalogFacadeService,
    private readonly http: HttpClient,
  ) {
    if (!environment.demoMode && this.auth.getToken()) {
      this.loadRecentOrders();
      this.loadRevenueBreakdown();
      if (this.isAdmin) {
        this.loadLowStockAlerts();
        this.loadBestSelling();
        this.loadRevenueSummary();
      }
    }
  }

  setRange(range: ReportRange): void {
    this.range.set(range);
    if (!environment.demoMode && this.auth.getToken()) {
      this.loadRevenueBreakdown();
      if (this.isAdmin) {
        this.loadRevenueSummary();
      }
    }
  }

  private getRangeBounds(): { from: Date; to: Date } {
    const now = new Date();
    const from = new Date(now);
    const days = this.range() === 'today' ? 0 : this.range() === '7d' ? 6 : 29;
    from.setDate(from.getDate() - days);
    from.setHours(0, 0, 0, 0);

    const to = new Date(now);
    to.setHours(23, 59, 59, 999);
    return { from, to };
  }

  loadRevenueBreakdown(): void {
    if (this.isDemoMode || !this.auth.getToken()) return;
    const { from, to } = this.getRangeBounds();

    this.revenueBreakdownLoading.set(true);
    this.revenueBreakdownError.set('');
    this.orderApi
      .getRevenueStats({
        groupBy: this.statsGroupBy(),
        fromDate: toLocalOffsetIsoString(from),
        toDate: toLocalOffsetIsoString(to),
        createdBy: this.isAdmin ? this.statsCashier().trim() || undefined : undefined,
      })
      .subscribe({
        next: (res) => {
          this.revenueBreakdown.set(res.data ?? []);
          this.revenueBreakdownLoading.set(false);
        },
        error: (err) => {
          this.revenueBreakdown.set([]);
          this.revenueBreakdownLoading.set(false);
          this.revenueBreakdownError.set(
            err?.error?.message || 'Không thể tải thống kê doanh thu theo kỳ & phương thức.',
          );
        },
      });
  }

  private loadRevenueSummary(): void {
    if (!this.auth.getToken()) return;
    const { from, to } = this.getRangeBounds();
    const params = new HttpParams()
      .set('fromDate', toLocalOffsetIsoString(from))
      .set('toDate', toLocalOffsetIsoString(to));

    this.revenueSummaryLoading.set(true);
    this.revenueSummaryError.set('');
    this.http
      .get<{
        success: boolean;
        message?: string;
        data: { data: RevenueSummary } | null;
      }>(`${environment.apiUrl}/api/reports/revenue`, { params })
      .subscribe({
        next: (response) => {
          const summary = response?.success ? response.data?.data : null;
          if (!summary) {
            this.revenueSummary.set(null);
            this.revenueSummaryError.set(response?.message || 'Báo cáo doanh thu không có dữ liệu hợp lệ.');
          } else {
            this.revenueSummary.set(summary);
          }
          this.revenueSummaryLoading.set(false);
        },
        error: (error) => {
          this.revenueSummary.set(null);
          this.revenueSummaryLoading.set(false);
          this.revenueSummaryError.set(
            error?.error?.message || 'Không thể tải doanh thu và thất thoát từ ReportService.',
          );
        },
      });
  }

  formatReportMoney(value: number | null | undefined): string {
    return value === null || value === undefined
      ? 'Chưa có dữ liệu'
      : `${new Intl.NumberFormat('vi-VN').format(value)}₫`;
  }

  private loadLowStockAlerts(): void {
    this.catalogFacade.load().subscribe({
      next: (items) => {
        const alerts: LowStockAlert[] = items
          .filter((i) => i.isLowStock || (i.quantity !== null && i.quantity <= i.minStockLevel))
          .slice(0, 6)
          .map((i) => ({
            name: i.name,
            sku: i.sku,
            qty: `Còn ${i.quantity ?? 0}/${i.minStockLevel} ${i.unit}`,
            status: (i.quantity ?? 0) === 0 ? 'Hết hàng' : 'Sắp hết',
            danger: (i.quantity ?? 0) === 0,
          }));
        this.apiLowStockAlerts.set(alerts);
      },
      error: () => this.apiLowStockAlerts.set([]),
    });
  }

  private loadBestSelling(): void {
    this.http
      .get<{ success: boolean; data: Array<{ productId: number; productName: string; quantitySold: number; revenue: number }> }>(
        `${environment.apiUrl}/api/orders/stats/best-selling`,
      )
      .subscribe({
        next: (res) => {
          const raw = res?.data ?? [];
          const maxQty = Math.max(...raw.map((x) => x.quantitySold), 1);
          this.apiBestSelling.set(
            raw.slice(0, 5).map((x) => ({
              name: x.productName,
              unit: 'đơn vị',
              qty: x.quantitySold,
              revenue: x.revenue,
              pct: Math.round((x.quantitySold / maxQty) * 100),
            })),
          );
        },
        error: () => this.apiBestSelling.set([]),
      });
  }

  readonly displayLowStockAlerts = computed<LowStockAlert[]>(() =>
    environment.demoMode ? this.lowStockAlerts : this.apiLowStockAlerts(),
  );

  loadRecentOrders(): void {
    if (!this.auth.getToken()) return;
    this.recentOrdersLoading.set(true);
    this.recentOrdersError.set('');
    this.orderApi.getOrders({ page: 1, pageSize: 6 }).subscribe({
      next: (res) => {
        const rows: RecentOrderRow[] = (res.data ?? []).map((o) => ({
          code: o.orderNumber || o.id,
          time: new Date(o.createdAt).toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }),
          customer: o.customerName || 'Khách lẻ',
          method: mapPaymentMethodLabel(o.payments?.[0]?.paymentMethod ?? 'Cash'),
          status: o.status.toLowerCase() === 'confirmed' ? 'Hoàn thành' : 'Đang giao',
          total: o.totalAmount,
        }));
        this.apiRecentOrders.set(rows);
        this.recentOrdersLoading.set(false);
      },
      error: (err) => {
        this.apiRecentOrders.set([]);
        this.recentOrdersLoading.set(false);
        const msg = err?.status === 401
          ? 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'
          : err?.status === 403
            ? 'Bạn không có quyền xem đơn hàng gần đây.'
            : err?.error?.message || 'Không thể tải danh sách đơn hàng gần đây từ máy chủ.';
        this.recentOrdersError.set(msg);
      },
    });
  }

  readonly displayRecentOrders = computed<RecentOrderRow[]>(() => {
    if (!environment.demoMode) {
      return this.apiRecentOrders();
    }
    const posOrders = this.store.orders();
    if (posOrders.length > 0) {
      return posOrders.slice(0, 6).map((o) => ({
        code: o.id,
        time: o.createdAt,
        customer: o.customer,
        method: o.paymentLabel,
        status: o.status === 'Hoàn thành' ? 'Hoàn thành' : 'Đang giao',
        total: o.total,
      }));
    }
    return this.recentOrders;
  });

  readonly kpis = computed<KpiItem[]>(() => {
    const breakdown = this.revenueBreakdown();
    const totalOrders = breakdown.reduce((sum, r) => sum + (r.orderCount || 0), 0);
    const totalRevenue = breakdown.reduce((sum, r) => sum + (r.revenue || 0), 0);

    if (!this.isAdmin && !this.isDemoMode) {
      return [
        {
          label: 'Doanh thu của tôi',
          value: this.revenueBreakdownLoading() ? 'Đang tải…' : this.formatReportMoney(totalRevenue),
          trend: 'Theo kỳ đang chọn',
          positive: true,
          tone: 'primary',
        },
        {
          label: 'Số đơn đã thanh toán',
          value: this.revenueBreakdownLoading() ? 'Đang tải…' : `${totalOrders} đơn`,
          trend: 'Theo kỳ đang chọn',
          positive: true,
          tone: 'neutral',
        },
      ];
    }

    const items = FIXED_KPI[this.range()];
    if (environment.demoMode) return items;

    const summary = this.revenueSummary();
    return items.map((item, index) => {
      if (index === 0) {
        return {
          ...item,
          value: summary
            ? this.formatReportMoney(summary.totalRevenue)
            : this.revenueSummaryLoading()
              ? 'Đang tải…'
              : '—',
        };
      }
      if (index === 1) {
        return {
          ...item,
          value: this.revenueBreakdownLoading() ? 'Đang tải…' : `${totalOrders} đơn`,
          trend: 'Theo kỳ đang chọn',
          positive: true,
        };
      }
      if (index === 2) {
        return { ...item, value: '—', trend: 'Chưa có dữ liệu chiết khấu theo kỳ', positive: true };
      }
      return { ...item, value: '—', trend: 'Chưa có dữ liệu khách mới theo kỳ', positive: true };
    });
  });

  readonly revenueSeries = computed<RevenuePoint[]>(() => {
    if (environment.demoMode) return FIXED_SERIES[this.range()];
    return this.revenueBreakdown().map((row) => ({
      label: row.period,
      value: row.revenue || 0,
    }));
  });

  readonly paymentSplit = computed<{ cashPct: number; transferPct: number; cardPct: number }>(() => {
    if (environment.demoMode) {
      const fixed = FIXED_PAYMENT_SPLIT[this.range()];
      return { ...fixed, cardPct: 0 };
    }

    const breakdown = this.revenueBreakdown();
    const todayKey = toLocalDateKey(new Date());
    const rows =
      this.range() === 'today' && this.statsGroupBy() === 'day'
        ? breakdown.filter((r) => r.period === todayKey)
        : breakdown;

    const totals = rows.reduce(
      (acc, r) => {
        acc.cash += r.cashRevenue || 0;
        acc.transfer += r.bankingRevenue || 0;
        acc.card += r.cardRevenue || 0;
        return acc;
      },
      { cash: 0, transfer: 0, card: 0 },
    );
    const sum = totals.cash + totals.transfer + totals.card;
    if (sum <= 0) return { cashPct: 0, transferPct: 0, cardPct: 0 };

    const cashPct = Math.round((totals.cash / sum) * 100);
    const transferPct = Math.round((totals.transfer / sum) * 100);
    const cardPct = Math.max(0, 100 - cashPct - transferPct);
    return { cashPct, transferPct, cardPct };
  });

  readonly maxRevenue = computed(() =>
    Math.max(...this.revenueSeries().map((p) => p.value), 1),
  );

  readonly topProducts = computed(() => {
    if (!environment.demoMode) {
      return this.apiBestSelling();
    }
    const r = this.range();
    const list = TOP_SELLING_PRODUCTS.slice(0, 5).map((p) => {
      const qty = r === 'today' ? p.soldToday : r === '7d' ? p.sold7d : p.sold30d;
      return { name: p.name, unit: p.unit, qty, revenue: qty * p.price };
    });
    const maxQty = Math.max(...list.map((x) => x.qty), 1);
    return list.map((x) => ({ ...x, pct: Math.round((x.qty / maxQty) * 100) }));
  });

  readonly donutCircumference = 2 * Math.PI * 42;
  readonly cashDash = computed(() => (this.paymentSplit().cashPct / 100) * this.donutCircumference);

  exportCsv(): void {
    const rLabel = this.range() === 'today' ? 'Hom_nay' : this.range() === '7d' ? '7_ngay' : '30_ngay';
    const ordersForCsv = this.displayRecentOrders();
    const lines: string[] = [
      'Nhóm,Chỉ tiêu,Giá trị,Ghi chú',
      ...this.kpis().map((k) => `"KPI","${k.label}","${k.value}","${k.trend}"`),
      ...this.revenueBreakdown().map(
        (r) => `"Doanh thu kỳ","${r.period}","${r.revenue} VND","Đơn: ${r.orderCount} | TM: ${r.cashRevenue} | CK: ${r.bankingRevenue} | Thẻ: ${r.cardRevenue}"`,
      ),
      ...ordersForCsv.map((o) => `"Đơn gần đây","${o.code} (${o.time})","${o.total} VND","${o.method} - ${o.status}"`),
    ];
    const blob = new Blob(['\uFEFF' + lines.join('\n')], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `minimart-bao-cao-${rLabel}.csv`;
    a.click();
    URL.revokeObjectURL(url);
    this.exportMsg.set(`Đã xuất file minimart-bao-cao-${rLabel}.csv`);
    this.toast.show(`Đã xuất file minimart-bao-cao-${rLabel}.csv`, 'success');
    setTimeout(() => this.exportMsg.set(''), 3000);
  }
}
