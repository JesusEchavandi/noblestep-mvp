import { DATOS_NEGOCIO } from '../../config/business.config';
import { Component, OnInit, ChangeDetectionStrategy } from '@angular/core';

import { RouterModule } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { MetaService } from '../../services/meta.service';
import { NotificationService } from '../../services/notification.service';
import { ShopService } from '../../services/shop.service';

@Component({
    selector: 'app-claims-book',
    imports: [RouterModule, FormsModule],
    templateUrl: './claims-book.component.html',
    changeDetection: ChangeDetectionStrategy.Eager,
    styleUrls: ['./claims-book.component.css']
})
export class ClaimsBookComponent implements OnInit {
  readonly negocio = DATOS_NEGOCIO;
  private readonly nombreRegex = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,100}$/;
  private readonly emailRegex = /^[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}$/;
  private readonly telefonoRegex = /^\d{9}$/;

  reclamacion = {
    tipoDocumento: 'DNI',
    numeroDocumento: '',
    nombres: '',
    apellidos: '',
    correo: '',
    telefono: '',
    direccion: '',
    menorEdad: false,
    apoderadoNombres: '',
    apoderadoCorreo: '',
    tipoReclamacion: 'reclamo',
    montoReclamado: null as number | null,
    descripcionProducto: '',
    detalleReclamacion: '',
    pedidoAccion: '',
    aceptaTerminos: false
  };

  enviado = false;
  enviando = false;
  numeroReclamo = '';

  constructor(
    private metaService: MetaService,
    private notificationService: NotificationService,
    private shopService: ShopService
  ) {}

  ngOnInit() {
    this.metaService.actualizarMetaEtiquetas({
      titulo: 'Libro de Reclamaciones - NobleStep',
      descripcion: 'Registra un reclamo o una queja sobre tu experiencia con NobleStep.',
      tipo: 'website'
    });
  }

  enviarReclamacion() {
    if (this.enviando || !this.validarFormulario()) return;

    this.enviando = true;
    
    this.shopService.enviarReclamacion({
      ...this.reclamacion,
      telefono: this.reclamacion.telefono || null,
      apoderadoCorreo: this.reclamacion.menorEdad ? this.reclamacion.apoderadoCorreo : null,
      apoderadoNombres: this.reclamacion.menorEdad ? this.reclamacion.apoderadoNombres : null
    }).subscribe({
      next: acuse => {
        this.numeroReclamo = acuse.numero;
        this.enviado = true;
        this.enviando = false;
        this.notificationService.success('Reclamación registrada correctamente.');
      },
      error: () => {
        this.enviando = false;
        this.notificationService.error('No se pudo registrar la reclamación. Revisa los datos e inténtalo nuevamente.');
      }
    });
  }

  validarFormulario(): boolean {
    this.reclamacion.numeroDocumento = (this.reclamacion.numeroDocumento || '').trim();
    this.reclamacion.nombres = (this.reclamacion.nombres || '').trim();
    this.reclamacion.apellidos = (this.reclamacion.apellidos || '').trim();
    this.reclamacion.correo = (this.reclamacion.correo || '').trim().toLowerCase();
    this.reclamacion.telefono = (this.reclamacion.telefono || '').replace(/\D/g, '');
    this.reclamacion.direccion = (this.reclamacion.direccion || '').trim();
    this.reclamacion.apoderadoNombres = (this.reclamacion.apoderadoNombres || '').trim();
    this.reclamacion.apoderadoCorreo = (this.reclamacion.apoderadoCorreo || '').trim().toLowerCase();
    this.reclamacion.descripcionProducto = (this.reclamacion.descripcionProducto || '').trim();
    this.reclamacion.detalleReclamacion = (this.reclamacion.detalleReclamacion || '').trim();
    this.reclamacion.pedidoAccion = (this.reclamacion.pedidoAccion || '').trim();

    if (!this.reclamacion.numeroDocumento || !this.reclamacion.nombres || !this.reclamacion.apellidos) {
      this.notificationService.error('Complete sus datos personales.');
      return false;
    }

    if (!this.nombreRegex.test(this.reclamacion.nombres) || !this.nombreRegex.test(this.reclamacion.apellidos)) {
      this.notificationService.error('Nombres y apellidos solo deben contener letras y espacios.');
      return false;
    }

    const documento = this.reclamacion.numeroDocumento.replace(/\D/g, '');
    if (this.reclamacion.tipoDocumento === 'DNI' && !/^\d{8}$/.test(documento)) {
      this.notificationService.error('El DNI debe tener exactamente 8 dígitos.');
      return false;
    }
    if (this.reclamacion.tipoDocumento === 'RUC' && !/^\d{11}$/.test(documento)) {
      this.notificationService.error('El RUC debe tener exactamente 11 dígitos.');
      return false;
    }
    if (this.reclamacion.tipoDocumento === 'DNI' || this.reclamacion.tipoDocumento === 'RUC') {
      this.reclamacion.numeroDocumento = documento;
    }
    if ((this.reclamacion.tipoDocumento === 'CE' || this.reclamacion.tipoDocumento === 'PASAPORTE') && !/^[A-Za-z0-9]{6,15}$/.test(this.reclamacion.numeroDocumento)) {
      this.notificationService.error('Documento inválido para CE/Pasaporte.');
      return false;
    }

    if (!this.reclamacion.correo || !this.emailRegex.test(this.reclamacion.correo)) {
      this.notificationService.error('Ingrese un correo electrónico válido.');
      return false;
    }

    if (this.reclamacion.telefono && !this.telefonoRegex.test(this.reclamacion.telefono)) {
      this.notificationService.error('El teléfono debe tener exactamente 9 dígitos.');
      return false;
    }

    if (this.reclamacion.menorEdad) {
      if (!this.reclamacion.apoderadoNombres || !this.nombreRegex.test(this.reclamacion.apoderadoNombres)) {
        this.notificationService.error('Ingrese nombres válidos del apoderado.');
        return false;
      }
      if (!this.reclamacion.apoderadoCorreo || !this.emailRegex.test(this.reclamacion.apoderadoCorreo)) {
        this.notificationService.error('Ingrese un correo válido del apoderado.');
        return false;
      }
    }

    if (!this.reclamacion.descripcionProducto) {
      this.notificationService.error('Describa el producto o servicio objeto del reclamo.');
      return false;
    }
    if (!this.reclamacion.detalleReclamacion) {
      this.notificationService.error('Detalle su reclamación o queja.');
      return false;
    }
    if (!this.reclamacion.aceptaTerminos) {
      this.notificationService.error('Debe aceptar los términos para enviar la reclamación.');
      return false;
    }
    return true;
  }

  nuevaReclamacion() {
    this.enviado = false;
    this.reclamacion = {
      tipoDocumento: 'DNI',
      numeroDocumento: '',
      nombres: '',
      apellidos: '',
      correo: '',
      telefono: '',
      direccion: '',
      menorEdad: false,
      apoderadoNombres: '',
      apoderadoCorreo: '',
      tipoReclamacion: 'reclamo',
      montoReclamado: null,
      descripcionProducto: '',
      detalleReclamacion: '',
      pedidoAccion: '',
      aceptaTerminos: false
    };
  }
}
