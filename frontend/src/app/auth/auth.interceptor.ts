import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from '../services/auth.service';
import { environment } from '../../environments/environment';
import { catchError, switchMap, throwError } from 'rxjs';

export const interceptorAutenticacion: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const token = authService.obtenerToken();

  if (token && req.url.startsWith(`${environment.apiUrl}/`)) {
    const clonedRequest = req.clone({
      setHeaders: {
        Authorization: `Bearer ${token}`
      }
    });
    return next(clonedRequest).pipe(catchError(error => {
      if (error.status !== 401 || req.url.includes('/auth/')) return throwError(() => error);
      return authService.refrescarToken().pipe(
        switchMap(session => next(req.clone({ setHeaders: { Authorization: `Bearer ${session.token}` } }))),
        catchError(refreshError => { if (refreshError.status === 401) authService.cerrarSesion(false); return throwError(() => refreshError); })
      );
    }));
  }

  return next(req);
};
