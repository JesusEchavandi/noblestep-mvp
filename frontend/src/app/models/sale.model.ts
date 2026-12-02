export interface Venta {
  id: number;
  clienteId: number;
  nombreCliente: string;
  fechaVenta: Date;
  total: number;
  estado: string;
  metodoPago: string | null;
  montoRecibido?: number | null;
  vuelto?: number | null;
  estadoPago?: string;
  idTransaccion?: string;
  detalles: DetalleVenta[];
}

export interface DetalleVenta {
  productoId: number;
  nombreProducto: string;
  cantidad: number;
  precioUnitario: number;
  subtotal: number;
}

export interface CrearVenta {
  montoRecibido?: number;
  clienteId: number;
  metodoPago: string;
  idTransaccion?: string;
  detalles: CrearDetalleVenta[];
}

export interface CrearDetalleVenta {
  productoId: number;
  cantidad: number;
}
