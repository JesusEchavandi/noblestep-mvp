import { AfterViewInit, OnInit, OnDestroy, OnChanges, Component, ElementRef, EventEmitter, Input, Output, ViewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';

export interface CampoDialogo {
  nombre: string;
  etiqueta: string;
  tipo: 'text' | 'number' | 'datetime-local' | 'textarea' | 'select';
  valor?: string;
  minimo?: number;
  paso?: number;
  longitudMaxima?: number;
  opciones?: { valor: string; etiqueta: string }[];
}
export interface ConfiguracionDialogo {
  titulo: string;
  descripcion: string;
  campos: CampoDialogo[];
  confirmar: string;
}
@Component({
  selector: 'ns-action-dialog', imports: [FormsModule],
  template: `
    <dialog #dialog class="ns-dialog" aria-labelledby="titulo-accion" aria-describedby="descripcion-accion" (cancel)="cancelar($event)" (keydown)="mantenerFoco($event)">
      <form ngNativeValidate (ngSubmit)="enviar()">
        <h2 id="titulo-accion">{{ configuracion.titulo }}</h2>
        <p id="descripcion-accion">{{ configuracion.descripcion }}</p>
        @for (campo of configuracion.campos; track campo.nombre) {
          <label [for]="'accion-' + campo.nombre">{{ campo.etiqueta }}</label>
          @if (campo.tipo === 'textarea') {
            <textarea [id]="'accion-' + campo.nombre" [name]="campo.nombre" [(ngModel)]="valores[campo.nombre]" required [attr.maxlength]="campo.longitudMaxima ?? 300" [disabled]="procesando"></textarea>
          } @else if (campo.tipo === 'select') {
            <select [id]="'accion-' + campo.nombre" [name]="campo.nombre" [(ngModel)]="valores[campo.nombre]" required [disabled]="procesando">
              <option value="">Seleccionar</option>@for (opcion of campo.opciones; track opcion.valor) { <option [value]="opcion.valor">{{ opcion.etiqueta }}</option> }
            </select>
          } @else {
            <input [id]="'accion-' + campo.nombre" [name]="campo.nombre" [type]="campo.tipo" [(ngModel)]="valores[campo.nombre]" required [attr.min]="campo.tipo === 'number' ? (campo.minimo ?? 0.01) : null" [attr.step]="campo.tipo === 'number' ? (campo.paso ?? 0.01) : null" maxlength="100" [disabled]="procesando">
          }
        }
        @if (error) { <p class="ns-error" role="alert">{{ error }}</p> }
        <div class="ns-dialog-actions"><button type="button" class="ns-button" (click)="cancelar()" [disabled]="procesando">Cancelar</button><button type="submit" class="ns-button ns-button-primary" [disabled]="procesando">{{ procesando ? 'Guardando…' : configuracion.confirmar }}</button></div>
      </form>
    </dialog>
  `
})
export class ActionDialogComponent implements OnInit, AfterViewInit, OnDestroy, OnChanges {
  @Input({ required: true }) configuracion!: ConfiguracionDialogo;
  @Input() procesando = false;
  @Input() error = '';
  @Output() confirmado = new EventEmitter<Record<string, string>>();
  @Output() cerrado = new EventEmitter<void>();
  @ViewChild('dialog') dialog!: ElementRef<HTMLDialogElement>;
  valores: Record<string, string> = {};
  private origen = document.activeElement as HTMLElement | null;
  ngOnInit(): void {
    this.valores = Object.fromEntries(this.configuracion.campos.map(c => [c.nombre, c.valor ?? '']));
  }
  ngAfterViewInit(): void {
    queueMicrotask(() => this.dialog.nativeElement.showModal());
  }
  cancelar(event?: Event): void {
    event?.preventDefault();
    if (this.procesando) return;
    this.dialog.nativeElement.close();
    this.origen?.focus();
    this.cerrado.emit();
  }
  ngOnChanges(): void {
    if (this.error && this.dialog?.nativeElement.open) {
      queueMicrotask(() => this.dialog.nativeElement.querySelector<HTMLElement>('input:not([disabled]), textarea:not([disabled]), select:not([disabled]), button:not([disabled])')?.focus());
    }
  }
  mantenerFoco(event: KeyboardEvent): void {
    if (event.key !== 'Tab') return;
    const elementos = Array.from(this.dialog.nativeElement.querySelectorAll<HTMLElement>('input:not([disabled]), textarea:not([disabled]), select:not([disabled]), button:not([disabled])'));
    const primero = elementos[0];
    const ultimo = elementos[elementos.length - 1];
    if (!primero) { event.preventDefault(); return; }
    if (event.shiftKey && document.activeElement === primero) { event.preventDefault(); ultimo.focus(); }
    else if (!event.shiftKey && document.activeElement === ultimo) { event.preventDefault(); primero.focus(); }
  }
  ngOnDestroy(): void { this.origen?.focus(); }
  enviar(): void { if (!this.procesando) this.confirmado.emit(this.valores); }
}
