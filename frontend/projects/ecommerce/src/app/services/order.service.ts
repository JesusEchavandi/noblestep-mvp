import { tap } from 'rxjs';
import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { environment } from '../../environments/environment';

export interface ItemPedido {
  productoId: number;
  varianteId?: number;
  cantidad: number;
}

export interface ZonaEnvio {
  id: number;
  ciudad: string;
  distrito: string;
  contraentrega: boolean;
}

export interface OpcionesCheckout {
  zonas: ZonaEnvio[];
  zonaObligatoria: boolean;
  yape?: string;
  transferencia?: string;
  yapeHabilitado: boolean;
  transferenciaHabilitada: boolean;
}

export interface CotizacionEnvio {
  items: { productoId: number; varianteId?: number; cantidad: number; precioUnitario: number; subtotal: number }[];
  zonaId: number;
  cotizacionId: string;
  venceUtc: string;
  subtotal: number;
  costoEnvio: number;
  total: number;
  contraentrega: boolean;
}

export interface DatosCrearPedido {
  envioZonaId?: number;
  cotizacionId?: string;
  totalCotizado?: number;
  nombreCompletoCliente: string;
  correoCliente: string;
  telefonoCliente: string;
  direccionCliente: string;
  ciudadCliente: string;
  distritoCliente: string;
  referenciaCliente?: string;
  documentoCliente?: string;
  metodoPago: string;
  detallesPago?: string;
  tipoComprobante: string;
  nombreEmpresa?: string;
  rucEmpresa?: string;
  direccionEmpresa?: string;
  items: ItemPedido[];
}

export interface DetallePedido {
  id: number;
  productoId: number;
  nombreProducto: string;
  codigoProducto: string;
  tallaProducto?: string;
  cantidad: number;
  precioUnitario: number;
  subtotal: number;
}

export interface Pedido {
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
  fechaEntregado?: Date;
  items: DetallePedido[];
}

export interface EvidenciaPago {
  id: number;
  estado: string;
  motivo?: string;
}

@Injectable({
  providedIn: 'root'
})
export class OrderService {
  private pendiente?: { cuerpo: string; archivo?: File; clave: string };
  private apiUrl = `${environment.apiUrl}/ecommerce/orders`;

  constructor(private http: HttpClient) { }

  obtenerZonas(): Observable<OpcionesCheckout> {
    return this.http.get<OpcionesCheckout>(`${environment.apiUrl}/shipping/zones`);
  }

  cotizar(zonaId: number, items: ItemPedido[]): Observable<CotizacionEnvio> {
    return this.http.post<CotizacionEnvio>(`${environment.apiUrl}/checkout/quote`, { zonaId, items });
  }

  solicitarCodigoInvitado(correo: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${environment.apiUrl}/checkout/guest-verification/request`, { correo });
  }

  verificarCodigoInvitado(correo: string, codigo: string): Observable<{ prueba: string }> {
    return this.http.post<{ prueba: string }>(`${environment.apiUrl}/checkout/guest-verification/confirm`, { correo, codigo });
  }

  crearPedido(datosPedido: DatosCrearPedido, archivo?: File, pruebaInvitado?: string): Observable<Pedido> {
    const cuerpo = JSON.stringify(datosPedido);
    if (this.pendiente?.cuerpo !== cuerpo || this.pendiente.archivo !== archivo) {
      this.pendiente = { cuerpo, archivo, clave: crypto.randomUUID() };
    }
    const clave = this.pendiente.clave;
    let contenido: DatosCrearPedido | FormData = datosPedido;
    if (archivo) {
      const formulario = new FormData();
      formulario.append('pedido', cuerpo);
      formulario.append('archivo', archivo);
      contenido = formulario;
    }
    return this.http.post<Pedido>(archivo ? `${this.apiUrl}/with-evidence` : this.apiUrl, contenido, {
      headers: { 'Idempotency-Key': clave, ...(pruebaInvitado ? { 'X-NobleStep-Checkout-Proof': pruebaInvitado } : {}) }
    }).pipe(tap(() => {
      if (this.pendiente?.clave === clave) this.pendiente = undefined;
    }));
  }

  obtenerMisPedidos(): Observable<Pedido[]> {
    return this.http.get<{ datos: Pedido[]; pagina: number; tamanoPagina: number; total: number; totalPaginas: number }>(`${this.apiUrl}/my-orders`).pipe(
      map(res => res.datos)
    );
  }

  obtenerPedido(id: number): Observable<Pedido> {
    return this.http.get<Pedido>(`${this.apiUrl}/${id}`);
  }

  listarEvidencias(id: number, accesoInvitado?: string): Observable<EvidenciaPago[]> {
    return this.http.get<EvidenciaPago[]>(`${this.apiUrl}/${id}/payment-evidence`, {
      headers: accesoInvitado ? { 'X-NobleStep-Guest-Order': accesoInvitado } : {}
    });
  }

  adjuntarEvidencia(id: number, archivo: File, accesoInvitado?: string): Observable<EvidenciaPago> {
    const formulario = new FormData();
    formulario.append('archivo', archivo);
    return this.http.post<EvidenciaPago>(`${this.apiUrl}/${id}/payment-evidence`, formulario, {
      headers: accesoInvitado ? { 'X-NobleStep-Guest-Order': accesoInvitado } : {}
    });
  }

  obtenerBoletaPedido(id: number): Observable<Blob> {
    return this.http.get(`${this.apiUrl}/${id}/receipt`, { responseType: 'blob' });
  }

  descargarBoletaPedido(id: number): Observable<Blob> {
    return this.http.get(`${this.apiUrl}/${id}/receipt?download=true`, { responseType: 'blob' });
  }
}
