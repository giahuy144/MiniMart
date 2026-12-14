import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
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
  constructor(
    readonly auth: AuthService,
    readonly cart: CartService,
  ) {}

  roleLabel(): string {
    switch (this.auth.userRole()) {
      case 'Admin': return 'Quản trị viên';
      case 'PromotionManager': return 'Quản lý khuyến mãi';
      case 'Cashier': return 'Thu ngân';
      case 'Stockkeeper': return 'Nhân viên kho';
      case 'Customer': return 'Khách hàng';
      default: return '';
    }
  }
}
