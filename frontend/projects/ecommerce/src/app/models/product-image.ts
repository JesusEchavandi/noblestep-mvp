export function imagenProducto(producto: { urlImagen?: string; nombreCategoria?: string }): string {
  if (producto.urlImagen) return producto.urlImagen;
  const categoria = (producto.nombreCategoria ?? '').toLowerCase();
  if (categoria.includes('bota')) return '/demo/bota.jpg';
  if (categoria.includes('formal')) return '/demo/formal.jpg';
  if (categoria.includes('sandalia')) return '/demo/sandalia.jpg';
  return '/demo/zapatilla.jpg';
}
