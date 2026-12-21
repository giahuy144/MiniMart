import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = (route, state) => {
  const auth   = inject(AuthService);
  const router = inject(Router);

  if (auth.isLoggedIn()) {
    if (!auth.isSupportedRole()) {
      auth.clearSession();
      return router.createUrlTree(['/login'], { queryParams: { reason: 'unsupported-role' } });
    }
    return true;
  }

  return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};

export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.isLoggedIn()) return true;
  if (!auth.isSupportedRole()) {
    auth.clearSession();
    return true;
  }
  return router.parseUrl(auth.homePathForRole());
};

export const homeRedirectGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (auth.isLoggedIn() && !auth.isSupportedRole()) {
    auth.clearSession();
    return router.createUrlTree(['/login'], { queryParams: { reason: 'unsupported-role' } });
  }
  return router.parseUrl(auth.homePathForRole());
};

export const roleGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.isSupportedRole()) {
    auth.clearSession();
    return router.createUrlTree(['/login'], { queryParams: { reason: 'unsupported-role' } });
  }
  const allowedRoles = route.data['roles'] as string[] | undefined;
  return !allowedRoles || allowedRoles.includes(auth.userRole())
    ? true
    : router.parseUrl(auth.homePathForRole());
};
