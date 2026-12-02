import { imagenProducto } from '../../models/product-image';
import { Component, OnInit, ChangeDetectionStrategy, DestroyRef, inject } from '@angular/core';
import { CommonModule, DecimalPipe } from '@angular/common';
import { RouterModule, Router } from '@angular/router';
import { CartService } from '../../services/cart.service';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ItemCarrito, Producto } from '../../models/product.model';
import { catchError, exhaustMap, fromEvent, merge, of, timer } from 'rxjs';

@Component({
    selector: 'app-cart',
    imports: [CommonModule, RouterModule, DecimalPipe],
    templateUrl: './cart.component.html',
    changeDetection: ChangeDetectionStrategy.Eager,
    styleUrls: ['./cart.component.css']
})
export class CartComponent implements OnInit {
  itemsCarrito: ItemCarrito[] = [];
  private readonly destroyRef = inject(DestroyRef);

  constructor(
    private cartService: CartService,
    private router: Router
  ) {}

  ngOnInit() {
    this.cartService.carrito$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(items => {
      this.itemsCarrito = items;
    });
    merge(timer(0, 15000), fromEvent(window, 'focus')).pipe(
      exhaustMap(() => this.cartService.rehidratarCarrito().pipe(
        catchError(() => { console.warn('No se pudo actualizar el carrito.'); return of(undefined); })
      )),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe();
  }

  cargarCarrito() {
    this.itemsCarrito = this.cartService.obtenerItemsCarrito();
  }

  actualizarCantidad(productoId: number, cantidad: number, varianteId?: number) {
    if (cantidad > 0) {
      // Validar que no supere el stock disponible de la variante
      const item = this.itemsCarrito.find(i => i.producto.id === productoId && i.varianteId === varianteId);
      if (item) {
        const variante = item.varianteId
          ? item.producto.tallas?.find(s => s.varianteId === item.varianteId)
          : null;
        const maxStock = variante ? variante.stock : item.producto.stock;
        if (cantidad > maxStock) {
          cantidad = maxStock;
        }
      }
      this.cartService.actualizarCantidad(productoId, cantidad, varianteId);
    }
  }

  quitarItem(productoId: number, varianteId?: number) {
    if (confirm('¿Estás seguro de eliminar este producto del carrito?')) {
      this.cartService.quitarDelCarrito(productoId, varianteId);
    }
  }

  vaciarCarrito() {
    if (confirm('¿Estás seguro de vaciar todo el carrito?')) {
      this.cartService.vaciarCarrito();
    }
  }

  obtenerSubtotal(): number {
    return this.cartService.obtenerTotal();
  }

  obtenerTotal(): number {
    return this.obtenerSubtotal();
  }

  formatearPrecio(precio: number): string {
    return `S/ ${precio.toFixed(2)}`;
  }

  obtenerImagenProducto(producto: Producto): string { return imagenProducto(producto); }

  irAlCheckout() {
    // Redirigir a la página de checkout para completar el pago
    this.router.navigate(['/checkout']);
  }

  consultarStock() {
    // Generar mensaje de WhatsApp para consulta de stock
    const mensaje = this.generarMensajeConsultaStock();
    const telefono = '51999999999'; // Número de WhatsApp de la tienda (cambiar por el real)
    const url = `https://wa.me/${telefono}?text=${encodeURIComponent(mensaje)}`;
    window.open(url, '_blank');
  }

  generarMensajeConsultaStock(): string {
    let mensaje = '¡Hola! Me gustaría consultar la disponibilidad de los siguientes productos:\n\n';

    this.itemsCarrito.forEach((item, index) => {
      const talla = item.tallaSeleccionada ? ` — Talla ${item.tallaSeleccionada}` : '';
      mensaje += `${index + 1}. ${item.producto.nombre}${talla}\n`;
      mensaje += `   Cantidad deseada: ${item.cantidad}\n\n`;
    });

    mensaje += '¿Están disponibles para entrega inmediata?';
    return mensaje;
  }
}
