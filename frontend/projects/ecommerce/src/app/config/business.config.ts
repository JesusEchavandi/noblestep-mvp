export interface DatosNegocio {
  nombreComercial: string;
  razonSocial: string | null;
  ruc: string | null;
  direccion: string | null;
  telefono: string | null;
  correo: string | null;
  horario: string | null;
}

// Fill only with data approved by the business owner. Null values are not displayed.
export const DATOS_NEGOCIO: DatosNegocio = {
  nombreComercial: 'NobleStep',
  razonSocial: null,
  ruc: null,
  direccion: null,
  telefono: null,
  correo: null,
  horario: null
};
