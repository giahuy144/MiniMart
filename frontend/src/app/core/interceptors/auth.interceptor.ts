import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';
import { ToastService } from '../services/toast.service';

const PUBLIC_PATHS = ['/products', '/cart'];

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const toastService = inject(ToastService);
  const router = inject(Router);
  const token = authService.getToken();

  const request = token
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req;

  return next(request).pipe(
    catchError((error) => {
      if (error?.status === 401) {
        const currentPath = (router.url || '').split('?')[0];
        const isPublic = PUBLIC_PATHS.some((p) => currentPath === p || currentPath.startsWith(`${p}/`));
        if (isPublic && token) {
          // Ở trang công khai: xoá phiên cũ, ở lại trang như guest và hiện toast tiếng Việt
          authService.clearSession();
          toastService.show('Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại', 'warning');
        } else {
          authService.handleAuthError(error);
        }
      } else if (error?.status === 403) {
        // Không đăng xuất khi bị 403; báo toast và trả lỗi về cho nơi gọi tự xử lý
        toastService.show('Bạn không có quyền thực hiện thao tác này', 'warning');
      }
      return throwError(() => error);
    }),
  );
};
