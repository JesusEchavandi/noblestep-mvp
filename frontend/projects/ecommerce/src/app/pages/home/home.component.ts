import { imagenProducto } from '../../models/product-image';
import { Component, OnInit, ChangeDetectionStrategy, DestroyRef, inject } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterModule } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, exhaustMap, fromEvent, merge, timer } from 'rxjs';
import { ShopService } from '../../services/shop.service';
import { MetaService } from '../../services/meta.service';
import { Producto, Categoria } from '../../models/product.model';

@Component({
  selector: 'app-home', imports: [DecimalPipe, RouterModule], templateUrl: './home.component.html',
  styleUrls: ['./home.component.css'], changeDetection: ChangeDetectionStrategy.Eager
})
export class HomeComponent implements OnInit {
  readonly imagenProducto = imagenProducto;
  private readonly destroyRef = inject(DestroyRef);
  private readonly shop = inject(ShopService);
  private readonly meta = inject(MetaService);
  productosDestacados: Producto[] = [];
  categorias: Categoria[] = [];
  cargando = true;
  error = '';

  ngOnInit(): void {
    this.meta.actualizarMetaEtiquetas({ titulo: 'NobleStep — Tu siguiente paso', descripcion: 'Encuentra calzado para tu estilo y conoce el total de tu compra antes de confirmar.', tipo: 'website' });
    this.shop.obtenerCategorias().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: categorias => this.categorias = categorias,
      error: () => this.error = 'No se pudieron cargar las categorías.'
    });
    merge(timer(0, 15000), fromEvent(window, 'focus')).pipe(
      exhaustMap(() => this.shop.obtenerProductosDestacados().pipe(catchError(() => {
        this.cargando = false;
        this.error = 'No se pudo actualizar la colección. Puedes abrir el catálogo e intentarlo nuevamente.';
        return EMPTY;
      }))), takeUntilDestroyed(this.destroyRef)
    ).subscribe(productos => { this.productosDestacados = productos; this.cargando = false; this.error = ''; });
  }
}
