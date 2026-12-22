import { Component, input } from '@angular/core';

export type BadgeVariant = 'success' | 'warning' | 'danger' | 'info' | 'primary' | 'neutral';

/**
 * Badge trạng thái tái sử dụng theo bảng màu backoffice.
 */
@Component({
  selector: 'app-badge',
  standalone: true,
  styles: [
    `
      .badge {
        display: inline-flex;
        align-items: center;
        gap: 6px;
        padding: 5px 10px;
        border-radius: 6px;
        font-size: 12px;
        font-weight: 500;
        line-height: 1.2;
        white-space: nowrap;
      }
      .badge-success {
        color: var(--bo-success, #36754a);
        background: var(--bo-success-soft, #eaf3e9);
      }
      .badge-warning {
        color: var(--bo-warning, #95601c);
        background: var(--bo-warning-soft, #fff4db);
      }
      .badge-danger {
        color: var(--bo-danger, #b84343);
        background: var(--bo-danger-soft, #fcecec);
      }
      .badge-info {
        color: var(--bo-info, #306d97);
        background: var(--bo-info-soft, #eaf3fa);
      }
      .badge-primary {
        color: var(--color-primary);
        background: var(--color-primary-soft);
      }
      .badge-neutral {
        color: var(--text-secondary);
        background: var(--bg-subtle);
      }
    `,
  ],
  template: `<span class="badge" [class]="'badge badge-' + variant()"><ng-content /></span>`,
})
export class BadgeComponent {
  readonly variant = input<BadgeVariant>('success');
}
