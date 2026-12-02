import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, KeyValuePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { environment } from '../../environments/environment';

interface Solicitud {
  id: string;
  tipo: string;
  estado: 'Pendiente' | 'Resuelta';
  creadaUtc: string;
}

interface DetalleSolicitud extends Solicitud {
  datos: Record<string, string | number | boolean | null>;
  respuesta: string | null;
  notificaciones: { tipo: string; enviadaUtc: string | null; agotadaUtc: string | null }[];
}

@Component({
  selector: 'app-support',
  imports: [FormsModule, DatePipe, KeyValuePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Atención al cliente</h1>
    @if (error()) { <p class="alert alert-danger" role="alert">{{ error() }}</p> }
    <label for="support-state">Estado</label>
    <select id="support-state" class="form-select w-auto mb-3" [(ngModel)]="estado" (ngModelChange)="cargar(1)" [disabled]="ocupado()">
      <option value="">Todos</option>
      <option value="Pendiente">Pendientes</option>
      <option value="Resuelta">Resueltas</option>
    </select>
    <div class="table-responsive" tabindex="0" role="region" aria-label="Solicitudes de atención">
      <table class="table">
        <caption>Solicitudes de contacto, reclamos y quejas</caption>
        <thead><tr><th>Número</th><th>Tipo</th><th>Fecha</th><th>Estado</th><th>Acción</th></tr></thead>
        <tbody>
          @for (item of items(); track item.id) {
            <tr>
              <td>{{ item.id }}</td><td>{{ item.tipo }}</td>
              <td>{{ item.creadaUtc | date:'short':'-0500' }}</td><td>{{ item.estado }}</td>
              <td><button class="btn btn-outline-primary btn-sm" type="button" [disabled]="ocupado()" (click)="abrir(item.id)">Ver solicitud</button></td>
            </tr>
          } @empty {
            <tr><td colspan="5">{{ ocupado() ? 'Cargando…' : 'No hay solicitudes para este filtro.' }}</td></tr>
          }
        </tbody>
      </table>
    </div>
    <div class="d-flex gap-2 mb-3">
      <button class="btn btn-outline-secondary" type="button" [disabled]="pagina() === 1 || ocupado()" (click)="cargar(pagina() - 1)">Anterior</button>
      <button class="btn btn-outline-secondary" type="button" [disabled]="!haySiguiente() || ocupado()" (click)="cargar(pagina() + 1)">Siguiente</button>
    </div>
    @if (seleccionada(); as detalle) {
      <section class="card p-3">
        <h2>Solicitud {{ detalle.id }}</h2>
        <dl>
          @for (campo of detalle.datos | keyvalue; track campo.key) {
            @if (campo.value !== null && campo.value !== '') {
              <dt>{{ etiqueta(campo.key) }}</dt><dd style="white-space: pre-wrap; overflow-wrap: anywhere">{{ campo.value }}</dd>
            }
          }
        </dl>
        @if (detalle.estado === 'Pendiente') {
          <form (ngSubmit)="resolver(detalle.id)">
            <label for="support-response">Respuesta al cliente</label>
            <textarea id="support-response" class="form-control mb-2" name="respuesta" maxlength="2000" required [(ngModel)]="respuesta"></textarea>
            <button class="btn btn-primary" type="submit" [disabled]="ocupado() || !respuesta.trim()">Registrar respuesta</button>
          </form>
        } @else {
          <h3>Respuesta registrada</h3>
          <p style="white-space: pre-wrap; overflow-wrap: anywhere">{{ detalle.respuesta }}</p>
        }
        <ul class="my-2">
          @for (envio of detalle.notificaciones; track envio.tipo) {
            <li>{{ envio.tipo }}: {{ envio.enviadaUtc ? 'Enviado' : envio.agotadaUtc ? 'Intentos agotados' : 'En cola' }}</li>
          }
        </ul>
      </section>
    }
  `
})
export class SupportComponent {
  private readonly http = inject(HttpClient);
  private readonly api = `${environment.apiUrl}/admin/support`;
  readonly items = signal<Solicitud[]>([]);
  readonly seleccionada = signal<DetalleSolicitud | null>(null);
  readonly pagina = signal(1);
  readonly haySiguiente = signal(false);
  readonly ocupado = signal(false);
  readonly error = signal('');
  estado = '';
  respuesta = '';

  constructor() { this.cargar(1); }

  cargar(pagina: number) {
    this.seleccionada.set(null);
    this.ocupado.set(true);
    this.error.set('');
    const params: Record<string, string> = { page: String(pagina) };
    if (this.estado) params['estado'] = this.estado;
    this.http.get<{ items: Solicitud[]; hasNextPage: boolean }>(this.api, { params })
      .pipe(finalize(() => this.ocupado.set(false))).subscribe({
        next: resultado => {
          this.items.set(resultado.items);
          this.pagina.set(pagina);
          this.haySiguiente.set(resultado.hasNextPage);
        },
        error: () => this.error.set('No se pudo cargar la bandeja de atención.')
      });
  }

  abrir(id: string) {
    this.ocupado.set(true);
    this.error.set('');
    this.seleccionada.set(null);
    this.respuesta = '';
    this.http.get<DetalleSolicitud>(`${this.api}/${id}`)
      .pipe(finalize(() => this.ocupado.set(false))).subscribe({
        next: detalle => this.seleccionada.set(detalle),
        error: () => this.error.set('No se pudo consultar la solicitud.')
      });
  }

  resolver(id: string) {
    if (this.ocupado() || !this.respuesta.trim()) return;
    this.ocupado.set(true);
    this.error.set('');
    this.http.post(`${this.api}/${id}/resolve`, { respuesta: this.respuesta.trim() }).subscribe({
      next: () => this.cargar(this.pagina()),
      error: () => {
        this.ocupado.set(false);
        this.error.set('No se pudo registrar la respuesta. Refresca la solicitud e inténtalo nuevamente.');
      }
    });
  }

  etiqueta(campo: string) {
    const etiquetas: Record<string, string> = {
      tipoDocumento: 'Tipo de documento', numeroDocumento: 'Número de documento', nombres: 'Nombres',
      apellidos: 'Apellidos', nombre: 'Nombre', correo: 'Correo', telefono: 'Teléfono', direccion: 'Dirección',
      menorEdad: 'Menor de edad', apoderadoNombres: 'Nombre del apoderado', apoderadoCorreo: 'Correo del apoderado',
      tipoReclamacion: 'Tipo de reclamación', montoReclamado: 'Monto reclamado (S/)',
      descripcionProducto: 'Descripción del producto', detalleReclamacion: 'Detalle', pedidoAccion: 'Acción solicitada',
      aceptaTerminos: 'Aceptó la política de privacidad', mensaje: 'Mensaje'
    };
    return etiquetas[campo] ?? campo;
  }
}
