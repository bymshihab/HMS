import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  return (await auth.restore()) || inject(Router).createUrlTree(['/login']);
};

/** The menu hides what a role cannot use; this stops them typing the URL. The API enforces the same rules. */
export const roleGuard = (...roles: string[]): CanActivateFn => () => {
  const auth = inject(AuthService);
  return auth.hasAnyRole(roles) || inject(Router).createUrlTree(['/']);
};
