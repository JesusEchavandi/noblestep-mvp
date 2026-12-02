import { Injectable } from '@angular/core';
import { HttpClient, HttpBackend } from '@angular/common/http';
import { BehaviorSubject, Observable, tap, finalize, shareReplay, firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { Router } from '@angular/router';
import { BrowserSession } from '../../../../../shared/browser-session';

export interface ClienteEcommerce {
  id: number;
  correo: string;
  nombreCompleto: string;
  telefono?: string;
  numeroDocumento?: string;
  direccion?: string;
  ciudad?: string;
  distrito?: string;
  correoVerificado: boolean;
  creadoEn: Date;
}

export interface RespuestaAutenticacion {
  token: string;
  tokenRefresco: string;
  expiracionTokenRefresco: Date;
  cliente: ClienteEcommerce;
}

export interface DatosRegistro {
  correo: string;
  contrasena: string;
  nombreCompleto: string;
  telefono?: string;
}

export interface DatosInicioSesion {
  correo: string;
  contrasena: string;
}

export interface DatosActualizarPerfil {
  nombreCompleto: string;
  telefono?: string;
  numeroDocumento?: string;
  direccion?: string;
  ciudad?: string;
  distrito?: string;
}

export interface RespuestaTokenRecuperacion {
  message: string;
  expiraEnMinutos: number;
}

@Injectable({
  providedIn: 'root'
})
export class EcommerceAuthService {
  private apiUrl = `${environment.apiUrl}/ecommerce/auth`;
  private sujetoClienteActual = new BehaviorSubject<ClienteEcommerce | null>(null);
  public clienteActual$ = this.sujetoClienteActual.asObservable();

  private token: string | null = null;
  private refrescoPendiente?: Observable<RespuestaAutenticacion>;
  private browser: BrowserSession;

  constructor(private http: HttpClient, private router: Router, backend: HttpBackend) {
    this.browser = new BrowserSession(backend, this.apiUrl);
    for (const key of ['ecommerce_token', 'ecommerce_refresh_token', 'ecommerce_customer']) {
      localStorage.removeItem(key);
      sessionStorage.removeItem(key);
    }
  }

  async restaurarSesion(): Promise<void> {
    const result = await firstValueFrom(this.browser.restore<RespuestaAutenticacion>('refresh-token'));
    if (result) this.manejarRespuestaAuth(result);
  }

  registrar(datos: DatosRegistro): Observable<RespuestaAutenticacion> {
    return this.browser.post<RespuestaAutenticacion>('register', datos).pipe(
      tap(respuesta => this.manejarRespuestaAuth(respuesta))
    );
  }

  iniciarSesion(datos: DatosInicioSesion): Observable<RespuestaAutenticacion> {
    return this.browser.post<RespuestaAutenticacion>('login', datos).pipe(
      tap(respuesta => this.manejarRespuestaAuth(respuesta))
    );
  }

  cerrarSesion(revocar = true) {
    this.token = null;
    this.sujetoClienteActual.next(null);
    this.router.navigate(['/login']);
    if (revocar) this.browser.post('session/logout', {}).subscribe({ error: () => console.warn('No se pudo revocar la sesión. Reintenta cuando se restablezca la conexión.') });
  }

  refrescarToken(): Observable<RespuestaAutenticacion> {
    if (this.refrescoPendiente) return this.refrescoPendiente;
    this.refrescoPendiente = this.browser.post<RespuestaAutenticacion>('refresh-token', {}).pipe(
      tap(respuesta => this.manejarRespuestaAuth(respuesta)),
      finalize(() => this.refrescoPendiente = undefined),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    return this.refrescoPendiente;
  }

  generarTokenRecuperacion(correo: string): Observable<RespuestaTokenRecuperacion> {
    return this.http.post<RespuestaTokenRecuperacion>(`${this.apiUrl}/forgot-password`, { correo });
  }

  restablecerContrasena(token: string, nuevaContrasena: string): Observable<any> {
    return this.http.post(`${this.apiUrl}/reset-password`, { token, nuevaContrasena });
  }

  obtenerPerfil(): Observable<ClienteEcommerce> {
    return this.http.get<ClienteEcommerce>(`${this.apiUrl}/profile`).pipe(
      tap(cliente => {
        this.sujetoClienteActual.next(cliente);
      })
    );
  }

  actualizarPerfil(datos: DatosActualizarPerfil): Observable<ClienteEcommerce> {
    return this.http.put<ClienteEcommerce>(`${this.apiUrl}/profile`, datos).pipe(
      tap(cliente => {
        this.sujetoClienteActual.next(cliente);
      })
    );
  }

  private manejarRespuestaAuth(respuesta: RespuestaAutenticacion) {
    this.token = respuesta.token;
    this.sujetoClienteActual.next(respuesta.cliente);
  }

  obtenerToken(): string | null {
    return this.token;
  }

  estaAutenticado(): boolean {
    const token = this.obtenerToken();
    if (!token) return false;
    return !this.tokenExpirado(token);
  }

  /** Decodifica el payload JWT y verifica si ya expiró */
  private tokenExpirado(token: string): boolean {
    try {
      const encoded = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
      const payload = JSON.parse(atob(encoded));
      if (typeof payload.exp !== 'number') return true;
      return Date.now() >= payload.exp * 1000;
    } catch {
      return true;
    }
  }

  obtenerClienteActual(): ClienteEcommerce | null {
    return this.sujetoClienteActual.value;
  }
}
