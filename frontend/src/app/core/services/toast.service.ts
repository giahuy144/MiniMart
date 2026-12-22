import { Injectable, signal } from '@angular/core';

export type ToastType = 'info' | 'success' | 'warning' | 'danger';

export interface ToastMessage {
  text: string;
  type: ToastType;
}

/**
 * Dịch vụ hiển thị thông báo nổi (toast) dùng chung cho các role nội bộ.
 */
@Injectable({ providedIn: 'root' })
export class ToastService {
  readonly current = signal<ToastMessage | null>(null);
  private timer?: ReturnType<typeof setTimeout>;

  show(text: string, type: ToastType = 'info', durationMs = 4500): void {
    this.current.set({ text, type });
    if (this.timer) {
      clearTimeout(this.timer);
    }
    this.timer = setTimeout(() => this.clear(), durationMs);
  }

  clear(): void {
    if (this.timer) {
      clearTimeout(this.timer);
      this.timer = undefined;
    }
    this.current.set(null);
  }
}
