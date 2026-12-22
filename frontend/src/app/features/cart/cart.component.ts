import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { CartService } from '../../core/services/cart.service';
import { CatalogFacadeService } from '../../core/services/catalog-facade.service';
import { ToastService } from '../../core/services/toast.service';
import { AuthService } from '../../core/services/auth.service';
import { environment } from '../../../environments/environment';

@Component({
  selector: 'app-cart',
  standalone: true,
  imports: [CommonModule, RouterModule],
  templateUrl: './cart.component.html',
  styleUrl: './cart.component.scss',
})
export class CartComponent implements OnInit {
  constructor(
    readonly cart: CartService,
    readonly auth: AuthService,
    private readonly catalogFacade: CatalogFacadeService,
    private readonly toast: ToastService,
  ) {}

  ngOnInit(): void {
    if (!environment.demoMode && this.cart.items().length > 0) {
      this.catalogFacade.load(true, false).subscribe({
        next: (items) => {
          const msg = this.cart.reconcileWithCatalog(items, 'customer');
          if (msg) this.toast.show(msg, 'info');
        },
        error: () => {
          // Bỏ qua nếu không kiểm tra được tồn kho ngay lúc mở giỏ
        },
      });
    }
  }
}
