import { Component, input } from '@angular/core';
import { AppIconComponent } from '../app-icon/app-icon.component';

/**
 * Hiển thị trạng thái rỗng khi danh sách/bảng không có dữ liệu.
 */
@Component({
  selector: 'app-empty-state',
  standalone: true,
  imports: [AppIconComponent],
  styles: [
    `
      .empty {
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        padding: 48px 24px;
        text-align: center;
        color: var(--text-secondary);
        border: 1px dashed var(--border-strong);
        border-radius: 12px;
        background: var(--bg-surface);
      }
      .empty-icon {
        margin-bottom: 12px;
        color: var(--text-muted);
      }
      h3 {
        margin: 0;
        font-size: 16px;
        font-weight: 600;
        color: var(--text-primary);
      }
      p {
        margin: 8px 0 0;
        font-size: 14px;
      }
      .empty-actions {
        margin-top: 16px;
      }
    `,
  ],
  template: `
    <div class="empty">
      <app-icon class="empty-icon" [name]="icon()" [size]="36" />
      <h3>{{ title() }}</h3>
      @if (description()) {
        <p>{{ description() }}</p>
      }
      <div class="empty-actions">
        <ng-content />
      </div>
    </div>
  `,
})
export class EmptyStateComponent {
  readonly icon = input<string>('search');
  readonly title = input<string>('Không có dữ liệu');
  readonly description = input<string>('');
}
