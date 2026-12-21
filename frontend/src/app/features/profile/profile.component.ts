import { Component, OnInit, computed, signal } from '@angular/core';
import { CommonModule, CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { CustomerApiDto, CustomerOrderApiDto } from '../../core/services/customer-api.service';
import {
  PointHistoryApiDto,
  ProfileApiService,
  computeTierProgress,
} from '../../core/services/profile-api.service';
import { UserInfo } from '../../core/models/auth.model';
import { AppIconComponent } from '../../shared/components/app-icon/app-icon.component';
import { BadgeComponent } from '../../shared/components/badge/badge.component';
import { LoadingComponent } from '../../shared/components/loading/loading.component';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';

const PHONE_REGEX = /^(\+84|0)[0-9]{8,10}$/;
const STRONG_PWD_REGEX = /(?=.*[A-Z])(?=.*[a-z])(?=.*\d).{8,}/;

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    CurrencyPipe,
    DatePipe,
    AppIconComponent,
    BadgeComponent,
    LoadingComponent,
    EmptyStateComponent,
  ],
  templateUrl: './profile.component.html',
  styleUrls: ['./profile.component.scss'],
})
export class ProfileComponent implements OnInit {
  readonly isCustomer = computed(() => this.auth.userRole() === 'Customer');
  readonly loading = signal(true);
  readonly loadError = signal('');
  readonly missingCustomerProfile = signal('');

  readonly authUser = signal<UserInfo | null>(null);
  readonly customerProfile = signal<CustomerApiDto | null>(null);
  readonly pointsHistory = signal<PointHistoryApiDto[]>([]);
  readonly recentOrders = signal<CustomerOrderApiDto[]>([]);

  readonly profileForm = signal({ fullName: '', phoneNumber: '', email: '', address: '' });
  readonly profileError = signal('');
  readonly savingProfile = signal(false);

  readonly pwdForm = signal({ oldPassword: '', newPassword: '', confirmPassword: '' });
  readonly pwdError = signal('');
  readonly savingPwd = signal(false);

  readonly initials = computed(() => {
    const name = this.authUser()?.fullName || this.auth.fullName() || 'U';
    return name
      .split(/\s+/)
      .filter(Boolean)
      .slice(-2)
      .map((w) => w[0]?.toUpperCase() ?? '')
      .join('');
  });

  readonly roleLabel = computed(() => {
    switch (this.auth.userRole()) {
      case 'Admin': return 'Quản trị viên';
      case 'Cashier': return 'Thu ngân';
      case 'Stockkeeper': return 'Thủ kho';
      case 'Customer': return 'Khách hàng';
      default: return this.auth.userRole();
    }
  });

  readonly tierProgress = computed(() =>
    computeTierProgress(this.customerProfile()?.totalSpent ?? 0),
  );

  constructor(
    readonly auth: AuthService,
    private readonly profileApi: ProfileApiService,
    private readonly toast: ToastService,
  ) {}

  ngOnInit(): void {
    this.loadProfile();
  }

  loadProfile(): void {
    this.loading.set(true);
    this.loadError.set('');
    this.missingCustomerProfile.set('');

    this.profileApi.getAuthMe().subscribe({
      next: (res) => {
        const user = res.data;
        if (user) {
          this.authUser.set(user);
          this.profileForm.set({
            fullName: user.fullName || '',
            phoneNumber: user.phoneNumber || '',
            email: user.email || '',
            address: '',
          });
        }
        if (this.isCustomer()) {
          this.loadCustomerData();
        } else {
          this.loading.set(false);
        }
      },
      error: (err) => {
        this.loading.set(false);
        this.loadError.set(this.extractError(err, 'Không thể tải thông tin hồ sơ.'));
      },
    });
  }

  private loadCustomerData(): void {
    this.profileApi.getCustomerMe().subscribe({
      next: (res) => {
        const c = res.data;
        if (c) {
          this.customerProfile.set(c);
          this.profileForm.set({
            fullName: c.fullName || '',
            phoneNumber: c.phoneNumber || '',
            email: c.email || this.authUser()?.email || '',
            address: c.address || '',
          });
          this.loadCustomerExtras();
        }
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);
        if (err?.status === 400) {
          this.missingCustomerProfile.set(
            err?.error?.message || 'Hồ sơ khách hàng chưa có số điện thoại, vui lòng bổ sung.',
          );
          return;
        }
        this.loadError.set(this.extractError(err, 'Không thể tải hồ sơ khách hàng.'));
      },
    });
  }

  private loadCustomerExtras(): void {
    this.profileApi.getMyPointsHistory(1, 10).subscribe({
      next: (res) => this.pointsHistory.set(res.data ?? []),
      error: () => this.pointsHistory.set([]),
    });
    this.profileApi.getMyOrders(1, 5).subscribe({
      next: (res) => this.recentOrders.set(res.data ?? []),
      error: () => this.recentOrders.set([]),
    });
  }

  updateProfileField<K extends keyof ReturnType<typeof this.profileForm>>(field: K, value: string): void {
    this.profileForm.update((f) => ({ ...f, [field]: value }));
  }

  updatePwdField<K extends keyof ReturnType<typeof this.pwdForm>>(field: K, value: string): void {
    this.pwdForm.update((f) => ({ ...f, [field]: value }));
  }

  resetProfileForm(): void {
    const c = this.customerProfile();
    const u = this.authUser();
    this.profileError.set('');
    this.profileForm.set({
      fullName: c?.fullName ?? u?.fullName ?? '',
      phoneNumber: c?.phoneNumber ?? u?.phoneNumber ?? '',
      email: c?.email ?? u?.email ?? '',
      address: c?.address ?? '',
    });
  }

  saveProfile(): void {
    this.profileError.set('');
    const f = this.profileForm();
    const fullName = f.fullName.trim();
    const phone = f.phoneNumber.trim();
    if (!fullName) {
      this.profileError.set('Họ tên không được để trống.');
      return;
    }
    if (!phone || !PHONE_REGEX.test(phone)) {
      this.profileError.set('Số điện thoại không đúng định dạng (ví dụ: 0901234567 hoặc +84901234567).');
      return;
    }

    this.savingProfile.set(true);
    if (this.isCustomer() && this.customerProfile()) {
      this.profileApi
        .updateCustomerMe({
          fullName,
          phoneNumber: phone,
          email: f.email.trim(),
          address: f.address.trim(),
        })
        .subscribe({
          next: (res) => {
            this.savingProfile.set(false);
            if (res.data) this.customerProfile.set(res.data);
            this.toast.show('Đã cập nhật hồ sơ khách hàng.', 'success');
          },
          error: (err) => {
            this.savingProfile.set(false);
            const msg = this.extractError(err, 'Không thể cập nhật hồ sơ.');
            this.profileError.set(msg);
            this.toast.show(msg, 'danger');
          },
        });
      return;
    }

    this.profileApi.updateAuthProfile({ fullName, phoneNumber: phone }).subscribe({
      next: (res) => {
        this.savingProfile.set(false);
        if (res.data) this.authUser.set(res.data);
        this.toast.show('Đã cập nhật thông tin tài khoản.', 'success');
      },
      error: (err) => {
        this.savingProfile.set(false);
        const msg = this.extractError(err, 'Không thể cập nhật thông tin tài khoản.');
        this.profileError.set(msg);
        this.toast.show(msg, 'danger');
      },
    });
  }

  savePassword(): void {
    this.pwdError.set('');
    const f = this.pwdForm();
    if (!f.oldPassword || !f.newPassword || !f.confirmPassword) {
      this.pwdError.set('Vui lòng điền đầy đủ thông tin mật khẩu.');
      return;
    }
    if (!STRONG_PWD_REGEX.test(f.newPassword)) {
      this.pwdError.set('Mật khẩu mới cần ít nhất 8 ký tự, gồm chữ hoa, chữ thường và chữ số.');
      return;
    }
    if (f.newPassword !== f.confirmPassword) {
      this.pwdError.set('Mật khẩu xác nhận không khớp.');
      return;
    }

    this.savingPwd.set(true);
    this.profileApi.changePassword(f).subscribe({
      next: () => {
        this.savingPwd.set(false);
        this.pwdForm.set({ oldPassword: '', newPassword: '', confirmPassword: '' });
        this.toast.show('Đổi mật khẩu thành công.', 'success');
      },
      error: (err) => {
        this.savingPwd.set(false);
        const msg = this.extractError(err, 'Không thể đổi mật khẩu.');
        this.pwdError.set(msg);
        this.toast.show(msg, 'danger');
      },
    });
  }

  private extractError(err: any, fallback: string): string {
    if (err?.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    if (err?.status === 403) return 'Bạn không có quyền thực hiện thao tác này.';
    return err?.error?.errors?.[0] || err?.error?.message || fallback;
  }
}
