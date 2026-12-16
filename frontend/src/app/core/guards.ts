import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = async () => {
  // inject() only works before the first await, so take everything the guard needs up front.
  const auth = inject(AuthService);
  const router = inject(Router);
  return (await auth.restore()) || router.createUrlTree(['/login']);
};

/** The menu hides what a role cannot use; this stops them typing the URL. The API enforces the same rules. */
export const roleGuard = (...roles: string[]): CanActivateFn => () => {
  const auth = inject(AuthService);
  return auth.hasAnyRole(roles) || inject(Router).createUrlTree(['/']);
};
