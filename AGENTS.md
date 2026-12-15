# Proyecto: One Thunder

Juego 2D de acción / combate cuerpo a cuerpo hecho en **Godot 4.7 (Mono / C#)** con sistema de parry y postura estilo Sekiro, dash con i-frames, ataque de onda con proyectil, enemigos con IA modular y transiciones entre niveles.
**Responde siempre en español.**

---

## Estructura real del proyecto
- `Scenes/` — Escenas (`.tscn`):
  - `Scenes/Player/Player.tscn`
  - `Scenes/Enemy/Enemy.tscn`, `Scenes/Enemy/EnemyBat.tscn`, `Scenes/Enemy/BossDemonSlime.tscn`
  - `Scenes/Attacks/Projectile.tscn`
  - `Scenes/Level/Level1_Valley.tscn`, `Scenes/Level/Level2_Forest.tscn`, `Scenes/Level/Level3_AutumnWoods.tscn`, `Scenes/Level/Level4_Canyon.tscn`, `Scenes/Level/Level5_MountainDusk.tscn`, `Scenes/Level/Level6_Cemetery.tscn`, `Scenes/Level/Level7_BossArena.tscn`
  - `Scenes/UI/HUD.tscn`, `Scenes/UI/PauseMenu.tscn`
- `Scripts/` — Código C# (`.cs`), organizado por dominio:
  - `Scripts/Player/` — `PlayerController` dividido en *partial classes*: `PlayerController.cs` (núcleo/estados), `PlayerMovement.cs`, `PlayerCombat.cs`, `PlayerDash.cs`, `PlayerParry.cs`, `PlayerAnimator.cs`.
  - `Scripts/Enemy/` — `EnemyAI` dividido en *partial classes*: `EnemyAI.cs` (núcleo), `EnemyMovement.cs`, `EnemyCombat.cs`, `EnemyDetection.cs`, `EnemyAnimator.cs`; subclases POO `EnemyAssassin.cs` (NightBorne ninja), `EnemyBrute.cs` (Guard/Elite pesados con super-armor), `EnemyFlying.cs` (Bat/ArchDemon vuelo 2D libre + esquiva), `EnemyRanged.cs` (Ratcher arquero), `EnemyBoss.cs` (Demon Slime); recurso `EnemyStats.cs` (`[GlobalClass]`).
  - `Scripts/Combat/` — `Hitbox.cs`, `Hurtbox.cs`, `Projectile.cs`, `FacingMirror.cs`.
  - `Scripts/Systems/` — `HealthSystem.cs`, `PostureSystem.cs`, `HealthBar.cs`, `SceneTransition.cs` (Autoload singleton).
  - `Scripts/Level/` — `LevelExit.cs`, `LevelCamera.cs`, `Checkpoint.cs`.
  - `Scripts/UI/` — `HUD.cs`, `PauseMenu.cs`, `DeathMenu.cs`, `Minimap.cs`.
- `Resources/` — Sprites, fondos y UI (pixel art). **No modificar ni borrar sin permiso.**
- `addons/` — Plugins de terceros (GitPlugin). **No tocar.**

---

## Arquitectura clave (no romper)

### Capas de física 2D (`project.godot`)
| Layer | Nombre | Uso |
|---|---|---|
| 1 (bit 1) | `World` | Suelo (`Ground`), paredes (`Walls`), `WorldBoundary` |
| 2 (bit 2) | `PlayerBody` | `Player` (`CharacterBody2D`) |
| 3 (bit 4) | `EnemyBody` | `Enemy` (`CharacterBody2D`) |
| 4 (bit 8) | `PlayerHurtbox` | `Player/Hurtbox` (`mask = 0`) |
| 5 (bit 16) | `EnemyHurtbox` | `Enemy/Hurtbox` (`mask = 0`) |
| 6 (bit 32) | `PlayerHitbox` | `AttackHitbox`, `AttackHitboxB`, `Projectile` del jugador (`mask = 16`, proyectil `mask = 17`) |
| 7 (bit 64) | `EnemyHitbox` | `Enemy/AttackHitbox` (`mask = 8`), proyectil enemigo (`mask = 9`) |

- `ParryBox`: `layer = 0`, `mask = 64` (`EnemyHitbox`).
- `LevelExit`: `layer = 0`, `mask = 2` (`PlayerBody`), `monitorable = false`.
- **Grupos:** `Player` en `groups=["player"]`; enemigos en `groups=["enemy"]` (nunca poner un enemigo en `"player"`).

### Origen, sprites y espejado
- **Regla de origen:** Todos los personajes (`Player`, `Enemy`) tienen su origen `(0, 0)` en los **pies**. Su `CollisionShape2D`, `Hurtbox`, `AttackHitbox` y `ParryBox` deben quedar centrados alrededor de `(0, 0)` y armados **mirando a la derecha**.
- `FacingMirror` espeja automáticamente los `CollisionShape2D` / `Marker2D` registrados al girar (`_facingDir = 1 / -1`).
- En `EnemyAnimator`, las hojas de NightBorne comparten el mismo tamaño de píxel: **todas las animaciones usan la misma escala uniforme** (`_baseSpriteScale` basada en `Idle`) y anclan los pies en `Y = 0` (`-(bottomRow + 1)`).
- Las animaciones que no son cíclicas (`Attack`, `AttackB`, `NormalAttack`, `Dash`, `Parry`, `Hurt`, `Death`) deben tener `"loop": 0` para que `AnimationFinished` se dispare.

### Combate y física
- En `Hitbox`, `Hurtbox` y `ParryBox`, cambiar `Monitoring` / `Monitorable` siempre con `SetDeferred(...)` para evitar errores durante callbacks de física y race conditions.
- Al instanciar proyectiles o nodos con coordenadas globales, llamar **primero** a `AddChild(node)` y **después** asignar `node.GlobalPosition` (las escenas de nivel pueden tener `position != (0, 0)`, como `level2.tscn`).
- En `level2.tscn`, las plataformas por encima del suelo deben usar `one_way_collision = true` para no crear techos invisibles al saltar.

### Estándar de HUD y piso entre niveles
- `Scenes/UI/HUD.tscn` ocupa pantalla completa (`anchors_preset = 15`) dentro de un `CanvasLayer`. Al instanciarlo en cualquier nivel nuevo, **no** agregar overrides de `anchor_*` ni `offset_*` en el `.tscn` del nivel; así la barra de vida, postura e indicadores quedan siempre en exactamente el mismo píxel.
- Para que el piso se vea a la **misma altura visual** en todos los niveles (sin saltos de medio escalón al cambiar de escena), mantener `Ground_top_Y - Camera2D_Y = +287` (en viewport `1152×648`, el piso queda en `Y = 611` de pantalla, 37 px sobre el borde inferior).

### Input Map (`project.godot`)
`move_left` (A), `move_right` (D), `Jump` (Espacio / W), `attack` (Clic izq.), `attack_b` (Clic der.), `normal_attack` (E), `dash` (Shift), `parry_` (Q), `use_potion` (F), `pause` (Esc).

---

## Cómo trabajar
- Haz las tareas completas sin pedir confirmación para leer, editar, compilar o probar.
- Cambios pequeños y enfocados: una funcionalidad o corrección a la vez. No refactorices lo que no pedí.
- Antes de un cambio grande, haz un commit como punto de guardado.
- Después de **cada** cambio, verifica compilación y carga del proyecto:
  1. Compilar C#:
     `dotnet build "One Thunder.csproj" --nologo -v minimal`
  2. Probar que las escenas carguen sin errores en headless (usar el ejecutable de consola de Godot 4.7):
     `godot --headless --path . --quit-after 30 "res://Scenes/Level/Level1_Valley.tscn"`
     `godot --headless --path . --quit-after 30 "res://Scenes/Level/Level6_Cemetery.tscn"`
- Si aparece un error de compilación o runtime, corrígelo antes de dar la tarea por terminada.
- Al final, resume qué cambiaste (con rutas clicables) y qué debo probar yo en el editor de Godot.

---

## Reglas de Godot y C#
- C# fuertemente tipado: `PascalCase` para clases, métodos, propiedades `[Export]` y nodos; `_camelCase` para campos privados/protegidos.
- Respeta la división en `partial class` existente en `PlayerController` y `EnemyAI` en lugar de duplicar archivos.
- No edites la carpeta `.godot/` ni archivos `.csproj.old`.
- No borres ni inventes archivos `.uid` o `.import`.
- Si mueves o renombras un recurso o escena, actualiza todas sus referencias `res://` y `TargetScenePath`.
- En los `.tscn`, haz ediciones mínimas y **nunca** cambies `unique_id` ni `id` de subrecursos existentes.
- No dejes `GD.Print` de depuración encendidos por defecto en `_PhysicsProcess` (usa flags `[Export] public bool DebugLogs`).

---

## Prohibido
- Borrar archivos, escenas o assets (`Resources/`) sin que yo lo pida explícitamente.
- `git reset --hard`, `git clean`, `git push --force`, `rm -rf`.
- Editar `addons/`, leer `.env`, tocar archivos fuera de este proyecto o instalar programas.

---

## Cuándo sí preguntarme
Solo si hay que borrar algo, cambiar el diseño/balance del juego de forma grande, hacer `git push`, o si llevas 3 intentos fallidos con el mismo error.
