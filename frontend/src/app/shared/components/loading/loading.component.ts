import { Component, input } from '@angular/core';

/**
 * Trạng thái đang tải (spinner) dùng chung.
 */
@Component({
  selector: 'app-loading',
  standalone: true,
  styles: [
    `
      .loading-wrap {
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        gap: 12px;
        padding: 32px 16px;
        color: var(--text-secondary);
        font-size: 13px;
      }
      .spinner {
        width: 28px;
        height: 28px;
        border: 3px solid var(--border-color);
        border-top-color: var(--color-primary);
        border-radius: 50%;
        animation: spin 0.7s linear infinite;
      }
      @keyframes spin {
        to {
          transform: rotate(360deg);
        }
      }
    `,
  ],
  template: `
    <div class="loading-wrap" role="status" aria-live="polite">
      <span class="spinner" aria-hidden="true"></span>
      @if (label()) {
        <span>{{ label() }}</span>
      }
    </div>
  `,
})
export class LoadingComponent {
  readonly label = input<string>('Đang tải dữ liệu...');
}
