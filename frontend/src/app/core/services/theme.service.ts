import { Injectable, signal } from '@angular/core';

export type BackofficeTheme = 'forest' | 'terracotta' | 'teal' | 'olive';

export interface ThemeOption {
  id: BackofficeTheme;
  name: string;
}

const THEME_STORAGE_KEY = 'minimart-theme';

/**
 * Quản lý theme màu sắc cho 3 giao diện nội bộ (Admin / Cashier / Stockkeeper).
 * Mặc định là `forest`, lưu vào localStorage['minimart-theme'].
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly themes: ThemeOption[] = [
    { id: 'forest', name: 'Xanh rừng' },
    { id: 'terracotta', name: 'Cam đất' },
    { id: 'teal', name: 'Xanh cổ vịt' },
    { id: 'olive', name: 'Nâu ô-liu' },
  ];

  readonly current = signal<BackofficeTheme>(this.loadTheme());

  setTheme(id: BackofficeTheme): void {
    this.current.set(id);
    try {
      localStorage.setItem(THEME_STORAGE_KEY, id);
    } catch {
      // Bỏ qua lỗi bộ nhớ trình duyệt
    }
  }

  private loadTheme(): BackofficeTheme {
    try {
      const saved = localStorage.getItem(THEME_STORAGE_KEY) as BackofficeTheme | null;
      if (saved && this.themes.some((t) => t.id === saved)) {
        return saved;
      }
    } catch {
      // Bỏ qua lỗi bộ nhớ trình duyệt
    }
    return 'forest';
  }
}
