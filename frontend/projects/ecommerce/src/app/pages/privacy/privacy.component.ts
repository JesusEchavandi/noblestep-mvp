import { DATOS_NEGOCIO } from '../../config/business.config';
import { Component, OnInit, ChangeDetectionStrategy } from '@angular/core';

import { RouterModule } from '@angular/router';
import { MetaService } from '../../services/meta.service';

@Component({
    selector: 'app-privacy',
    imports: [RouterModule],
    templateUrl: './privacy.component.html',
    changeDetection: ChangeDetectionStrategy.Eager,
    styleUrls: ['./privacy.component.css']
})
export class PrivacyComponent implements OnInit {
  readonly negocio = DATOS_NEGOCIO;
  constructor(private metaService: MetaService) {}

  ngOnInit() {
    this.metaService.actualizarMetaEtiquetas({
      titulo: 'Política de Privacidad - NobleStep',
      descripcion: 'Conoce cómo protegemos tu información personal en NobleStep.',
      tipo: 'website'
    });
  }
}
