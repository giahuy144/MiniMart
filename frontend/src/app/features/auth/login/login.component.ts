import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, RouterModule, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AuthService, UNSUPPORTED_ROLE_MESSAGE } from '../../../core/services/auth.service';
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
    { role: 'Admin', label: 'Quản trị viên', email: 'admin@gmail.com' },
    { role: 'Cashier', label: 'Thu ngân', email: 'cashier@gmail.com' },
    { role: 'Stockkeeper', label: 'Nhân viên kho', email: 'stock@gmail.com' },
    { role: 'Customer', label: 'Khách hàng', email: 'customer@gmail.com' },
  ];
  form: LoginRequest = { email: '', password: '' };
  isLoading = signal(false);
  errorMsg = signal('');
  showPwd = signal(false);
  constructor(
    private auth: AuthService,
    private router: Router,
    private route: ActivatedRoute,
  ) {
    if (this.route.snapshot.queryParamMap.get('reason') === 'unsupported-role') {
      this.errorMsg.set(UNSUPPORTED_ROLE_MESSAGE);
    }
  }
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
        if (r.success && r.data) {
          if (!this.auth.isSupportedRole(r.data.role)) {
            this.auth.clearSession();
            this.errorMsg.set(UNSUPPORTED_ROLE_MESSAGE);
            return;
          }
          const rawReturn = this.route.snapshot.queryParamMap.get('returnUrl') || '';
          const safeReturn = rawReturn.startsWith('/') && !rawReturn.startsWith('//') ? rawReturn : '';
          this.router.navigateByUrl(safeReturn || this.auth.homePathForRole(r.data.role));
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

  // Đăng nhập nhanh bằng các tài khoản seed của AuthService.
  quickLogin(email: string): void {
    if (!this.isDev) return;
    this.form.email = email;
    this.form.password = '123456';
    this.onSubmit();
  }
}
