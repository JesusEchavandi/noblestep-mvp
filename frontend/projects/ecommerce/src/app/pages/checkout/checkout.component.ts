import { imagenProducto } from '../../models/product-image';
import { catchError, exhaustMap, fromEvent, merge, of, switchMap, timer } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Component, OnInit, ChangeDetectionStrategy, DestroyRef, inject } from '@angular/core';
import { CommonModule, DecimalPipe } from '@angular/common';
import { RouterModule, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { CartService, ItemCarrito } from '../../services/cart.service';
import { NotificationService } from '../../services/notification.service';
import { OrderService, DatosCrearPedido, CotizacionEnvio, ZonaEnvio, OpcionesCheckout } from '../../services/order.service';
import { EcommerceAuthService } from '../../services/ecommerce-auth.service';
import { Producto } from '../../models/product.model';

@Component({
    selector: 'app-checkout',
    imports: [CommonModule, RouterModule, FormsModule, DecimalPipe],
    templateUrl: './checkout.component.html',
    changeDetection: ChangeDetectionStrategy.Eager,
    styleUrls: ['./checkout.component.css']
})
export class CheckoutComponent implements OnInit {
  paso = 1;
  errorPaso = '';
  private cotizacionRevisada = '';

  private firmaCotizacion(cotizacion: CotizacionEnvio): string {
    return JSON.stringify({ zona: cotizacion.zonaId, envio: cotizacion.costoEnvio, total: cotizacion.total,
      items: [...cotizacion.items].sort((a, b) => a.productoId - b.productoId || (a.varianteId ?? 0) - (b.varianteId ?? 0)) });
  }

  irPaso(paso: number): void {
    if (this.procesando || paso < 1 || paso > this.paso) return;
    this.paso = paso;
    this.errorPaso = '';
    this.enfocarPaso();
  }

  continuarPaso(): void {
    this.errorPaso = '';
    if (this.paso === 1) {
      if (!this.nombreRegex.test(this.datosCliente.nombreCompleto.trim()) ||
          !this.telefonoRegex.test(this.datosCliente.telefono) || !this.correoValido) {
        this.errorPaso = 'Revisa tu nombre, un teléfono de nueve dígitos y tu correo.';
        return;
      }
      if (this.esInvitado && !this.pruebaInvitado) {
        this.errorPaso = 'Verifica tu correo antes de continuar.';
        return;
      }
      this.paso = 2;
    } else if (this.paso === 2) {
      if (!this.cotizacion || !this.datosCliente.direccion.trim()) {
        this.errorPaso = 'Selecciona un distrito y escribe tu dirección de entrega.';
        return;
      }
      this.cotizacionRevisada = this.firmaCotizacion(this.cotizacion);
      this.paso = 3;
    }
    this.enfocarPaso();
  }

  private enfocarPaso(): void {
    requestAnimationFrame(() => {
      const elemento = document.querySelector<HTMLElement>('.form-card:not([hidden])');
      elemento?.setAttribute('tabindex', '-1');
      elemento?.focus({ preventScroll: true });
      elemento?.scrollIntoView({ block: 'start', behavior: 'smooth' });
    });
  }
  private readonly nombreRegex = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,120}$/;
  private readonly telefonoRegex = /^\d{9}$/;
  private readonly emailRegex = /^[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}$/;
  private readonly rucRegex = /^(10|20)\d{9}$/;

  itemsCarrito: ItemCarrito[] = [];
  zonas: ZonaEnvio[] = [];
  zonaId: number | null = null;
  cotizacion: CotizacionEnvio | null = null;
  zonasCargadas = false;
  zonaObligatoria = true;
  opciones: OpcionesCheckout | null = null;
  
  // Datos del cliente
  datosCliente = {
    nombreCompleto: '',
    correo: '',
    telefono: '',
    direccion: '',
    ciudad: '',
    distrito: '',
    referencia: ''
  };
  
  // Método de pago seleccionado
  metodoPago: 'yape' | 'transfer' | 'efectivo' = 'yape';
  
  // Datos de pago
  datosPago = {
    // Para Yape
    telefonoYape: '',
    
    // Para transferencia
    bancoTransferencia: '',
    cuentaTransferencia: ''
  };
  
  // Comprobante de pago
  archivoComprobante: File | null = null;
  vistaComprobante: string | null = null;
  
  procesando = false;
  codigoInvitado = '';
  correoCodigo = '';
  pruebaInvitado = '';
  verificandoCorreo = false;
  mensajeVerificacion = '';
  terminosAceptados = false;
  tipoComprobante: 'Boleta' | 'Factura' = 'Boleta';
  
  // Datos de factura
  datosFactura = {
    razonSocial: '',
    ruc: '',
    direccionEmpresa: ''
  };

  constructor(
    private cartService: CartService,
    private notificationService: NotificationService,
    private orderService: OrderService,
    private authService: EcommerceAuthService,
    private router: Router
  ) {}

  private readonly destroyRef = inject(DestroyRef);

  get esInvitado(): boolean { return !this.authService.estaAutenticado(); }

  get correoCheckout(): string { return this.datosCliente.correo.trim().toLowerCase(); }

  get correoValido(): boolean { return this.esCorreoValido(this.correoCheckout); }

  cambiarCorreo(): void {
    if (this.correoCodigo === this.correoCheckout) return;
    this.correoCodigo = '';
    this.codigoInvitado = '';
    this.pruebaInvitado = '';
    this.mensajeVerificacion = '';
  }

  solicitarCodigo(): void {
    if (!this.esInvitado || !this.correoValido || this.verificandoCorreo) return;
    const correo = this.correoCheckout;
    this.verificandoCorreo = true;
    this.orderService.solicitarCodigoInvitado(correo).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: respuesta => {
        this.verificandoCorreo = false;
        if (correo !== this.correoCheckout) return;
        this.correoCodigo = correo;
        this.codigoInvitado = '';
        this.pruebaInvitado = '';
        this.mensajeVerificacion = respuesta.message;
      },
      error: error => {
        this.verificandoCorreo = false;
        if (correo === this.correoCheckout)
          this.mensajeVerificacion = error.error?.message ?? 'No se pudo enviar el código. Inténtalo más tarde.';
      }
    });
  }

  verificarCodigo(): void {
    const correo = this.correoCheckout;
    if (this.verificandoCorreo || this.correoCodigo !== correo || !/^[0-9]{6}$/.test(this.codigoInvitado)) return;
    this.verificandoCorreo = true;
    this.orderService.verificarCodigoInvitado(correo, this.codigoInvitado).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ({ prueba }) => {
        this.verificandoCorreo = false;
        if (correo !== this.correoCheckout) return;
        this.pruebaInvitado = prueba;
        this.codigoInvitado = '';
        this.mensajeVerificacion = 'Correo verificado. Ya puedes confirmar el pedido.';
      },
      error: error => {
        this.verificandoCorreo = false;
        if (correo === this.correoCheckout)
          this.mensajeVerificacion = error.error?.message ?? 'No se pudo verificar el código.';
      }
    });
  }

  ngOnInit() {
    this.orderService.obtenerZonas().subscribe({
      next: opciones => {
        this.opciones = opciones;
        this.zonas = opciones.zonas;
        this.zonaObligatoria = opciones.zonaObligatoria;
        if (!opciones.yapeHabilitado) this.metodoPago = 'transfer';
        this.zonasCargadas = true;
      },
      error: () => this.notificationService.error('No se pudieron consultar las zonas de envío.')
    });
    this.cartService.rehidratarCarrito().pipe(
      switchMap(() => this.cartService.carrito$),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe({
      next: items => {
        this.itemsCarrito = items;
        this.cotizacion = null;
        if (items.length && this.zonaId) this.cotizarZona();
        if (!items.length && !this.procesando) {
          this.notificationService.warning('Tu carrito está vacío');
          this.router.navigate(['/catalog']);
        }
      },
      error: () => this.notificationService.error('No se pudo recuperar el carrito. Recarga la página para intentarlo de nuevo.')
    });

    merge(timer(15000, 15000), fromEvent(window, 'focus')).pipe(
      exhaustMap(() => this.procesando ? of(undefined) : this.cartService.rehidratarCarrito().pipe(
        catchError(() => {
          this.cotizacion = null;
          this.notificationService.warning('No se pudo actualizar el carrito. Vuelve a cotizar antes de confirmar.');
          return of(undefined);
        })
      )),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe();

    // Pre-rellenar datos si el usuario está autenticado
    const cliente = this.authService.obtenerClienteActual();
    if (cliente) {
      this.datosCliente.nombreCompleto = cliente.nombreCompleto;
      this.datosCliente.correo = cliente.correo;
      this.datosCliente.telefono = cliente.telefono || '';
      this.datosCliente.direccion = cliente.direccion || '';
      this.datosCliente.ciudad = cliente.ciudad || '';
      this.datosCliente.distrito = cliente.distrito || '';
    }
  }

  obtenerSubtotal(): number {
    if (this.cotizacion) return this.cotizacion.subtotal;
    return this.itemsCarrito.reduce((total, item) => 
      total + (item.producto.precioVenta * item.cantidad), 0
    );
  }

  obtenerEnvio(): number {
    return this.cotizacion?.costoEnvio ?? (this.zonaObligatoria ? 0 : this.obtenerSubtotal() >= 100 ? 0 : 10);
  }

  obtenerTotal(): number {
    return this.cotizacion?.total ?? this.obtenerSubtotal() + this.obtenerEnvio();
  }

  formatearPrecio(precio: number): string {
    return `S/ ${precio.toFixed(2)}`;
  }

  cotizarZona(): void {
    this.cotizacion = null;
    const zonaId = this.zonaId;
    const itemsCarrito = this.itemsCarrito;
    const solicitud = ++this.ultimaCotizacion;
    const zona = this.zonas.find(z => z.id === zonaId);
    if (!zona) return;
    if (this.metodoPago === 'efectivo' && !zona.contraentrega) this.seleccionarMetodoPago('transfer');
    this.datosCliente.ciudad = zona.ciudad;
    this.datosCliente.distrito = zona.distrito;
    this.orderService.cotizar(zona.id, this.itemsParaPedido()).subscribe({
      next: cotizacion => {
        if (solicitud === this.ultimaCotizacion && this.zonaId === zonaId && this.itemsCarrito === itemsCarrito) {
          this.cotizacion = cotizacion;
          if (this.paso === 3 && this.cotizacionRevisada !== this.firmaCotizacion(cotizacion)) {
            this.paso = 2;
            this.errorPaso = 'La compra cambió. Revisa los productos y el total antes de continuar.';
          }
        }
      },
      error: err => {
        if (solicitud === this.ultimaCotizacion)
          this.notificationService.error(err.error?.message ?? 'No fue posible cotizar el envío.');
      }
    });
  }

  private ultimaCotizacion = 0;

  precioCotizado(item: ItemCarrito): number {
    return this.cotizacion?.items.find(linea => linea.productoId === item.producto.id &&
      (linea.varianteId ?? null) === (item.varianteId ?? null))?.precioUnitario ?? item.producto.precioVenta;
  }

  private itemsParaPedido() {
    return this.itemsCarrito.map(item => ({
      productoId: item.producto.id,
      varianteId: item.varianteId,
      cantidad: item.cantidad
    }));
  }

  seleccionarMetodoPago(metodo: 'yape' | 'transfer' | 'efectivo') {
    if (this.metodoPago !== metodo) this.quitarComprobante();
    this.metodoPago = metodo;
  }

  alSeleccionarComprobante(event: any) {
    const file = event.target.files[0];
    if (file) {
      // Validar tipo de archivo
      if (!['image/jpeg', 'image/png'].includes(file.type)) {
        this.notificationService.warning('Adjunta una imagen JPEG o PNG');
        return;
      }

      // Validar tamaño (máx 5MB)
      if (file.size > 5 * 1024 * 1024) {
        this.notificationService.warning('La imagen no debe superar 5MB');
        return;
      }

      this.archivoComprobante = file;

      // Generar preview
      const reader = new FileReader();
      reader.onload = (e: any) => {
        if (this.archivoComprobante === file) this.vistaComprobante = e.target.result;
      };
      reader.readAsDataURL(file);
    }
  }

  quitarComprobante() {
    this.archivoComprobante = null;
    this.vistaComprobante = null;
  }

  /** Regex RFC 5322 simplificada para validar correo electrónico */
  private esCorreoValido(correo: string): boolean {
    return this.emailRegex.test(correo);
  }

  /** Valida RUC peruano: 11 dígitos, empieza con 10 o 20 */
  private esRucValido(ruc: string): boolean {
    return this.rucRegex.test(ruc);
  }

  private soloDigitos(valor: string): string {
    return (valor || '').replace(/\D/g, '');
  }

  esFormularioValido(): boolean {
    const nombreCompleto = this.datosCliente.nombreCompleto.trim();
    const correo = this.datosCliente.correo.trim().toLowerCase();
    const telefono = this.soloDigitos(this.datosCliente.telefono);
    const direccion = this.datosCliente.direccion.trim();
    const ciudad = this.datosCliente.ciudad.trim();
    const distrito = this.datosCliente.distrito.trim();

    this.datosCliente.nombreCompleto = nombreCompleto;
    this.datosCliente.correo = correo;
    this.datosCliente.telefono = telefono;
    this.datosCliente.direccion = direccion;
    this.datosCliente.ciudad = ciudad;
    this.datosCliente.distrito = distrito;
    this.datosCliente.referencia = this.datosCliente.referencia.trim();

    // Validar datos del cliente
    const clienteValido = !!(
      nombreCompleto &&
      correo &&
      telefono &&
      direccion &&
      ciudad &&
      distrito
    );
    if (!clienteValido) return false;

    if (!this.nombreRegex.test(nombreCompleto)) return false;

    if (!this.telefonoRegex.test(telefono)) return false;

    // Validar correo con regex
    if (!this.esCorreoValido(correo)) return false;

    // Validar datos de factura si aplica
    if (this.tipoComprobante === 'Factura') {
      this.datosFactura.razonSocial = this.datosFactura.razonSocial.trim();
      this.datosFactura.ruc = this.soloDigitos(this.datosFactura.ruc);
      this.datosFactura.direccionEmpresa = this.datosFactura.direccionEmpresa.trim();

      if (!this.datosFactura.razonSocial) return false;
      if (!this.esRucValido(this.datosFactura.ruc)) return false;
    }

    // Validar según método de pago
    if (this.metodoPago === 'yape') {
      if (!this.opciones?.yapeHabilitado) return false;
      this.datosPago.telefonoYape = this.soloDigitos(this.datosPago.telefonoYape);
      return !!this.datosPago.telefonoYape && this.telefonoRegex.test(this.datosPago.telefonoYape);
    } else if (this.metodoPago === 'transfer') {
      if (!this.opciones?.transferenciaHabilitada) return false;
      this.datosPago.bancoTransferencia = this.datosPago.bancoTransferencia.trim();
      this.datosPago.cuentaTransferencia = this.datosPago.cuentaTransferencia.trim();
      return !!(
        this.datosPago.bancoTransferencia &&
        this.datosPago.cuentaTransferencia
      );
    }

    return this.metodoPago === 'efectivo' && this.cotizacion?.contraentrega === true;
  }

  procesarPago() {
    if (this.paso !== 3) return;
    if (this.procesando || !this.zonasCargadas) return;
    if (this.esInvitado && !this.pruebaInvitado) return;
    if (this.cotizacion && Date.parse(this.cotizacion.venceUtc) <= Date.now()) {
      this.cotizarZona();
      this.notificationService.warning('La cotización venció. Revisa el total actualizado antes de confirmar.');
      return;
    }
    if (this.zonaObligatoria && !this.cotizacion) {
      this.notificationService.warning('Selecciona una zona y confirma el total del envío.');
      return;
    }
    if (!this.terminosAceptados) {
      this.notificationService.warning('Debes aceptar los términos y condiciones');
      return;
    }

    if (!this.esFormularioValido()) {
      if (this.datosCliente.nombreCompleto && !this.nombreRegex.test(this.datosCliente.nombreCompleto)) {
        this.notificationService.warning('El nombre solo debe contener letras y espacios');
      } else if (this.datosCliente.telefono && !this.telefonoRegex.test(this.datosCliente.telefono)) {
        this.notificationService.warning('El teléfono debe tener exactamente 9 dígitos');
      } else if (this.datosCliente.correo && !this.esCorreoValido(this.datosCliente.correo)) {
        this.notificationService.warning('Por favor ingresa un email válido');
      } else if (this.tipoComprobante === 'Factura' && this.datosFactura.ruc && !this.esRucValido(this.datosFactura.ruc)) {
        this.notificationService.warning('El RUC debe tener 11 dígitos y empezar con 10 o 20');
      } else {
        this.notificationService.warning('Por favor, completa todos los campos requeridos');
      }
      return;
    }

    // Validar comprobante para métodos que lo requieren
    if (this.metodoPago === 'yape' && !this.archivoComprobante) {
      this.notificationService.warning('Por favor, adjunta el comprobante de pago de Yape');
      return;
    }

    this.procesando = true;

    // Preparar datos del pedido
    const datosPedido: DatosCrearPedido = {
      nombreCompletoCliente: this.datosCliente.nombreCompleto.trim(),
      correoCliente: this.datosCliente.correo.trim().toLowerCase(),
      telefonoCliente: this.soloDigitos(this.datosCliente.telefono),
      direccionCliente: this.datosCliente.direccion.trim(),
      ciudadCliente: this.datosCliente.ciudad.trim(),
      distritoCliente: this.datosCliente.distrito.trim(),
      referenciaCliente: this.datosCliente.referencia.trim() || undefined,
      metodoPago: this.metodoPago,
      envioZonaId: this.cotizacion?.zonaId,
      cotizacionId: this.cotizacion?.cotizacionId,
      totalCotizado: this.cotizacion?.total,
      detallesPago: this.metodoPago === 'transfer'
        ? this.datosPago.cuentaTransferencia.slice(0, 100) : undefined,
      tipoComprobante: this.tipoComprobante,
      nombreEmpresa: this.tipoComprobante === 'Factura' ? this.datosFactura.razonSocial.trim() : undefined,
      rucEmpresa: this.tipoComprobante === 'Factura' ? this.soloDigitos(this.datosFactura.ruc) : undefined,
      direccionEmpresa: this.tipoComprobante === 'Factura' ? this.datosFactura.direccionEmpresa.trim() : undefined,
      items: this.itemsParaPedido()
    };

    // Enviar pedido al backend
    const comprobante = this.metodoPago === 'efectivo' ? undefined : this.archivoComprobante ?? undefined;
    this.orderService.crearPedido(datosPedido, comprobante, this.esInvitado ? this.pruebaInvitado : undefined).subscribe({
      next: (pedido) => {
        this.notificationService.success(
          `¡Pedido #${pedido.numeroPedido} realizado con éxito! Recibirás un email de confirmación.`
        );
        
        // Limpiar carrito
        this.cartService.vaciarCarrito();
        this.procesando = false;
        
        // Redirigir según si está autenticado
        if (this.authService.estaAutenticado()) {
          this.router.navigate(['/account'], { queryParams: { tab: 'orders' } });
        } else {
          this.router.navigate(['/track-order'], { queryParams: { pedido: pedido.numeroPedido } });
        }
      },
      error: (error) => {
        this.procesando = false;
        if (error.error?.code === 'guest_verification_required') {
          this.pruebaInvitado = '';
          this.mensajeVerificacion = 'El acceso para confirmar venció. Solicita un nuevo código.';
        }
        this.notificationService.error(
          error.error?.message || 'Error al procesar el pedido. Por favor intenta nuevamente.'
        );
      }
    });
  }

  obtenerImagenProducto(producto: Producto): string { return imagenProducto(producto); }

  cotizarEnvioWsp(): void {
    const telefono = '51999999999';
    const distrito = this.datosCliente.distrito || 'mi distrito';
    const msg = `¡Hola! Quisiera cotizar el costo de envío a *${distrito}* para mi pedido de NobleStep. 📦`;
    window.open(`https://wa.me/${telefono}?text=${encodeURIComponent(msg)}`, '_blank');
  }

  cotizarPedidoCompleto(): void {
    const telefono = '51999999999';
    let msg = '¡Hola! Quiero realizar el siguiente pedido en NobleStep:\n\n';
    this.itemsCarrito.forEach((item, i) => {
      const talla = item.tallaSeleccionada ? ` (Talla ${item.tallaSeleccionada})` : '';
      msg += `${i + 1}. *${item.producto.nombre}*${talla} x${item.cantidad} — S/ ${(item.producto.precioVenta * item.cantidad).toFixed(2)}\n`;
    });
    msg += `\n💰 *Subtotal: S/ ${this.obtenerSubtotal().toFixed(2)}*`;
    if (this.datosCliente.distrito) msg += `\n📍 Distrito: ${this.datosCliente.distrito}`;
    if (this.datosCliente.nombreCompleto) msg += `\n👤 Nombre: ${this.datosCliente.nombreCompleto}`;
    if (this.datosCliente.telefono) msg += `\n📱 Celular: ${this.datosCliente.telefono}`;
    msg += '\n\n¿Me pueden ayudar a coordinar el envío y confirmar el pedido?';
    window.open(`https://wa.me/${telefono}?text=${encodeURIComponent(msg)}`, '_blank');
  }

  consultarStock() {
    this.cotizarPedidoCompleto();
  }

  generarMensajeConsultaStock(): string {
    return '';
  }
}
