import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';
import { ToastService } from '../services/toast.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const toastService = inject(ToastService);
  const token = authService.getToken();

  const request = token
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req;

  return next(request).pipe(
    catchError((error) => {
      if (error?.status === 401) {
        authService.handleAuthError(error);
      } else if (error?.status === 403) {
        // Không đăng xuất khi bị 403; báo toast và trả lỗi về cho nơi gọi tự xử lý
        toastService.show('Bạn không có quyền thực hiện thao tác này', 'warning');
      }
      return throwError(() => error);
    }),
  );
};
