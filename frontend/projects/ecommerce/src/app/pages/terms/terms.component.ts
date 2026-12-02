import { DATOS_NEGOCIO } from '../../config/business.config';
import { Component, OnInit, ChangeDetectionStrategy } from '@angular/core';

import { RouterModule } from '@angular/router';
import { MetaService } from '../../services/meta.service';

@Component({
    selector: 'app-terms',
    imports: [RouterModule],
    templateUrl: './terms.component.html',
    changeDetection: ChangeDetectionStrategy.Eager,
    styleUrls: ['./terms.component.css']
})
export class TermsComponent implements OnInit {
  readonly negocio = DATOS_NEGOCIO;
  constructor(private metaService: MetaService) {}

  ngOnInit() {
    this.metaService.actualizarMetaEtiquetas({
      titulo: 'Términos y Condiciones - NobleStep',
      descripcion: 'Consulta los términos y condiciones de compra en NobleStep.',
      tipo: 'website'
    });
  }
}
