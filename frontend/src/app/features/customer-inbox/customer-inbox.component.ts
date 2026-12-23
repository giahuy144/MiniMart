import { Component, OnInit, signal } from '@angular/core';
import { CommonModule, DatePipe } from '@angular/common';
import { RouterModule } from '@angular/router';
import {
  CustomerApiService,
  CustomerNotificationApiDto,
} from '../../core/services/customer-api.service';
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
  readonly loading = signal(false);
  readonly error = signal('');

  constructor(
    private readonly customerApi: CustomerApiService,
    private readonly toast: ToastService,
  ) {}

  ngOnInit(): void {
    this.loadNotifications();
  }

  loadNotifications(): void {
    if (environment.demoMode) {
      this.notifications.set([]);
      return;
    }

    this.loading.set(true);
    this.error.set('');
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
}
