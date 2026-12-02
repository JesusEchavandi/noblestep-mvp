# Archivos privados y recuperación

Se incorpora SkiaSharp 4.153.3 con activos Linux NoDependencies (MIT). Los comprobantes se decodifican por completo y se recodifican desde píxeles; se rechazan formatos ajenos, animaciones, imágenes incompletas, dimensiones mayores a 4096 y más de 12 millones de píxeles. Se eliminan metadatos y cargas añadidas. Entrada/salida hasta 5 MB.

Los reembolsos nuevos usan POST /api/admin/ecommerce-orders/{id}/payments/refund-with-evidence multipart: Referencia, Importe y Archivo JPEG/PNG. La ruta JSON antigua responde refund_evidence_required. Evidencia, hash SHA256, movimiento y auditoría se guardan juntos. GET .../payments/refund/evidence exige administrador y devuelve attachment privado sin caché. Aplicar 20261201_evidencia_reembolso.sql; los históricos permanecen sin evidencia inventada.

El respaldo genera checksum y status.json sin secretos; NOBLESTEP_BACKUP_EXTERNAL_DIR permite copia a un destino montado con comparación antes de confirmar. El timer systemd horario está preparado, no instalado. Configurar usuario dedicado, rutas y archivo privado /etc/noblestep/backup.env antes de habilitarlo. Monitorizar antigüedad de status.json (alertar pasados 70 minutos) y external_copy=true. Retención de 30 días debe configurarse en el destino externo con políticas de almacenamiento; no se eliminaron respaldos existentes. Faltan instalar/ensayar timer, copia realmente externa y restauración completa con configuración/claves dentro del RPO/RTO.

No se ejecutó sobre producción. Validación de paquete nativo, pruebas y compilación se integran centralmente por el agente raíz; no se declara certificación hasta tener esos resultados.


Validación central: 97 pruebas backend aprobadas; recodificador real probado dentro de la imagen Linux sin privilegios. Recorrido Chrome/MySQL de reembolso completo aprobado: datos preservados tras 503, evidencia privada, movimiento único y repetición rechazada. El formulario muestra los errores asíncronos sin quedar bloqueado. El respaldo cifrado se restauró y concilió en otra base desechable. Esto no instala el timer ni prueba RPO/RTO del servidor real.
