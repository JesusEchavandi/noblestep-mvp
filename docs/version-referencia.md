# Referencia del MVP

La rama de trabajo es `codex/mvp-hardening`. Su base Git es `66faacd`; los cambios locales del MVP deben revisarse y registrarse antes de etiquetar una entrega.

Las referencias disponibles al comparar los dos repositorios tienen 30 commits exclusivos de `origin/main` y uno exclusivo de `targetrepo/main`. La consulta remota de `targetrepo/main` confirmó `5e4b3dd`. Consultar `origin/main` requiere credenciales de GitHub, por lo que su referencia guardada localmente se usa solo como comparación provisional.

El commit exclusivo de `targetrepo/main` modifica la recuperación de contraseña. La implementación actual ya tiene vencimiento configurable, guarda un hash del token e invalida sesiones al cambiar la contraseña. Conservar esta implementación y evitar incorporar el commit antiguo completo.

Antes de archivar referencias, identificar el commit o artefacto que ejecuta cada servicio publicado y comparar el esquema de su base de datos. Registrar el commit, los artefactos y las migraciones de la nueva entrega en la misma ficha.
