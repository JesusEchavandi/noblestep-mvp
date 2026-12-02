export const MENSAJE_CONTRASENA = 'Usa al menos 12 caracteres y un máximo de 72 bytes UTF-8.';
export function contrasenaValida(value: string): boolean {
  return !!value.trim() && value.length >= 12 && new TextEncoder().encode(value).length <= 72;
}
