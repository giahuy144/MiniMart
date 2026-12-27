import { Component, computed, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { AuthService } from './core/services/auth.service';
import { CartService } from './core/services/cart.service';
import { ThemeService } from './core/services/theme.service';
import { ChatbotComponent } from './shared/components/chatbot/chatbot.component';
import { AppIconComponent } from './shared/components/app-icon/app-icon.component';
import { ModalComponent } from './shared/components/modal/modal.component';
import { ToastComponent } from './shared/components/toast/toast.component';

interface NavItem {
  path: string;
  label: string;
  icon: string;
  roles: string[];
  badge?: string;
}

interface LowStockAlert {
  name: string;
  quantity: number;
  unit: string;
}

const BACKOFFICE_ROLES = new Set(['Admin', 'Cashier', 'Stockkeeper']);
const SIDEBAR_KEY = 'minimart-sidebar-collapsed';

@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    ChatbotComponent,
    AppIconComponent,
    ModalComponent,
    ToastComponent,
  ],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  readonly currentUrl = signal<string>('/');
  readonly isPhoneScan = computed(() => this.currentUrl().startsWith('/phone-scan'));
  readonly sidebarCollapsed = signal<boolean>(this.loadSidebarState());
  readonly activeModal = signal<'' | 'help' | 'notifications'>('');
  readonly unreadInboxCount = signal<number>(0);

  // Chỉ hiển thị các mục đã có route/API thật theo quyết định đã duyệt.
  readonly navItems: NavItem[] = [
    { path: '/reports', label: 'Tổng quan', icon: 'grid', roles: ['Admin'] },
    { path: '/reports', label: 'Doanh thu của tôi', icon: 'chart', roles: ['Cashier'] },
    { path: '/pos', label: 'Bán hàng tại quầy', icon: 'cart', roles: ['Admin', 'Cashier'], badge: 'POS' },
    { path: '/products', label: 'Sản phẩm', icon: 'box', roles: ['Admin', 'Cashier'] },
    { path: '/inventory', label: 'Quản lý kho', icon: 'warehouse', roles: ['Admin', 'Stockkeeper'] },
    { path: '/promotions', label: 'Khuyến mãi', icon: 'tag', roles: ['Admin'] },
    { path: '/customers', label: 'Khách hàng', icon: 'users', roles: ['Admin', 'Cashier'] },
    { path: '/back-orders', label: 'Đơn hàng', icon: 'receipt', roles: ['Admin', 'Cashier'] },
  ];

  readonly isBackoffice = computed(
    () => this.auth.isLoggedIn() && BACKOFFICE_ROLES.has(this.auth.userRole()),
  );

  readonly visibleNav = computed(() =>
    this.navItems.filter((item) => item.roles.includes(this.auth.userRole())),
  );

  readonly pageTitle = computed(() => {
    const url = this.currentUrl().split('?')[0];
    if (url === '/profile' || url.startsWith('/profile/')) return 'Hồ sơ cá nhân';
    const match = this.visibleNav().find((item) => url === item.path || url.startsWith(`${item.path}/`));
    return match?.label ?? 'MiniMart';
  });

  readonly roleShortCode = computed(() => {
    switch (this.auth.userRole()) {
      case 'Admin':
        return 'AD';
      case 'Cashier':
        return 'TN';
      case 'Stockkeeper':
        return 'TK';
      default:
        return 'KH';
    }
  });

  constructor(
    readonly auth: AuthService,
    readonly cart: CartService,
    readonly theme: ThemeService,
    private router: Router,
  ) {
    this.currentUrl.set(this.router.url || '/');
    this.router.events
      .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd))
      .subscribe((e) => this.currentUrl.set(e.urlAfterRedirects));
  }

  roleLabel(): string {
    switch (this.auth.userRole()) {
      case 'Admin':
        return 'Quản trị viên';
      case 'Cashier':
        return 'Thu ngân';
      case 'Stockkeeper':
        return 'Thủ kho';
      case 'Customer':
        return 'Khách hàng';
      default:
        return '';
    }
  }

  toggleSidebar(): void {
    const next = !this.sidebarCollapsed();
    this.sidebarCollapsed.set(next);
    try {
      localStorage.setItem(SIDEBAR_KEY, next ? '1' : '0');
    } catch {
      // Bỏ qua lỗi bộ nhớ trình duyệt
    }
  }

  openModal(name: 'help' | 'notifications'): void {
    this.activeModal.set(name);
  }

  closeModal(): void {
    this.activeModal.set('');
  }

  lowStockAlerts(): LowStockAlert[] {
    try {
      const raw = localStorage.getItem('minimart_stock_items');
      if (raw) {
        const items = JSON.parse(raw) as Array<{ name: string; quantity: number; minimum: number; unit: string }>;
        return items
          .filter((item) => item.quantity <= item.minimum)
          .map((item) => ({ name: item.name, quantity: item.quantity, unit: item.unit }));
      }
    } catch {
      // Fallback sang danh sách mặc định bên dưới
    }
    return [
      { name: 'Nước khoáng thiên nhiên Lavie 500ml', quantity: 0, unit: 'chai' },
      { name: 'Sữa tươi tiệt trùng Vinamilk 100% 1L', quantity: 18, unit: 'hộp' },
      { name: 'Táo đỏ nhập khẩu', quantity: 12, unit: 'kg' },
    ];
  }

  private loadSidebarState(): boolean {
    try {
      return localStorage.getItem(SIDEBAR_KEY) === '1';
    } catch {
      return false;
    }
  }
}
