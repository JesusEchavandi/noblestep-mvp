import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, OnChanges, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { OrderService } from '../../services/order.service';

@Component({
  selector: 'app-payment-evidence',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (rechazado()) {
      <p>El comprobante fue rechazado.</p>
      @if (motivo(); as texto) { <p>Motivo del rechazo: {{ texto }}</p> }
    }
    <label [for]="'pago-' + pedidoId()">{{ rechazado() ? 'Nuevo comprobante' : 'Comprobante de pago' }}</label>
    <input #archivo [id]="'pago-' + pedidoId()" type="file" accept="image/jpeg,image/png"
      [disabled]="enviando()" (change)="seleccionar(archivo)">
    <small>JPEG o PNG, hasta 5 MB.</small>
    <button type="button" [disabled]="!seleccion() || enviando()" (click)="enviar()">
      {{ enviando() ? 'Enviando…' : 'Enviar comprobante' }}
    </button>
    @if (mensaje(); as texto) { <p role="status">{{ texto }}</p> }
  `,
  styles: [`
    :host { display: grid; gap: 0.65rem; margin: 1rem 0; }
    input { max-width: 100%; }
    button { justify-self: start; min-height: 2.5rem; padding: 0.4rem 0.8rem; }
  `]
})
export class PaymentEvidenceComponent implements OnChanges {
  private readonly pedidos = inject(OrderService);
  private readonly destroyRef = inject(DestroyRef);
  readonly pedidoId = input.required<number>();
  readonly accesoInvitado = input<string>();
  readonly rechazado = input(false);
  readonly enviado = output<void>();
  readonly seleccion = signal<File | null>(null);
  readonly enviando = signal(false);
  readonly mensaje = signal('');
  readonly motivo = signal('');

  ngOnChanges(): void {
    if (!this.rechazado()) return;
    this.pedidos.listarEvidencias(this.pedidoId(), this.accesoInvitado()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: evidencias => this.motivo.set(evidencias.find(e => e.estado === 'Rechazado')?.motivo ?? ''),
      error: () => this.mensaje.set('No se pudo cargar el motivo del rechazo.')
    });
  }

  seleccionar(inputArchivo: HTMLInputElement): void {
    const archivo = inputArchivo.files?.[0];
    this.seleccion.set(null);
    this.mensaje.set('');
    if (!archivo) return;
    if (!['image/jpeg', 'image/png'].includes(archivo.type) || archivo.size === 0 || archivo.size > 5 * 1024 * 1024) {
      inputArchivo.value = '';
      this.mensaje.set('Adjunta una imagen JPEG o PNG de hasta 5 MB.');
      return;
    }
    this.seleccion.set(archivo);
  }

  enviar(): void {
    const archivo = this.seleccion();
    if (!archivo || this.enviando()) return;
    this.mensaje.set('');
    this.enviando.set(true);
    this.pedidos.adjuntarEvidencia(this.pedidoId(), archivo, this.accesoInvitado()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.enviado.emit(),
      error: (error: HttpErrorResponse) => {
        this.enviando.set(false);
        this.mensaje.set(this.accesoInvitado() && error.status === 401
          ? 'El acceso privado venció. Cierra el seguimiento y solicita un nuevo enlace.'
          : error.error?.message ?? 'No se pudo enviar el comprobante. Inténtalo nuevamente.');
      }
    });
  }
}
