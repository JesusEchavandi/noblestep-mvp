import { ConfirmationService } from '../services/confirmation.service';
import { FocusDialogDirective } from '../../../shared/focus-dialog.directive';
import { ActionDialogComponent, ConfiguracionDialogo } from '../../../shared/action-dialog.component';
import { Component, OnInit, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { ProductService } from '../services/product.service';
import { CategoryService } from '../services/category.service';
import { NotificationService } from '../services/notification.service';
import { AuthService } from '../services/auth.service';
import { Producto, VarianteProducto, CrearVariante } from '../models/product.model';
import { Categoria } from '../models/category.model';

@Component({
    selector: 'app-product-list',
    imports: [CommonModule, RouterLink, FormsModule, ActionDialogComponent, FocusDialogDirective],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: `
    <div class="container-fluid">
      @if (dialogoStock; as configuracion) { <ns-action-dialog [configuracion]="configuracion" [procesando]="guardandoStock" [error]="errorStock" (confirmado)="confirmarStock($event)" (cerrado)="cerrarAjusteStock()" /> }
      <div class="d-flex justify-content-between align-items-center mb-4 flex-wrap gap-2">
        <div>
          <h2 class="mb-1">Productos</h2>
          <small class="text-muted">Gestiona precios, stock y estado en tiempo real</small>
        </div>
        @if (esAdmin) {
          <a routerLink="/products/new" class="btn btn-primary">
            Agregar Nuevo Producto
          </a>
        }
      </div>

      <div class="card mb-3">
        <div class="card-body">
          <div class="row g-2 align-items-end">
            <div class="col-md-4">
              <label class="form-label">Buscar</label>
              <input aria-label="Buscar"
                type="text"
                class="form-control"
                placeholder="Nombre, marca o SKU"
                [(ngModel)]="terminoBusqueda"
                (input)="aplicarFiltros()"
                />
            </div>
            <div class="col-md-3">
              <label class="form-label">Categoría</label>
              <select aria-label="Categoría" class="form-select" [(ngModel)]="categoriaSeleccionadaId" (change)="aplicarFiltros()">
                <option [ngValue]="null">Todas</option>
                @for (cat of categorias; track cat) {
                  <option [ngValue]="cat.id">
                    {{ cat.nombre }}
                  </option>
                }
              </select>
            </div>
            <div class="col-md-3">
              <label class="form-label">Estado</label>
              <select aria-label="Estado" class="form-select" [(ngModel)]="filtroEstado" (change)="aplicarFiltros()">
                <option value="all">Todos</option>
                <option value="active">Activos</option>
                <option value="inactive">Inactivos</option>
              </select>
            </div>
            <div class="col-md-2">
              <label class="form-label">Stock</label>
              <select aria-label="Stock" class="form-select" [(ngModel)]="filtroStock" (change)="aplicarFiltros()">
                <option value="all">Todos</option>
                <option value="low">Bajo stock</option>
                <option value="out">Agotados</option>
              </select>
            </div>
          </div>
        </div>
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

          @if (!loading && productosFiltrados.length === 0) {
            <div class="text-center py-5 text-muted">
              <h5>No se encontraron productos</h5>
              <p>Prueba ajustando los filtros o agregando un nuevo producto</p>
            </div>
          }

          @if (!loading && productosFiltrados.length > 0) {
            <div class="table-responsive">
              <table class="table table-hover align-middle">
                <thead>
                  <tr>
                    <th>Producto</th>
                    <th>Categoría</th>
                    <th>Talla</th>
                    <th class="text-end">Precio</th>
                    <th class="text-end">Stock</th>
                    <th>Estado</th>
                    @if (esAdmin) {
                      <th class="text-end">Acciones</th>
                    }
                  </tr>
                </thead>
                <tbody>
                  @for (producto of productosPaginados; track producto) {
                    <tr>
                      <td>
                        <strong>{{ producto.nombre }}</strong>
                        <div class="text-muted small">{{ producto.marca }} · SKU {{ producto.id }}</div>
                      </td>
                      <td>{{ producto.nombreCategoria }}</td>
                      <td>
                        <!-- Si tiene variantes, mostrar badges por talla con su stock -->
                        @if (producto.variantes && producto.variantes.length > 0) {
                          <div class="d-flex flex-wrap gap-1">
                            @for (v of producto.variantes; track v) {
                              <span
                                class="badge"
                                [class.bg-success]="v.stock > 5"
                                [class.bg-danger]="v.stock === 0"
                                [style.background]="(v.stock > 0 && v.stock <= 5) ? '#8b5111' : null"
                                [style.color]="(v.stock > 0 && v.stock <= 5) ? '#fff' : null"
                                [title]="'Stock: ' + v.stock">
                                {{ v.talla }} ({{ v.stock }})
                              </span>
                            }
                          </div>
                        }
                        <!-- Fallback legacy: talla única -->
                        @if (!producto.variantes || producto.variantes.length === 0) {
                          <span>
                            {{ producto.talla || '—' }}
                          </span>
                        }
                      </td>
                      <td class="text-end">
                        S/ {{ producto.precio | number:'1.2-2' }}
                      </td>
                      <td class="text-end">
                        <span [class.text-danger]="producto.stock === 0" [style.color]="(producto.stock > 0 && producto.stock < 10) ? '#8b5111' : null" [style.font-weight]="(producto.stock > 0 && producto.stock < 10) ? '600' : null">
                          {{ producto.stock }}
                        </span>
                        <span class="badge ms-2" [class.bg-danger]="producto.stock === 0" [class.bg-success]="producto.stock >= 10" [style.background]="(producto.stock > 0 && producto.stock < 10) ? '#8b5111' : null" [style.color]="(producto.stock > 0 && producto.stock < 10) ? '#fff' : null">
                          {{ producto.stock === 0 ? 'Agotado' : (producto.stock < 10 ? 'Bajo' : 'Ok') }}
                        </span>
                      </td>
                      <td>
                        <span class="badge" [class.bg-success]="producto.activo" [class.bg-secondary]="!producto.activo">
                          {{ producto.activo ? 'Activo' : 'Inactivo' }}
                        </span>
                      </td>
                      @if (esAdmin) {
                        <td class="text-end">
                          <a [routerLink]="['/products/edit', producto.id]" class="btn btn-sm btn-outline-primary me-1">
                            Editar
                          </a>
                          <button aria-label="Gestionar tallas" (click)="abrirModalVariantes(producto)" class="btn btn-sm btn-outline-info me-1" title="Gestionar tallas">
                            📐 Tallas
                          </button>
                          <button (click)="eliminarProducto(producto.id)" class="btn btn-sm btn-outline-danger">
                            Eliminar
                          </button>
                        </td>
                      }
                    </tr>
                  }
                </tbody>
              </table>
              <!-- Paginación -->
              @if (totalPaginas > 1) {
                <div class="d-flex justify-content-between align-items-center mt-3">
                  <small class="text-muted">
                    {{ (paginaActual-1)*tamanoPagina+1 }}–{{ paginaActual*tamanoPagina > productosFiltrados.length ? productosFiltrados.length : paginaActual*tamanoPagina }} de {{ productosFiltrados.length }}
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
          }
        </div>
      </div>
    </div>

    <!-- Modal Gestión de Tallas/Variantes -->
    @if (mostrarModalVariantes) {
      <div class="modal fade show d-block" style="background:rgba(0,0,0,0.5)">
        <div class="modal-dialog modal-lg modal-dialog-centered">
          <div class="modal-content" nsFocusDialog aria-label="Gestión de tallas" (dismiss)="cerrarModalVariantes()">
            <div class="modal-header">
              <h5 class="modal-title">📐 Tallas — {{ productoSeleccionado?.nombre }}</h5>
              <button type="button" class="btn-close" aria-label="Cerrar gestión de tallas" (click)="cerrarModalVariantes()"></button>
            </div>
            <div class="modal-body">
              <!-- Tabla de variantes existentes -->
              <div class="mb-4">
                <h6 class="fw-bold mb-2">Variantes actuales</h6>
                @if (!productoSeleccionado?.variantes?.length) {
                  <div class="text-muted text-center py-3">
                    Sin variantes. Agrega tallas abajo.
                  </div>
                }
                @if (resumenInventario; as saldo) {
                  <dl class="row mb-3">
                    <dt class="col">Físico</dt><dd class="col">{{ saldo.stockFisico }}</dd>
                    <dt class="col">Reservado</dt><dd class="col">{{ saldo.stockReservado }}</dd>
                    <dt class="col">Disponible</dt><dd class="col">{{ saldo.stockDisponible }}</dd>
                  </dl>
                }
                @if (productoSeleccionado?.variantes?.length) {
                  <table class="table table-sm table-bordered align-middle">
                    <thead class="table-light">
                      <tr>
                        <th>Talla</th>
                        <th class="text-center">Stock</th>
                        <th class="text-center">Estado</th>
                        <th class="text-end">Acciones</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (v of productoSeleccionado?.variantes; track v) {
                        <tr>
                          <td><span class="badge bg-secondary fs-6">{{ v.talla }}</span></td>
                          <td class="text-center">
                            <input [attr.aria-label]="'Existencia física de talla ' + v.talla" type="number" min="0" step="1" class="form-control form-control-sm text-center"
                              style="width:80px;margin:auto"
                              [(ngModel)]="v.stock"
                              (change)="actualizarStockVariante(v)">
                          </td>
                          <td class="text-center">
                            <span class="badge" [class.bg-success]="v.activo" [class.bg-secondary]="!v.activo">
                              {{ v.activo ? 'Activa' : 'Inactiva' }}
                            </span>
                          </td>
                          <td class="text-end">
                            <button [attr.aria-label]="'Eliminar talla ' + v.talla" class="btn btn-sm btn-outline-danger" (click)="eliminarVariante(v)">🗑</button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                }
              </div>
              <!-- Agregar talla individual -->
              <div class="border rounded p-3 mb-3">
                <h6 class="fw-bold mb-3">Agregar talla</h6>
                <div class="row g-2 align-items-end">
                  <div class="col-md-5">
                    <label class="form-label">Talla</label>
                    <select aria-label="Talla" class="form-select" [(ngModel)]="nuevaVariante.talla">
                      <option value="">Selecciona...</option>
                      @for (s of tallasVariante; track s) {
                        <option [value]="s">{{ s }}</option>
                      }
                    </select>
                  </div>
                  <div class="col-md-4">
                    <label class="form-label">Stock inicial</label>
                    <input aria-label="Stock inicial" type="number" min="0" class="form-control" [(ngModel)]="nuevaVariante.stock">
                  </div>
                  <div class="col-md-3">
                    <button class="btn btn-primary w-100" (click)="agregarVariante()" [disabled]="!nuevaVariante.talla || cargandoVariante">
                      {{ cargandoVariante ? 'Guardando...' : '+ Agregar' }}
                    </button>
                  </div>
                </div>
              </div>
              <!-- Agregar todas las tallas de golpe -->
              <div class="border rounded p-3 bg-light">
                <h6 class="fw-bold mb-2">⚡ Agregar rango completo</h6>
                <p class="text-muted small mb-2">Agrega todas las tallas de un rango con el mismo stock inicial.</p>
                <div class="row g-2 align-items-end">
                  <div class="col-md-3">
                    <label class="form-label">Desde</label>
                    <select aria-label="Desde" class="form-select form-select-sm" [(ngModel)]="masivoDesde">
                      @for (s of tallasVariante; track s) {
                        <option [value]="s">{{ s }}</option>
                      }
                    </select>
                  </div>
                  <div class="col-md-3">
                    <label class="form-label">Hasta</label>
                    <select aria-label="Hasta" class="form-select form-select-sm" [(ngModel)]="masivoHasta">
                      @for (s of tallasVariante; track s) {
                        <option [value]="s">{{ s }}</option>
                      }
                    </select>
                  </div>
                  <div class="col-md-3">
                    <label class="form-label">Stock c/u</label>
                    <input aria-label="Stock c/u" type="number" min="0" class="form-control form-control-sm" [(ngModel)]="masivoStock">
                  </div>
                  <div class="col-md-3">
                    <button class="btn btn-outline-primary btn-sm w-100" (click)="agregarVariantesMasivo()" [disabled]="cargandoVariante">
                      Agregar rango
                    </button>
                  </div>
                </div>
              </div>
            </div>
            <div class="modal-footer">
              <button class="btn btn-secondary" (click)="cerrarModalVariantes()">Cerrar</button>
            </div>
          </div>
        </div>
      </div>
    }
    `
})
export class ProductListComponent implements OnInit {
  private readonly confirmaciones = inject(ConfirmationService);
  private productService = inject(ProductService);
  private categoryService = inject(CategoryService);
  private authService = inject(AuthService);
  private notificationService = inject(NotificationService);

  productos: Producto[] = [];
  productosFiltrados: Producto[] = [];
  productosPaginados: Producto[] = [];
  categorias: Categoria[] = [];
  loading = true;
  esAdmin = this.authService.tieneRol('Administrador');

  // Modal de variantes
  mostrarModalVariantes = false;
  productoSeleccionado: Producto | null = null;
  resumenInventario: { stockFisico: number; stockReservado: number; stockDisponible: number; sizes?: { variantId: number; stockFisico: number }[] } | null = null;
  cargandoVariante = false;
  nuevaVariante: CrearVariante = { talla: '', stock: 0 };
  tallasVariante = ['35','36','37','38','39','40','41','42','43','44','45','46'];
  masivoDesde = '38';
  masivoHasta = '44';
  masivoStock = 10;

  terminoBusqueda = '';
  categoriaSeleccionadaId: number | null = null;
  filtroEstado: 'all' | 'active' | 'inactive' = 'all';
  filtroStock: 'all' | 'low' | 'out' = 'all';

  // Paginación
  paginaActual = 1;
  tamanoPagina = 10;
  totalPaginas = 1;
  paginas: number[] = [];

  ngOnInit(): void {
    this.cargarCategorias();
    this.cargarProductos();
  }

  cargarCategorias(): void {
    this.categoryService.obtenerCategorias().subscribe({
      next: (datos) => {
        this.categorias = datos;
      },
      error: (err: any) => console.error('Error cargando categorías:', err)
    });
  }

  cargarProductos(): void {
    this.loading = true;
    this.productService.obtenerProductos().subscribe({
      next: (datos) => {
        this.productos = datos;
        this.aplicarFiltros();
        this.loading = false;
      },
      error: (err: any) => {
        console.error('Error cargando productos:', err);
        this.loading = false;
      }
    });
  }

  aplicarFiltros(): void {
    let filtrados = [...this.productos];
    if (this.terminoBusqueda) {
      const termino = this.terminoBusqueda.toLowerCase();
      filtrados = filtrados.filter(p =>
        p.nombre.toLowerCase().includes(termino) ||
        p.marca.toLowerCase().includes(termino) ||
        p.id.toString().includes(termino)
      );
    }
    if (this.categoriaSeleccionadaId) filtrados = filtrados.filter(p => p.categoriaId === this.categoriaSeleccionadaId);
    if (this.filtroEstado !== 'all') filtrados = filtrados.filter(p => this.filtroEstado === 'active' ? p.activo : !p.activo);
    if (this.filtroStock === 'low') filtrados = filtrados.filter(p => p.stock > 0 && p.stock < 10);
    else if (this.filtroStock === 'out') filtrados = filtrados.filter(p => p.stock === 0);
    this.productosFiltrados = filtrados;
    this.paginaActual = 1;
    this.actualizarPaginacion();
  }

  actualizarPaginacion(): void {
    this.totalPaginas = Math.ceil(this.productosFiltrados.length / this.tamanoPagina);
    this.paginas = Array.from({ length: this.totalPaginas }, (_, i) => i + 1);
    const inicio = (this.paginaActual - 1) * this.tamanoPagina;
    this.productosPaginados = this.productosFiltrados.slice(inicio, inicio + this.tamanoPagina);
  }

  irAPagina(pagina: number): void {
    if (pagina < 1 || pagina > this.totalPaginas) return;
    this.paginaActual = pagina;
    this.actualizarPaginacion();
  }

  async eliminarProducto(id: number): Promise<void> {
    if (await this.confirmaciones.confirmar('¿Está seguro que desea eliminar este producto?')) {
      this.productService.eliminarProducto(id).subscribe({
        next: () => {
          this.notificationService.success('Producto eliminado');
          this.cargarProductos();
        },
        error: () => this.notificationService.error('Error al eliminar producto')
      });
    }
  }

  // ── Variantes ────────────────────────────────────────────
  abrirModalVariantes(producto: Producto): void {
    this.productoSeleccionado = { ...producto, variantes: producto.variantes ? [...producto.variantes] : [] };
    this.resumenInventario = null;
    this.actualizarResumenInventario(producto.id);
    this.nuevaVariante = { talla: '', stock: 0 };
    this.mostrarModalVariantes = true;
    // Cargar variantes frescas del servidor
    this.productService.obtenerVariantes(producto.id).subscribe({
      next: (variantes) => { if (this.productoSeleccionado) this.productoSeleccionado.variantes = variantes; }
    });
  }

  cerrarModalVariantes(): void {
    this.mostrarModalVariantes = false;
    this.productoSeleccionado = null;
    this.resumenInventario = null;
    this.cargarProductos(); // refrescar stock totales
  }

  agregarVariante(): void {
    if (!this.productoSeleccionado || !this.nuevaVariante.talla) return;
    this.cargandoVariante = true;
    this.productService.agregarVariante(this.productoSeleccionado.id, this.nuevaVariante).subscribe({
      next: (v) => {
        this.productoSeleccionado!.variantes = [...(this.productoSeleccionado!.variantes || []), v];
        this.nuevaVariante = { talla: '', stock: 0 };
        this.cargandoVariante = false;
        this.notificationService.success(`Talla ${v.talla} agregada`);
      },
      error: (err: any) => {
        this.cargandoVariante = false;
        this.notificationService.error(err?.error?.message || 'Error al agregar talla');
      }
    });
  }

  agregarVariantesMasivo(): void {
    if (!this.productoSeleccionado) return;
    const desdeIdx = this.tallasVariante.indexOf(this.masivoDesde);
    const hastaIdx = this.tallasVariante.indexOf(this.masivoHasta);
    if (desdeIdx < 0 || hastaIdx < 0 || desdeIdx > hastaIdx) {
      this.notificationService.warning('Rango de tallas inválido');
      return;
    }
    const tallas = this.tallasVariante.slice(desdeIdx, hastaIdx + 1).map(talla => ({ talla, stock: this.masivoStock }));
    this.cargandoVariante = true;
    this.productService.agregarVariantesMasivo(this.productoSeleccionado.id, tallas).subscribe({
      next: (variantes) => {
        this.productoSeleccionado!.variantes = variantes;
        this.cargandoVariante = false;
        this.notificationService.success(`${variantes.length} tallas agregadas`);
      },
      error: () => {
        this.cargandoVariante = false;
        this.notificationService.error('Error al agregar tallas en bloque');
      }
    });
  }

  dialogoStock: ConfiguracionDialogo | null = null;
  guardandoStock = false;
  errorStock = '';
  private ajusteStock?: { productoId: number; variante: VarianteProducto; clave: string; contenido?: string };

  actualizarStockVariante(variante: VarianteProducto): void {
    if (!this.productoSeleccionado || this.guardandoStock) return;
    if (!this.resumenInventario?.sizes?.some(v => v.variantId === variante.id)) {
      this.notificationService.error('Espera a que se cargue el saldo físico y reservado antes de ajustar.');
      return;
    }
    this.ajusteStock = { productoId: this.productoSeleccionado.id, variante, clave: crypto.randomUUID() };
    this.errorStock = '';
    this.dialogoStock = { titulo: 'Ajustar inventario', descripcion: 'Talla ' + variante.talla + '. El ajuste quedará registrado con su motivo.', confirmar: 'Registrar ajuste', campos: [
      { nombre: 'cantidad', etiqueta: 'Existencia física final', tipo: 'number', valor: String(this.resumenInventario?.sizes?.find(v => v.variantId === variante.id)?.stockFisico ?? variante.stock), minimo: 0, paso: 1 },
      { nombre: 'motivo', etiqueta: 'Motivo del ajuste', tipo: 'textarea', longitudMaxima: 160 }
    ] };
  }

  cerrarAjusteStock(): void {
    if (this.guardandoStock) return;
    const producto = this.productoSeleccionado;
    this.dialogoStock = null;
    this.ajusteStock = undefined;
    if (producto) this.productService.obtenerVariantes(producto.id).subscribe({
      next: variantes => producto.variantes = variantes,
      error: () => this.notificationService.error('No se pudo actualizar el inventario. Vuelve a abrir el producto.')
    });
  }

  confirmarStock(datos: Record<string, string>): void {
    if (!this.ajusteStock || this.guardandoStock) return;
    const cantidad = Number(datos['cantidad']);
    const motivo = datos['motivo']?.trim();
    if (!Number.isSafeInteger(cantidad) || cantidad < 0 || !motivo || motivo.length > 160) {
      this.errorStock = 'Indica una cantidad entera y un motivo de hasta 160 caracteres.';
      return;
    }
    const contenido = JSON.stringify({ cantidad, motivo });
    if (this.ajusteStock.contenido && this.ajusteStock.contenido !== contenido) this.ajusteStock.clave = crypto.randomUUID();
    this.ajusteStock.contenido = contenido;
    const { productoId, variante, clave } = this.ajusteStock;
    this.guardandoStock = true;
    this.errorStock = '';
    this.productService.actualizarStockVariante(productoId, variante.id, cantidad, motivo, variante.stock, clave).subscribe({
      next: () => {
        this.guardandoStock = false;
        this.cerrarAjusteStock();
        this.actualizarResumenInventario(productoId);
        this.notificationService.success('Inventario de talla ' + variante.talla + ' actualizado');
      },
      error: err => {
        this.guardandoStock = false;
        this.errorStock = err.error?.message ?? 'No se pudo guardar el ajuste. Revisa la cantidad e inténtalo nuevamente.';
      }
    });
  }

  private actualizarResumenInventario(productoId: number): void {
    this.productService.obtenerResumenInventario(productoId).subscribe({
      next: resumen => {
        if (this.productoSeleccionado?.id === productoId) this.resumenInventario = resumen;
      },
      error: () => {
        if (this.productoSeleccionado?.id === productoId) this.resumenInventario = null;
      }
    });
  }

  async eliminarVariante(variante: VarianteProducto): Promise<void> {
    if (!this.productoSeleccionado) return;
    if (!(await this.confirmaciones.confirmar(`¿Eliminar talla ${variante.talla}?`))) return;
    this.productService.eliminarVariante(this.productoSeleccionado.id, variante.id).subscribe({
      next: () => {
        this.productoSeleccionado!.variantes = this.productoSeleccionado!.variantes!.filter(v => v.id !== variante.id);
        this.notificationService.success(`Talla ${variante.talla} eliminada`);
      },
      error: () => this.notificationService.error('Error al eliminar talla')
    });
  }
}
