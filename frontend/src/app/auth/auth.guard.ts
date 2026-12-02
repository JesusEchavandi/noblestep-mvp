import { inject } from '@angular/core';
import { Router, CanActivateFn } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { catchError, map, of } from 'rxjs';

export const guardiaAutenticacion: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.estaAutenticado()) {
    return true;
  }

  const login = router.createUrlTree(['/login']);
  if (!authService.obtenerUsuarioActual()) return login;
  return authService.refrescarToken().pipe(map(() => true), catchError(() => of(login)));
};

export const guardiaAdministrador: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.estaAutenticado()) {
    if (!auth.obtenerUsuarioActual()) return router.createUrlTree(['/login']);
    return auth.refrescarToken().pipe(
      map(() => auth.tieneRol('Administrador') || router.createUrlTree(['/sales'])),
      catchError(() => of(router.createUrlTree(['/login'])))
    );
  }
  return auth.tieneRol('Administrador') || router.createUrlTree(['/sales']);
};
