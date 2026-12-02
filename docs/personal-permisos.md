# Personal y permisos

Inspección: todas las rutas de UsuariosController exigen Administrador. Actualización y desactivación ya usaban transacción serializable, pero comenzaban con lecturas compartidas y podían competir por upgrade de bloqueo. Ahora ambas toman lectura actual exclusiva FOR UPDATE de usuarios en orden id antes de validar; DELETE reutiliza desactivación y elimina cualquier entidad previamente seguida. Esto preserva el último administrador sin reasignar autoría ni borrar usuarios.

Prueba HTTP MySQL nueva: frontend/tests/last-admin.cjs, export verificar({api,token}). SOLO base desechable, fase final o proceso aislado; compite desactivaciones de todos los administradores, exige un superviviente y rechaza eliminarlo por estado/rol, luego reactiva usuarios originales. Invalida sesiones durante la prueba; el token inicial puede quedar revocado. No ejecutar contra base manual ni producción. Requiere presupuesto de login libre y contraseñas conocidas del seed; no cambia límites del servidor.

Validación central completada en MySQL desechable: carrera de desactivación con una sesión propia por usuario, exactamente un administrador superviviente y rechazo de su desactivación/cambio de rol. Se reactivan las cuentas del ensayo; no se ejecutó contra la base manual ni producción.

Permiso contraentrega: PagosPedidoController sigue reservado a Administrador. Para vendedor asignado falta modelar asignación explícita y probar propiedad; no debe abrirse el endpoint genéricamente a todo vendedor. Se comunica como pendiente, sin inventar asignaciones ni ampliar privilegios.
