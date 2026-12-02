import { Subscription } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { imagenProducto } from '../../models/product-image';
import { Component, OnInit, OnDestroy, DestroyRef, inject, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterModule, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { ShopService } from '../../services/shop.service';
import { CartService } from '../../services/cart.service';
import { NotificationService } from '../../services/notification.service';
import { MetaService } from '../../services/meta.service';
import { Producto } from '../../models/product.model';

@Component({
    selector: 'app-product-detail',
    imports: [CommonModule, RouterModule, FormsModule, DecimalPipe],
    templateUrl: './product-detail.component.html',
    changeDetection: ChangeDetectionStrategy.Eager,
    styleUrls: ['./product-detail.component.css']
})
export class ProductDetailComponent implements OnInit, OnDestroy {
  private readonly destroyRef = inject(DestroyRef);
  private carga?: Subscription;
  private relacionados?: Subscription;
  readonly imagenProducto = imagenProducto;
  producto: Producto | null = null;
  cargando = true;
  error = false;
  cantidad = 1;
  tallaSeleccionada: string | null = null;
  varianteSeleccionadaId: number | null = null;
  productosRelacionados: Producto[] = [];

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private shopService: ShopService,
    private cartService: CartService,
    private notificationService: NotificationService,
    private metaService: MetaService
  ) {}

  ngOnInit() {
    this.route.params.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const id = +params['id'];
      this.cantidad = 1;
      this.tallaSeleccionada = null;
      this.cargarProducto(id);
    });
  }

  ngOnDestroy(): void { this.carga?.unsubscribe(); this.relacionados?.unsubscribe(); }

  cargarProducto(id: number) {
    this.carga?.unsubscribe();
    this.relacionados?.unsubscribe();
    this.productosRelacionados = [];
    this.cargando = true;
    this.error = false;

    this.carga = this.shopService.obtenerProducto(id).subscribe({
      next: (producto) => {
        this.producto = producto;
        this.cargando = false;
        // Si el producto tiene variantes del backend, usarlas
        // Si no (legacy), parsear el campo size como talla única
        const tieneVariantes = producto.tallas && producto.tallas.length > 0;
        if (!tieneVariantes && producto.talla) {
          // Compatibilidad legacy: convertir campo size a variante ficticia
          producto.tallas = [{ varianteId: 0, talla: producto.talla, stock: producto.stock, disponible: producto.stock > 0 }];
        }
        // Auto-seleccionar si solo hay una talla disponible
        const disponibles = (producto.tallas || []).filter(s => s.disponible);
        if (disponibles.length === 1) {
          this.tallaSeleccionada = disponibles[0].talla;
          this.varianteSeleccionadaId = disponibles[0].varianteId || null;
        }


        this.metaService.establecerMetaProducto({
          nombre: producto.nombre,
          descripcion: producto.descripcion || producto.nombreCategoria,
          precioVenta: producto.precioVenta,
          urlImagen: producto.urlImagen
        });

        // Cargar productos relacionados
        this.relacionados = this.shopService.obtenerProductos(producto.categoriaId).subscribe({
          next: (res: any) => {
            const items = res.items || res;
            this.productosRelacionados = items.filter((p: Producto) => p.id !== producto.id).slice(0, 4);
          },
          error: () => {}
        });
      },
      error: () => {
        this.cargando = false;
        this.error = true;
      }
    });
  }

  get productoId(): number { return Number(this.route.snapshot.paramMap.get('id')); }
  get volverCatalogo(): string {
    const destino = this.route.snapshot.queryParamMap.get('returnUrl');
    return destino?.startsWith('/catalog') && !destino.startsWith('//') ? destino : '/catalog';
  }
  regresar(): void { this.router.navigateByUrl(this.volverCatalogo); }

  obtenerPorcentajeDescuento(): number {
    if (!this.producto || !this.producto.precioVenta || this.producto.precioVenta >= this.producto.precio) return 0;
    return Math.round((1 - this.producto.precioVenta / this.producto.precio) * 100);
  }

  seleccionarTalla(talla: string, varianteId: number) {
    this.tallaSeleccionada = talla;
    this.varianteSeleccionadaId = varianteId || null;
  }

  obtenerVarianteSeleccionada() {
    if (!this.producto || !this.tallaSeleccionada) return null;
    return (this.producto.tallas || []).find(s => s.talla === this.tallaSeleccionada) ?? null;
  }

  obtenerStockSeleccionado(): number {
    const variante = this.obtenerVarianteSeleccionada();
    return variante ? variante.stock : (this.producto?.stock ?? 0);
  }

  aumentarCantidad() {
    const maxStock = this.obtenerStockSeleccionado();
    if (this.cantidad < maxStock) {
      this.cantidad++;
    } else {
      this.notificationService.warning(`Stock máximo disponible: ${maxStock}`);
    }
  }

  disminuirCantidad() {
    if (this.cantidad > 1) this.cantidad--;
  }

  agregarAlCarrito() {
    if (!this.producto) return;
    const tieneVariantes = this.producto.tallas && this.producto.tallas.filter(s => s.disponible).length > 0;
    if (tieneVariantes && !this.tallaSeleccionada) {
      this.notificationService.warning('Selecciona una talla para continuar');
      return;
    }
    const variante = this.obtenerVarianteSeleccionada();
    const resultado = this.cartService.agregarAlCarrito(
      this.producto,
      this.cantidad,
      variante && variante.varianteId ? variante : undefined
    );
    if (resultado.success) {
      const label = this.tallaSeleccionada ? ` — Talla ${this.tallaSeleccionada}` : '';
      this.notificationService.success(`✓ ${this.cantidad}x ${this.producto.nombre}${label} agregado al carrito`);
      this.cantidad = 1;
    } else {
      this.notificationService.error(resultado.message);
    }
  }

  esTallaSeleccionada(talla: string): boolean {
    return this.tallaSeleccionada === talla;
  }
}
