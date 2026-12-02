import { Component, ChangeDetectionStrategy, EventEmitter, Input, Output, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { FocusDialogDirective } from '../../../shared/focus-dialog.directive';
import { environment } from '../../environments/environment';

@Component({
  selector: 'app-refund-evidence-dialog',
  changeDetection: ChangeDetectionStrategy.Eager,
  imports: [FormsModule, FocusDialogDirective],
  template: `
    <div class="backdrop">
      <section nsFocusDialog aria-labelledby="refund-heading" (dismiss)="cerrar()">
        <h2 id="refund-heading">Registrar reembolso</h2>
        <p>Pedido {{ numero }}. Registra la devolución real del total de S/ {{ total.toFixed(2) }}.</p>
        <form (ngSubmit)="guardar()" ngNativeValidate>
          <fieldset [disabled]="guardando">
            <label for="refund-reference">Referencia de la operación</label>
            <input id="refund-reference" name="referencia" [(ngModel)]="referencia" required maxlength="100">
            <label for="refund-amount">Importe devuelto en soles</label>
            <input id="refund-amount" name="importe" type="number" [(ngModel)]="importe" required min="0.01" step="0.01">
            <label for="refund-file">Comprobante del reembolso (JPEG o PNG, hasta 5 MB)</label>
            <input id="refund-file" type="file" accept="image/jpeg,image/png" required (change)="seleccionar($event)">
          </fieldset>
          @if (error) { <p role="alert">{{ error }}</p> }
          <div class="actions"><button type="button" [disabled]="guardando" (click)="cerrar()">Cancelar</button>
          <button type="submit" [disabled]="guardando">{{ guardando ? 'Guardando…' : 'Registrar reembolso' }}</button></div>
        </form>
      </section>
    </div>`,
  styles: [`
    .backdrop{position:fixed;inset:0;background:#111a;display:grid;place-items:center;z-index:1200;padding:16px}
    section{width:min(100%,500px);max-height:90vh;overflow:auto;background:white;color:#172033;border-radius:12px;padding:24px;box-sizing:border-box}
    h2{font-size:1.4rem;margin-top:0}fieldset{padding:0;border:0;margin:0}label{display:block;margin:16px 0 6px;font-weight:600}
    input{box-sizing:border-box;width:100%;padding:10px;border:1px solid #667085;border-radius:6px;font:inherit}
    .actions{display:flex;justify-content:flex-end;gap:12px;margin-top:24px}button{padding:10px 14px;font:inherit;border:1px solid #667085;border-radius:6px;background:#fff;color:#172033}
    button[type=submit]{background:#173b68;color:white}button:disabled{opacity:.65}p[role=alert]{color:#a01520}
  `]
})
export class RefundEvidenceDialogComponent {
  @Input({ required: true }) pedidoId!: number;
  @Input({ required: true }) numero = '';
  @Input({ required: true }) set total(value: number) { this.totalValue = value; this.importe = value; }
  get total(): number { return this.totalValue; }
  private totalValue = 0;
  @Output() cerrado = new EventEmitter<void>();
  @Output() completado = new EventEmitter<void>();
  private http = inject(HttpClient);
  referencia = ''; importe = 0; archivo?: File; guardando = false; error = '';
  seleccionar(event: Event): void { this.archivo = (event.target as HTMLInputElement).files?.[0]; this.error = ''; }
  cerrar(): void { if (!this.guardando) this.cerrado.emit(); }
  guardar(): void {
    if (this.guardando) return;
    if (!this.referencia.trim() || this.importe !== this.total) { this.error = 'Indica una referencia y el importe total del pedido.'; return; }
    if (!this.archivo || !['image/jpeg','image/png'].includes(this.archivo.type) || this.archivo.size <= 0 || this.archivo.size > 5 * 1024 * 1024) {
      this.error = 'Adjunta un comprobante JPEG o PNG válido de hasta 5 MB.'; return;
    }
    const body = new FormData(); body.append('referencia', this.referencia.trim()); body.append('importe', String(this.importe)); body.append('archivo', this.archivo);
    this.guardando = true; this.error = '';
    this.http.post(`${environment.apiUrl}/admin/ecommerce-orders/${this.pedidoId}/payments/refund-with-evidence`, body).subscribe({
      next: () => { this.guardando = false; this.completado.emit(); },
      error: error => { this.guardando = false; this.error = error.error?.message || 'No se pudo registrar el reembolso. Revisa el estado y reintenta.'; }
    });
  }
}
