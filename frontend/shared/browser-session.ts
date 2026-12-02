import { HttpBackend, HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable, catchError, finalize, firstValueFrom, from, map, of, shareReplay, tap } from 'rxjs';

/** Credentials and CSRF stay in memory; renewal is carried only by a host-only HttpOnly cookie. */
export class BrowserSession {
  private readonly http: HttpClient;
  private csrf?: string;
  private pending?: Observable<string>;
  constructor(backend: HttpBackend, private readonly url: string) { this.http = new HttpClient(backend); }

  private csrfToken(): Observable<string> {
    if (this.csrf) return of(this.csrf);
    if (!this.pending) this.pending = this.http.get<{ token: string }>(`${this.url}/session/csrf`, {
      withCredentials: true, headers: { 'X-NobleStep-Browser': '1' }
    }).pipe(map(result => result.token), tap(token => this.csrf = token),
      finalize(() => this.pending = undefined), shareReplay({ bufferSize: 1, refCount: false }));
    return this.pending;
  }

  post<T>(path: string, body: unknown): Observable<T> {
    const execute = async (): Promise<T> => {
      const csrf = await firstValueFrom(this.csrfToken());
      return firstValueFrom(this.http.post<T>(`${this.url}/${path}`, body, {
        withCredentials: true,
        headers: new HttpHeaders({ 'X-NobleStep-Browser': '1', 'X-NobleStep-CSRF': csrf })
      }));
    };
    // A browser-wide lock serializes rotation across same-origin tabs. No credential is
    // shared through localStorage, BroadcastChannel or window. Each waiter reads the
    // newest HttpOnly cookie only when its HTTP request actually starts.
    const run = async (): Promise<T> => {
      if (navigator.locks) return navigator.locks.request(`noblestep-session:${this.url}`, execute);
      if (path === 'refresh' || path === 'refresh-token')
        throw new Error('Este navegador no permite renovar la sesión entre pestañas. Inicia sesión nuevamente.');
      return execute();
    };
    // Defer starting until subscribed, as with HttpClient itself.
    return new Observable<T>(subscriber => {
      const subscription = from(run()).subscribe(subscriber);
      return () => subscription.unsubscribe();
    });
  }

  restore<T>(path: string): Observable<T | null> {
    return this.post<T>(path, {}).pipe(catchError(() => of(null)));
  }
}
