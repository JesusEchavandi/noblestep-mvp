import { ApplicationRef, EnvironmentInjector, Injectable, createComponent, inject } from '@angular/core';
import { ActionDialogComponent } from '../../../shared/action-dialog.component';

@Injectable({ providedIn: 'root' })
export class ConfirmationService {
  private readonly app = inject(ApplicationRef);
  private readonly environment = inject(EnvironmentInjector);
  private pendiente = false;

  confirmar(descripcion: string, confirmar = 'Confirmar'): Promise<boolean> {
    if (this.pendiente) return Promise.resolve(false);
    this.pendiente = true;
    return new Promise(resolve => {
      const host = document.createElement('ns-confirmation');
      document.body.appendChild(host);
      const component = createComponent(ActionDialogComponent, { hostElement: host, environmentInjector: this.environment });
      component.setInput('configuracion', { titulo: 'Confirmar operación', descripcion, campos: [], confirmar });
      const cerrar = (resultado: boolean) => {
        this.app.detachView(component.hostView);
        component.destroy();
        host.remove();
        this.pendiente = false;
        resolve(resultado);
      };
      component.instance.confirmado.subscribe(() => cerrar(true));
      component.instance.cerrado.subscribe(() => cerrar(false));
      this.app.attachView(component.hostView);
      component.changeDetectorRef.detectChanges();
    });
  }
}
