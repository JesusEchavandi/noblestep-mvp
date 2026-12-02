import { FocusDialogDirective } from '../../../../../../shared/focus-dialog.directive';
import { Component, OnInit, ChangeDetectionStrategy, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, fromEvent, merge, Subject, switchMap, timer } from 'rxjs';

import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { EcommerceAuthService, ClienteEcommerce } from '../../services/ecommerce-auth.service';
import { OrderService, Pedido } from '../../services/order.service';
import { NotificationService } from '../../services/notification.service';
import { PaymentEvidenceComponent } from './payment-evidence.component';

@Component({
    selector: 'app-account',
    imports: [FormsModule, RouterModule, PaymentEvidenceComponent, FocusDialogDirective],
    templateUrl: './account.component.html',
    changeDetection: ChangeDetectionStrategy.Eager,
    styleUrls: ['./account.component.css']
})
export class AccountComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly actualizarPedidos = new Subject<void>();
  private readonly nombreRegex = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,100}$/;
  private readonly telefonoRegex = /^\d{9}$/;

  pedidoDetalle: Pedido | null = null;
  cliente: ClienteEcommerce | null = null;
  pedidos: Pedido[] = [];
  pestanaActiva: 'pedidos' | 'perfil' | 'configuracion' = 'pedidos';
  cargando = false;
  editandoPerfil = false;
  guardandoPerfil = false;
  errorPerfil = '';
  mensajePerfil = '';
  errorPedidos = '';

  // Boleta de pedidos
  mostrarModalBoleta = false;
  cargandoBoleta = false;
  boletaError = '';
  contenidoBoleta = '';
  boletaBlob: Blob | null = null;
  pedidoBoleta: Pedido | null = null;

  formularioPerfil = {
    nombreCompleto: '',
    telefono: '',
    numeroDocumento: '',
    direccion: '',
    ciudad: '',
    distrito: ''
  };

  constructor(
    private authService: EcommerceAuthService,
    private orderService: OrderService,
    private notificationService: NotificationService,
    private router: Router
  ) {}

  ngOnInit() {
    this.authService.clienteActual$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(cliente => {
      this.cliente = cliente;
      if (cliente && !this.editandoPerfil) {
        this.formularioPerfil = {
          nombreCompleto: cliente.nombreCompleto,
          telefono: cliente.telefono || '',
          numeroDocumento: cliente.numeroDocumento || '',
          direccion: cliente.direccion || '',
          ciudad: cliente.ciudad || '',
          distrito: cliente.distrito || ''
        };
      }
    });

    this.cargando = true;
    merge(timer(0, 15000), fromEvent(window, 'focus'), this.actualizarPedidos).pipe(
      switchMap(() => this.orderService.obtenerMisPedidos().pipe(catchError(() => {
        this.cargando = false;
        this.errorPedidos = 'No se pudieron actualizar los pedidos. Tus datos anteriores se conservan.';
        return EMPTY;
      }))),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe(pedidos => {
      this.errorPedidos = '';
      this.pedidos = pedidos;
      if (this.pedidoDetalle) this.pedidoDetalle = pedidos.find(p => p.id === this.pedidoDetalle!.id) ?? null;
      this.cargando = false;
    });
  }

  cargarPedidos() {
    this.actualizarPedidos.next();
  }

  establecerPestanaActiva(pestana: 'pedidos' | 'perfil' | 'configuracion') {
    if (this.guardandoPerfil) return;
    this.pestanaActiva = pestana;
    if (this.editandoPerfil) this.alternarEditarPerfil();
  }

  alternarEditarPerfil() {
    if (this.guardandoPerfil) return;
    this.errorPerfil = '';
    this.mensajePerfil = '';
    const cliente = this.authService.obtenerClienteActual();
    if (cliente) this.formularioPerfil = {
      nombreCompleto: cliente.nombreCompleto, telefono: cliente.telefono ?? '', numeroDocumento: cliente.numeroDocumento ?? '',
      direccion: cliente.direccion ?? '', ciudad: cliente.ciudad ?? '', distrito: cliente.distrito ?? ''
    };
    this.editandoPerfil = !this.editandoPerfil;
  }

  guardarPerfil() {
    if (this.guardandoPerfil) return;
    this.errorPerfil = '';
    this.mensajePerfil = '';
    this.formularioPerfil.nombreCompleto = this.formularioPerfil.nombreCompleto.trim();
    this.formularioPerfil.telefono = (this.formularioPerfil.telefono || '').replace(/\D/g, '');
    this.formularioPerfil.numeroDocumento = (this.formularioPerfil.numeroDocumento || '').replace(/\D/g, '');
    this.formularioPerfil.direccion = (this.formularioPerfil.direccion || '').trim();
    this.formularioPerfil.ciudad = (this.formularioPerfil.ciudad || '').trim();
    this.formularioPerfil.distrito = (this.formularioPerfil.distrito || '').trim();

    if (!this.formularioPerfil.nombreCompleto) {
      this.mostrarErrorPerfil('El nombre es requerido');
      return;
    }

    if (!this.nombreRegex.test(this.formularioPerfil.nombreCompleto)) {
      this.mostrarErrorPerfil('El nombre solo debe contener letras y espacios');
      return;
    }

    if (this.formularioPerfil.telefono && !this.telefonoRegex.test(this.formularioPerfil.telefono)) {
      this.mostrarErrorPerfil('El teléfono debe tener exactamente 9 dígitos');
      return;
    }

    if (this.formularioPerfil.numeroDocumento && !/^(\d{8}|\d{11})$/.test(this.formularioPerfil.numeroDocumento)) {
      this.mostrarErrorPerfil('El documento debe tener 8 u 11 dígitos');
      return;
    }

    this.guardandoPerfil = true;
    this.authService.actualizarPerfil(this.formularioPerfil).subscribe({
      next: (cliente) => {
        this.guardandoPerfil = false;
        this.editandoPerfil = false;
        this.mensajePerfil = 'Perfil actualizado correctamente.';
      },
      error: (error) => {
        this.guardandoPerfil = false;
        this.mostrarErrorPerfil('No se pudo guardar el perfil. Tus cambios se conservan; vuelve a intentarlo.');
      }
    });
  }

  private mostrarErrorPerfil(mensaje: string): void {
    this.errorPerfil = mensaje;
    requestAnimationFrame(() => document.getElementById('error-perfil')?.focus());
  }

  cerrarSesion() {
    this.authService.cerrarSesion();
    this.notificationService.success('Sesión cerrada');
    this.router.navigate(['/']);
  }

  obtenerColorEstado(estado: string): string {
    const colores: { [key: string]: string } = {
      'Pendiente': '#f59e0b',
      'EnProceso': '#3b82f6',
      'Enviado': '#8b5cf6',
      'Entregado': '#10b981',
      'Cancelado': '#ef4444',
      'Reembolsado': '#6b7280'
    };
    return colores[estado] || '#6b7280';
  }

  obtenerTextoEstado(estado: string): string {
    const textos: { [key: string]: string } = {
      'Pendiente': 'Pendiente',
      'EnProceso': 'En preparación',
      'Confirmado': 'Confirmado',
      'EnPreparacion': 'En preparación',
      'Enviado': 'Enviado',
      'Entregado': 'Entregado',
      'Cancelado': 'Cancelado',
      'Vencido': 'Vencido',
      'Devuelto': 'Devuelto',
      'IncidenciaEntrega': 'Incidencia de entrega',
      'ReembolsoPendiente': 'Reembolso pendiente',
      'Reembolsado': 'Reembolsado'
    };
    return textos[estado] || estado;
  }

  obtenerTextoEstadoPago(estado: string): string {
    const textos: { [key: string]: string } = {
      'Pendiente': 'Pendiente',
      'EnRevision': 'En revisión',
      'Rechazado': 'Rechazado',
      'Pagado': 'Pagado',
      'Fallido': 'Fallido',
      'Vencido': 'Vencido',
      'Devuelto': 'Devuelto',
      'IncidenciaEntrega': 'Incidencia de entrega',
      'ReembolsoPendiente': 'Reembolso pendiente',
      'Reembolsado': 'Reembolsado'
    };
    return textos[estado] || estado;
  }

  permiteAdjuntarComprobante(pedido: Pedido): boolean {
    return ['yape', 'transfer'].includes(pedido.metodoPago) &&
      ['Pendiente', 'Confirmado', 'EnPreparacion', 'EnProceso'].includes(pedido.estadoPedido) &&
      ['Pendiente', 'Fallido', 'Rechazado'].includes(pedido.estadoPago);
  }

  confirmarComprobante(pedido: Pedido): void {
    pedido.estadoPago = 'EnRevision';
    this.notificationService.success('Comprobante enviado para revisión.');
  }

  formatearPrecio(precio: number): string {
    return `S/ ${precio.toFixed(2)}`;
  }

  formatearFecha(fecha: Date | string): string {
    return new Date(fecha).toLocaleDateString('es-PE', {
      year: 'numeric',
      month: 'long',
      day: 'numeric',
      timeZone: 'America/Lima'
    });
  }

  obtenerIconoEstadoPedido(estado: string): string {
    const iconos: { [key: string]: string } = {
      'Pendiente': '⏳',
      'EnProceso': '📦',
      'Enviado': '🚚',
      'Entregado': '✅',
      'Cancelado': '❌',
      'Reembolsado': '🔄'
    };
    return iconos[estado] || '📋';
  }

  obtenerNombreMetodoPago(metodo: string): string {
    const metodos: { [key: string]: string } = {
      'yape': 'Yape',
      'card': 'Tarjeta',
      'transfer': 'Transferencia'
    };
    return metodos[metodo] || metodo;
  }

  verDetallesPedido(pedido: Pedido) {
    this.pedidoDetalle = pedido;
  }

  verBoletaPedido(pedido: Pedido) {
    this.pedidoBoleta = pedido;
    this.mostrarModalBoleta = true;
    this.cargandoBoleta = true;
    this.boletaError = '';
    this.contenidoBoleta = '';
    this.boletaBlob = null;

    this.orderService.obtenerBoletaPedido(pedido.id).subscribe({
      next: (blob) => {
        if (this.pedidoBoleta?.id !== pedido.id) return;
        this.boletaBlob = blob;
        blob.text().then((txt) => {
          if (this.pedidoBoleta?.id !== pedido.id) return;
          this.contenidoBoleta = txt;
          this.cargandoBoleta = false;
        });
      },
      error: () => {
        if (this.pedidoBoleta?.id !== pedido.id) return;
        this.boletaError = 'No se pudo cargar la constancia del pedido. Puedes volver a intentarlo.';
        this.cargandoBoleta = false;
      }
    });
  }

  descargarBoletaPedido(pedido: Pedido) {
    this.orderService.descargarBoletaPedido(pedido.id).subscribe({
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
        this.notificationService.error('No se pudo descargar la boleta del pedido');
      }
    });
  }

  descargarBoletaActual() {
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

  cerrarModalBoleta() {
    this.mostrarModalBoleta = false;
    this.cargandoBoleta = false;
    this.boletaError = '';
    this.contenidoBoleta = '';
    this.boletaBlob = null;
    this.pedidoBoleta = null;
  }

  rastrearPedido(numeroPedido: string) {
    this.pedidoDetalle = this.pedidos.find(p => p.numeroPedido === numeroPedido) ?? null;
  }
}
