import { Component, HostListener, input, output } from '@angular/core';
import { AppIconComponent } from '../app-icon/app-icon.component';

/**
 * Hộp thoại modal tái sử dụng, hỗ trợ phím ESC để đóng, click nền để đóng và in ấn.
 */
@Component({
  selector: 'app-modal',
  standalone: true,
  imports: [AppIconComponent],
  styles: [
    `
      .modal-backdrop {
        position: fixed;
        inset: 0;
        z-index: 90;
        display: flex;
        align-items: center;
        justify-content: center;
        padding: 16px;
        background: rgba(23, 41, 31, 0.42);
        backdrop-filter: blur(3px);
      }
      .modal-card {
        width: 100%;
        max-height: 88dvh;
        overflow-y: auto;
        border-radius: 16px;
        border: 1px solid var(--border-color);
        background: var(--bg-surface);
        color: var(--text-primary);
        box-shadow: 0 20px 50px rgba(23, 41, 31, 0.2);
      }
      .modal-header {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 12px;
        padding: 16px 24px;
        border-bottom: 1px solid var(--border-color);
      }
      .modal-title {
        margin: 0;
        font-size: 18px;
        font-weight: 600;
        color: var(--text-primary);
      }
      .modal-body {
        padding: 24px;
      }
      .close-btn {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 38px;
        height: 38px;
        border-radius: 8px;
        border: none;
        background: transparent;
        color: var(--text-secondary);
        cursor: pointer;
      }
      .close-btn:hover {
        background: var(--bg-subtle);
        color: var(--text-primary);
      }
      @media print {
        .modal-backdrop {
          position: static;
          padding: 0;
          background: transparent;
          backdrop-filter: none;
        }
        .modal-card {
          max-height: none;
          border: 0;
          box-shadow: none;
        }
        .modal-header {
          display: none;
        }
      }
    `,
  ],
  template: `
    @if (open()) {
      <div class="modal-backdrop" (click)="onBackdropClick($event)">
        <div
          class="modal-card"
          [style.max-width.px]="maxWidth()"
          role="dialog"
          aria-modal="true"
          [attr.aria-label]="title()"
        >
          <div class="modal-header">
            <h2 class="modal-title">{{ title() }}</h2>
            <button type="button" class="close-btn" (click)="closed.emit()" aria-label="Đóng hộp thoại">
              <app-icon name="close" [size]="18" />
            </button>
          </div>
          <div class="modal-body">
            <ng-content />
          </div>
        </div>
      </div>
    }
  `,
})
export class ModalComponent {
  readonly open = input<boolean>(false);
  readonly title = input<string>('');
  readonly maxWidth = input<number>(480);
  readonly closed = output<void>();

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.open()) {
      this.closed.emit();
    }
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.closed.emit();
    }
  }
}
