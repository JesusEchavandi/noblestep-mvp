import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { SaleService } from '../services/sale.service';
import { Venta } from '../models/sale.model';

@Component({
    selector: 'app-sale-list',
    imports: [CommonModule, RouterLink],
    template: `
    <div class="container-fluid">
      @if (avisoOperacion) { <p role="alert" class="ns-error">{{ avisoOperacion }}</p> }
      <div class="d-flex justify-content-between align-items-center mb-4">
        <h2>Ventas</h2>
        <a routerLink="/sales/new" class="btn btn-primary">
          Nueva Venta
        </a>
      </div>

      <div class="card">
        <div class="card-body">
          @if (loading) {
            <div class="spinner-container">
              <div class="spinner-border text-primary" role="status">
                <span class="visually-hidden">Cargando...</span>
              </div>
            </div>
          }

          @if (!loading && ventas.length === 0) {
            <div class="text-center py-5 text-muted">
              <h5>No se encontraron ventas</h5>
              <p>Cree su primera venta para comenzar</p>
            </div>
          }

          @if (!loading && ventas.length > 0) {
            <div class="table-responsive">
              <table class="table table-hover">
                <thead>
                  <tr>
                    <th>Venta #</th>
                    <th>Fecha</th>
                    <th>Cliente</th>
                    <th class="text-end">Total</th>
                    <th>Método de Pago</th>
                    <th>Estado</th>
                    <th class="text-end actions-col">Acciones</th>
                  </tr>
                </thead>
                <tbody>
                  @for (venta of ventasPaginadas; track venta) {
                    <tr>
                      <td>{{ venta.id }}</td>
                      <td>{{ venta.fechaVenta | date:'short':'-0500' }}</td>
                      <td>{{ venta.nombreCliente }}</td>
                      <td class="text-end">{{ venta.total | currency }}</td>
                      <td>
                        <span class="payment-badge" [ngClass]="obtenerClaseBadgePago(venta.metodoPago)">
                          <i [ngClass]="obtenerIconoPago(venta.metodoPago)" class="me-1"></i>
                          {{ (venta.metodoPago | titlecase) || 'Sin registro' }}
                        </span>
                      </td>
                      <td>
                        <span class="badge bg-success">{{ venta.estado }}</span>
                      </td>
                      <td class="text-end actions-cell">
                        <div class="actions-wrap">
                          <button (click)="verDetalles(venta)" class="btn btn-sm btn-outline-primary">
                            Ver Detalles
                          </button>
                          <button (click)="verBoleta(venta.id)" class="btn btn-sm btn-outline-dark">
                            Ver Boleta
                          </button>
                          <button (click)="descargarBoleta(venta.id)" class="btn btn-sm btn-outline-success">
                            Descargar
                          </button>
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <!-- Paginación -->
          @if (totalPaginas > 1) {
            <div class="d-flex justify-content-between align-items-center mt-3">
              <small class="text-muted">
                {{ (paginaActual-1)*tamanoPagina+1 }}–{{ paginaActual*tamanoPagina > ventas.length ? ventas.length : paginaActual*tamanoPagina }} de {{ ventas.length }}
              </small>
              <ul class="pagination pagination-sm mb-0">
                <li class="page-item" [class.disabled]="paginaActual===1">
                  <button class="page-link" (click)="irAPagina(paginaActual-1)">‹</button>
                </li>
                @for (p of paginas; track p) {
                  <li class="page-item" [class.active]="p===paginaActual">
                    <button class="page-link" (click)="irAPagina(p)">{{ p }}</button>
                  </li>
                }
                <li class="page-item" [class.disabled]="paginaActual===totalPaginas">
                  <button class="page-link" (click)="irAPagina(paginaActual+1)">›</button>
                </li>
              </ul>
            </div>
          }
        </div>
      </div>

      <!-- Modal Detalles de Venta -->
      @if (ventaSeleccionada) {
        <div class="modal fade show d-block" style="background: rgba(0,0,0,0.5)">
          <div class="modal-dialog modal-lg">
            <div class="modal-content">
              <div class="modal-header">
                <h5 class="modal-title">Detalles de Venta #{{ ventaSeleccionada.id }}</h5>
                <button type="button" class="btn-close" (click)="cerrarDetalles()"></button>
              </div>
              <div class="modal-body">
                <div class="row mb-3">
                  <div class="col-md-6">
                    <strong>Cliente:</strong> {{ ventaSeleccionada.nombreCliente }}
                  </div>
                  <div class="col-md-6">
                    <strong>Fecha:</strong> {{ ventaSeleccionada.fechaVenta | date:'medium':'-0500' }}
                  </div>
                </div>
                <div class="row mb-3">
                  <div class="col-md-6">
                    <strong>Método de Pago:</strong>
                    <span class="payment-badge ms-2" [ngClass]="obtenerClaseBadgePago(ventaSeleccionada.metodoPago)">
                      <i [ngClass]="obtenerIconoPago(ventaSeleccionada.metodoPago)" class="me-1"></i>
                      {{ (ventaSeleccionada.metodoPago | titlecase) || 'Sin registro' }}
                    </span>
                  </div>
                  @if (ventaSeleccionada.idTransaccion) {
                    <div class="col-md-6">
                      <strong>ID de Transacción:</strong>
                      <code class="ms-2">{{ ventaSeleccionada.idTransaccion }}</code>
                    </div>
                  }
                </div>
                <h6 class="mb-3">Artículos:</h6>
                <table class="table table-sm">
                  <thead>
                    <tr>
                      <th>Producto</th>
                      <th class="text-end">Cantidad</th>
                      <th class="text-end">Precio Unitario</th>
                      <th class="text-end">Subtotal</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (detalle of ventaSeleccionada.detalles; track detalle) {
                      <tr>
                        <td>{{ detalle.nombreProducto }}</td>
                        <td class="text-end">{{ detalle.cantidad }}</td>
                        <td class="text-end">{{ detalle.precioUnitario | currency }}</td>
                        <td class="text-end">{{ detalle.subtotal | currency }}</td>
                      </tr>
                    }
                  </tbody>
                  <tfoot>
                    <tr>
                      <th colspan="3" class="text-end">Total:</th>
                      <th class="text-end">{{ ventaSeleccionada.total | currency }}</th>
                    </tr>
                  </tfoot>
                </table>
              </div>
              <div class="modal-footer">
                <button type="button" class="btn btn-secondary" (click)="cerrarDetalles()">
                  Cerrar
                </button>
              </div>
            </div>
          </div>
        </div>
      }

      <!-- Modal Boleta -->
      @if (mostrarModalBoleta) {
        <div class="modal fade show d-block" style="background: rgba(0,0,0,0.5)">
          <div class="modal-dialog modal-lg modal-dialog-centered">
            <div class="modal-content">
              <div class="modal-header">
                <h5 class="modal-title">Boleta de Venta #{{ boletaVentaId }}</h5>
                <button type="button" class="btn-close" (click)="cerrarBoleta()"></button>
              </div>
              <div class="modal-body">
                @if (cargandoBoleta) {
                  <div class="text-center py-4">
                    <div class="spinner-border text-primary" role="status"></div>
                    <p class="mt-2 mb-0 text-muted">Cargando boleta...</p>
                  </div>
                }
                @if (!cargandoBoleta && boletaError) {
                  <div class="alert alert-danger mb-0">
                    {{ boletaError }}
                  </div>
                }
                @if (!cargandoBoleta && !boletaError) {
                  <div class="border rounded p-3 boleta-preview">
                    <pre class="mb-0">{{ contenidoBoleta }}</pre>
                  </div>
                }
              </div>
              <div class="modal-footer">
                <button type="button" class="btn btn-outline-success" (click)="descargarBoletaActual()" [disabled]="!boletaBlob">
                  Descargar
                </button>
                <button type="button" class="btn btn-secondary" (click)="cerrarBoleta()">
                  Cerrar
                </button>
              </div>
            </div>
          </div>
        </div>
      }
    </div>
    `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    .payment-badge {
      display: inline-flex;
      align-items: center;
      padding: 0.375rem 0.75rem;
      border-radius: var(--radius-full);
      font-size: var(--font-size-sm);
      font-weight: var(--font-weight-medium);
      border: 1px solid;
    }

    .payment-badge.efectivo {
      background-color: rgba(153, 184, 152, 0.1);
      color: var(--color-success);
      border-color: var(--color-success);
    }

    .payment-badge.tarjeta {
      background-color: rgba(232, 74, 95, 0.1);
      color: var(--color-primary);
      border-color: var(--color-primary);
    }

    .payment-badge.yape {
      background-color: rgba(255, 132, 124, 0.1);
      color: var(--color-secondary);
      border-color: var(--color-secondary);
    }

    .payment-badge.transferencia {
      background-color: rgba(42, 54, 59, 0.1);
      color: var(--color-dark);
      border-color: var(--color-dark);
    }

    code {
      background-color: var(--color-gray-50);
      padding: 0.25rem 0.5rem;
      border-radius: var(--radius-sm);
      font-size: var(--font-size-sm);
      color: var(--color-dark);
    }

    .boleta-preview {
      max-height: 380px;
      overflow: auto;
      background: #fcfcfc;
    }

    .boleta-preview pre {
      white-space: pre-wrap;
      font-family: 'Courier New', monospace;
      font-size: 0.9rem;
    }

    .actions-col,
    .actions-cell {
      width: 1%;
      white-space: nowrap;
    }

    .actions-wrap {
      display: inline-flex;
      align-items: center;
      gap: 0.5rem;
      justify-content: flex-end;
      width: 100%;
    }
  `]
})
export class SaleListComponent implements OnInit {
  avisoOperacion = '';
  private saleService = inject(SaleService);

  ventas: Venta[] = [];
  ventasPaginadas: Venta[] = [];
  ventaSeleccionada: Venta | null = null;
  loading = true;

  // Boleta
  mostrarModalBoleta = false;
  cargandoBoleta = false;
  boletaError = '';
  contenidoBoleta = '';
  boletaBlob: Blob | null = null;
  boletaVentaId: number | null = null;

  // Paginación
  paginaActual = 1;
  tamanoPagina = 10;
  totalPaginas = 1;
  paginas: number[] = [];

  ngOnInit(): void {
    this.cargarVentas();
  }

  cargarVentas(): void {
    this.loading = true;
    this.saleService.obtenerVentas().subscribe({
      next: (datos) => {
        this.ventas = datos;
        this.actualizarPaginacion();
        this.loading = false;
      },
      error: (err: any) => {
        console.error('Error cargando ventas:', err);
        this.loading = false;
      }
    });
  }

  obtenerIconoPago(metodoPago: string | null): string {
    const iconos: { [key: string]: string } = {
      'efectivo': 'bi bi-cash-coin',
      'tarjeta': 'bi bi-credit-card',
      'yape': 'bi bi-phone',
      'transferencia': 'bi bi-bank'
    };
    return iconos[metodoPago?.toLowerCase() ?? ''] || 'bi bi-question-circle';
  }

  obtenerClaseBadgePago(metodoPago: string | null): string {
    const clases: { [key: string]: string } = {
      'efectivo': 'efectivo',
      'tarjeta': 'tarjeta',
      'yape': 'yape',
      'transferencia': 'transferencia'
    };
    return clases[metodoPago?.toLowerCase() ?? ''] || '';
  }

  actualizarPaginacion(): void {
    this.totalPaginas = Math.max(1, Math.ceil(this.ventas.length / this.tamanoPagina));
    if (this.paginaActual > this.totalPaginas) this.paginaActual = this.totalPaginas;
    const inicio = (this.paginaActual - 1) * this.tamanoPagina;
    this.ventasPaginadas = this.ventas.slice(inicio, inicio + this.tamanoPagina);
    this.paginas = Array.from({ length: this.totalPaginas }, (_, i) => i + 1);
  }

  irAPagina(pagina: number): void {
    if (pagina < 1 || pagina > this.totalPaginas) return;
    this.paginaActual = pagina;
    this.actualizarPaginacion();
  }

  verDetalles(venta: Venta): void {
    this.ventaSeleccionada = venta;
  }

  cerrarDetalles(): void {
    this.ventaSeleccionada = null;
  }

  verBoleta(ventaId: number): void {
    this.mostrarModalBoleta = true;
    this.cargandoBoleta = true;
    this.boletaError = '';
    this.contenidoBoleta = '';
    this.boletaBlob = null;
    this.boletaVentaId = ventaId;

    this.saleService.obtenerBoletaVenta(ventaId).subscribe({
      next: (blob) => {
        this.boletaBlob = blob;
        blob.text().then((texto) => {
          this.contenidoBoleta = texto;
          this.cargandoBoleta = false;
        });
      },
      error: () => {
        this.boletaError = 'No se pudo cargar la boleta de esta venta.';
        this.cargandoBoleta = false;
      }
    });
  }

  descargarBoleta(ventaId: number): void {
    this.saleService.descargarBoletaVenta(ventaId).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const anchor = document.createElement('a');
        anchor.href = url;
        anchor.download = `boleta-venta-${ventaId}.txt`;
        document.body.appendChild(anchor);
        anchor.click();
        anchor.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
      },
      error: () => {
        this.avisoOperacion = 'No se pudo descargar la constancia. Intenta nuevamente.';
      }
    });
  }

  descargarBoletaActual(): void {
    if (!this.boletaBlob || !this.boletaVentaId) return;

    const url = URL.createObjectURL(this.boletaBlob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = `boleta-venta-${this.boletaVentaId}.txt`;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  cerrarBoleta(): void {
    this.mostrarModalBoleta = false;
    this.cargandoBoleta = false;
    this.boletaError = '';
    this.contenidoBoleta = '';
    this.boletaBlob = null;
    this.boletaVentaId = null;
  }
}
