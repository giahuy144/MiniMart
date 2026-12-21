import { CommonModule, CurrencyPipe, DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, OnInit, signal } from '@angular/core';
import { environment } from '../../../../environments/environment';
import { AuthService } from '../../../core/services/auth.service';

interface CustomerResponse { success: boolean; data: { id: number } | null; }
interface OrderSummary {
  id: string; orderNumber: string; status: string; paymentStatus: string;
  totalAmount: number; createdAt: string;
  details: Array<{ productName: string; quantity: number }>;
}
interface OrdersResponse { success: boolean; data: OrderSummary[] | null; }

@Component({
  selector: 'app-order-history', standalone: true,
  imports: [CommonModule, CurrencyPipe, DatePipe],
  template: `
    <section class="orders-page">
      <header><p class="eyebrow">TÀI KHOẢN CỦA BẠN</p><h1>Lịch sử đơn hàng</h1><p>Theo dõi các đơn hàng bạn đã đặt tại MiniMart.</p></header>
      @if (loading()) { <div class="message">Đang tải đơn hàng…</div> }
      @else if (error()) { <div class="message error">{{ error() }}</div> }
      @else if (orders().length === 0) { <div class="empty"><h2>Bạn chưa có đơn hàng nào</h2><p>Các đơn hàng của bạn sẽ xuất hiện tại đây sau khi đặt hàng.</p></div> }
      @else { <div class="order-list">@for (order of orders(); track order.id) {
        <article class="order-card"><div class="order-heading"><div><span class="label">MÃ ĐƠN</span><strong>{{ order.orderNumber }}</strong></div><span class="status" [class.shipping]="order.status !== 'Hoàn thành'">{{ order.status }}</span></div>
          <p class="date">{{ order.createdAt | date:'dd/MM/yyyy, HH:mm' }}</p><ul>@for (item of order.details; track $index) { <li>{{ item.productName }} <span>× {{ item.quantity }}</span></li> }</ul>
          <footer><span>{{ order.paymentStatus }}</span><strong>{{ order.totalAmount | currency:'VND':'symbol':'1.0-0':'vi-VN' }}</strong></footer></article>
      }</div>}
    </section>
  `,
  styles: [`
    .orders-page{max-width:960px;margin:0 auto;padding:32px 16px 64px;color:var(--text-primary)}header{margin-bottom:24px}.eyebrow,.label{font-size:12px;letter-spacing:.06em;color:var(--text-secondary);font-weight:700}h1{font:700 clamp(24px,3vw,30px)/1.25 var(--font-family);margin:6px 0}header p:last-child,.date{color:var(--text-secondary);line-height:1.5}.message,.empty{padding:44px 24px;text-align:center;background:var(--bg-surface);border:1px solid var(--border-color);border-radius:var(--radius-lg);box-shadow:var(--shadow-sm)}.empty h2{font:600 22px/1.3 var(--font-family)}.order-list{display:grid;gap:14px}.order-card{background:var(--bg-surface);border:1px solid var(--border-color);border-radius:var(--radius-lg);box-shadow:var(--shadow-sm);padding:20px 24px}.order-heading,footer{display:flex;justify-content:space-between;align-items:center}.order-heading>div{display:grid;gap:6px}.status{color:var(--color-primary);background:var(--color-primary-soft);padding:4px 12px;border-radius:999px;font-size:12px;font-weight:600;white-space:nowrap}.status.shipping{color:var(--color-warning);background:var(--color-warning-bg)}.date{font-size:13px;margin:14px 0}.order-card ul{padding:0;list-style:none;border-top:1px solid var(--border-color)}.order-card li{display:flex;justify-content:space-between;padding:10px 0;border-bottom:1px solid var(--border-color);font-size:14px}.order-card li span{color:var(--text-secondary)}.order-card footer{padding-top:15px;color:var(--text-secondary);font-size:13px}.order-card footer strong{font-size:17px;color:var(--color-primary);font-variant-numeric:tabular-nums}.error{color:var(--color-danger)}
  `],
})
export class OrderHistoryComponent implements OnInit {
  readonly orders = signal<OrderSummary[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');

  constructor(private readonly http: HttpClient, private readonly auth: AuthService) {}

  ngOnInit(): void {
    const userId = this.auth.currentUser()?.userId;
    if (!userId) { this.fail('Không tìm thấy thông tin tài khoản. Vui lòng đăng nhập lại.'); return; }
    // Customer sử dụng /api/customers/me (endpoint by-user chỉ dành cho Admin/Cashier/Internal)
    this.http.get<CustomerResponse>(`${environment.apiUrl}/api/customers/me`)
      .subscribe({
        next: (customer) => {
          if (!customer.success || !customer.data) { this.orders.set([]); this.loading.set(false); return; }
          this.http.get<OrdersResponse>(`${environment.apiUrl}/api/orders`, { params: { customerId: customer.data.id, page: 1, pageSize: 50 } })
            .subscribe({
              next: (response) => { this.orders.set(response.success ? (response.data ?? []) : []); this.loading.set(false); },
              error: () => this.fail('Không thể tải lịch sử đơn hàng. Vui lòng thử lại sau.'),
            });
        },
        error: (response) => {
          if (response.status === 404) { this.orders.set([]); this.loading.set(false); }
          else if (response.status === 400 || response.status === 409) {
            this.fail(response?.error?.message || 'Hồ sơ khách hàng chưa có số điện thoại, vui lòng bổ sung.');
          }
          else this.fail('Không thể tải thông tin khách hàng. Vui lòng thử lại sau.');
        },
      });
  }
  private fail(message: string): void { this.error.set(message); this.loading.set(false); }
}
