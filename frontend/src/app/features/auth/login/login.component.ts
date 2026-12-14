import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../../../core/services/auth.service';
import { LoginRequest } from '../../../core/models/auth.model';
import { environment } from '../../../../environments/environment';
@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule],
  templateUrl: './login.component.html',
  styleUrls: ['./login.component.scss'],
})
export class LoginComponent {
  readonly isDev = !environment.production;
  readonly demoAccounts = [
    { role: 'PromotionManager', label: 'Quản lý khuyến mãi', email: 'promo@gmail.com', landingPath: '/promotions' },
    { role: 'Admin', label: 'Quản trị viên', email: 'admin@minimart.vn' },
    { role: 'Cashier', label: 'Thu ngân', email: 'cashier@minimart.vn' },
    { role: 'Stockkeeper', label: 'Nhân viên kho', email: 'stock@minimart.vn' },
    { role: 'Customer', label: 'Khách hàng', email: 'customer@minimart.vn' },
  ];
  form: LoginRequest = { email: '', password: '' };
  isLoading = signal(false);
  errorMsg = signal('');
  showPwd = signal(false);
  private quickLandingPath: string | null = null;
  constructor(
    private auth: AuthService,
    private router: Router,
  ) {}
  onSubmit(): void {
    this.errorMsg.set('');
    if (!this.form.email.trim() || !this.form.password.trim()) {
      this.errorMsg.set('Vui lòng nhập email và mật khẩu.');
      return;
    }
    this.isLoading.set(true);
    this.auth.login({ ...this.form, email: this.form.email.trim().toLowerCase() }).subscribe({
      next: (r) => {
        this.isLoading.set(false);
        if (r.success) {
          const landingPath = this.quickLandingPath ?? this.auth.homePathForRole(r.data?.role);
          this.quickLandingPath = null;
          this.router.navigateByUrl(landingPath);
        } else this.errorMsg.set(r.message || 'Đăng nhập thất bại.');
      },
      error: (e) => {
        this.isLoading.set(false);
        this.errorMsg.set(
          e?.error?.message ||
            'Không thể kết nối đến máy chủ. Vui lòng kiểm tra Backend đang chạy.',
        );
      },
    });
  }
  togglePwd(): void {
    this.showPwd.update((v) => !v);
  }

  // Đăng nhập nhanh cho môi trường dev (dùng tài khoản demo; khi nối backend thật cần seed các tài khoản này)
  quickLogin(email: string, landingPath?: string): void {
    if (!this.isDev) return;
    this.form.email = email;
    this.form.password = 'demo';
    this.quickLandingPath = landingPath ?? null;
    this.onSubmit();
  }
}
