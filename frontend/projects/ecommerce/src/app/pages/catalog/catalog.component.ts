import { imagenProducto } from '../../models/product-image';
import { Component, OnInit, ChangeDetectionStrategy, DestroyRef, inject } from '@angular/core';
import { CommonModule, DecimalPipe } from '@angular/common';
import { RouterModule, ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, forkJoin, switchMap } from 'rxjs';
import { ShopService } from '../../services/shop.service';
import { Producto, Categoria } from '../../models/product.model';

@Component({
  selector: 'app-catalog', imports: [CommonModule, RouterModule, FormsModule, DecimalPipe],
  templateUrl: './catalog.component.html', styleUrls: ['./catalog.component.css'],
  changeDetection: ChangeDetectionStrategy.Eager
})
export class CatalogComponent implements OnInit {
  readonly imagenProducto = imagenProducto;
  private readonly shop = inject(ShopService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  productos: Producto[] = [];
  categorias: Categoria[] = [];
  marcas: string[] = [];
  tallas: string[] = [];
  cargando = true;
  error = '';
  filtrosAbiertos = false;
  categoriaSeleccionadaId: number | null = null;
  terminoBusqueda = '';
  marca = '';
  talla = '';
  precioMinimo: number | null = null;
  precioMaximo: number | null = null;
  ordenarPor = 'relevancia';
  paginaActual = 1;
  totalItems = 0;
  totalPaginas = 0;
  get catalogUrl(): string { return this.router.url; }

  ngOnInit(): void {
    this.shop.obtenerCategorias().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: categorias => this.categorias = categorias, error: () => this.error = 'No se pudieron cargar las categorías.'
    });
    this.route.queryParamMap.pipe(
      switchMap(params => {
        const numero = (key: string) => {
          const valor = params.get(key);
          return valor !== null && Number.isFinite(Number(valor)) && Number(valor) >= 0 ? Number(valor) : null;
        };
        this.categoriaSeleccionadaId = numero('category');
        this.terminoBusqueda = params.get('search') ?? '';
        this.marca = params.get('brand') ?? '';
        this.talla = params.get('size') ?? '';
        this.precioMinimo = numero('minPrice');
        this.precioMaximo = numero('maxPrice');
        this.ordenarPor = params.get('sort') ?? 'relevancia';
        this.paginaActual = Math.max(1, Math.floor(numero('page') ?? 1));
        this.cargando = true;
        this.error = '';
        return forkJoin({
          resultado: this.shop.obtenerProductos(this.categoriaSeleccionadaId ?? undefined, this.terminoBusqueda || undefined,
            this.precioMinimo ?? undefined, this.precioMaximo ?? undefined, this.paginaActual, 20,
            this.marca || undefined, this.talla || undefined, this.ordenarPor),
          filtros: this.shop.obtenerFiltros(this.categoriaSeleccionadaId ?? undefined, this.terminoBusqueda || undefined)
        }).pipe(catchError(() => { this.error = 'No pudimos cargar los productos. Puedes volver a intentarlo.'; this.cargando = false; return EMPTY; }));
      }), takeUntilDestroyed(this.destroyRef)
    ).subscribe(({ resultado, filtros }) => {
      this.productos = resultado.items;
      this.totalItems = resultado.totalItems;
      this.totalPaginas = resultado.totalPages;
      this.marcas = filtros.marcas;
      this.tallas = filtros.tallas;
      this.cargando = false;
    });
  }

  aplicar(pagina = 1): void {
    if (this.precioMinimo !== null && this.precioMaximo !== null && this.precioMinimo > this.precioMaximo) {
      this.error = 'El precio mínimo debe ser menor o igual al máximo.';
      return;
    }
    this.router.navigate([], { relativeTo: this.route, queryParams: {
      category: this.categoriaSeleccionadaId || null, search: this.terminoBusqueda.trim() || null,
      brand: this.marca || null, size: this.talla || null, minPrice: this.precioMinimo,
      maxPrice: this.precioMaximo, sort: this.ordenarPor === 'relevancia' ? null : this.ordenarPor,
      page: pagina > 1 ? pagina : null
    } });
    this.filtrosAbiertos = false;
  }

  reintentar(): void { window.location.reload(); }
  limpiar(): void { this.router.navigate(['/catalog']); this.filtrosAbiertos = false; }
  get paginas(): number[] {
    const inicio = Math.max(1, this.paginaActual - 2);
    return Array.from({ length: Math.max(0, Math.min(this.totalPaginas, inicio + 4) - inicio + 1) }, (_, i) => inicio + i);
  }
  quitar(tipo: string): void {
    if (tipo === 'brand') this.marca = '';
    if (tipo === 'size') this.talla = '';
    if (tipo === 'category') this.categoriaSeleccionadaId = null;
    if (tipo === 'search') this.terminoBusqueda = '';
    if (tipo === 'price') { this.precioMinimo = null; this.precioMaximo = null; }
    this.aplicar();
  }
}
