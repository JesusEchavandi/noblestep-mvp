import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { EcommerceAuthService } from '../services/ecommerce-auth.service';
import { environment } from '../../environments/environment';

export const interceptorAutenticacionEcommerce: HttpInterceptorFn = (req, next) => {
  if (req.headers.has('X-NobleStep-Guest-Order')) return next(req);
  const authService = inject(EcommerceAuthService);
  const token = authService.obtenerToken();
  const esReqEcommerce = req.url.startsWith(`${environment.apiUrl}/ecommerce/`);

  // Agregar token JWT si existe y es petición al ecommerce
  if (token && esReqEcommerce) {
    req = req.clone({
      setHeaders: { Authorization: `Bearer ${token}` }
    });
  }

  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      // Solo intentar refresh en rutas del ecommerce, excluyendo el propio refresh-token y login
      const esEndpointAuth = req.url.includes('/refresh-token') || req.url.includes('/login') ||
        req.url.includes('/register') || req.url.endsWith('/logout');

      if (error.status === 401 && esReqEcommerce && !esEndpointAuth) {
        const tokenRefresco = authService.obtenerClienteActual();

        if (tokenRefresco) {
          // Intentar renovar el JWT usando el refresh token
          return authService.refrescarToken().pipe(
            switchMap(respuesta => {
              // Reintentar la petición original con el nuevo token
              const reqReintento = req.clone({
                setHeaders: { Authorization: `Bearer ${respuesta.token}` }
              });
              return next(reqReintento);
            }),
            catchError(errorRefresco => {
              // Si el refresh falla, cerrar sesión
              if (errorRefresco.status === 401) authService.cerrarSesion(false);
              return throwError(() => errorRefresco);
            })
          );
        }

        // Sin refresh token disponible, cerrar sesión
        authService.cerrarSesion(false);
      }

      return throwError(() => error);
    })
  );
};
