import { FocusDialogDirective } from '../../../../../../shared/focus-dialog.directive';
import { contrasenaValida, MENSAJE_CONTRASENA } from '../../../../../../shared/password-policy';
import { Component, OnInit, ChangeDetectionStrategy } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { Router, RouterModule, ActivatedRoute } from '@angular/router';
import { EcommerceAuthService } from '../../services/ecommerce-auth.service';
import { NotificationService } from '../../services/notification.service';
import { finalize } from 'rxjs';

@Component({
    selector: 'app-login',
    imports: [FormsModule, RouterModule, FocusDialogDirective],
    template: `
    <div class="login-page">
      <!-- Panel izquierdo: imagen editorial -->
      <div class="login-visual">
        <img src="/demo/zapatilla.jpg" alt="NobleStep" class="visual-img" />
        <div class="visual-overlay">
          <a routerLink="/" class="visual-brand">NobleStep</a>
          <div class="visual-quote">
            <p>"El calzado perfecto<br>para cada momento."</p>
            <div class="quote-dots">
              <span class="dot active"></span>
              <span class="dot"></span>
              <span class="dot"></span>
            </div>
          </div>
        </div>
      </div>

      <!-- Panel derecho: formulario -->
      <div class="login-form-panel">
        <div class="form-wrap">

          <!-- Enlace volver -->
          <a routerLink="/" class="back-link">
            <i class="fi fi-rr-arrow-left"></i> Volver a la tienda
          </a>

          <!-- Encabezado -->
          <div class="form-header">
            <h1>{{ esInicioSesion ? 'Bienvenido de vuelta' : 'Crea tu cuenta' }}</h1>
            <p>{{ esInicioSesion ? 'Ingresa tus datos para continuar' : 'Registra tus datos para comprar y consultar tus pedidos' }}</p>
          </div>

          <!-- Formulario -->
          <form ngNativeValidate (ngSubmit)="alEnviar()" class="auth-form" autocomplete="on">
            @if (errorAutenticacion) { <p class="ns-error" role="alert">{{ errorAutenticacion }}</p> }

            @if (!esInicioSesion) {
              <div class="field-group">
                <label for="fullName">
                  <i class="fi fi-rr-user"></i> Nombre completo
                </label>
                <input type="text" id="fullName" [(ngModel)]="datosFormulario.nombreCompleto" name="fullName" placeholder="Juan Pérez" required />
              </div>
            }

            <div class="field-group">
              <label for="email">
                <i class="fi fi-rr-envelope"></i> Correo electrónico
              </label>
              <input type="email" id="email" [(ngModel)]="datosFormulario.correo" name="email" placeholder="tu@email.com" required autocomplete="email" />
            </div>

            @if (!esInicioSesion) {
              <div class="field-group">
                <label for="phone">
                  <i class="fi fi-rr-phone-call"></i> Teléfono <span class="optional">(opcional)</span>
                </label>
                <input type="tel" id="phone" [(ngModel)]="datosFormulario.telefono" name="phone" placeholder="999 999 999" />
              </div>
            }

            <div class="field-group">
              <label for="password">
                <i class="fi fi-rr-lock"></i> Contraseña
              </label>
              <input type="password" id="password" [(ngModel)]="datosFormulario.contrasena" name="password" placeholder="••••••••" required [attr.autocomplete]="esInicioSesion ? 'current-password' : 'new-password'" maxlength="128" />
              @if (esInicioSesion) {
                <button type="button" class="forgot-link" (click)="abrirRecuperacion()">¿Olvidaste tu contraseña?</button>
              }
            </div>

            @if (!esInicioSesion) {
              <div class="field-group">
                <label for="confirmPassword">
                  <i class="fi fi-rr-lock"></i> Confirmar contraseña
                </label>
                <input type="password" id="confirmPassword" [(ngModel)]="confirmarContrasena" name="confirmPassword" placeholder="••••••••" required maxlength="128" />
              </div>
            }

            <button type="submit" class="btn-submit" [disabled]="cargando">
              @if (!cargando) {
                <span>
                  <i class="fi fi-rr-sign-in-alt"></i>
                  {{ esInicioSesion ? 'Iniciar sesión' : 'Crear cuenta' }}
                </span>
              }
              @if (cargando) {
                <span class="spinner"></span>
              }
            </button>

            <div class="divider"><span>o</span></div>

            <button type="button" class="btn-guest" (click)="continuarComoInvitado()">
              <i class="fi fi-rr-shopping-bag"></i> Continuar sin cuenta
            </button>

            <p class="toggle-text">
              {{ esInicioSesion ? '¿No tienes cuenta?' : '¿Ya tienes cuenta?' }}
              <button type="button" (click)="alternarModo()" class="toggle-link">
                {{ esInicioSesion ? 'Regístrate gratis' : 'Inicia sesión' }}
              </button>
            </p>

          </form>
        </div>
      </div>

      <!-- Modal recuperar contraseña -->
      @if (mostrarRecuperacion) {
        <div class="modal-backdrop" (click)="cerrarRecuperacion()">
          <div class="modal-box" nsFocusDialog aria-label="Recuperar contraseña" (dismiss)="cerrarRecuperacion()" (click)="$event.stopPropagation()">
            <div class="modal-head">
              <h2>Recuperar contraseña</h2>
              <button aria-label="Cerrar recuperación" [disabled]="cargando" (click)="cerrarRecuperacion()"><i class="fi fi-rr-cross"></i></button>
            </div>
            @if (pasoRecuperacion === 1) {
              <p>Ingresa tu correo y te enviaremos un enlace para restablecer tu contraseña.</p>
            }
            @if (pasoRecuperacion === 2) {
              <p>Crea tu nueva contraseña para completar la recuperación.</p>
            }
            @if (pasoRecuperacion === 1) {
              <div class="field-group">
                <label><i class="fi fi-rr-envelope"></i> Correo electrónico</label>
                <input aria-label="Correo electrónico" type="email" [(ngModel)]="correoRecuperacion" placeholder="tu@email.com" />
              </div>
            }
            @if (pasoRecuperacion === 2) {
              <div class="field-group">
                <label><i class="fi fi-rr-lock"></i> Nueva contraseña</label>
                <input aria-label="Nueva contraseña" type="password" [(ngModel)]="nuevaContrasenaRecuperacion" placeholder="••••••••" maxlength="128" />
              </div>
            }
            @if (pasoRecuperacion === 2) {
              <div class="field-group">
                <label><i class="fi fi-rr-lock"></i> Confirmar nueva contraseña</label>
                <input aria-label="Confirmar nueva contraseña" type="password" [(ngModel)]="confirmarContrasenaRecuperacion" placeholder="••••••••" maxlength="128" />
              </div>
            }
            @if (errorRecuperacion) { <p class="ns-error" role="alert">{{ errorRecuperacion }}</p> }
            @if (mensajeRecuperacion) { <p role="status">{{ mensajeRecuperacion }}</p> }
            @if (pasoRecuperacion === 2) { <p>Al menos 12 caracteres; máximo 72 bytes UTF-8.</p><button type="button" class="btn-cancel" (click)="pasoRecuperacion = 1; errorRecuperacion = ''">Solicitar otro enlace</button> }
            <div class="modal-actions">
              <button class="btn-cancel" (click)="cerrarRecuperacion()">Cancelar</button>
              @if (pasoRecuperacion === 1) {
                <button class="btn-submit" (click)="generarTokenRecuperacion()" [disabled]="cargando">
                  {{ cargando ? 'Enviando...' : 'Enviar enlace' }}
                </button>
              }
              @if (pasoRecuperacion === 2) {
                <button class="btn-submit" (click)="confirmarRecuperacionConToken()" [disabled]="cargando">
                  {{ cargando ? 'Restableciendo...' : 'Cambiar contraseña' }}
                </button>
              }
            </div>
          </div>
        </div>
      }
    </div>
    `,
    changeDetection: ChangeDetectionStrategy.Eager,
    styles: [`
    .login-page {
      min-height: 100vh;
      display: grid;
      grid-template-columns: 1fr 1fr;
    }

    /* ---- LEFT VISUAL ---- */
    .login-visual {
      position: relative;
      overflow: hidden;
    }
    .visual-img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
    .visual-overlay {
      position: absolute;
      inset: 0;
      background: linear-gradient(180deg, rgba(0,0,0,0.3) 0%, rgba(0,0,0,0.65) 100%);
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      padding: 2.5rem;
    }
    .visual-brand {
      font-size: 2rem;
      font-weight: 800;
      font-style: italic;
      color: #fff;
      text-decoration: none;
      letter-spacing: -1px;
    }
    .visual-quote p {
      font-size: 1.6rem;
      font-weight: 600;
      color: #fff;
      line-height: 1.4;
      margin: 0 0 1rem;
    }
    .quote-dots { display: flex; gap: 6px; }
    .quote-dots .dot {
      width: 8px; height: 8px;
      border-radius: 50%;
      background: rgba(255,255,255,0.4);
    }
    .quote-dots .dot.active { background: #fff; }

    /* ---- RIGHT FORM ---- */
    .login-form-panel {
      background: #f7f4f0;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 3rem 2rem;
    }
    .form-wrap {
      width: 100%;
      max-width: 420px;
    }
    .back-link {
      display: inline-flex;
      align-items: center;
      gap: 0.4rem;
      font-size: 0.85rem;
      color: #666;
      text-decoration: none;
      margin-bottom: 2rem;
      transition: color 0.2s;
    }
    .back-link:hover { color: #1a1a1a; }
    .form-header { margin-bottom: 2rem; }
    .form-header h1 {
      font-size: 1.8rem;
      font-weight: 700;
      color: #1a1a1a;
      margin: 0 0 0.4rem;
      letter-spacing: -0.5px;
    }
    .form-header p { font-size: 0.9rem; color: #58636b; margin: 0; }

    /* Fields */
    .field-group { margin-bottom: 1.25rem; position: relative; }
    .field-group label {
      display: flex;
      align-items: center;
      gap: 0.4rem;
      font-size: 0.78rem;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.5px;
      color: #555;
      margin-bottom: 0.5rem;
    }
    .optional { font-weight: 400; text-transform: none; color: #65717a; font-size: 0.75rem; }
    .field-group input {
      width: 100%;
      padding: 0.85rem 1rem;
      border: 1.5px solid #e0dbd3;
      border-radius: 10px;
      font-size: 0.95rem;
      color: #1a1a1a;
      background: #fff;
      font-family: inherit;
      transition: border-color 0.2s, box-shadow 0.2s;
      box-sizing: border-box;
    }
    .field-group input:focus {
      outline: none;
      border-color: #1a1a1a;
      box-shadow: 0 0 0 3px rgba(26,26,26,0.07);
    }
    .forgot-link {
      display: block;
      text-align: right;
      font-size: 0.8rem;
      color: #58636b;
      cursor: pointer;
      margin-top: 0.4rem;
      text-decoration: underline;
    }
    .forgot-link:hover { color: #1a1a1a; }

    /* Buttons */
    .btn-submit {
      width: 100%;
      padding: 0.9rem;
      background: #1a1a1a;
      color: #fff;
      border: none;
      border-radius: 10px;
      font-size: 0.95rem;
      font-weight: 600;
      cursor: pointer;
      display: flex;
      align-items: center;
      justify-content: center;
      gap: 0.5rem;
      transition: background 0.2s, transform 0.2s;
      font-family: inherit;
      margin-top: 0.5rem;
    }
    .btn-submit:hover:not(:disabled) { background: #333; transform: translateY(-1px); }
    .btn-submit:disabled { opacity: 0.6; cursor: not-allowed; }

    .divider {
      text-align: center;
      margin: 1.25rem 0;
      position: relative;
    }
    .divider::before {
      content: '';
      position: absolute;
      top: 50%; left: 0; right: 0;
      height: 1px;
      background: #e0dbd3;
    }
    .divider span {
      position: relative;
      background: #f7f4f0;
      padding: 0 0.75rem;
      font-size: 0.8rem;
      color: #65717a;
    }

    .btn-guest {
      width: 100%;
      padding: 0.85rem;
      background: transparent;
      color: #1a1a1a;
      border: 1.5px solid #e0dbd3;
      border-radius: 10px;
      font-size: 0.9rem;
      font-weight: 500;
      cursor: pointer;
      display: flex;
      align-items: center;
      justify-content: center;
      gap: 0.5rem;
      transition: background 0.2s, border-color 0.2s;
      font-family: inherit;
    }
    .btn-guest:hover { background: #fff; border-color: #1a1a1a; }

    .toggle-text {
      text-align: center;
      font-size: 0.85rem;
      color: #58636b;
      margin: 1.25rem 0 0;
    }
    .toggle-link {
      color: #1a1a1a;
      font-weight: 600;
      cursor: pointer;
      text-decoration: underline;
    }

    .spinner {
      width: 20px; height: 20px;
      border: 2px solid rgba(255,255,255,0.3);
      border-top-color: #fff;
      border-radius: 50%;
      animation: spin 0.7s linear infinite;
      display: inline-block;
    }
    @keyframes spin { to { transform: rotate(360deg); } }

    /* Modal */
    .modal-backdrop {
      position: fixed; inset: 0;
      background: rgba(0,0,0,0.5);
      display: flex; align-items: center; justify-content: center;
      z-index: 2000; padding: 1rem;
    }
    .modal-box {
      background: #fff;
      border-radius: 16px;
      padding: 2rem;
      width: 100%;
      max-width: 420px;
      box-shadow: 0 20px 60px rgba(0,0,0,0.2);
    }
    .modal-head {
      display: flex; justify-content: space-between; align-items: center;
      margin-bottom: 1rem;
    }
    .modal-head h2 { font-size: 1.2rem; font-weight: 700; color: #1a1a1a; margin: 0; }
    .modal-head button { background: none; border: none; cursor: pointer; font-size: 1rem; color: #58636b; }
    .modal-box p { font-size: 0.9rem; color: #666; margin: 0 0 1.25rem; }
    .modal-actions { display: flex; gap: 0.75rem; margin-top: 1.25rem; }
    .btn-cancel {
      flex: 1; padding: 0.8rem; background: #f7f4f0;
      border: 1.5px solid #e0dbd3; border-radius: 10px;
      font-size: 0.9rem; cursor: pointer; font-family: inherit; font-weight: 500;
    }
    .modal-actions .btn-submit { flex: 1; margin-top: 0; }

    /* Responsive */

    /* Laptop 1366px */
    @media (max-width: 1399px) {
      .visual-overlay { padding: 2rem; }
      .visual-brand { font-size: 1.6rem; }
      .visual-quote p { font-size: 1.3rem; }
      .form-header h1 { font-size: 1.5rem; }
      .field-group input { padding: 0.75rem 0.9rem; font-size: 0.9rem; }
      .btn-submit { padding: 0.8rem; font-size: 0.9rem; }
    }

    /* QHD 2560x1440 */
    @media (min-width: 1920px) {
      .visual-brand { font-size: 2.5rem; }
      .visual-quote p { font-size: 2rem; }
      .form-wrap { max-width: 500px; }
      .form-header h1 { font-size: 2.25rem; }
      .field-group input { padding: 1rem 1.25rem; font-size: 1.05rem; }
      .btn-submit { padding: 1.1rem; font-size: 1.05rem; }
    }

    @media (max-width: 768px) {
      .login-page { grid-template-columns: 1fr; }
      .login-visual { display: none; }
      .login-form-panel { padding: 2rem 1.25rem; }
    }

  `]
})
export class LoginComponent implements OnInit {
  private readonly nombreRegex = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,100}$/;
  private readonly telefonoRegex = /^\d{9}$/;
  private readonly emailRegex = /^[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}$/;

  errorAutenticacion = '';
  errorRecuperacion = '';
  mensajeRecuperacion = '';
  esInicioSesion = true;
  cargando = false;
  mostrarRecuperacion = false;
  pasoRecuperacion: 1 | 2 = 1;
  correoRecuperacion = '';
  tokenRecuperacion = '';
  nuevaContrasenaRecuperacion = '';
  confirmarContrasenaRecuperacion = '';
  minutosExpiracionToken = 0;
  confirmarContrasena = '';
  urlRetorno = '/';

  datosFormulario = {
    correo: '',
    contrasena: '',
    nombreCompleto: '',
    telefono: ''
  };

  constructor(
    private authService: EcommerceAuthService,
    private notificationService: NotificationService,
    private router: Router,
    private route: ActivatedRoute
  ) {}

  ngOnInit() {
    // Verificar si ya está autenticado
    if (this.authService.estaAutenticado() && !this.route.snapshot.queryParams['resetToken'] && !this.route.snapshot.queryParams['token']) {
      this.router.navigate(['/account']);
      return;
    }

    // Obtener URL de retorno — validar que sea ruta relativa para evitar open redirect
    const rawReturnUrl = this.route.snapshot.queryParams['returnUrl'] || '/';
    // Solo permitir rutas relativas (deben empezar con '/')
    this.urlRetorno = typeof rawReturnUrl === 'string' && rawReturnUrl.startsWith('/') && !rawReturnUrl.startsWith('//') && !rawReturnUrl.includes('\\') ? rawReturnUrl : '/';

    const resetToken = this.route.snapshot.queryParams['token'] || this.route.snapshot.queryParams['resetToken'];
    if (typeof resetToken === 'string' && resetToken.trim()) {
      this.esInicioSesion = true;
      this.mostrarRecuperacion = true;
      this.pasoRecuperacion = 2;
      this.tokenRecuperacion = resetToken.trim();
      this.minutosExpiracionToken = 0;
      this.router.navigate([], { relativeTo: this.route, queryParams: { returnUrl: this.urlRetorno }, replaceUrl: true });
    }
  }

  alternarModo() {
    this.errorAutenticacion = '';
    this.esInicioSesion = !this.esInicioSesion;
    this.confirmarContrasena = '';
  }

  abrirRecuperacion() {
    this.errorRecuperacion = '';
    this.mensajeRecuperacion = '';
    this.mostrarRecuperacion = true;
    this.pasoRecuperacion = 1;
    this.tokenRecuperacion = '';
    this.nuevaContrasenaRecuperacion = '';
    this.confirmarContrasenaRecuperacion = '';
    this.minutosExpiracionToken = 0;
  }

  cerrarRecuperacion() {
    if (this.cargando) return;
    this.mostrarRecuperacion = false;
    this.pasoRecuperacion = 1;
    this.tokenRecuperacion = '';
    this.nuevaContrasenaRecuperacion = '';
    this.confirmarContrasenaRecuperacion = '';
    this.minutosExpiracionToken = 0;
    this.correoRecuperacion = '';
  }

  alEnviar() {
    if (this.esInicioSesion) {
      this.iniciarSesion();
    } else {
      this.registrar();
    }
  }

  iniciarSesion() {
    if (this.cargando) return;
    this.errorAutenticacion = '';
    this.datosFormulario.correo = this.datosFormulario.correo.trim().toLowerCase();

    if (!this.datosFormulario.correo || !this.datosFormulario.contrasena) {
      this.errorAutenticacion = 'Por favor completa todos los campos';
      return;
    }

    if (!this.emailRegex.test(this.datosFormulario.correo)) {
      this.errorAutenticacion = 'Ingresa un correo electrónico válido';
      return;
    }

    this.cargando = true;
    this.authService.iniciarSesion({
      correo: this.datosFormulario.correo,
      contrasena: this.datosFormulario.contrasena
    }).subscribe({
      next: (respuesta) => {
        this.cargando = false;
        this.notificationService.success('¡Bienvenido de vuelta!');
        this.router.navigate([this.urlRetorno]);
      },
      error: (error) => {
        this.cargando = false;
        this.errorAutenticacion = error.error?.message || 'Error al iniciar sesión';
      }
    });
  }

  registrar() {
    if (this.cargando) return;
    this.errorAutenticacion = '';
    this.datosFormulario.correo = this.datosFormulario.correo.trim().toLowerCase();
    this.datosFormulario.nombreCompleto = this.datosFormulario.nombreCompleto.trim();
    const telefono = this.datosFormulario.telefono.replace(/\D/g, '');

    if (!this.datosFormulario.correo || !this.datosFormulario.contrasena || !this.datosFormulario.nombreCompleto) {
      this.errorAutenticacion = 'Por favor completa todos los campos obligatorios';
      return;
    }

    if (!this.emailRegex.test(this.datosFormulario.correo)) {
      this.errorAutenticacion = 'Ingresa un correo electrónico válido';
      return;
    }

    if (!this.nombreRegex.test(this.datosFormulario.nombreCompleto)) {
      this.errorAutenticacion = 'El nombre solo debe contener letras y espacios';
      return;
    }

    if (telefono && !this.telefonoRegex.test(telefono)) {
      this.errorAutenticacion = 'El teléfono debe tener exactamente 9 dígitos';
      return;
    }

    this.datosFormulario.telefono = telefono;

    if (!contrasenaValida(this.datosFormulario.contrasena)) {
      this.errorAutenticacion = MENSAJE_CONTRASENA;
      return;
    }

    if (this.datosFormulario.contrasena.length > 128) {
      this.errorAutenticacion = 'La contraseña no puede superar los 128 caracteres';
      return;
    }

    if (this.datosFormulario.contrasena !== this.confirmarContrasena) {
      this.errorAutenticacion = 'Las contraseñas no coinciden';
      return;
    }

    this.cargando = true;
    this.authService.registrar({
      correo: this.datosFormulario.correo,
      contrasena: this.datosFormulario.contrasena,
      nombreCompleto: this.datosFormulario.nombreCompleto,
      telefono: this.datosFormulario.telefono
    })
      .pipe(
        finalize(() => {
          this.cargando = false;
        })
      )
      .subscribe({
        next: () => {
          this.notificationService.success('¡Cuenta creada exitosamente!');
          this.router.navigate([this.urlRetorno]);
        },
        error: (error) => {
          if (error?.status === 429) {
            this.errorAutenticacion = 'Demasiados intentos de registro. Espera unos minutos e inténtalo nuevamente.';
          } else {
            this.errorAutenticacion = error.error?.message || 'Error al crear la cuenta';
          }
        }
      });
  }

  private redirigirALoginDespuesDeRegistro() {
    this.cargando = false;
    this.esInicioSesion = true;
    this.confirmarContrasena = '';
    this.notificationService.info('Cuenta creada. Inicia sesión para continuar.');
    this.router.navigate(['/login'], {
      queryParams: { returnUrl: this.urlRetorno }
    });
  }

  generarTokenRecuperacion() {
    if (this.cargando) return;
    this.errorRecuperacion = '';
    this.correoRecuperacion = this.correoRecuperacion.trim().toLowerCase();

    if (!this.correoRecuperacion) {
      this.errorRecuperacion = 'Por favor ingresa tu correo electrónico';
      return;
    }

    if (!this.emailRegex.test(this.correoRecuperacion)) {
      this.errorRecuperacion = 'Ingresa un correo electrónico válido';
      return;
    }

    this.cargando = true;
    this.authService.generarTokenRecuperacion(this.correoRecuperacion).subscribe({
      next: (respuesta) => {
        this.cargando = false;
        this.minutosExpiracionToken = respuesta.expiraEnMinutos;
        this.mensajeRecuperacion = respuesta.message || 'Si el correo está registrado, recibirás un enlace de recuperación.';
      },
      error: (error: any) => {
        this.cargando = false;
        this.errorRecuperacion = error.error?.message || 'No se pudo enviar el enlace de recuperación';
      }
    });
  }

  confirmarRecuperacionConToken() {
    if (this.cargando) return;
    this.errorRecuperacion = '';
    if (!this.tokenRecuperacion) {
      this.errorRecuperacion = 'No se encontró token de recuperación vigente';
      this.pasoRecuperacion = 1;
      return;
    }


    if (!this.nuevaContrasenaRecuperacion || !this.confirmarContrasenaRecuperacion) {
      this.errorRecuperacion = 'Por favor completa todos los campos';
      return;
    }

    if (!contrasenaValida(this.nuevaContrasenaRecuperacion)) {
      this.errorRecuperacion = MENSAJE_CONTRASENA;
      return;
    }

    if (this.nuevaContrasenaRecuperacion.length > 128) {
      this.errorRecuperacion = 'La contraseña no puede superar los 128 caracteres';
      return;
    }

    if (this.nuevaContrasenaRecuperacion !== this.confirmarContrasenaRecuperacion) {
      this.errorRecuperacion = 'Las contraseñas no coinciden';
      return;
    }

    this.cargando = true;
    this.authService.restablecerContrasena(this.tokenRecuperacion, this.nuevaContrasenaRecuperacion).subscribe({
      next: () => {
        this.cargando = false;
        this.notificationService.success('Contraseña actualizada correctamente. Ahora inicia sesión.');
        this.cerrarRecuperacion();
        this.datosFormulario.contrasena = '';
        this.router.navigate(['/login'], {
          queryParams: { returnUrl: this.urlRetorno }
        });
      },
      error: (error: any) => {
        this.cargando = false;
        this.errorRecuperacion = error.error?.message || 'No se pudo restablecer la contraseña';
      }
    });
  }

  continuarComoInvitado() {
    // Si vino desde checkout u otra ruta protegida, regresar allí; si no, al catálogo
    const destino = this.urlRetorno && this.urlRetorno !== '/' ? this.urlRetorno : '/catalog';
    this.router.navigate([destino]);
  }
}
