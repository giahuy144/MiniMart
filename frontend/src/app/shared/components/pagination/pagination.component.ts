import { Component, computed, input, output } from '@angular/core';
import { AppIconComponent } from '../app-icon/app-icon.component';

/**
 * Thanh phân trang đơn giản, tái sử dụng cho bảng và lưới sản phẩm.
 */
@Component({
  selector: 'app-pagination',
  standalone: true,
  imports: [AppIconComponent],
  styles: [
    `
      .pager {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 12px;
        font-size: 12px;
        color: var(--text-secondary);
      }
      .pager-controls {
        display: flex;
        align-items: center;
        gap: 4px;
      }
      .pager-btn {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 32px;
        height: 32px;
        border-radius: 6px;
        border: 1px solid transparent;
        background: transparent;
        color: var(--text-secondary);
        font-size: 12px;
        font-weight: 500;
        cursor: pointer;
      }
      .pager-btn:hover:not(:disabled) {
        background: var(--bg-subtle);
        color: var(--color-primary);
      }
      .pager-btn.active {
        background: var(--color-primary);
        color: #ffffff;
      }
      .pager-btn:disabled {
        opacity: 0.4;
        cursor: not-allowed;
      }
      .rotate-180 {
        transform: rotate(180deg);
      }
    `,
  ],
  template: `
    <div class="pager">
      <span>Hiển thị {{ startItem() }}–{{ endItem() }} trên {{ total() }} mục</span>
      <div class="pager-controls">
        <button
          type="button"
          class="pager-btn"
          [disabled]="page() <= 1"
          (click)="pageChange.emit(page() - 1)"
          aria-label="Trang trước"
        >
          <app-icon class="rotate-180" name="chevron" [size]="14" />
        </button>
        @for (p of pages(); track p) {
          <button
            type="button"
            class="pager-btn"
            [class.active]="p === page()"
            (click)="pageChange.emit(p)"
          >
            {{ p }}
          </button>
        }
        <button
          type="button"
          class="pager-btn"
          [disabled]="page() >= totalPages()"
          (click)="pageChange.emit(page() + 1)"
          aria-label="Trang sau"
        >
          <app-icon name="chevron" [size]="14" />
        </button>
      </div>
    </div>
  `,
})
export class PaginationComponent {
  readonly total = input<number>(0);
  readonly page = input<number>(1);
  readonly pageSize = input<number>(12);
  readonly pageChange = output<number>();

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));
  readonly startItem = computed(() => (this.total() === 0 ? 0 : (this.page() - 1) * this.pageSize() + 1));
  readonly endItem = computed(() => Math.min(this.total(), this.page() * this.pageSize()));
  readonly pages = computed(() => {
    const count = this.totalPages();
    const current = this.page();
    const start = Math.max(1, current - 2);
    const end = Math.min(count, start + 4);
    const list: number[] = [];
    for (let i = start; i <= end; i++) list.push(i);
    return list;
  });
}
