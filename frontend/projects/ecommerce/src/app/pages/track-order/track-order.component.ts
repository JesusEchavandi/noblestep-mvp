import { CurrencyPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, ChangeDetectionStrategy, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, fromEvent, merge, Subject, switchMap, tap, timer } from 'rxjs';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { environment } from '../../../environments/environment';
import { PaymentEvidenceComponent } from '../account/payment-evidence.component';

interface ResumenInvitado {
  numeroPedido: string;
  estadoPedido: string;
  estadoPago: string;
  total: number;
  pedidoId: number;
  acceso: string;
  permiteComprobante: boolean;
}

@Component({
  imports: [FormsModule, CurrencyPipe, PaymentEvidenceComponent],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <main aria-labelledby="titulo-seguimiento" style="max-width: 38rem; margin: 3rem auto; padding: 1rem">
      <h1 id="titulo-seguimiento">Consultar pedido como invitado</h1>
      @if (resumen; as pedido) {
        <p>Pedido {{ pedido.numeroPedido }}</p>
        <p>Estado del pedido: {{ pedido.estadoPedido }}</p>
        <p>Estado del pago: {{ pedido.estadoPago === 'EnRevision' ? 'En revisión' : pedido.estadoPago }}</p>
        <p>Total: {{ pedido.total | currency:'PEN' }}</p>
        <button type="button" (click)="actualizarEstado()">Actualizar estado</button>
        @if (pedido.permiteComprobante) {
          <app-payment-evidence [pedidoId]="pedido.pedidoId" [accesoInvitado]="pedido.acceso"
            [rechazado]="pedido.estadoPago === 'Rechazado'" (enviado)="comprobanteEnviado(pedido)" />
        }
        <button type="button" (click)="cerrarSeguimiento()">Cerrar seguimiento</button>
      } @else {
        <form (ngSubmit)="solicitar()">
          <label for="numero-pedido">Número del pedido</label>
          <input id="numero-pedido" name="numero" [(ngModel)]="numero" required maxlength="50">
          <label for="correo-pedido">Correo usado en la compra</label>
          <input id="correo-pedido" type="email" name="correo" [(ngModel)]="correo" required maxlength="254">
          <button type="submit" [disabled]="cargando || !numero.trim() || !correo.trim()">Solicitar enlace</button>
        </form>
      }
      @if (mensaje) { <p role="status">{{ mensaje }}</p> }
    </main>
  `
})
export class TrackOrderComponent {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiUrl + '/ecommerce/guest-orders';
  private readonly destroyRef = inject(DestroyRef);
  private readonly consultarEstado = new Subject<void>();
  numero = '';
  correo = '';
  mensaje = '';
  cargando = false;
  resumen?: ResumenInvitado;

  constructor() {
    merge(timer(15000, 15000), fromEvent(window, 'focus'), this.consultarEstado).pipe(
      switchMap(() => {
        const pedido = this.resumen;
        if (!pedido) return EMPTY;
        return this.http.get<Omit<ResumenInvitado, 'acceso' | 'pedidoId'>>(`${this.api}/${pedido.pedidoId}/status`, {
          headers: { 'X-NobleStep-Guest-Order': pedido.acceso }
        }).pipe(
          catchError(error => {
            if (error.status === 401 || error.status === 404) {
              this.cerrarSeguimiento();
              this.mensaje = 'El acceso privado venció. Solicita un nuevo enlace.';
            } else this.mensaje = 'No se pudo actualizar el estado. Inténtalo nuevamente.';
            return EMPTY;
          }),
          // Al cerrar el seguimiento se descarta también la respuesta que estaba en curso.
          tap(respuesta => {
            if (this.resumen === pedido) Object.assign(pedido, respuesta);
          })
        );
      }),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe();
    const ruta = inject(ActivatedRoute).snapshot;
    this.numero = ruta.queryParamMap.get('pedido') ?? '';
    const token = ruta.fragment;
    if (!token || !/^[A-F0-9]{64}$/.test(token)) return;
    history.replaceState(history.state, '', location.pathname + location.search);
    this.cargando = true;
    this.http.post<ResumenInvitado>(this.api + '/redeem', { token }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: pedido => { this.resumen = pedido; this.cargando = false; },
      error: () => {
        this.mensaje = 'El enlace ya no está disponible. Solicita otro.';
        this.cargando = false;
      }
    });
  }

  actualizarEstado(): void { this.consultarEstado.next(); }

  solicitar(): void {
    if (this.cargando) return;
    this.cargando = true;
    this.mensaje = '';
    this.http.post<{message: string}>(this.api + '/request', {
      numeroPedido: this.numero.trim(), correo: this.correo.trim()
    }).subscribe({
      next: respuesta => { this.mensaje = respuesta.message; this.cargando = false; },
      error: () => { this.mensaje = 'No se pudo solicitar el enlace. Inténtalo más tarde.'; this.cargando = false; }
    });
  }

  comprobanteEnviado(pedido: ResumenInvitado): void {
    pedido.estadoPago = 'EnRevision';
    pedido.permiteComprobante = false;
    this.mensaje = 'Comprobante enviado para revisión.';
  }

  cerrarSeguimiento(): void {
    this.numero = this.resumen?.numeroPedido ?? '';
    this.resumen = undefined;
    this.consultarEstado.next();
    this.mensaje = '';
  }
}
