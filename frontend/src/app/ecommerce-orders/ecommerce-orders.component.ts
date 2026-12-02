import { RefundEvidenceDialogComponent } from './refund-evidence-dialog.component';
import { FocusDialogDirective } from '../../../shared/focus-dialog.directive';
import { Component, OnInit, ChangeDetectionStrategy, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, fromEvent, merge, Subject, switchMap, timer } from 'rxjs';

import { ActionDialogComponent, ConfiguracionDialogo } from '../../../shared/action-dialog.component';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../environments/environment';

interface Pedido {
  id: number;
  numeroPedido: string;
  nombreCompletoCliente: string;
  correoCliente: string;
  telefonoCliente: string;
  direccionCliente: string;
  ciudadCliente: string;
  distritoCliente: string;
  referenciaCliente?: string;
  subtotal: number;
  costoEnvio: number;
  total: number;
  metodoPago: string;
  estadoPago: string;
  estadoPedido: string;
  urlComprobantePago?: string;
  notasAdmin?: string;
  tipoComprobante: string;
  nombreEmpresa?: string;
  rucEmpresa?: string;
  fechaPedido: Date;
  fechaEntrega?: Date;
  despachoProgramadoUtc?: string;
  alertaPagoSinPreparar?: boolean;
  items: DetallePedido[];
}

interface ZonaEnvio {
  id: number;
  codigoDistrito: string;
  ciudad: string;
  distrito: string;
  tarifa: number;
  contraentrega: boolean;
  activa: boolean;
}

interface DocumentoFiscal {
  id: number;
  tipo: string;
  serie: string;
  numero: string;
}

interface DetallePedido {
  id: number;
  productoId: number;
  nombreProducto: string;
  codigoProducto: string;
  tallaProducto?: string;
  cantidad: number;
  precioUnitario: number;
  subtotal: number;
}

@Component({
    selector: 'app-ecommerce-orders',
    imports: [RefundEvidenceDialogComponent, FormsModule, ActionDialogComponent, FocusDialogDirective],
    template: `
    @if (reembolsoPedido; as p) {
      <app-refund-evidence-dialog [pedidoId]="p.id" [numero]="p.numeroPedido" [total]="p.total"
        (cerrado)="reembolsoPedido = null" (completado)="reembolsoPedido = null; mensajeOperacion = 'Reembolso registrado.'; cargarPedidos()" />
    }

    <section aria-label="Notificaciones de pedidos">
      <button type="button" (click)="cargarAvisos()">Consultar notificaciones pendientes</button>
      @if (errorAvisos) { <p role="alert">{{ errorAvisos }}</p> }
      @for (aviso of avisos; track aviso.id) {
        <p>{{ aviso.numeroPedido }} · {{ aviso.tipo }} · Intentos: {{ aviso.intentos }}
          @if (aviso.agotadaUtc) { <button type="button" [disabled]="reintentandoAviso" (click)="reintentarAviso(aviso.id)">Reintentar aviso agotado</button> }
        </p>
      }
    </section>

    <div class="orders-container">
      @if (mensajeOperacion) { <p role="status" class="ns-panel">{{ mensajeOperacion }}</p> }
      @if (dialogo; as configuracion) { <ns-action-dialog [configuracion]="configuracion" [procesando]="procesandoAccion" [error]="errorAccion" (confirmado)="confirmarAccion($event)" (cerrado)="cerrarAccion()" /> }
      <div class="page-header">
        <h1>Pedidos del E-commerce</h1>
        <p>Administración de todos los pedidos realizados en la tienda online</p>
      </div>

      <details>
        <summary>Zonas de envío</summary>
        <form ngNativeValidate (ngSubmit)="guardarZona()">
          <label>Código de distrito <input name="codigo" [(ngModel)]="zona.codigoDistrito" required pattern="[0-9]{6}"></label>
          <label>Ciudad <input name="ciudad" [(ngModel)]="zona.ciudad" required maxlength="80"></label>
          <label>Distrito <input name="distrito" [(ngModel)]="zona.distrito" required maxlength="80"></label>
          <label>Tarifa (S/) <input name="tarifa" type="number" [(ngModel)]="zona.tarifa" min="0" step="0.01" required></label>
          <label><input name="contraentrega" type="checkbox" [(ngModel)]="zona.contraentrega"> Contraentrega</label>
          <label><input name="activa" type="checkbox" [(ngModel)]="zona.activa"> Activa</label>
          <button type="submit">Guardar zona</button>
        </form>
        <button type="button" (click)="cargarZonas()">Consultar zonas</button>
        @for (destino of zonas; track destino.id) {
          <button type="button" (click)="zona = { ...destino }">
            {{ destino.distrito }} · {{ destino.codigoDistrito }} · {{ formatearPrecio(destino.tarifa) }}
          </button>
        }
      </details>

      <div class="filters">
        <div class="filter-group">
          <label for="filtro-pedido">Estado del pedido</label>
          <select id="filtro-pedido" [(ngModel)]="filtroEstado" (change)="cargarPedidos()">
            <option value="">Todos</option>
            <option value="Pendiente">Pendiente</option>
            <option value="Confirmado">Confirmado</option><option value="EnPreparacion">En preparación</option><option value="EnProceso">Preparación histórica</option>
            <option value="Enviado">Enviado</option>
            <option value="Entregado">Entregado</option>
            <option value="Cancelado">Cancelado</option>
            <option value="Vencido">Vencido</option>
            <option value="IncidenciaEntrega">Incidencia de entrega</option>
            <option value="Devuelto">Devuelto</option>
          </select>
        </div>

        <div class="filter-group">
          <label for="filtro-pago">Estado del pago</label>
          <select id="filtro-pago" [(ngModel)]="filtroEstadoPago" (change)="cargarPedidos()">
            <option value="">Todos</option>
            <option value="Pendiente">Pendiente</option>
            <option value="Pagado">Pagado</option>
            <option value="EnRevision">En revisión</option><option value="Rechazado">Rechazado</option><option value="ReembolsoPendiente">Reembolso pendiente</option><option value="Reembolsado">Reembolsado</option>
          </select>
        </div>

        <div class="stats">
          <div class="metric-card card-orders">
            <div class="metric-icon">
              <i class="bi bi-box-seam"></i>
            </div>
            <div class="metric-content">
              <h6>Total Pedidos</h6>
              <h3>{{ totalPedidos }}</h3>
              <p class="mb-0">
                <i class="bi bi-cart-check"></i> Pedidos registrados
              </p>
            </div>
          </div>
          <div class="metric-card card-revenue">
            <div class="metric-icon">
              <i class="bi bi-cash-coin"></i>
            </div>
            <div class="metric-content">
              <h6>Importe listado</h6>
              <h3>{{ formatearPrecio(obtenerTotalVentas()) }}</h3>
              <p class="mb-0">
                <i class="bi bi-graph-up"></i> Importe de pedidos mostrados
              </p>
            </div>
          </div>
        </div>
      </div>

      @if (cargando) {
        <div class="loading">Cargando pedidos...</div>
      }

      @if (!cargando && pedidos.length === 0) {
        <div class="empty-state">
          <p>No hay pedidos para mostrar</p>
        </div>
      }

      @if (!cargando && pedidos.length > 0) {
        <div class="orders-table">
          <table>
            <thead>
              <tr>
                <th>Nº Pedido</th>
                <th>Cliente</th>
                <th>Fecha</th>
                <th>Total</th>
                <th>Pago</th>
                <th>Estado</th>
                <th>Acciones</th>
              </tr>
            </thead>
            <tbody>
              @for (pedido of pedidosPaginados; track pedido.id) {
                <tr>
                  <td>
                    <strong>{{ pedido.numeroPedido }}</strong>
                    @if (pedido.alertaPagoSinPreparar) { <p role="status">Pago recibido hace más de 48 h: preparar pedido.</p> }
                  </td>
                  <td>
                    <div class="customer-info">
                      <strong>{{ pedido.nombreCompletoCliente }}</strong>
                      <small>{{ pedido.correoCliente }}</small>
                      <small>{{ pedido.telefonoCliente }}</small>
                    </div>
                  </td>
                  <td>{{ formatearFecha(pedido.fechaPedido) }}</td>
                  <td><strong>{{ formatearPrecio(pedido.total) }}</strong></td>
                  <td>
                    <span class="badge" [class.badge-pending]="pedido.estadoPago === 'Pendiente' || pedido.estadoPago === 'EnRevision' || pedido.estadoPago === 'ReembolsoPendiente'"
                      [class.badge-success]="pedido.estadoPago === 'Pagado'"
                      [class.badge-danger]="pedido.estadoPago === 'Fallido' || pedido.estadoPago === 'Rechazado'">
                      {{ obtenerTextoEstadoPago(pedido.estadoPago) }}
                    </span>
                  </td>
                  <td>
                    <select
                      [value]="pedido.estadoPedido"
                      (change)="actualizarEstadoPedido(pedido, $event)"
                      class="status-select" [attr.aria-label]="'Estado del pedido ' + pedido.numeroPedido" [disabled]="procesandoAccion">
                      @for (estado of estadosPermitidos(pedido); track estado) { <option [value]="estado">{{ estado === 'EnProceso' ? 'En Proceso' : estado }}</option> }
                    </select>
                  </td>
                  <td>
                    <div class="actions">
                      <button (click)="verPedido(pedido)" class="btn-action btn-view" title="Ver Detalles" aria-label="Ver Detalles">
                        <i class="bi bi-eye-fill"></i>
                      </button>
                      @if (pedido.estadoPago === 'EnRevision' || (pedido.metodoPago === 'efectivo' && pedido.estadoPedido === 'Enviado' && pedido.estadoPago === 'Pendiente')) {
                        <button (click)="actualizarEstadoPago(pedido)" class="btn-action btn-payment" title="Registrar cobro" aria-label="Registrar cobro">
                          <i class="bi bi-credit-card-2-front-fill"></i>
                        </button>
                      }
                      @if (pedido.estadoPago === 'EnRevision') {
                        <button (click)="descargarEvidencia(pedido)" class="btn-action btn-view" title="Descargar comprobante" aria-label="Descargar comprobante">
                          <i class="bi bi-image"></i>
                        </button>
                        <button (click)="rechazarPago(pedido)" class="btn-action btn-view" title="Rechazar comprobante" aria-label="Rechazar comprobante">
                          <i class="bi bi-x-circle"></i>
                        </button>
                      }
                      @if ((pedido.estadoPago === 'Pagado' || pedido.estadoPago === 'ReembolsoPendiente') && (pedido.estadoPedido === 'Cancelado' || pedido.estadoPedido === 'Devuelto')) {
                        <button (click)="registrarReembolso(pedido)" class="btn-action btn-payment" title="Registrar reembolso" aria-label="Registrar reembolso">
                          <i class="bi bi-arrow-return-left"></i>
                        </button>
                      }
                      <button (click)="verBoleta(pedido)" class="btn-action btn-receipt" title="Ver constancia de pedido" aria-label="Ver constancia de pedido">
                        <i class="bi bi-receipt-cutoff"></i>
                      </button>
                      <button (click)="descargarBoleta(pedido)" class="btn-action btn-download" title="Descargar constancia de pedido" aria-label="Descargar constancia de pedido">
                        <i class="bi bi-download"></i>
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
        <div class="pagination-container" style="display:flex;justify-content:space-between;align-items:center;margin-top:1rem;padding:0 1rem;">
          <small style="color:#6b7280;">
            {{ (paginaActual-1)*tamanoPagina+1 }}–{{ paginaActual*tamanoPagina > totalPedidos ? totalPedidos : paginaActual*tamanoPagina }} de {{ totalPedidos }}
          </small>
          <div style="display:flex;gap:0.25rem;">
            <button (click)="irAPagina(paginaActual-1)" [disabled]="paginaActual===1" style="padding:0.25rem 0.5rem;border:1px solid #d1d5db;border-radius:4px;background:white;cursor:pointer;">‹</button>
            @for (p of paginas; track p) {
              <button (click)="irAPagina(p)"
                [style.background]="p===paginaActual ? '#e84a5f' : 'white'"
                [style.color]="p===paginaActual ? 'white' : '#374151'"
              style="padding:0.25rem 0.5rem;border:1px solid #d1d5db;border-radius:4px;cursor:pointer;">{{ p }}</button>
            }
            <button (click)="irAPagina(paginaActual+1)" [disabled]="paginaActual===totalPaginas" style="padding:0.25rem 0.5rem;border:1px solid #d1d5db;border-radius:4px;background:white;cursor:pointer;">›</button>
          </div>
        </div>
      }

      <!-- Modal de Detalles -->
      @if (pedidoSeleccionado) {
        <div class="modal" (click)="cerrarModal()">
          <div class="modal-content" nsFocusDialog aria-label="Detalle del pedido" (dismiss)="cerrarModal()" (click)="$event.stopPropagation()">
            <div class="modal-header">
              <h2>Detalles del Pedido #{{ pedidoSeleccionado.numeroPedido }}</h2>
              <button class="close-btn" aria-label="Cerrar detalle" (click)="cerrarModal()">&times;</button>
            </div>
            <div class="modal-body">
              <details>
                <summary>Comprobantes emitidos externamente</summary>
                <form #formularioDocumento ngNativeValidate (ngSubmit)="registrarDocumento(pedidoSeleccionado, serie.value, numero.value, fecha.value, pdf.files?.[0], formularioDocumento)">
                  @if (errorDocumento) { <p class="ns-error" role="alert">{{ errorDocumento }}</p> }
                  @if (mensajeDocumento) { <p role="status">{{ mensajeDocumento }}</p> }
                  <label>Serie <input #serie required pattern="[A-Za-z0-9]{1,10}"></label>
                  <label>Número <input #numero required inputmode="numeric" pattern="[0-9]{1,15}"></label>
                  <label>Fecha de emisión <input #fecha type="date" required></label>
                  <label>PDF <input #pdf type="file" accept="application/pdf" required></label>
                  <button type="submit" [disabled]="guardandoDocumento">{{ guardandoDocumento ? 'Guardando…' : 'Registrar ' + pedidoSeleccionado.tipoComprobante }}</button>
                </form>
                @for (documento of documentos; track documento.id) {
                  <button type="button" (click)="descargarDocumento(pedidoSeleccionado, documento)">
                    {{ documento.tipo }} {{ documento.serie }}-{{ documento.numero }}
                  </button>
                }
              </details>

              <div class="order-section">
                <h3>Información del Cliente</h3>
                <div class="info-grid">
                  <div class="info-item">
                    <strong>Nombre:</strong>
                    <span>{{ pedidoSeleccionado.nombreCompletoCliente }}</span>
                  </div>
                  <div class="info-item">
                    <strong>Email:</strong>
                    <span>{{ pedidoSeleccionado.correoCliente }}</span>
                  </div>
                  <div class="info-item">
                    <strong>Teléfono:</strong>
                    <span>{{ pedidoSeleccionado.telefonoCliente }}</span>
                  </div>
                  <div class="info-item">
                    <strong>Dirección:</strong>
                    <span>{{ pedidoSeleccionado.direccionCliente }}, {{ pedidoSeleccionado.distritoCliente }}, {{ pedidoSeleccionado.ciudadCliente }}</span>
                  </div>
                </div>
              </div>
              <div class="order-section">
                <h3>Productos</h3>
                <div class="items-list">
                  @for (item of pedidoSeleccionado.items; track item) {
                    <div class="item-row">
                      <div class="item-info">
                        <strong>{{ item.nombreProducto }}</strong>
                        <small>Código: {{ item.codigoProducto }}</small>
                      </div>
                      <div class="item-quantity">
                        {{ item.cantidad }} x {{ formatearPrecio(item.precioUnitario) }}
                      </div>
                      <div class="item-total">
                        {{ formatearPrecio(item.subtotal) }}
                      </div>
                    </div>
                  }
                </div>
              </div>
              <div class="order-section">
                <h3>Resumen</h3>
                <div class="summary">
                  <div class="summary-row">
                    <span>Subtotal:</span>
                    <strong>{{ formatearPrecio(pedidoSeleccionado.subtotal) }}</strong>
                  </div>
                  <div class="summary-row">
                    <span>Envío:</span>
                    <strong>{{ formatearPrecio(pedidoSeleccionado.costoEnvio) }}</strong>
                  </div>
                  <div class="summary-row total">
                    <span>Total:</span>
                    <strong>{{ formatearPrecio(pedidoSeleccionado.total) }}</strong>
                  </div>
                </div>
              </div>
              <div class="order-section">
                <h3>Información de Pago</h3>
                <div class="info-grid">
                  <div class="info-item">
                    <strong>Método:</strong>
                    <span>{{ pedidoSeleccionado.metodoPago }}</span>
                  </div>
                  <div class="info-item">
                    <strong>Estado de Pago:</strong>
                    <span class="badge" [class.badge-pending]="pedidoSeleccionado.estadoPago === 'Pendiente' || pedidoSeleccionado.estadoPago === 'EnRevision' || pedidoSeleccionado.estadoPago === 'ReembolsoPendiente'"
                      [class.badge-success]="pedidoSeleccionado.estadoPago === 'Pagado'"
                      [class.badge-danger]="pedidoSeleccionado.estadoPago === 'Fallido' || pedidoSeleccionado.estadoPago === 'Rechazado'">
                      {{ obtenerTextoEstadoPago(pedidoSeleccionado.estadoPago) }}
                    </span>
                  </div>
                  <div class="info-item">
                    <strong>Comprobante:</strong>
                    <span>{{ pedidoSeleccionado.tipoComprobante }}</span>
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      }

      <!-- Modal de Boleta -->
      @if (mostrarModalBoleta) {
        <div class="modal" (click)="cerrarModalBoleta()">
          <div class="modal-content" nsFocusDialog aria-label="Constancia del pedido" (dismiss)="cerrarModalBoleta()" (click)="$event.stopPropagation()">
            <div class="modal-header">
              <h2>Boleta Pedido #{{ pedidoBoleta?.numeroPedido }}</h2>
              <button class="close-btn" aria-label="Cerrar detalle" (click)="cerrarModalBoleta()">&times;</button>
            </div>
            <div class="modal-body">
              @if (cargandoBoleta) {
                <div class="loading">Cargando boleta...</div>
              }
              @if (!cargandoBoleta && errorBoleta) {
                <div class="error-box">{{ errorBoleta }}</div>
              }
              @if (!cargandoBoleta && !errorBoleta) {
                <div class="receipt-preview">
                  <pre>{{ contenidoBoleta }}</pre>
                </div>
              }
            </div>
            <div class="modal-footer">
              <button class="btn-secondary" (click)="cerrarModalBoleta()">Cerrar</button>
              <button class="btn-primary" [disabled]="!boletaBlob" (click)="descargarBoletaActual()">Descargar</button>
            </div>
          </div>
        </div>
      }
    </div>
    `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    .orders-container {
      padding: 2rem;
    }

    .page-header {
      margin-bottom: 2rem;
    }

    .page-header h1 {
      font-size: 2rem;
      color: #1f2937;
      margin-bottom: 0.5rem;
    }

    .page-header p {
      color: #6b7280;
    }

    .filters {
      display: flex;
      gap: 1rem;
      margin-bottom: 2rem;
      flex-wrap: wrap;
      align-items: center;
    }

    .filter-group {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
    }

    .filter-group label {
      font-weight: 600;
      color: #374151;
      font-size: 0.875rem;
    }

    .filter-group select {
      padding: 0.5rem;
      border: 1px solid #d1d5db;
      border-radius: 6px;
      font-size: 0.875rem;
    }

    .stats {
      display: flex;
      gap: 1.5rem;
      margin-left: auto;
    }

    /* ============================================
       METRIC CARDS - Diseño idéntico al Dashboard
       ============================================ */
    .metric-card {
      border-radius: 16px;
      padding: 1.5rem 1.75rem;
      min-width: 240px;
      box-shadow: 0 4px 6px rgba(0,0,0,0.07);
      transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
      display: flex;
      align-items: center;
      gap: 1.25rem;
      position: relative;
      overflow: hidden;
      border: 1px solid rgba(255, 255, 255, 0.18);
    }

    .metric-card::before {
      content: '';
      position: absolute;
      top: 0;
      right: 0;
      width: 120px;
      height: 120px;
      background: rgba(255, 255, 255, 0.1);
      border-radius: 50%;
      transform: translate(40%, -40%);
    }

    .metric-card:hover {
      transform: translateY(-6px);
      box-shadow: 0 12px 24px rgba(0,0,0,0.12);
    }

    .metric-icon {
      font-size: 2.25rem;
      width: 64px;
      height: 64px;
      display: flex;
      align-items: center;
      justify-content: center;
      border-radius: 14px;
      flex-shrink: 0;
      position: relative;
      z-index: 1;
    }

    .metric-content {
      flex: 1;
      position: relative;
      z-index: 1;
    }

    .metric-content h6 {
      font-size: 0.7rem;
      font-weight: 700;
      margin-bottom: 0.5rem;
      opacity: 0.9;
      text-transform: uppercase;
      letter-spacing: 1px;
    }

    .metric-content h3 {
      font-size: 1.6rem;
      font-weight: 800;
      margin-bottom: 0.35rem;
      line-height: 1.2;
    }

    .metric-content p {
      font-size: 0.8rem;
      opacity: 0.85;
      margin: 0;
      font-weight: 500;
    }

    .metric-content p i {
      margin-right: 0.25rem;
    }

    /* Total Pedidos - Dark */
    .card-orders {
      background: linear-gradient(135deg, var(--color-dark, #2a363b) 0%, #1f282d 100%);
      color: white;
    }

    .card-orders .metric-icon {
      background: rgba(255, 255, 255, 0.15);
      color: #f5e6ca;
    }

    /* Total Ventas - Primary */
    .card-revenue {
      background: linear-gradient(135deg, var(--color-primary, #e84a5f) 0%, #d63f57 100%);
      color: white;
    }

    .card-revenue .metric-icon {
      background: rgba(255, 255, 255, 0.25);
      color: white;
    }

    .loading {
      text-align: center;
      padding: 3rem;
      color: #6b7280;
    }

    .empty-state {
      text-align: center;
      padding: 4rem;
      color: #6b7280;
    }

    .orders-table {
      background: white;
      border-radius: 8px;
      box-shadow: 0 1px 3px rgba(0, 0, 0, 0.1);
      overflow-x: auto;
      border: 1px solid rgba(42, 54, 59, 0.1);
    }

    table {
      width: 100%;
      border-collapse: collapse;
    }

    th {
      background: var(--color-dark, #2A363B);
      padding: 1rem;
      text-align: left;
      font-weight: 600;
      color: #fff;
      font-size: 0.75rem;
      text-transform: uppercase;
      letter-spacing: 0.05em;
      border-bottom: 3px solid #000;
      border-right: 2px solid #000;
    }

    th:last-child {
      border-right: none;
    }

    td {
      padding: 1rem;
      border-bottom: 2px solid #000;
      border-right: 2px solid #000;
    }

    td:last-child {
      border-right: none;
    }

    tr:last-child td {
      border-bottom: none;
    }

    tbody tr:nth-child(even) {
      background: rgba(42, 54, 59, 0.02);
    }

    .customer-info {
      display: flex;
      flex-direction: column;
      gap: 0.25rem;
    }

    .customer-info small {
      color: #6b7280;
      font-size: 0.875rem;
    }

    .badge {
      color: #243238;
      background: #e9edeb;
      display: inline-block;
      padding: 0.25rem 0.75rem;
      border-radius: 12px;
      font-size: 0.75rem;
      font-weight: 600;
    }

    .badge-pending {
      background: #fef3c7;
      color: #92400e;
    }

    .badge-success {
      background: #d1fae5;
      color: #065f46;
    }

    .badge-danger {
      background: #fee2e2;
      color: #991b1b;
    }

    .status-select {
      padding: 0.5rem;
      border: 1px solid #d1d5db;
      border-radius: 6px;
      font-size: 0.875rem;
      cursor: pointer;
    }

    .actions {
      display: flex;
      gap: 0.5rem;
    }

    .btn-action {
      width: 2.2rem;
      height: 2.2rem;
      padding: 0;
      border: none;
      background: #f3f4f6;
      border-radius: 6px;
      cursor: pointer;
      font-size: 1rem;
      transition: all 0.2s ease;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      border: 1px solid #e5e7eb;
      color: #374151;
    }

    .btn-action:hover {
      transform: translateY(-1px);
    }

    .btn-view:hover {
      background: #e0f2fe;
      border-color: #7dd3fc;
      color: #0369a1;
    }

    .btn-payment:hover {
      background: #dcfce7;
      border-color: #86efac;
      color: #15803d;
    }

    .btn-receipt:hover {
      background: #fef9c3;
      border-color: #fde047;
      color: #a16207;
    }

    .btn-download:hover {
      background: #ede9fe;
      border-color: #c4b5fd;
      color: #6d28d9;
    }

    /* Modal */
    .modal {
      position: fixed;
      top: 0;
      left: 0;
      right: 0;
      bottom: 0;
      background: rgba(0, 0, 0, 0.5);
      display: flex;
      align-items: center;
      justify-content: center;
      z-index: 1000;
    }

    .modal-content {
      background: white;
      border-radius: 12px;
      max-width: 800px;
      width: 90%;
      max-height: 90vh;
      overflow-y: auto;
      border: 1px solid rgba(42, 54, 59, 0.1);
    }

    .modal-header {
      padding: 1.5rem;
      border-bottom: 3px solid var(--color-primary, #E84A5F);
      background: var(--color-dark, #2A363B);
      color: #fff;
      display: flex;
      justify-content: space-between;
      align-items: center;
      border-radius: 12px 12px 0 0;
    }

    .modal-header h2 {
      margin: 0;
      color: #fff;
    }

    .close-btn {
      background: none;
      border: none;
      font-size: 2rem;
      cursor: pointer;
      color: rgba(255, 255, 255, 0.7);
    }

    .close-btn:hover {
      color: #fff;
    }

    .modal-body {
      padding: 1.5rem;
    }

    .modal-footer {
      padding: 1rem 1.5rem 1.5rem;
      display: flex;
      justify-content: flex-end;
      gap: 0.75rem;
      border-top: 1px solid rgba(42, 54, 59, 0.12);
    }

    .receipt-preview {
      border: 1px solid rgba(42, 54, 59, 0.15);
      border-radius: 8px;
      background: #fafafa;
      padding: 1rem;
      max-height: 52vh;
      overflow: auto;
    }

    .receipt-preview pre {
      margin: 0;
      white-space: pre-wrap;
      font-family: 'Courier New', monospace;
      font-size: 0.9rem;
      color: #111827;
    }

    .error-box {
      border: 1px solid #fecaca;
      background: #fef2f2;
      color: #b91c1c;
      border-radius: 8px;
      padding: 0.85rem 1rem;
    }

    .btn-primary, .btn-secondary {
      padding: 0.6rem 1rem;
      border: none;
      border-radius: 8px;
      cursor: pointer;
      font-weight: 600;
    }

    .btn-primary {
      background: var(--color-primary, #E84A5F);
      color: #fff;
    }

    .btn-primary:disabled {
      opacity: 0.6;
      cursor: not-allowed;
    }

    .btn-secondary {
      background: #f3f4f6;
      color: #374151;
    }

    .order-section {
      margin-bottom: 2rem;
      padding-bottom: 1.5rem;
      border-bottom: 1px solid rgba(42, 54, 59, 0.1);
    }

    .order-section:last-child {
      border-bottom: none;
      margin-bottom: 0;
      padding-bottom: 0;
    }

    .order-section h3 {
      font-size: 1.25rem;
      color: #1f2937;
      margin-bottom: 1rem;
      border-bottom: 2px solid rgba(42, 54, 59, 0.12);
      padding-bottom: 0.5rem;
    }

    .info-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
      gap: 1rem;
    }

    .info-item {
      display: flex;
      flex-direction: column;
      gap: 0.25rem;
      padding: 0.75rem;
      background: rgba(42, 54, 59, 0.02);
      border-radius: 8px;
      border-left: 3px solid rgba(42, 54, 59, 0.15);
    }

    .info-item strong {
      color: #374151;
      font-size: 0.875rem;
    }

    .info-item span {
      color: #6b7280;
    }

    .items-list {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }

    .item-row {
      display: grid;
      grid-template-columns: 1fr auto auto;
      gap: 1rem;
      padding: 1rem;
      background: rgba(42, 54, 59, 0.03);
      border-radius: 8px;
      align-items: center;
      border-left: 3px solid var(--color-primary, #E84A5F);
    }

    .item-info {
      display: flex;
      flex-direction: column;
      gap: 0.25rem;
    }

    .item-info small {
      color: #6b7280;
      font-size: 0.875rem;
    }

    .summary {
      background: rgba(42, 54, 59, 0.03);
      padding: 1rem;
      border-radius: 8px;
      border: 1px solid rgba(42, 54, 59, 0.08);
    }

    .summary-row {
      display: flex;
      justify-content: space-between;
      padding: 0.5rem 0;
      border-bottom: 1px solid rgba(42, 54, 59, 0.06);
    }

    .summary-row:last-child {
      border-bottom: none;
    }

    .summary-row.total {
      border-top: 2px solid rgba(42, 54, 59, 0.15);
      border-bottom: none;
      padding-top: 1rem;
      margin-top: 0.5rem;
      font-size: 1.125rem;
    }

    /* Laptop 1366px */
    @media (max-width: 1399px) {
      .orders-container { padding: 1rem; }
      .page-header h1 { font-size: 1.5rem; }
      .stats { gap: 1rem; }
      .metric-card { min-width: 180px; padding: 1rem 1.25rem; }
      .metric-icon { width: 48px; height: 48px; font-size: 1.5rem; border-radius: 10px; }
      .metric-content h3 { font-size: 1.25rem; }
      .metric-content h6 { font-size: 0.6rem; }
      .metric-content p { font-size: 0.7rem; }
      th, td { padding: 0.65rem 0.75rem; font-size: 0.85rem; }
      .modal-content { max-width: 700px; }
    }

    /* QHD 2560x1440 */
    @media (min-width: 1920px) {
      .orders-container { padding: 2.5rem; }
      .page-header h1 { font-size: 2.25rem; }
      .metric-card { min-width: 280px; padding: 1.75rem 2rem; }
      .metric-icon { width: 76px; height: 76px; font-size: 2.75rem; }
      .metric-content h3 { font-size: 2rem; }
      .metric-content h6 { font-size: 0.8rem; }
      th, td { padding: 1.1rem 1.25rem; }
      .modal-content { max-width: 960px; }
    }

    /* Tablet */
    @media (max-width: 768px) {
      .filters { flex-direction: column; }
      .stats { width: 100%; flex-direction: column; }
      .metric-card { min-width: auto; }
    }
  `]
})
export class EcommerceOrdersComponent implements OnInit {
  avisos: { id: number; numeroPedido: string; tipo: string; intentos: number; agotadaUtc?: string }[] = [];
  errorAvisos = '';
  reintentandoAviso = false;
  cargarAvisos() {
    this.http.get<typeof this.avisos>(environment.apiUrl + '/admin/order-notifications').subscribe({
      next: result => { this.avisos = result; this.errorAvisos = ''; },
      error: () => this.errorAvisos = 'No se pudieron consultar los avisos. Reintenta.'
    });
  }
  reintentarAviso(id: number) {
    if (this.reintentandoAviso) return;
    this.reintentandoAviso = true;
    this.http.post(environment.apiUrl + '/admin/order-notifications/' + id + '/retry', {}).subscribe({
      next: () => { this.reintentandoAviso = false; this.cargarAvisos(); },
      error: () => { this.reintentandoAviso = false; this.errorAvisos = 'No se pudo reprogramar el aviso. Actualiza la lista.'; }
    });
  }
  pedidos: Pedido[] = [];
  pedidosPaginados: Pedido[] = [];
  cargando = false;
  pedidoSeleccionado: Pedido | null = null;
  filtroEstado = '';
  filtroEstadoPago = '';

  // Boleta
  mostrarModalBoleta = false;
  cargandoBoleta = false;
  errorBoleta = '';
  contenidoBoleta = '';
  boletaBlob: Blob | null = null;
  pedidoBoleta: Pedido | null = null;

  // Paginación
  paginaActual = 1;
  tamanoPagina = 10;
  totalPaginas = 1;
  totalPedidos = 0;
  paginas: number[] = [];

  guardandoDocumento = false;
  errorDocumento = '';
  mensajeDocumento = '';
  documentos: DocumentoFiscal[] = [];
  zonas: ZonaEnvio[] = [];
  zona: Omit<ZonaEnvio, 'id'> = { codigoDistrito: '', ciudad: '', distrito: '', tarifa: 0, contraentrega: false, activa: true };
  private readonly zonasUrl = `${environment.apiUrl}/admin/shipping/zones`;

  cargarZonas(): void {
    this.http.get<ZonaEnvio[]>(this.zonasUrl).subscribe({
      next: zonas => this.zonas = zonas,
      error: () => this.mensajeOperacion = 'No se pudieron consultar las zonas.'
    });
  }

  guardarZona(): void {
    const { codigoDistrito, ...datos } = this.zona;
    this.http.put(`${this.zonasUrl}/${encodeURIComponent(codigoDistrito)}`, datos).subscribe({
      next: () => this.cargarZonas(),
      error: err => this.mensajeOperacion = err.error?.message ?? 'No se pudo guardar la zona.'
    });
  }

  private documentosUrl(pedido: Pedido): string {
    return `${environment.apiUrl}/ecommerce/orders/${pedido.id}/fiscal-documents`;
  }

  private cargarDocumentos(pedido: Pedido): void {
    this.documentos = [];
    this.http.get<DocumentoFiscal[]>(this.documentosUrl(pedido)).subscribe({
      next: items => {
        if (this.pedidoSeleccionado?.id === pedido.id) this.documentos = items;
      },
      error: () => this.mensajeOperacion = 'No se pudieron consultar los documentos.'
    });
  }

  registrarDocumento(pedido: Pedido, serie: string, numero: string, fecha: string, pdf?: File, formulario?: HTMLFormElement): void {
    if (this.guardandoDocumento) return;
    this.errorDocumento = '';
    this.mensajeDocumento = '';
    if (!pdf || pdf.size <= 0 || pdf.size > 5 * 1024 * 1024 || !pdf.name.toLowerCase().endsWith('.pdf') || pdf.type && pdf.type !== 'application/pdf') {
      this.errorDocumento = 'Selecciona un PDF de hasta 5 MB. Tus datos se conservan.';
      return;
    }
    if (!/^[A-Za-z0-9]{1,10}$/.test(serie) || !/^[0-9]{1,15}$/.test(numero) || !fecha) {
      this.errorDocumento = 'Revisa la serie, el número y la fecha de emisión.';
      return;
    }
    this.guardandoDocumento = true;
    const datos = new FormData();
    datos.append('tipo', pedido.tipoComprobante);
    datos.append('serie', serie);
    datos.append('numero', numero);
    datos.append('fechaEmision', fecha);
    datos.append('archivo', pdf);
    this.http.post(this.documentosUrl(pedido), datos).subscribe({
      next: () => {
        this.guardandoDocumento = false;
        if (this.pedidoSeleccionado?.id !== pedido.id) return;
        this.mensajeDocumento = 'Documento registrado correctamente.';
        formulario?.reset();
        this.cargarDocumentos(pedido);
      },
      error: err => {
        this.guardandoDocumento = false;
        if (this.pedidoSeleccionado?.id === pedido.id) this.errorDocumento = err.error?.message ?? 'No se pudo registrar el documento. Tus datos se conservan; vuelve a intentarlo.';
      }
    });
  }

  descargarDocumento(pedido: Pedido, documento: DocumentoFiscal): void {
    this.http.get(`${this.documentosUrl(pedido)}/${documento.id}`, { responseType: 'blob' }).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        const enlace = document.createElement('a');
        enlace.href = url;
        enlace.download = `${documento.serie}-${documento.numero}.pdf`;
        enlace.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
      },
      error: () => this.mensajeOperacion = 'No se pudo descargar el documento.'
    });
  }

  private apiUrl = `${environment.apiUrl}/admin/ecommerce-orders`;
  private readonly destroyRef = inject(DestroyRef);
  private readonly refrescarPedidos = new Subject<void>();

  constructor(private http: HttpClient) {}

  ngOnInit() {
    this.cargando = true;
    merge(timer(0, 15000), fromEvent(window, 'focus'), this.refrescarPedidos).pipe(
      switchMap(() => {
        const params: Record<string, string> = { pageNumber: String(this.paginaActual), pageSize: String(this.tamanoPagina) };
        if (this.filtroEstado) params['status'] = this.filtroEstado;
        if (this.filtroEstadoPago) params['paymentStatus'] = this.filtroEstadoPago;
        return this.http.get<Pedido[]>(this.apiUrl, { params, observe: 'response' }).pipe(catchError(() => {
          this.cargando = false;
          this.mensajeOperacion = 'No se pudieron actualizar los pedidos. Vuelve a intentarlo.';
          return EMPTY;
        }));
      }),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe(respuesta => {
      const pedidos = respuesta.body ?? [];
      this.totalPedidos = Number(respuesta.headers.get('X-Total-Count') ?? pedidos.length);
      this.pedidos = pedidos;
      this.actualizarPaginacion();
      if (this.pedidoSeleccionado) {
        const actual = pedidos.find(p => p.id === this.pedidoSeleccionado!.id);
        if (actual) Object.assign(this.pedidoSeleccionado, actual);
      }
      this.cargando = false;
    });
  }

  cargarPedidos() {
    this.paginaActual = 1;
    this.refrescarPedidos.next();
  }

  verPedido(pedido: Pedido) {
    this.errorDocumento = '';
    this.mensajeDocumento = '';
    this.pedidoSeleccionado = pedido;
    this.cargarDocumentos(pedido);
  }

  cerrarModal() {
    this.pedidoSeleccionado = null;
  }

  estadosPermitidos(pedido: Pedido): string[] {
    const transiciones: Record<string, string[]> = {
      Pendiente: ['Confirmado', 'Cancelado'], Confirmado: ['EnPreparacion', 'Cancelado'], EnPreparacion: ['Enviado', 'Cancelado'], EnProceso: ['EnPreparacion', 'Enviado', 'Cancelado'],
      Enviado: ['Entregado', 'IncidenciaEntrega'], IncidenciaEntrega: ['Enviado', 'Devuelto'], Entregado: ['Devuelto']
    };
    return [pedido.estadoPedido, ...(transiciones[pedido.estadoPedido] ?? [])].filter(estado => {
      if (estado === 'Entregado' && pedido.estadoPedido !== estado) return pedido.estadoPago === 'Pagado';
      if (estado === 'Enviado' && pedido.metodoPago !== 'efectivo') return pedido.estadoPago === 'Pagado';
      return true;
    });
  }

  dialogo: ConfiguracionDialogo | null = null;
  procesandoAccion = false;
  errorAccion = '';
  mensajeOperacion = '';
  private prepararAccion?: (datos: Record<string, string>) => { url: string; cuerpo: object; metodo: 'POST' | 'PUT' };

  actualizarEstadoPedido(pedido: Pedido, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const estado = select.value;
    select.value = pedido.estadoPedido;
    if (estado === pedido.estadoPedido) return;
    const campos: ConfiguracionDialogo['campos'] = [];
    if (estado === 'Confirmado' && pedido.metodoPago === 'efectivo') campos.push({ nombre: 'despacho', etiqueta: 'Despacho programado (hora de Lima)', tipo: 'datetime-local' });
    if (estado === 'Devuelto') campos.push({ nombre: 'reposicion', etiqueta: 'Resultado de la recepci\u00f3n f\u00edsica', tipo: 'select', opciones: [{ valor: 'SI', etiqueta: 'Mercader\u00eda apta para venta' }, { valor: 'NO', etiqueta: 'Mercader\u00eda no revendible' }] });
    this.abrirAccion({ titulo: 'Actualizar pedido', descripcion: 'Pedido ' + pedido.numeroPedido + '. Cambiar a ' + estado + '.', campos, confirmar: 'Confirmar cambio' }, datos => {
      let despachoProgramado: string | undefined;
      if (datos['despacho']) {
        const fecha = new Date(datos['despacho'] + ':00-05:00');
        if (!Number.isFinite(fecha.getTime())) throw new Error('Revisa la fecha de despacho.');
        despachoProgramado = fecha.toISOString();
      }
      return { url: this.apiUrl + '/' + pedido.id + '/status', metodo: 'PUT', cuerpo: { estadoPedido: estado, despachoProgramado, reponerDevueltos: datos['reposicion'] === 'SI' } };
    });
  }

  actualizarEstadoPago(pedido: Pedido): void { this.registrarMovimiento(pedido, 'verify'); }
  reembolsoPedido: Pedido | null = null;
  registrarReembolso(pedido: Pedido): void { this.reembolsoPedido = pedido; }

  private registrarMovimiento(pedido: Pedido, accion: 'verify' | 'refund'): void {
    const titulo = accion === 'verify' ? 'Registrar cobro' : 'Registrar reembolso';
    this.abrirAccion({ titulo, descripcion: 'Pedido ' + pedido.numeroPedido + '. Total ' + this.formatearPrecio(pedido.total) + '.', confirmar: titulo, campos: [
      { nombre: 'referencia', etiqueta: 'Referencia de la operaci\u00f3n', tipo: 'text' },
      { nombre: 'importe', etiqueta: 'Importe comprobado en soles', tipo: 'number', valor: pedido.total.toFixed(2) }
    ] }, datos => ({ url: this.apiUrl + '/' + pedido.id + '/payments/' + accion, metodo: 'POST', cuerpo: { referencia: datos['referencia'].trim(), importe: Number(datos['importe']) } }));
  }

  rechazarPago(pedido: Pedido): void {
    this.abrirAccion({ titulo: 'Rechazar comprobante', descripcion: 'Pedido ' + pedido.numeroPedido + '. El cliente podr\u00e1 presentar una nueva evidencia.', confirmar: 'Registrar rechazo', campos: [{ nombre: 'motivo', etiqueta: 'Motivo para el cliente', tipo: 'textarea' }] }, datos => ({ url: this.apiUrl + '/' + pedido.id + '/payments/reject', metodo: 'POST', cuerpo: { motivo: datos['motivo'].trim() } }));
  }

  private abrirAccion(configuracion: ConfiguracionDialogo, preparar: NonNullable<EcommerceOrdersComponent['prepararAccion']>): void {
    this.errorAccion = '';
    this.dialogo = configuracion;
    this.prepararAccion = preparar;
  }

  cerrarAccion(): void {
    if (this.procesandoAccion) return;
    this.dialogo = null;
    this.prepararAccion = undefined;
  }

  confirmarAccion(datos: Record<string, string>): void {
    if (this.procesandoAccion || !this.prepararAccion) return;
    let comando;
    try { comando = this.prepararAccion(datos); }
    catch { this.errorAccion = 'Revisa los datos introducidos.'; return; }
    this.procesandoAccion = true;
    this.errorAccion = '';
    this.http.request(comando.metodo, comando.url, { body: comando.cuerpo }).subscribe({
      next: () => { this.procesandoAccion = false; this.cerrarAccion(); this.mensajeOperacion = 'Operaci\u00f3n registrada.'; this.cargarPedidos(); },
      error: error => { this.procesandoAccion = false; this.errorAccion = error.error?.message ?? 'No se pudo completar la operaci\u00f3n. Revisa el estado e int\u00e9ntalo de nuevo.'; }
    });
  }

  descargarEvidencia(pedido: Pedido): void {
    const url = `${environment.apiUrl}/ecommerce/orders/${pedido.id}/payment-evidence`;
    this.http.get<{id: number; estado: string}[]>(url).subscribe({
      next: items => {
        const item = items.find(e => e.estado === 'EnRevision');
        if (!item) return;
        this.http.get(`${url}/${item.id}`, { responseType: 'blob', observe: 'response' }).subscribe({
          next: response => {
            if (!response.body) return;
            const archivo = URL.createObjectURL(response.body);
            const a = document.createElement('a');
            a.href = archivo;
            const nombre = response.headers.get('Content-Disposition')?.match(/filename="?([^";]+)/)?.[1];
            a.download = nombre ?? 'comprobante';
            a.click();
            setTimeout(() => URL.revokeObjectURL(archivo), 1000);
          },
          error: () => this.mensajeOperacion = 'No se pudo descargar el comprobante.'
        });
      },
      error: () => this.mensajeOperacion = 'No se pudieron cargar los comprobantes.'
    });
  }

  obtenerTotalVentas(): number {
    return this.pedidos.reduce((suma, pedido) => suma + pedido.total, 0);
  }

  formatearPrecio(precio: number): string {
    return `S/ ${precio.toFixed(2)}`;
  }

  formatearFecha(fecha: Date | string): string {
    return new Date(fecha).toLocaleDateString('es-PE', {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
      hour12: false,
      timeZone: 'America/Lima'
    });
  }

  obtenerTextoEstadoPago(estado: string): string {
    const textos: { [key: string]: string } = {
      'Pendiente': 'Pendiente',
      'Pagado': 'Pagado',
      'Fallido': 'Fallido',
      'Reembolsado': 'Reembolsado'
    };
    return textos[estado] || estado;
  }

  verBoleta(pedido: Pedido): void {
    this.pedidoBoleta = pedido;
    this.mostrarModalBoleta = true;
    this.cargandoBoleta = true;
    this.errorBoleta = '';
    this.contenidoBoleta = '';
    this.boletaBlob = null;

    this.http.get(`${this.apiUrl}/${pedido.id}/receipt`, { responseType: 'blob' }).subscribe({
      next: (blob) => {
        this.boletaBlob = blob;
        blob.text().then((txt) => {
          this.contenidoBoleta = txt;
          this.cargandoBoleta = false;
        });
      },
      error: () => {
        this.errorBoleta = 'No se pudo cargar la boleta del pedido.';
        this.cargandoBoleta = false;
      }
    });
  }

  descargarBoleta(pedido: Pedido): void {
    this.http.get(`${this.apiUrl}/${pedido.id}/receipt?download=true`, { responseType: 'blob' }).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const anchor = document.createElement('a');
        anchor.href = url;
        anchor.download = `boleta-pedido-${pedido.numeroPedido || pedido.id}.txt`;
        document.body.appendChild(anchor);
        anchor.click();
        anchor.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
      },
      error: () => {
        this.mensajeOperacion = 'No se pudo descargar la boleta del pedido.';
      }
    });
  }

  descargarBoletaActual(): void {
    if (!this.boletaBlob || !this.pedidoBoleta) return;

    const url = URL.createObjectURL(this.boletaBlob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = `boleta-pedido-${this.pedidoBoleta.numeroPedido || this.pedidoBoleta.id}.txt`;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  cerrarModalBoleta(): void {
    this.mostrarModalBoleta = false;
    this.cargandoBoleta = false;
    this.errorBoleta = '';
    this.contenidoBoleta = '';
    this.boletaBlob = null;
    this.pedidoBoleta = null;
  }

  actualizarPaginacion(): void {
    this.totalPaginas = Math.max(1, Math.ceil(this.totalPedidos / this.tamanoPagina));
    if (this.paginaActual > this.totalPaginas) {
      this.paginaActual = this.totalPaginas;
      this.refrescarPedidos.next();
      return;
    }
    this.pedidosPaginados = this.pedidos;
    const first = Math.max(1, this.paginaActual - 2);
    const last = Math.min(this.totalPaginas, this.paginaActual + 2);
    this.paginas = Array.from({ length: last - first + 1 }, (_, i) => first + i);
  }

  irAPagina(pagina: number): void {
    if (pagina < 1 || pagina > this.totalPaginas) return;
    this.paginaActual = pagina;
    this.refrescarPedidos.next();
  }
}
