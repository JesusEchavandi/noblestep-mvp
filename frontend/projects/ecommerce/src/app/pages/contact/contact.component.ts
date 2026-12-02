import { DATOS_NEGOCIO } from '../../config/business.config';
import { Component, ChangeDetectionStrategy } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { ShopService } from '../../services/shop.service';
import { NotificationService } from '../../services/notification.service';

@Component({
    selector: 'app-contact',
    imports: [FormsModule],
    templateUrl: './contact.component.html',
    changeDetection: ChangeDetectionStrategy.Eager,
    styleUrls: ['./contact.component.css']
})
export class ContactComponent {
  readonly negocio = DATOS_NEGOCIO;
  private readonly nombreRegex = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,100}$/;
  private readonly telefonoRegex = /^\d{9}$/;
  private readonly emailRegex = /^[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}$/;

  formularioContacto = {
    name: '',
    email: '',
    phone: '',
    message: ''
  };
  
  enviando = false;
  enviado = false;
  error = false;
  numeroSolicitud = '';

  constructor(
    private shopService: ShopService,
    private notificationService: NotificationService
  ) {}

  alEnviar() {
    if (this.enviando) return;
    if (this.esFormularioValido()) {
      this.enviando = true;
      
      this.shopService.enviarContacto(this.formularioContacto).subscribe({
        next: acuse => {
          this.enviando = false;
          this.enviado = true;
          this.error = false;
          this.numeroSolicitud = acuse.numero;
          this.notificationService.success('Mensaje registrado correctamente.');
          this.reiniciarFormulario();
        },
        error: (err) => {
          console.error('Error al enviar formulario de contacto:', err);
          this.enviando = false;
          this.error = true;
          this.notificationService.error('Error al enviar el mensaje. Por favor, intenta nuevamente.');
        }
      });
    } else {
      this.notificationService.warning('Por favor, completa todos los campos del formulario');
    }
  }

  esFormularioValido(): boolean {
    this.formularioContacto.name = this.formularioContacto.name.trim();
    this.formularioContacto.email = this.formularioContacto.email.trim().toLowerCase();
    this.formularioContacto.phone = this.formularioContacto.phone.replace(/\D/g, '');
    this.formularioContacto.message = this.formularioContacto.message.trim();

    if (!this.formularioContacto.name ||
      !this.formularioContacto.email ||
      !this.formularioContacto.phone ||
      !this.formularioContacto.message) {
      return false;
    }

    if (!this.nombreRegex.test(this.formularioContacto.name)) {
      this.notificationService.warning('El nombre solo debe contener letras y espacios');
      return false;
    }

    if (!this.emailRegex.test(this.formularioContacto.email)) {
      this.notificationService.warning('Por favor ingresa un correo válido');
      return false;
    }

    if (!this.telefonoRegex.test(this.formularioContacto.phone)) {
      this.notificationService.warning('El teléfono debe tener exactamente 9 dígitos');
      return false;
    }

    return true;
  }

  reiniciarFormulario() {
    this.formularioContacto = {
      name: '',
      email: '',
      phone: '',
      message: ''
    };
  }
}
