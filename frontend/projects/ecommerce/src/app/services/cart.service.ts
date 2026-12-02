import { Injectable } from '@angular/core';
import { BehaviorSubject, catchError, forkJoin, map, Observable, of, throwError } from 'rxjs';
import { ShopService } from './shop.service';
import { Producto, ItemCarrito, TallaProducto } from '../models/product.model';

export { ItemCarrito };

/** Estructura mínima persistida en localStorage — no incluye datos de producto */
interface ItemCarritoLean {
  productoId: number;
  varianteId?: number;
  cantidad: number;
  tallaSeleccionada?: string;
}

@Injectable({
  providedIn: 'root'
})
export class CartService {
  private itemsCarrito: ItemCarrito[] = [];
  private sujetoCarrito = new BehaviorSubject<ItemCarrito[]>([]);

  carrito$ = this.sujetoCarrito.asObservable();

  constructor(private shopService: ShopService) {
    this.cargarCarritoLean();
  }

  /** Persiste solo IDs y cantidades — nunca precios ni datos de producto */
  private guardarCarritoLean(): void {
    const lean: ItemCarritoLean[] = this.itemsCarrito.map(item => ({
      productoId: item.producto.id,
      varianteId: item.varianteId,
      cantidad: item.cantidad,
      tallaSeleccionada: item.tallaSeleccionada
    }));
    localStorage.setItem('cart', JSON.stringify(lean));
    this.sujetoCarrito.next([...this.itemsCarrito]);
  }

  /**
   * Carga el carrito lean desde localStorage.
   * Los ItemCarrito sin producto completo NO se emiten hasta rehidratación.
   */
  private cargarCarritoLean(): void {
    try {
      const saved = localStorage.getItem('cart');
      if (saved) {
        const lean: ItemCarritoLean[] = JSON.parse(saved);
        if (Array.isArray(lean)) {
          this.itemsCarrito = lean
            .filter(i => i && typeof i.productoId === 'number' && typeof i.cantidad === 'number')
            .map(i => ({
              producto: { id: i.productoId } as Producto, // placeholder hasta rehidratación
              varianteId: i.varianteId,
              cantidad: i.cantidad,
              tallaSeleccionada: i.tallaSeleccionada
            }));
        }
      }
    } catch {
      localStorage.removeItem('cart');
    }
  }

  rehidratarCarrito(): Observable<void> {
    const ids = [...new Set(this.itemsCarrito.map(item => item.producto.id))];
    if (!ids.length) return of(undefined);

    const solicitudes = ids.map(id => this.shopService.obtenerProducto(id).pipe(
      catchError(error => error.status === 404 ? of(null) : throwError(() => error))
    ));
    return forkJoin(solicitudes).pipe(map(productos => {
      const porId = new Map(ids.map((id, index) => [id, productos[index]]));
      const actualizados = this.itemsCarrito.flatMap(item => {
        if (!porId.has(item.producto.id)) return [item];
        const producto = porId.get(item.producto.id);
        return producto ? [{ ...item, producto }] : [];
      });
      if (JSON.stringify(actualizados) !== JSON.stringify(this.itemsCarrito)) {
        this.itemsCarrito = actualizados;
        this.guardarCarritoLean();
      }
    }));
  }

  agregarAlCarrito(
    producto: Producto,
    cantidad: number = 1,
    variante?: TallaProducto
  ): { success: boolean; message: string } {
    const tieneVariantes = producto.tallas?.some(talla => talla.varianteId > 0) ?? false;
    if (tieneVariantes && !variante) {
      return { success: false, message: 'Debes seleccionar una talla' };
    }
    const stockDisponible = variante ? variante.stock : producto.stock;
    if (stockDisponible <= 0) {
      return { success: false, message: 'No hay stock disponible para esta talla' };
    }
    const varianteId = variante?.varianteId;
    const itemExistente = this.itemsCarrito.find(item =>
      item.producto.id === producto.id &&
      item.varianteId === varianteId
    );
    if (itemExistente) {
      const nuevaCantidad = itemExistente.cantidad + cantidad;
      if (nuevaCantidad > stockDisponible) {
        return { success: false, message: `Solo hay ${stockDisponible} unidades disponibles en talla ${variante?.talla ?? ''}` };
      }
      itemExistente.cantidad = nuevaCantidad;
    } else {
      if (cantidad > stockDisponible) {
        return { success: false, message: `Solo hay ${stockDisponible} unidades disponibles` };
      }
      this.itemsCarrito.push({
        producto,
        cantidad,
        varianteId: variante?.varianteId,
        tallaSeleccionada: variante?.talla ?? producto.talla
      });
    }
    this.guardarCarritoLean();
    return { success: true, message: 'Producto agregado al carrito' };
  }

  quitarDelCarrito(productoId: number, varianteId?: number): void {
    this.itemsCarrito = this.itemsCarrito.filter(item =>
      !(item.producto.id === productoId &&
        item.varianteId === varianteId)
    );
    this.guardarCarritoLean();
  }

  actualizarCantidad(productoId: number, cantidad: number, varianteId?: number): void {
    const item = this.itemsCarrito.find(item =>
      item.producto.id === productoId &&
      item.varianteId === varianteId
    );
    if (item) {
      if (cantidad <= 0) {
        this.quitarDelCarrito(productoId, varianteId);
      } else {
        item.cantidad = cantidad;
        this.guardarCarritoLean();
      }
    }
  }

  vaciarCarrito(): void {
    this.itemsCarrito = [];
    this.guardarCarritoLean();
  }

  obtenerItemsCarrito(): ItemCarrito[] {
    return [...this.itemsCarrito];
  }

  obtenerCantidadItems(): number {
    return this.itemsCarrito.reduce((total, item) => total + item.cantidad, 0);
  }

  obtenerCantidadItemsLean(): number {
    try {
      const saved = localStorage.getItem('cart');
      if (saved) {
        const lean: ItemCarritoLean[] = JSON.parse(saved);
        if (Array.isArray(lean)) {
          return lean.reduce((sum, i) => sum + (i.cantidad || 0), 0);
        }
      }
    } catch { /* ignore */ }
    return 0;
  }

  obtenerTotal(): number {
    return this.itemsCarrito.reduce(
      (total, item) => total + ((item.producto.precioVenta || item.producto.precio) * item.cantidad),
      0
    );
  }
}
