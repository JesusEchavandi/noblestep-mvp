import { inject } from '@angular/core';
import { Router, CanActivateFn } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { EcommerceAuthService } from '../services/ecommerce-auth.service';

export const guardiaAutenticacionEcommerce: CanActivateFn = (route, state) => {
  const authService = inject(EcommerceAuthService);
  const router = inject(Router);

  if (authService.estaAutenticado()) {
    return true;
  }

  const login = router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  return authService.refrescarToken().pipe(map(() => true), catchError(() => of(login)));
};
