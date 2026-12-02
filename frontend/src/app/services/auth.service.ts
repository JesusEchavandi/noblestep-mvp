import { Injectable, inject } from '@angular/core';
import { HttpBackend } from '@angular/common/http';
import { BehaviorSubject, Observable, finalize, firstValueFrom, shareReplay, tap } from 'rxjs';
import { SolicitudInicioSesion, RespuestaInicioSesion } from '../models/user.model';
import { Router } from '@angular/router';
import { environment } from '../../environments/environment';
import { BrowserSession } from '../../../shared/browser-session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private router = inject(Router);
  private browser = new BrowserSession(inject(HttpBackend), `${environment.apiUrl}/auth`);
  private sujetoUsuarioActual = new BehaviorSubject<RespuestaInicioSesion | null>(null);
  public usuarioActual$ = this.sujetoUsuarioActual.asObservable();
  private pendiente?: Observable<RespuestaInicioSesion>;

  constructor() {
    localStorage.removeItem('currentUser');
    sessionStorage.removeItem('currentUser');
  }

  async restaurarSesion(): Promise<void> {
    const result = await firstValueFrom(this.browser.restore<RespuestaInicioSesion>('refresh'));
    this.sujetoUsuarioActual.next(result);
  }

  iniciarSesion(credenciales: SolicitudInicioSesion): Observable<RespuestaInicioSesion> {
    return this.browser.post<RespuestaInicioSesion>('login', credenciales).pipe(tap(result => this.sujetoUsuarioActual.next(result)));
  }

  refrescarToken(): Observable<RespuestaInicioSesion> {
    if (!this.pendiente) this.pendiente = this.browser.post<RespuestaInicioSesion>('refresh', {}).pipe(
      tap(result => this.sujetoUsuarioActual.next(result)),
      finalize(() => this.pendiente = undefined), shareReplay({ bufferSize: 1, refCount: false }));
    return this.pendiente;
  }

  cerrarSesion(revocar = true): void {
    this.sujetoUsuarioActual.next(null);
    this.router.navigate(['/login']);
    if (revocar) this.browser.post('session/logout', {}).subscribe({ error: () => console.warn('No se pudo revocar la sesión. Reintenta cerrar sesión cuando se restablezca la conexión.') });
  }

  obtenerToken(): string | null { return this.sujetoUsuarioActual.value?.token || null; }
  obtenerUsuarioActual(): RespuestaInicioSesion | null { return this.sujetoUsuarioActual.value; }
  estaAutenticado(): boolean {
    const user = this.sujetoUsuarioActual.value;
    return !!user && new Date(user.expiraEn) > new Date();
  }
  tieneRol(rol: string): boolean { return this.sujetoUsuarioActual.value?.rol === rol; }
}
