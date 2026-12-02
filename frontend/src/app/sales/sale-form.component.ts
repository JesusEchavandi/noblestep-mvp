import { ActionDialogComponent, ConfiguracionDialogo } from '../../../shared/action-dialog.component';
import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { SaleService } from '../services/sale.service';
import { CustomerService } from '../services/customer.service';
import { ProductService } from '../services/product.service';
import { AuthService } from '../services/auth.service';
import { CrearVenta, CrearDetalleVenta } from '../models/sale.model';
import { Cliente } from '../models/customer.model';
import { Producto } from '../models/product.model';
import { environment } from '../../environments/environment';

@Component({
    selector: 'app-sale-form',
    imports: [CommonModule, FormsModule, ActionDialogComponent],
    // SlicePipe incluido en CommonModule
    template: `
    <div class="container-fluid">
      @if (dialogoPago; as configuracion) { <ns-action-dialog [configuracion]="configuracion" [error]="errorPago" (confirmado)="confirmarPagoPresencial($event)" (cerrado)="dialogoPago = null" /> }
      @if (avisoOperacion) { <p role="status" class="ns-panel">{{ avisoOperacion }}</p> }
      <div class="row justify-content-center">
        <div class="col-md-10">
          <div class="card">
            <div class="card-header">
              <h4 class="mb-0">Nueva Venta</h4>
            </div>
            <div class="card-body">
              <form (ngSubmit)="onSubmit()" #saleForm="ngForm">
                <!-- ===== SECCIÓN CLIENTE ===== -->
                <div class="customer-section mb-4">
                  <div class="cs-header">
                    <div class="cs-header-left">
                      <div class="cs-icon-wrap"><i class="fi fi-rr-user"></i></div>
                      <div>
                        <h5 class="cs-title">Cliente</h5>
                        <span class="cs-subtitle">Selecciona o registra un nuevo cliente</span>
                      </div>
                    </div>
                    <!-- Badge cliente seleccionado -->
                    @if (venta.clienteId > 0) {
                      <div class="cs-selected-badge">
                        <i class="fi fi-rr-check-circle"></i> Cliente asignado
                      </div>
                    }
                  </div>

                  <!-- Tabs modernos -->
                  <div class="cs-tabs">
                    <button type="button" class="cs-tab" [class.active]="modoCliente === 'select'" (click)="setModoCliente('select')">
                      <i class="fi fi-rr-users"></i>
                      <span>Cliente existente</span>
                    </button>
                    <button type="button" class="cs-tab" [class.active]="modoCliente === 'new'" (click)="setModoCliente('new')">
                      <i class="fi fi-rr-user-add"></i>
                      <span>Nuevo cliente</span>
                    </button>
                  </div>

                  <!-- Panel: Seleccionar cliente existente -->
                  @if (modoCliente === 'select') {
                    <div class="cs-panel">
                      <div class="cs-search-wrap">
                        <i class="fi fi-rr-search cs-search-icon"></i>
                        <input type="text" class="cs-search-input" placeholder="Buscar por nombre o N° documento..."
                          [(ngModel)]="busquedaCliente" name="busquedaCliente" (input)="filtrarClientes()" />
                      </div>
                      <div class="cs-list-wrap">
                        @if (clientesFiltrados.length === 0) {
                          <div class="cs-empty">
                            <i class="fi fi-rr-user-slash"></i>
                            <span>No se encontraron clientes</span>
                          </div>
                        }
                        @for (c of clientesFiltrados | slice:0:6; track c) {
                          <div class="cs-customer-item"
                            [class.selected]="venta.clienteId === c.id"
                            (click)="seleccionarCliente(c)">
                            <div class="cs-avatar">{{ c.nombreCompleto.charAt(0) }}</div>
                            <div class="cs-customer-info">
                              <strong>{{ c.nombreCompleto }}</strong>
                              <span><i class="fi fi-rr-id-card"></i> {{ c.numeroDocumento }}
                              @if (c.telefono) {
                                <span> · <i class="fi fi-rr-phone-call"></i> {{ c.telefono }}</span>
                              }
                            </span>
                          </div>
                          @if (venta.clienteId === c.id) {
                            <i class="fi fi-rr-check-circle cs-check"></i>
                          }
                        </div>
                      }
                      @if (clientesFiltrados.length > 6) {
                        <div class="cs-more">
                          +{{ clientesFiltrados.length - 6 }} más — afina la búsqueda
                        </div>
                      }
                    </div>
                    <!-- Cliente seleccionado -->
                    @if (infoClienteSeleccionado && venta.clienteId > 0) {
                      <div class="cs-confirmed-card">
                        <div class="cs-confirmed-avatar">{{ infoClienteSeleccionado.nombreCompleto.charAt(0) }}</div>
                        <div class="cs-confirmed-info">
                          <strong>{{ infoClienteSeleccionado.nombreCompleto }}</strong>
                          @if (infoClienteSeleccionado.telefono) {
                            <span><i class="fi fi-rr-phone-call"></i> {{ infoClienteSeleccionado.telefono }}</span>
                          }
                          @if (infoClienteSeleccionado.correo) {
                            <span><i class="fi fi-rr-envelope"></i> {{ infoClienteSeleccionado.correo }}</span>
                          }
                        </div>
                        <button aria-label="Cambiar cliente" type="button" class="cs-clear-btn" (click)="limpiarCliente()" title="Cambiar cliente">
                          <i class="fi fi-rr-refresh"></i>
                        </button>
                      </div>
                    }
                  </div>
                }

                <!-- Panel: Nuevo cliente con DNI -->
                @if (modoCliente === 'new') {
                  <div class="cs-panel">
                    <!-- DNI Lookup -->
                    <div class="cs-dni-wrap">
                      <div class="cs-dni-header">
                        <i class="fi fi-rr-id-badge"></i>
                        <div>
                          <strong>Consulta de documento</strong>
                          <span>Ingresa el DNI para autocompletar los datos</span>
                        </div>
                      </div>
                      <div class="cs-dni-input-row">
                        <div class="cs-dni-field">
                          <input type="text" class="cs-dni-input" aria-label="DNI para consulta" placeholder="00000000" inputmode="numeric"
                            [(ngModel)]="consultaDni" name="consultaDni" maxlength="8"
                            (keydown.enter)="$event.preventDefault(); consultarDni()" />
                          <span class="cs-dni-chars">{{ consultaDni.length }}/8</span>
                        </div>
                        <button type="button" class="cs-dni-btn" (click)="consultarDni()"
                          [disabled]="cargandoDni || consultaDni.length !== 8"
                          [class.loading]="cargandoDni">
                          @if (cargandoDni) {
                            <span class="spinner-border spinner-border-sm"></span>
                          }
                          @if (!cargandoDni) {
                            <i class="fi fi-rr-search"></i>
                          }
                          {{ cargandoDni ? 'Consultando...' : 'Consultar DNI' }}
                        </button>
                      </div>
                      @if (dniEncontrado) {
                        <div class="cs-dni-result success">
                          <i class="fi fi-rr-shield-check"></i>
                          <div>
                            <strong>Datos recibidos para revisión</strong>
                            <span>Verifica los datos y completa el teléfono</span>
                          </div>
                        </div>
                      }
                      @if (errorDni) {
                        <div class="cs-dni-result warning" role="alert">
                          <i class="fi fi-rr-exclamation"></i>
                          <div>
                            <strong>No se pudo completar la consulta</strong>
                            <span>{{ errorDni }}</span>
                          </div>
                        </div>
                      }
                    </div>
                    <!-- Formulario nuevo cliente — SIN required para no bloquear el form principal -->
                    <div class="cs-new-form">
                      <div class="cs-field-group">
                        <div class="cs-field">
                          <label><i class="fi fi-rr-user"></i> Nombre Completo *</label>
                          <input aria-label="Nombre Completo *" type="text" [(ngModel)]="nuevoCliente.nombreCompleto" name="nuevoNombreCompleto"
                            placeholder="Nombre completo" [class.filled]="nuevoCliente.nombreCompleto" />
                        </div>
                        <div class="cs-field">
                          <label><i class="fi fi-rr-id-card"></i> DNI / Documento *</label>
                          <input aria-label="DNI / Documento *" type="text" [(ngModel)]="nuevoCliente.numeroDocumento" name="nuevoNumeroDocumento"
                            placeholder="Número de documento" [class.filled]="nuevoCliente.numeroDocumento" />
                        </div>
                        <div class="cs-field">
                          <label><i class="fi fi-rr-phone-call"></i> Teléfono *</label>
                          <input aria-label="Teléfono *" type="tel" [(ngModel)]="nuevoCliente.telefono" name="nuevoTelefono"
                            placeholder="987 654 321" [class.filled]="nuevoCliente.telefono" />
                        </div>
                        <div class="cs-field">
                          <label><i class="fi fi-rr-envelope"></i> Email <span class="cs-optional">opcional</span></label>
                          <input aria-label="Email opcional" type="email" [(ngModel)]="nuevoCliente.correo" name="nuevoCorreo"
                            placeholder="correo@email.com" [class.filled]="nuevoCliente.correo" />
                        </div>
                      </div>
                      <div class="cs-new-actions">
                        <button type="button" class="cs-create-btn"
                          (click)="crearYSeleccionarCliente()"
                          [disabled]="guardandoCliente || !nuevoCliente.nombreCompleto || !nuevoCliente.numeroDocumento || !nuevoCliente.telefono">
                          @if (guardandoCliente) {
                            <span class="spinner-border spinner-border-sm"></span>
                          }
                          @if (!guardandoCliente) {
                            <i class="fi fi-rr-user-add"></i>
                          }
                          {{ guardandoCliente ? 'Guardando...' : 'Crear y seleccionar cliente' }}
                        </button>
                        @if (clienteCreado) {
                          <div class="cs-created-toast">
                            <i class="fi fi-rr-check-circle"></i> ¡Cliente creado y seleccionado!
                          </div>
                        }
                      </div>
                    </div>
                  </div>
                }
              </div>

              <h5 class="mb-3">Artículos de Venta</h5>

              @for (item of itemsVenta; track item; let i = $index) {
                <div class="card mb-3">
                  <div class="card-body">
                    <div class="row align-items-end">
                      <div class="col-md-5">
                        <label class="form-label">Producto *</label>
                        <select aria-label="Producto *"
                          class="form-select"
                          [(ngModel)]="item.productoId"
                          [name]="'producto_' + i"
                          (change)="onCambioProducto(i)"
                          required
                          >
                          <option [ngValue]="0" disabled>Seleccione un producto</option>
                          @for (producto of productos; track producto) {
                            <option [ngValue]="producto.id">
                              {{ producto.nombre }} - {{ producto.marca }} ({{ producto.talla }})
                              - Stock: {{ producto.stock }}
                            </option>
                          }
                        </select>
                      </div>
                      <div class="col-md-2">
                        <label class="form-label">Cantidad *</label>
                        <input aria-label="Cantidad *"
                          type="number"
                          class="form-control"
                          [(ngModel)]="item.cantidad"
                          [name]="'cantidad_' + i"
                          (change)="calcularTotal()"
                          min="1"
                          required
                          />
                      </div>
                      <div class="col-md-2">
                        <label class="form-label">Precio Unitario</label>
                        <input aria-label="Precio Unitario"
                          type="text"
                          class="form-control"
                          [value]="item.precioUnitario | currency"
                          readonly
                          />
                      </div>
                      <div class="col-md-2">
                        <label class="form-label">Subtotal</label>
                        <input aria-label="Subtotal"
                          type="text"
                          class="form-control"
                          [value]="item.subtotal | currency"
                          readonly
                          />
                      </div>
                      <div class="col-md-1">
                        <button
                          type="button"
                          class="btn btn-danger btn-sm"
                          (click)="quitarItem(i)"
                          [disabled]="itemsVenta.length === 1"
                          >
                          Quitar
                        </button>
                      </div>
                    </div>
                  </div>
                </div>
              }

              <div class="mb-4">
                <button type="button" class="btn btn-outline-primary" (click)="agregarItem()">
                  + Agregar Artículo
                </button>
              </div>

              <!-- Payment Method Selection -->
              <div class="mb-4">
                <h5 class="mb-3">💳 Método de Pago</h5>
                <div class="row g-3">
                  <!-- Efectivo -->
                  <div class="col-md-3">
                    <button type="button"
                      class="payment-method-card"
                      aria-label="Efectivo" [attr.aria-pressed]="metodoPagoSeleccionado === 'Efectivo'" [class.active]="metodoPagoSeleccionado === 'Efectivo'"
                      (click)="seleccionarMetodoPago('Efectivo')"
                      >
                      <i class="bi bi-cash-coin payment-icon"></i>
                      <div class="payment-name">Efectivo</div>
                      @if (metodoPagoSeleccionado === 'Efectivo') {
                        <i class="bi bi-check-circle-fill check-icon"></i>
                      }
                    </button>
                  </div>

                  <!-- Yape -->
                  <div class="col-md-3">
                    <button type="button"
                      class="payment-method-card"
                      aria-label="Yape" [attr.aria-pressed]="metodoPagoSeleccionado === 'Yape'" [class.active]="metodoPagoSeleccionado === 'Yape'"
                      [class.confirmed]="metodoPagoSeleccionado === 'Yape' && pagoConfirmado"
                      (click)="seleccionarMetodoPago('Yape')"
                      >
                      <i class="bi bi-phone payment-icon"></i>
                      <div class="payment-name">Yape</div>
                      @if (metodoPagoSeleccionado === 'Yape' && pagoConfirmado) {
                        <i class="bi bi-check-circle-fill check-icon"></i>
                      }
                    </button>
                  </div>

                  <!-- Transferencia -->
                  <div class="col-md-3">
                    <button type="button"
                      class="payment-method-card"
                      aria-label="Transferencia" [attr.aria-pressed]="metodoPagoSeleccionado === 'Transferencia'" [class.active]="metodoPagoSeleccionado === 'Transferencia'"
                      [class.confirmed]="metodoPagoSeleccionado === 'Transferencia' && pagoConfirmado"
                      (click)="seleccionarMetodoPago('Transferencia')"
                      >
                      <i class="bi bi-bank payment-icon"></i>
                      <div class="payment-name">Transferencia</div>
                      @if (metodoPagoSeleccionado === 'Transferencia' && pagoConfirmado) {
                        <i class="bi bi-check-circle-fill check-icon"></i>
                      }
                    </button>
                  </div>
                </div>
              </div>

              <div class="row mb-4">
                <div class="col-md-12 text-end">
                  <h4>Total: {{ montoTotal | currency }}</h4>
                  @if (metodoPagoSeleccionado === 'Efectivo') {
                    <label for="efectivo-recibido">Efectivo recibido</label>
                    <input id="efectivo-recibido" class="form-control" type="number"
                      min="0" step="0.01" [(ngModel)]="montoRecibido"
                      [ngModelOptions]="{standalone: true}">
                    @if (montoRecibido !== null && montoRecibido >= montoTotal) {
                      <p>Vuelto estimado: {{ (montoRecibido - montoTotal) | currency }}</p>
                    }
                  }
                </div>
              </div>

              @if (mensajeError) {
                <div class="alert alert-danger" role="alert">
                  {{ mensajeError }}
                </div>
              }

              <div class="d-flex justify-content-end gap-2">
                <button type="button" class="btn btn-secondary" (click)="cancelar()">
                  Cancelar
                </button>
                <button
                  type="submit"
                  class="btn btn-primary"
                  [disabled]="guardando || !puedeEnviar()"
                  >
                  @if (guardando) {
                    <span class="spinner-border spinner-border-sm me-2"></span>
                  }
                  {{ guardando ? 'Procesando...' : 'Completar Venta' }}
                </button>
              </div>
            </form>
          </div>
        </div>
      </div>
    </div>
    </div>

    <!-- Modal Boleta de Venta -->
    <div class="modal fade" [class.show]="mostrarModalBoleta" [style.display]="mostrarModalBoleta ? 'block' : 'none'" tabindex="-1">
      <div class="modal-dialog modal-lg modal-dialog-centered">
        <div class="modal-content">
          <div class="modal-header" style="background: var(--color-dark); color: white;">
            <h5 class="modal-title"><i class="bi bi-receipt me-2"></i>Boleta de Venta #{{ ventaCreadaId }}</h5>
            <button type="button" class="btn-close btn-close-white" (click)="cerrarModalBoleta()"></button>
          </div>
          <div class="modal-body p-4">
            <p class="mb-2 text-muted">La venta se registró correctamente. Puedes visualizar y descargar la boleta.</p>
            <div class="border rounded p-3" style="max-height: 360px; overflow: auto; background: #fcfcfc;">
              <pre class="mb-0" style="white-space: pre-wrap; font-family: 'Courier New', monospace; font-size: 0.9rem;">{{ contenidoBoleta }}</pre>
            </div>
          </div>
          <div class="modal-footer">
            <button type="button" class="btn btn-outline-secondary" (click)="descargarBoletaActual()">
              <i class="bi bi-download me-2"></i>Descargar
            </button>
            <button type="button" class="btn btn-primary" (click)="finalizarYVolverAVentas()">
              Continuar
            </button>
          </div>
        </div>
      </div>
    </div>

    <!-- Modal Backdrop -->
    @if (mostrarModalBoleta) {
      <div class="modal-backdrop fade" [class.show]="mostrarModalBoleta"
      ></div>
    }
    `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    /* ===== CUSTOMER SECTION STYLES ===== */
    .customer-section {
      background: #fff;
      border: 1.5px solid #e8e8e8;
      border-radius: 16px;
      overflow: hidden;
    }

    .cs-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 1.25rem 1.5rem;
      background: linear-gradient(135deg, #f8f9fa, #fff);
      border-bottom: 1px solid #f0f0f0;
    }

    .cs-header-left {
      display: flex;
      align-items: center;
      gap: 0.875rem;
    }

    .cs-icon-wrap {
      width: 42px;
      height: 42px;
      background: linear-gradient(135deg, var(--color-primary), var(--color-secondary));
      border-radius: 12px;
      display: flex;
      align-items: center;
      justify-content: center;
      color: white;
      font-size: 1.1rem;
    }

    .cs-title {
      margin: 0;
      font-size: 1rem;
      font-weight: 700;
      color: var(--color-dark);
    }

    .cs-subtitle {
      font-size: 0.75rem;
      color: #6c757d;
    }

    .cs-selected-badge {
      display: flex;
      align-items: center;
      gap: 0.375rem;
      background: #d4edda;
      color: #155724;
      font-size: 0.75rem;
      font-weight: 600;
      padding: 0.375rem 0.875rem;
      border-radius: 20px;
    }

    .cs-tabs {
      display: flex;
      gap: 0;
      border-bottom: 1px solid #f0f0f0;
      background: #fafafa;
    }

    .cs-tab {
      flex: 1;
      display: flex;
      align-items: center;
      justify-content: center;
      gap: 0.5rem;
      padding: 0.875rem 1rem;
      border: none;
      background: transparent;
      color: #6c757d;
      font-size: 0.875rem;
      font-weight: 500;
      cursor: pointer;
      transition: all 0.2s;
      border-bottom: 2px solid transparent;
    }

    .cs-tab:hover { background: #f0f0f0; color: var(--color-dark); }

    .cs-tab.active {
      color: var(--color-primary);
      border-bottom-color: var(--color-primary);
      background: #fff;
      font-weight: 600;
    }

    .cs-panel {
      padding: 1.25rem 1.5rem;
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }

    /* Search */
    .cs-search-wrap {
      position: relative;
    }

    .cs-search-icon {
      position: absolute;
      left: 0.875rem;
      top: 50%;
      transform: translateY(-50%);
      color: #65717a;
      font-size: 0.875rem;
      pointer-events: none;
    }

    .cs-search-input {
      width: 100%;
      padding: 0.75rem 1rem 0.75rem 2.5rem;
      border: 1.5px solid #e8e8e8;
      border-radius: 10px;
      font-size: 0.875rem;
      transition: border-color 0.2s;
      outline: none;
    }

    .cs-search-input:focus { border-color: var(--color-primary); }

    /* Customer list */
    .cs-list-wrap {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      max-height: 260px;
      overflow-y: auto;
    }

    .cs-customer-item {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      padding: 0.75rem 1rem;
      border: 1.5px solid #f0f0f0;
      border-radius: 10px;
      cursor: pointer;
      transition: all 0.18s;
      background: #fafafa;
    }

    .cs-customer-item:hover {
      border-color: var(--color-primary);
      background: #fff5f6;
      transform: translateX(2px);
    }

    .cs-customer-item.selected {
      border-color: var(--color-primary);
      background: linear-gradient(135deg, rgba(232,74,95,0.04), rgba(255,132,124,0.04));
    }

    .cs-avatar {
      width: 38px;
      height: 38px;
      background: linear-gradient(135deg, var(--color-primary), var(--color-secondary));
      color: white;
      border-radius: 50%;
      display: flex;
      align-items: center;
      justify-content: center;
      font-weight: 700;
      font-size: 1rem;
      flex-shrink: 0;
      text-transform: uppercase;
    }

    .cs-customer-info {
      flex: 1;
      min-width: 0;
    }

    .cs-customer-info strong {
      display: block;
      font-size: 0.875rem;
      font-weight: 600;
      color: var(--color-dark);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }

    .cs-customer-info span {
      font-size: 0.75rem;
      color: #6c757d;
      display: flex;
      align-items: center;
      gap: 0.25rem;
      flex-wrap: wrap;
    }

    .cs-check { color: var(--color-primary); font-size: 1.1rem; }

    .cs-more {
      text-align: center;
      font-size: 0.75rem;
      color: #65717a;
      padding: 0.5rem;
      border: 1px dashed #ddd;
      border-radius: 8px;
    }

    .cs-empty {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.5rem;
      padding: 2rem;
      color: #65717a;
      font-size: 0.875rem;
    }

    .cs-empty i { font-size: 2rem; }

    /* Confirmed card */
    .cs-confirmed-card {
      display: flex;
      align-items: center;
      gap: 0.875rem;
      padding: 1rem 1.25rem;
      background: linear-gradient(135deg, #d4edda, #c3e6cb);
      border: 1.5px solid #b8dacc;
      border-radius: 12px;
    }

    .cs-confirmed-avatar {
      width: 44px;
      height: 44px;
      background: #28a745;
      color: white;
      border-radius: 50%;
      display: flex;
      align-items: center;
      justify-content: center;
      font-weight: 700;
      font-size: 1.1rem;
      flex-shrink: 0;
      text-transform: uppercase;
    }

    .cs-confirmed-info {
      flex: 1;
      display: flex;
      flex-direction: column;
      gap: 0.2rem;
    }

    .cs-confirmed-info strong {
      font-size: 0.9rem;
      font-weight: 700;
      color: #155724;
    }

    .cs-confirmed-info span {
      font-size: 0.75rem;
      color: #1e7e34;
      display: flex;
      align-items: center;
      gap: 0.35rem;
    }

    .cs-clear-btn {
      background: rgba(255,255,255,0.6);
      border: 1px solid #b8dacc;
      border-radius: 8px;
      padding: 0.5rem;
      cursor: pointer;
      color: #155724;
      font-size: 0.9rem;
      transition: all 0.2s;
    }

    .cs-clear-btn:hover { background: white; }

    /* DNI Lookup */
    .cs-dni-wrap {
      background: linear-gradient(135deg, #f8f9ff, #f0f4ff);
      border: 1.5px solid #c8d8ff;
      border-radius: 12px;
      padding: 1.25rem;
      display: flex;
      flex-direction: column;
      gap: 0.875rem;
    }

    .cs-dni-header {
      display: flex;
      align-items: center;
      gap: 0.75rem;
    }

    .cs-dni-header i {
      font-size: 1.5rem;
      color: #4a6cf7;
    }

    .cs-dni-header strong {
      display: block;
      font-size: 0.875rem;
      font-weight: 700;
      color: #1a2a6c;
    }

    .cs-dni-header span {
      font-size: 0.75rem;
      color: #6c757d;
    }

    .cs-dni-input-row {
      display: flex;
      gap: 0.75rem;
      align-items: stretch;
    }

    .cs-dni-field {
      position: relative;
      flex: 1;
    }

    .cs-dni-input {
      width: 100%;
      padding: 0.875rem 3rem 0.875rem 1rem;
      border: 2px solid #c8d8ff;
      border-radius: 10px;
      font-size: 1.25rem;
      font-weight: 700;
      letter-spacing: 0.15em;
      text-align: center;
      color: #1a2a6c;
      background: white;
      outline: none;
      transition: border-color 0.2s;
    }

    .cs-dni-input:focus { border-color: #4a6cf7; }

    .cs-dni-chars {
      position: absolute;
      right: 0.75rem;
      top: 50%;
      transform: translateY(-50%);
      font-size: 0.7rem;
      color: #65717a;
      font-weight: 600;
    }

    .cs-dni-btn {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      padding: 0 1.5rem;
      background: linear-gradient(135deg, #1a2a6c, #4a6cf7);
      color: white;
      border: none;
      border-radius: 10px;
      font-size: 0.875rem;
      font-weight: 600;
      cursor: pointer;
      transition: all 0.2s;
      white-space: nowrap;
    }

    .cs-dni-btn:disabled { opacity: 0.5; cursor: not-allowed; }
    .cs-dni-btn:not(:disabled):hover { transform: translateY(-1px); box-shadow: 0 4px 12px rgba(74,108,247,0.3); }

    .cs-dni-result {
      display: flex;
      align-items: flex-start;
      gap: 0.75rem;
      padding: 0.875rem 1rem;
      border-radius: 10px;
      font-size: 0.8rem;
      animation: slideIn 0.3s ease;
    }

    .cs-dni-result.success { background: #d4edda; border: 1px solid #b8dacc; color: #155724; }
    .cs-dni-result.warning { background: #fff3cd; border: 1px solid #ffeaa7; color: #856404; }

    .cs-dni-result i { font-size: 1.2rem; margin-top: 0.1rem; flex-shrink: 0; }
    .cs-dni-result strong { display: block; font-weight: 700; margin-bottom: 0.2rem; }

    @keyframes slideIn {
      from { opacity: 0; transform: translateY(-8px); }
      to { opacity: 1; transform: translateY(0); }
    }

    /* New customer form */
    .cs-new-form {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }

    .cs-field-group {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 0.875rem;
    }

    .cs-field {
      display: flex;
      flex-direction: column;
      gap: 0.375rem;
    }

    .cs-field label {
      font-size: 0.75rem;
      font-weight: 600;
      color: #555;
      display: flex;
      align-items: center;
      gap: 0.35rem;
      text-transform: uppercase;
      letter-spacing: 0.03em;
    }

    .cs-field input {
      padding: 0.75rem 1rem;
      border: 1.5px solid #e8e8e8;
      border-radius: 10px;
      font-size: 0.875rem;
      outline: none;
      transition: all 0.2s;
      background: #fafafa;
    }

    .cs-field input:focus { border-color: var(--color-primary); background: white; }
    .cs-field input.filled { border-color: #28a745; background: #f8fff8; }

    .cs-optional {
      font-size: 0.65rem;
      color: #65717a;
      font-weight: 400;
      text-transform: none;
      letter-spacing: 0;
    }

    .cs-new-actions {
      display: flex;
      align-items: center;
      gap: 1rem;
      flex-wrap: wrap;
    }

    .cs-create-btn {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      padding: 0.875rem 1.75rem;
      background: linear-gradient(135deg, var(--color-primary), var(--color-secondary));
      color: white;
      border: none;
      border-radius: 12px;
      font-size: 0.875rem;
      font-weight: 600;
      cursor: pointer;
      transition: all 0.2s;
    }

    .cs-create-btn:disabled { opacity: 0.5; cursor: not-allowed; }
    .cs-create-btn:not(:disabled):hover { transform: translateY(-2px); box-shadow: 0 6px 16px rgba(232,74,95,0.35); }

    .cs-created-toast {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      background: #d4edda;
      color: #155724;
      font-size: 0.8rem;
      font-weight: 600;
      padding: 0.5rem 1rem;
      border-radius: 20px;
      animation: slideIn 0.3s ease;
    }

    /* Laptop 1366px */
    @media (max-width: 1399px) {
      .cs-search-input { padding: 0.65rem 0.9rem 0.65rem 2.5rem; font-size: 0.8rem; }
      .cs-customer-item { padding: 0.6rem 0.8rem; }
      .cs-avatar { width: 32px; height: 32px; font-size: 0.85rem; }
      .cs-customer-info strong { font-size: 0.8rem; }
      .cs-customer-info span { font-size: 0.7rem; }
      .cs-dni-input { padding: 0.65rem 2.5rem 0.65rem 0.75rem; font-size: 1rem; }
      .cs-dni-btn { padding: 0 1rem; font-size: 0.8rem; }
      .cs-field input { padding: 0.6rem 0.85rem; font-size: 0.8rem; }
      .cs-field label { font-size: 0.7rem; }
      .cs-create-btn { padding: 0.7rem 1.25rem; font-size: 0.8rem; }
    }

    @media (max-width: 768px) {
      .cs-field-group { grid-template-columns: 1fr; }
      .cs-dni-input-row { flex-direction: column; }
      .cs-dni-btn { padding: 0.875rem; justify-content: center; }
    }

    /* Payment Method Cards */
    .payment-method-card {
      width:100%;
      border: 2px solid var(--color-gray-200);
      border-radius: var(--radius-lg);
      padding: 1.5rem 1rem;
      text-align: center;
      cursor: pointer;
      transition: all var(--transition-base);
      background: white;
      position: relative;
      min-height: 140px;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
    }

    .payment-method-card:hover {
      transform: translateY(-4px);
      box-shadow: var(--shadow-md);
      border-color: var(--color-primary);
    }

    .payment-method-card.active {
      border-color: var(--color-primary);
      background: linear-gradient(135deg, rgba(232, 74, 95, 0.05), rgba(255, 132, 124, 0.05));
      box-shadow: var(--shadow-md);
    }

    .payment-method-card.confirmed {
      border-color: var(--color-success);
      background: linear-gradient(135deg, rgba(153, 184, 152, 0.05), rgba(153, 184, 152, 0.1));
    }

    .payment-icon {
      font-size: 3rem;
      color: var(--color-dark);
      margin-bottom: 0.5rem;
      transition: all var(--transition-base);
    }

    .payment-method-card.active .payment-icon {
      color: var(--color-primary);
      transform: scale(1.1);
    }

    .payment-method-card.confirmed .payment-icon {
      color: var(--color-success);
    }

    .payment-name {
      font-weight: var(--font-weight-semibold);
      color: var(--color-dark);
      font-size: var(--font-size-base);
    }

    .check-icon {
      position: absolute;
      top: 0.5rem;
      right: 0.5rem;
      font-size: 1.5rem;
      color: var(--color-success);
    }


    /* Modal Styles */
    .modal {
      background: rgba(42, 54, 59, 0.7);
    }

    .modal.show {
      display: block !important;
    }

    .modal-backdrop.show {
      opacity: 0.5;
    }

    .modal-content {
      border: none;
      border-radius: var(--radius-xl);
      box-shadow: var(--shadow-xl);
    }

    .modal-header {
      border-bottom: 1px solid var(--color-gray-100);
      padding: 1.5rem;
    }

    .modal-body {
      max-height: 70vh;
      overflow-y: auto;
    }

    /* Responsive */

    /* Laptop 1366px — payment cards */
    @media (max-width: 1399px) {
      .payment-method-card { min-height: 110px; padding: 1rem 0.75rem; }
      .payment-icon { font-size: 2.25rem; }
      .payment-name { font-size: 0.85rem; }
    }

    @media (max-width: 768px) {
      .payment-method-card {
        min-height: 120px;
        padding: 1rem 0.5rem;
      }

      .payment-icon {
        font-size: 2.5rem;
      }

      .payment-name {
        font-size: var(--font-size-sm);
      }
    }
  `]
})
export class SaleFormComponent implements OnInit {
  private saleService = inject(SaleService);
  private customerService = inject(CustomerService);
  private productService = inject(ProductService);
  private http = inject(HttpClient);
  private router = inject(Router);

  // Cliente
  modoCliente: 'select' | 'new' = 'select';
  busquedaCliente = '';
  clientesFiltrados: Cliente[] = [];
  infoClienteSeleccionado: Cliente | null = null;
  nuevoCliente = { nombreCompleto: '', numeroDocumento: '', telefono: '', correo: '' };
  guardandoCliente = false;
  clienteCreado = false;

  // Consulta DNI
  consultaDni = '';
  cargandoDni = false;
  errorDni = '';
  dniEncontrado = false;

  venta: CrearVenta = {
    clienteId: 0,
    metodoPago: 'Efectivo',
    detalles: []
  };

  itemsVenta: any[] = [{
    productoId: 0,
    cantidad: 1,
    precioUnitario: 0,
    subtotal: 0
  }];

  clientes: Cliente[] = [];
  productos: Producto[] = [];
  montoTotal = 0;
  montoRecibido: number | null = null;
  mensajeError = '';
  guardando = false;

  // Método de pago
  metodoPagoSeleccionado = 'Efectivo';
  
  pagoConfirmado = false;

  // Boleta
  mostrarModalBoleta = false;
  contenidoBoleta = '';
  boletaBlob: Blob | null = null;
  ventaCreadaId: number | null = null;

  ngOnInit(): void {
    this.cargarClientes();
    this.cargarProductos();
  }

  cargarClientes(): void {
    this.customerService.obtenerClientes().subscribe({
      next: (datos) => {
        this.clientes = datos;
        this.clientesFiltrados = datos;
      },
      error: (err: any) => console.error('Error cargando clientes:', err)
    });
  }

  setModoCliente(modo: 'select' | 'new'): void {
    this.modoCliente = modo;
    this.errorDni = '';
    this.dniEncontrado = false;
    this.clienteCreado = false;
    if (modo === 'select') {
      this.nuevoCliente = { nombreCompleto: '', numeroDocumento: '', telefono: '', correo: '' };
      this.consultaDni = '';
    }
  }

  filtrarClientes(): void {
    const q = this.busquedaCliente.toLowerCase();
    this.clientesFiltrados = this.clientes.filter(c =>
      c.nombreCompleto.toLowerCase().includes(q) ||
      c.numeroDocumento.toLowerCase().includes(q)
    );
  }

  seleccionarCliente(c: Cliente): void {
    this.venta.clienteId = c.id;
    this.infoClienteSeleccionado = c;
  }

  limpiarCliente(): void {
    this.venta.clienteId = 0;
    this.infoClienteSeleccionado = null;
    this.busquedaCliente = '';
    this.clientesFiltrados = [...this.clientes];
  }

  consultarDni(): void {
    if (this.cargandoDni || this.consultaDni.length !== 8) return;
    this.cargandoDni = true;
    this.errorDni = '';
    this.dniEncontrado = false;
    this.http.get<any>(
      `${environment.apiUrl}/dni/${this.consultaDni}`
    ).subscribe({
      next: (data: any) => {
        this.cargandoDni = false;
        this.dniEncontrado = true;
        const nombre = data.nombres || data.name || '';
        const ap = data.apellidoPaterno || data.apellido_paterno || '';
        const am = data.apellidoMaterno || data.apellido_materno || '';
        this.nuevoCliente.nombreCompleto = `${nombre} ${ap} ${am}`.trim();
        this.nuevoCliente.numeroDocumento = data.dni || data.numero || this.consultaDni;
      },
      error: (err: any) => {
        this.cargandoDni = false;
        this.errorDni = err.error?.message || 'DNI no encontrado. Ingresa los datos manualmente.';
        this.nuevoCliente.numeroDocumento = this.consultaDni;
      }
    });
  }

  crearYSeleccionarCliente(): void {
    if (!this.nuevoCliente.nombreCompleto || !this.nuevoCliente.numeroDocumento || !this.nuevoCliente.telefono) return;
    this.guardandoCliente = true;
    const payloadCliente = {
      ...this.nuevoCliente,
      nombreCompleto: (this.nuevoCliente.nombreCompleto || '').trim(),
      numeroDocumento: (this.nuevoCliente.numeroDocumento || '').trim(),
      telefono: (this.nuevoCliente.telefono || '').trim(),
      correo: (this.nuevoCliente.correo || '').trim() || null
    };

    this.customerService.crearCliente(payloadCliente).subscribe({
      next: (creado: Cliente) => {
        this.clientes.push(creado);
        this.clientesFiltrados = [...this.clientes];
        this.venta.clienteId = creado.id;
        this.guardandoCliente = false;
        this.clienteCreado = true;
        this.modoCliente = 'select';
        this.busquedaCliente = creado.nombreCompleto;
        this.filtrarClientes();
        setTimeout(() => { this.clienteCreado = false; }, 3000);
      },
      error: (err: any) => {
        this.guardandoCliente = false;

        const validationErrors = err?.error?.errors;
        const validationMessage = validationErrors
          ? Object.values(validationErrors).flat().join(' | ')
          : '';
        const backendMessage = (err?.error?.message || validationMessage || '').toString();
        const esDuplicado = backendMessage.toLowerCase().includes('documento')
          || backendMessage.toLowerCase().includes('dni')
          || backendMessage.toLowerCase().includes('existe');

        if (esDuplicado) {
          const dni = (this.nuevoCliente.numeroDocumento || '').trim();
          const encontrado = this.clientes.find(c => (c.numeroDocumento || '').trim() === dni);

          if (encontrado) {
            this.venta.clienteId = encontrado.id;
            this.infoClienteSeleccionado = encontrado;
            this.modoCliente = 'select';
            this.busquedaCliente = encontrado.nombreCompleto;
            this.filtrarClientes();
            this.avisoOperacion = 'El cliente ya existe y fue seleccionado para continuar la venta.';
            return;
          }

          // Si no está en la lista local, recargar y reintentar selección por DNI.
          this.customerService.obtenerClientes().subscribe({
            next: (datos) => {
              this.clientes = datos;
              this.clientesFiltrados = [...datos];
              const cliente = this.clientes.find(c => (c.numeroDocumento || '').trim() === dni);
              if (cliente) {
                this.venta.clienteId = cliente.id;
                this.infoClienteSeleccionado = cliente;
                this.modoCliente = 'select';
                this.busquedaCliente = cliente.nombreCompleto;
                this.filtrarClientes();
                this.avisoOperacion = 'El cliente ya existe y fue seleccionado para continuar la venta.';
                return;
              }

              this.avisoOperacion = backendMessage || 'Error al crear el cliente. Verifica los datos ingresados.';
            },
            error: () => {
              this.avisoOperacion = backendMessage || 'Error al crear el cliente. Verifica los datos ingresados.';
            }
          });
          return;
        }

        this.avisoOperacion = backendMessage || 'Error al crear el cliente. Verifica los datos ingresados.';
      }
    });
  }

  cargarProductos(): void {
    this.productService.obtenerProductos().subscribe({
      next: (datos) => {
        this.productos = datos.filter(p => p.stock > 0);
      },
      error: (err: any) => console.error('Error cargando productos:', err)
    });
  }

  onCambioProducto(index: number): void {
    const item = this.itemsVenta[index];
    const producto = this.productos.find(p => p.id === item.productoId);
    
    if (producto) {
      item.precioUnitario = producto.precio;
      item.subtotal = item.cantidad * item.precioUnitario;
      this.calcularTotal();
    }
  }

  calcularTotal(): void {
    this.montoTotal = this.itemsVenta.reduce((sum: number, item: any) => {
      return sum + (item.cantidad * item.precioUnitario);
    }, 0);

    if (this.metodoPagoSeleccionado !== 'Efectivo' && this.importeVerificado !== this.montoTotal) {
      this.pagoConfirmado = false;
      this.venta.idTransaccion = undefined;
    }
    this.itemsVenta.forEach((item: any) => {
      item.subtotal = item.cantidad * item.precioUnitario;
    });
  }

  agregarItem(): void {
    this.itemsVenta.push({ productoId: 0, cantidad: 1, precioUnitario: 0, subtotal: 0 });
  }

  quitarItem(index: number): void {
    this.itemsVenta.splice(index, 1);
    this.calcularTotal();
  }

  puedeEnviar(): boolean {
    return this.venta.clienteId > 0 &&
      this.itemsVenta.length > 0 &&
      this.itemsVenta.every((item: any) => item.productoId > 0 && item.cantidad > 0) &&
      this.montoTotal > 0;
  }

  dialogoPago: ConfiguracionDialogo | null = null;
  errorPago = '';
  avisoOperacion = '';
  private importeVerificado = 0;

  seleccionarMetodoPago(metodo: string): void {
    this.metodoPagoSeleccionado = metodo;
    this.venta.metodoPago = metodo;
    this.venta.idTransaccion = undefined;
    this.pagoConfirmado = metodo === 'Efectivo';
    if (metodo === 'Efectivo') return;
    this.errorPago = '';
    this.dialogoPago = { titulo: 'Verificar pago presencial por ' + metodo,
      descripcion: 'Comprueba el ingreso real en la cuenta del negocio antes de registrar la venta. Adjuntar o ver una constancia no acredita el cobro.', confirmar: 'Registrar verificación', campos: [
        { nombre: 'referencia', etiqueta: 'Referencia real de la operación', tipo: 'text' },
        { nombre: 'importe', etiqueta: 'Importe verificado en soles', tipo: 'number', valor: this.montoTotal.toFixed(2) },
        { nombre: 'verificado', etiqueta: 'Comprobación del ingreso', tipo: 'select', opciones: [{ valor: 'SI', etiqueta: 'He comprobado el ingreso en la cuenta del negocio' }] }
      ] };
  }

  confirmarPagoPresencial(datos: Record<string, string>): void {
    const referencia = datos['referencia']?.trim();
    if (!referencia || Number(datos['importe']) !== Number(this.montoTotal.toFixed(2)) || this.montoTotal <= 0 || datos['verificado'] !== 'SI') {
      this.errorPago = 'Indica la referencia real y verifica el importe completo de la venta.';
      return;
    }
    this.venta.idTransaccion = referencia;
    this.importeVerificado = this.montoTotal;
    this.pagoConfirmado = true;
    this.dialogoPago = null;
    this.avisoOperacion = 'Verificación de pago registrada. Confirma la venta para guardarla.';
  }

  private abrirBoletaPostVenta(ventaId: number): void {
    this.ventaCreadaId = ventaId;

    this.saleService.obtenerBoletaVenta(ventaId).subscribe({
      next: (blob) => {
        this.boletaBlob = blob;
        blob.text().then((texto) => {
          this.contenidoBoleta = texto;
          this.mostrarModalBoleta = true;
          this.guardando = false;
        });
      },
      error: () => {
        this.guardando = false;
        this.avisoOperacion = 'Venta registrada, pero no se pudo obtener la boleta.';
        this.router.navigate(['/sales']);
      }
    });
  }

  descargarBoletaActual(): void {
    if (!this.boletaBlob || !this.ventaCreadaId) return;

    const url = URL.createObjectURL(this.boletaBlob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = `boleta-venta-${this.ventaCreadaId}.txt`;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  cerrarModalBoleta(): void {
    this.mostrarModalBoleta = false;
  }

  finalizarYVolverAVentas(): void {
    this.mostrarModalBoleta = false;
    this.router.navigate(['/sales']);
  }

  onSubmit(): void {
    // Validate payment for digital methods
    if ((this.metodoPagoSeleccionado === 'Yape' || this.metodoPagoSeleccionado === 'Transferencia') && !this.pagoConfirmado) {
      this.avisoOperacion = 'Por favor complete el proceso de pago antes de continuar';
      return;
    }

    this.mensajeError = '';
    this.guardando = true;

    this.venta.detalles = this.itemsVenta.map((item: any) => ({
      productoId: item.productoId,
      cantidad: item.cantidad
    }));

    if (this.metodoPagoSeleccionado === 'Efectivo' &&
        (this.montoRecibido === null || this.montoRecibido < Number(this.montoTotal.toFixed(2)))) {
      this.mensajeError = 'El efectivo recibido debe cubrir el total.';
      this.guardando = false;
      return;
    }
    this.saleService.crearVenta({
      ...this.venta,
      montoRecibido: this.metodoPagoSeleccionado === 'Efectivo' ? this.montoRecibido ?? undefined : undefined
    }).subscribe({
      next: (ventaCreada) => {
        this.abrirBoletaPostVenta(ventaCreada.id);
      },
      error: (err: any) => {
        this.mensajeError = err.error?.message || 'Error al crear la venta. Por favor intente nuevamente.';
        this.guardando = false;
      }
    });
  }

  cancelar(): void {
    this.router.navigate(['/sales']);
  }
}
