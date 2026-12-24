import { Component, OnInit, signal } from '@angular/core';
import { CommonModule, DatePipe } from '@angular/common';
import { RouterModule } from '@angular/router';
import {
  CustomerApiService,
  CustomerInboxMessageApiDto,
  CustomerNotificationApiDto,
} from '../../core/services/customer-api.service';
import { PromotionApiDto, PromotionApiService } from '../../core/services/promotion-api.service';
import { ToastService } from '../../core/services/toast.service';
import { environment } from '../../../environments/environment';

@Component({
  selector: 'app-customer-inbox',
  standalone: true,
  imports: [CommonModule, DatePipe, RouterModule],
  templateUrl: './customer-inbox.component.html',
  styleUrls: ['./customer-inbox.component.scss'],
})
export class CustomerInboxComponent implements OnInit {
  readonly notifications = signal<CustomerNotificationApiDto[]>([]);
  readonly inboxMessages = signal<CustomerInboxMessageApiDto[]>([]);
  readonly promoDetails = signal<Record<string, PromotionApiDto>>({});
  readonly promoStatuses = signal<Record<string, 'unused' | 'used' | 'expired'>>({});
  readonly loading = signal(false);
  readonly error = signal('');

  constructor(
    private readonly customerApi: CustomerApiService,
    private readonly promotionApi: PromotionApiService,
    private readonly toast: ToastService,
  ) {}

  ngOnInit(): void {
    this.loadNotifications();
  }

  loadNotifications(): void {
    if (environment.demoMode) {
      this.notifications.set([]);
      this.inboxMessages.set([]);
      return;
    }

    this.loading.set(true);
    this.error.set('');
    this.customerApi.getMyInbox(1, 30).subscribe({
      next: (res) => {
        if (res.success && res.data) {
          this.inboxMessages.set(res.data.items);
          for (const msg of res.data.items) {
            if (msg.promoCode) {
              this.loadPromoMeta(msg.promoCode, msg.customerId);
            }
          }
        }
      },
    });

    this.customerApi.getMyNotifications().subscribe({
      next: (response) => {
        this.loading.set(false);
        if (!response.success || !response.data) {
          this.error.set(response.message || 'Không thể tải hộp thư.');
          return;
        }
        this.notifications.set(response.data);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(err?.error?.message || 'Không thể tải hộp thư.');
      },
    });
  }

  markAsRead(notification: CustomerNotificationApiDto): void {
    if (notification.isRead || environment.demoMode) return;

    this.customerApi.markNotificationAsRead(notification.id).subscribe({
      next: (response) => {
        if (!response.success || response.data !== true) {
          this.toast.show(response.message || 'Không thể cập nhật trạng thái thông báo.', 'danger');
          return;
        }
        this.notifications.update((items) =>
          items.map((item) => item.id === notification.id ? { ...item, isRead: true } : item),
        );
      },
      error: (err) => this.toast.show(
        err?.error?.message || 'Không thể cập nhật trạng thái thông báo.',
        'danger',
      ),
    });
  }

  markInboxAsRead(msg: CustomerInboxMessageApiDto): void {
    if (msg.isRead || environment.demoMode) return;
    this.customerApi.markInboxAsRead(msg.id).subscribe({
      next: (res) => {
        if (res.success) {
          this.inboxMessages.update((items) =>
            items.map((item) => item.id === msg.id ? { ...item, isRead: true } : item),
          );
        }
      },
    });
  }

  copyPromoCode(code: string): void {
    if (!code) return;
    navigator.clipboard?.writeText(code).then(
      () => this.toast.show(`Đã sao chép mã ${code}`, 'success'),
      () => this.toast.show(`Mã của bạn: ${code}`, 'info'),
    );
  }

  private loadPromoMeta(code: string, customerId: number): void {
    const key = code.trim().toUpperCase();
    if (this.promoDetails()[key]) return;

    this.promotionApi.getByCode(key).subscribe({
      next: (res) => {
        if (!res.success || !res.data) return;
        const promo = res.data;
        this.promoDetails.update((map) => ({ ...map, [key]: promo }));

        const now = Date.now();
        const isExpired = !promo.isActive || new Date(promo.endDate).getTime() < now || promo.usedCount >= promo.usageLimit;
        if (isExpired) {
          this.promoStatuses.update((map) => ({ ...map, [key]: 'expired' }));
          return;
        }

        this.promotionApi.calculate({
          promoCode: key,
          orderTotal: Math.max(promo.minOrderAmount || 0, 100000),
          customerId: String(customerId),
        }).subscribe({
          next: (calcRes) => {
            const status = calcRes.success && calcRes.data?.isValid ? 'unused' : 'used';
            this.promoStatuses.update((map) => ({ ...map, [key]: status }));
          },
          error: (err) => {
            const msg = String(err?.error?.message || '').toLowerCase();
            const status = msg.includes('đã sử dụng') ? 'used' : 'expired';
            this.promoStatuses.update((map) => ({ ...map, [key]: status }));
          },
        });
      },
    });
  }
}
