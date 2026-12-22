import { Component, DestroyRef, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import { AuthService } from './core/services/auth.service';
import { CartService } from './core/services/cart.service';
import { ChatbotComponent } from './shared/components/chatbot/chatbot.component';
@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ChatbotComponent],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  /** Trang quét bằng camera điện thoại mở độc lập, không hiện navbar/chatbot. */
  readonly isPhoneScan = signal(this.router.url.startsWith('/phone-scan'));

  constructor(
    readonly auth: AuthService,
    readonly cart: CartService,
  ) {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => this.isPhoneScan.set(this.router.url.startsWith('/phone-scan')));
  }

  roleLabel(): string {
    switch (this.auth.userRole()) {
      case 'Admin': return 'Quản trị viên';
      case 'Cashier': return 'Thu ngân';
      case 'Stockkeeper': return 'Nhân viên kho';
      case 'Customer': return 'Khách hàng';
      default: return '';
    }
  }
}
