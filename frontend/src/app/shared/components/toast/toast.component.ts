import { Component } from '@angular/core';
import { ToastService } from '../../../core/services/toast.service';
import { AppIconComponent } from '../app-icon/app-icon.component';

/**
 * Thanh thông báo nổi (toast) đọc trạng thái từ ToastService.
 */
@Component({
  selector: 'app-toast',
  standalone: true,
  imports: [AppIconComponent],
  styles: [
    `
      .toast {
        position: fixed;
        bottom: 24px;
        left: 50%;
        z-index: 120;
        transform: translateX(-50%);
        display: flex;
        align-items: center;
        gap: 12px;
        max-width: 90vw;
        padding: 12px 16px 12px 20px;
        border-radius: 12px;
        background: var(--text-primary, #202a24);
        color: var(--bg-surface, #ffffff);
        font-size: 14px;
        box-shadow: 0 12px 32px rgba(0, 0, 0, 0.22);
      }
      .toast-success {
        background: #234f33;
      }
      .toast-warning {
        background: #95601c;
      }
      .toast-danger {
        background: #991b1b;
      }
      .toast-close {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 32px;
        height: 32px;
        border: none;
        border-radius: 8px;
        background: transparent;
        color: inherit;
        opacity: 0.85;
        cursor: pointer;
      }
      .toast-close:hover {
        opacity: 1;
        background: rgba(255, 255, 255, 0.14);
      }
    `,
  ],
  template: `
    @if (toast.current(); as msg) {
      <div class="toast" [class]="'toast toast-' + msg.type" role="status" aria-live="polite">
        <span>{{ msg.text }}</span>
        <button type="button" class="toast-close" (click)="toast.clear()" aria-label="Đóng thông báo">
          <app-icon name="close" [size]="16" />
        </button>
      </div>
    }
  `,
})
export class ToastComponent {
  constructor(readonly toast: ToastService) {}
}
