import { Component, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BackOrder, BackofficeDataService } from '../../core/services/backoffice-data.service';
import { AppIconComponent } from '../../shared/components/app-icon/app-icon.component';
import { BadgeComponent } from '../../shared/components/badge/badge.component';
import { ModalComponent } from '../../shared/components/modal/modal.component';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';

@Component({
  selector: 'app-backoffice-orders',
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
  templateUrl: './backoffice-orders.component.html',
  styleUrls: ['./backoffice-orders.component.scss'],
})
export class BackofficeOrdersComponent {
  readonly searchQuery = signal('');
  readonly paymentFilter = signal('all');
  readonly statusFilter = signal('all');
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly selectedOrder = signal<BackOrder | null>(null);

  readonly filteredOrders = computed(() => {
    const q = this.searchQuery().trim().toLocaleLowerCase('vi');
    const pay = this.paymentFilter();
    const st = this.statusFilter();
    return this.store.orders().filter((o) => {
      if (pay !== 'all' && o.paymentLabel !== pay) return false;
      if (st !== 'all' && o.status !== st) return false;
      if (!q) return true;
      return `${o.id} ${o.customer} ${o.paymentLabel}`.toLocaleLowerCase('vi').includes(q);
    });
  });

  readonly pagedOrders = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.filteredOrders().slice(start, start + this.pageSize);
  });

  constructor(readonly store: BackofficeDataService) {}

  money(n: number): string {
    return `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
  }

  onSearch(v: string): void {
    this.searchQuery.set(v);
    this.page.set(1);
  }

  clearFilters(): void {
    this.searchQuery.set('');
    this.paymentFilter.set('all');
    this.statusFilter.set('all');
    this.page.set(1);
  }

  printReceipt(): void {
    window.print();
  }
}
