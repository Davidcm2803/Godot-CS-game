<div align="center">

<img src="docs/media/hero_banner.gif" alt="One Thunder - Pixel-Art Action Combat Banner" width="860" />

<br />
<br />

![Engine](https://img.shields.io/badge/Godot-4.7%20Mono-478cbf?style=flat-square&logo=godotengine&logoColor=white)
![Language](https://img.shields.io/badge/C%23-.NET%208-68217A?style=flat-square&logo=dotnet&logoColor=white)
![Genre](https://img.shields.io/badge/Genre-2D%20Action%20%2F%20Parry-b5303a?style=flat-square)
![Art](https://img.shields.io/badge/Art-Pixel%20Art-2b2d42?style=flat-square)
![Tests](https://img.shields.io/badge/Verification-68%2F68%20Checks-2e7d32?style=flat-square)

**Juego 2D de acción y combate cuerpo a cuerpo en pixel art construido con Godot 4.7 (Mono / C#).**  
Parry por frame exacto estilo Sekiro, ruptura de postura, jalón con cambio de lado, dash con i-frames, IA enemiga modular orientada a objetos y progresión persistente entre santuarios.

[Combate](#sistema-de-combate) · [Bestiario](#bestiario) · [Mundos](#mundos-y-progresion) · [Controles](#controles) · [Arquitectura](#arquitectura) · [Ejecucion y Tests](#ejecucion-y-verificacion)

</div>

---

## Sistema de Combate

<div align="center">
  <img src="docs/media/player_moveset.gif" alt="Moveset del protagonista: Onda, Jalon, Parry y Dash" width="784" />
</div>

<br />

| Mecánica | Descripción |
| :--- | :--- |
| **Onda de Espada** (`Clic Izq.`) | Tajo largo que dispara un proyectil de energía (`Onda`) desde la punta del arma con alcance controlado y colisión limpia que atraviesa plataformas saltables. |
| **Jalón y Cambio de Lado** (`Clic Der.`) | Impacto cuerpo a cuerpo que engancha a cualquier enemigo común, lo arrastra hacia el lado contrario al que miras y lo empuja alejándolo. Los jefes son inmunes al desplazamiento. |
| **Parry por Frame Exacto** (`Q`) | Ventana reactiva sincronizada con los frames reales de impacto del arma enemiga. Al acertar aplica hit-freeze, destello dorado, recupera postura propia, paraliza al atacante cuerpo a cuerpo y desvía flechas en el aire sin paralizar al arquero. |
| **Dash Relámpago** (`Shift`) | Desplazamiento rápido de `240 px` con invencibilidad (i-frames) que atraviesa enemigos y frena únicamente ante muros frontales sólidos. |
| **Combate Aéreo y Cancelación** | Saltar libremente sobre enemigos sin recibir daño por contacto, ataque aéreo dedicado (`NormalAttack`) y cancelación con retroceso al golpear de frente contra estructuras o bordes. |

---

## Bestiario

Toda la IA enemiga hereda de `EnemyAI` (`partial class`) con especialización orientada a objetos por arquetipo. Cada enemigo cuerpo a cuerpo activa su `AttackHitbox` exactamente en los frames donde su arma impacta.

<table>
  <tr>
    <td align="center" width="33%">
      <img src="docs/media/enemy_nightborne.gif" alt="NightBorne" width="168" /><br />
      <strong>NightBorne</strong><br />
      <code>EnemyAssassin</code><br />
      <sub>Asesino veloz tipo ninja con estela de sombra violeta al esprintar y arremetida rápida. Impacto: frames 9-10 de 12.</sub>
    </td>
    <td align="center" width="33%">
      <img src="docs/media/enemy_guard.gif" alt="Guard" width="168" /><br />
      <strong>Guard</strong><br />
      <code>EnemyBrute</code><br />
      <sub>Guerrero pesado con hiper-armadura durante sus tajos. No se interrumpe con golpes ligeros; contrarréstalo con Parry. Impacto: frames 6-7 de 8.</sub>
    </td>
    <td align="center" width="33%">
      <img src="docs/media/enemy_elite.gif" alt="Elite" width="168" /><br />
      <strong>Elite</strong><br />
      <code>EnemyBrute</code><br />
      <sub>Versión de alto daño con mayor alcance y presión de postura. Requiere lectura de parry o ruptura de postura. Impacto: frames 6-8 de 9.</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="33%">
      <img src="docs/media/enemy_ratcher.gif" alt="Ratcher" width="168" /><br />
      <strong>Ratcher</strong><br />
      <code>EnemyRanged</code><br />
      <sub>Arquero táctico que mantiene distancia y calcula arcos balísticos incluso hacia plataformas elevadas. Sus flechas pueden desviarse con Parry.</sub>
    </td>
    <td align="center" width="33%">
      <img src="docs/media/enemy_bat.gif" alt="Bat" width="168" /><br />
      <strong>Bat</strong><br />
      <code>EnemyFlying</code><br />
      <sub>Vuelo libre en 2D (diagonales, altura y picadas) con esquiva aérea reactiva cuando atacas cerca. Impacto: frames 5-7 de 8.</sub>
    </td>
    <td align="center" width="33%">
      <img src="docs/media/enemy_archdemon.gif" alt="ArchDemon" width="168" /><br />
      <strong>ArchDemon</strong><br />
      <code>EnemyArchDemon</code><br />
      <sub>Élite aéreo de largo alcance: dispara y rota descargas oscuras en 360° con ráfaga predictiva y Fase 2 en abanico de 3 proyectiles. Al hacerles Parry (Q), sus disparos rebotan directo hacia él.</sub>
    </td>
  </tr>
</table>

### Jefe Final: Demon Slime

<table>
  <tr>
    <td align="center" width="270">
      <img src="docs/media/boss_demon_slime.gif" alt="Boss Demon Slime" width="248" />
    </td>
    <td valign="middle">
      <strong>Clase:</strong> <code>EnemyBoss : EnemyAI</code> &nbsp;|&nbsp; <strong>Escena:</strong> <code>Scenes/Enemy/BossDemonSlime.tscn</code><br /><br />
      <ul>
        <li><strong>Arena cerrada:</strong> las salidas de <code>Level7_BossArena.tscn</code> quedan bloqueadas hasta derrotar al jefe.</li>
        <li><strong>Barra fija de jefe:</strong> integrada en la parte superior central del HUD junto al sistema de postura.</li>
        <li><strong>Hiper-armadura e inmunidad al jalón:</strong> inmune a interrupciones ligeras y al desplazamiento de <code>AttackB</code>; vulnerable a Parry preciso (frames 10-11 de 15) y ruptura de postura.</li>
        <li><strong>Fase 2 (&lt;= 50% HP):</strong> aumenta velocidad de persecución, cadencia y daño de sus cortes.</li>
      </ul>
    </td>
  </tr>
</table>

---

## Santuarios, Pociones y Persistencia

<table>
  <tr>
    <td align="center" width="220">
      <img src="docs/media/shrine_rest.gif" alt="Checkpoint y Pocion" width="200" />
    </td>
    <td valign="middle">
      El juego implementa persistencia estilo Souls gestionada por el Autoload <code>SceneTransition</code>:
      <ul>
        <li>Los enemigos eliminados permanecen derrotados al avanzar o retroceder entre pantallas.</li>
        <li>La salud actual y la poción de curación completa (<code>F</code>) se conservan entre niveles.</li>
        <li>Descansar en un santuario (<code>Clic Izq.</code>) activa la transición carmesí-negro, restaura vida y pociones, guarda punto de reaparición y revive a los enemigos.</li>
        <li>Al descubrir múltiples santuarios puedes usar <strong>Viaje Rápido</strong> (<code>V</code>) y guiarte con el minimapa en tiempo real.</li>
      </ul>
    </td>
  </tr>
</table>

---

## Mundos y Progresion

<div align="center">
  <img src="docs/media/biomes_strip.png" alt="Biomas de One Thunder" width="858" />
</div>

<br />

| # | Zona | Escena | Características |
| :---: | :--- | :--- | :--- |
| 1 | **Valle de Cascadas** | `Scenes/Level/Level1_Valley.tscn` | Día soleado, santuario inicial (`CheckpointFlame`), parallax y tutorial opcional sin daño. |
| 2 | **Bosque Dorado** | `Scenes/Level/Level2_Forest.tscn` | Escenario amplio con parallax multicapa, plataformas escalonadas, Ratcher, Guard y NightBorne. |
| 3 | **Bosque en Ocaso** | `Scenes/Level/Level3_AutumnWoods.tscn` | Tarde otoñal: enemigos voladores (`Bat`) combinados con arqueros y cuerpo a cuerpo. |
| 4 | **Cañón al Atardecer** | `Scenes/Level/Level4_Canyon.tscn` | Atardecer con combate vertical: `Guard`, `Elite`, `Bat` y `Ratcher`. |
| 5 | **Cordillera Crepuscular** | `Scenes/Level/Level5_MountainDusk.tscn` | Crepúsculo, santuario intermedio (`CheckpointMountain`) y aparición del `ArchDemon`. |
| 6 | **Cementerio Nocturno** | `Scenes/Level/Level6_Cemetery.tscn` | Noche lunar con parallax gótico, viaductos de piedra completos y 4 enemigos antes del jefe. |
| 7 | **Arena del Demon Slime** | `Scenes/Level/Level7_BossArena.tscn` | Eclipse carmesí: combate final bloqueado contra el jefe `BossDemonSlime`. |

---

## Controles

| Acción | Entrada | Input Map (`project.godot`) |
| :--- | :--- | :--- |
| Mover izquierda / derecha | `A` / `D` | `move_left` / `move_right` |
| Saltar | `Espacio` / `W` | `Jump` |
| Ataque de onda / Descansar en santuario | `Clic Izquierdo` | `attack` |
| Ataque cuerpo a cuerpo con jalón | `Clic Derecho` | `attack_b` |
| Ataque básico / aéreo | `E` | `normal_attack` |
| Parry (desvío y parálisis) | `Q` | `parry_` |
| Dash con i-frames | `Shift` | `dash` |
| Usar poción roja (curación 100%) | `F` | `use_potion` |
| Viaje rápido (en santuario) | `V` | `Key.V` |
| Menú de pausa | `Esc` | `pause` |

---

## Arquitectura

### Estructura de Directorios

```text
one-thunder/
├── Scenes/
│   ├── Attacks/        # Projectile.tscn, EnemyArrow.tscn
│   ├── Enemy/          # Enemy, Guard, Elite, Ratcher, Bat, ArchDemon, BossDemonSlime
│   ├── Level/          # 7 niveles jugables + CheckpointFlame.tscn
│   ├── Player/         # Player.tscn
│   └── UI/             # HUD.tscn, PauseMenu.tscn, DeathMenu
├── Scripts/
│   ├── Combat/         # Hitbox.cs, Hurtbox.cs, Projectile.cs, FacingMirror.cs
│   ├── Enemy/          # EnemyAI (partial: Core, Movement, Combat, Detection, Animator)
│   │                   # Subclases POO: EnemyAssassin, EnemyBrute, EnemyFlying, EnemyRanged, EnemyBoss
│   ├── Level/          # LevelExit.cs, LevelCamera.cs, Checkpoint.cs
│   ├── Player/         # PlayerController (partial: Core, Movement, Combat, Dash, Parry, Animator)
│   ├── Systems/        # HealthSystem.cs, PostureSystem.cs, SceneTransition.cs (Autoload)
│   └── UI/             # HUD.cs, PauseMenu.cs, DeathMenu.cs, Minimap.cs
├── Resources/          # Sprites pixel art, fondos parallax, tilesets y UI
├── docs/media/         # Animaciones GIF y banners generados desde los sprites reales
└── tools/
    ├── verify_project.py        # Suite de verificación automatizada (68 checks)
    └── generate_readme_media.py # Generador reproducible de GIFs del README
```

### Capas de Física 2D

| Layer | Bit | Nombre | Rol |
| :---: | :---: | :--- | :--- |
| 1 | `1` | `World` | Suelo (`Ground`), plataformas `one_way_collision` y muros. |
| 2 | `2` | `PlayerBody` | Cuerpo físico del jugador (`CharacterBody2D`). |
| 3 | `4` | `EnemyBody` | Cuerpo físico de los enemigos (`mask = 1`, nunca bloquean el cuerpo del jugador). |
| 4 | `8` | `PlayerHurtbox` | Zona vulnerable del jugador (`mask = 0`). |
| 5 | `16` | `EnemyHurtbox` | Zona vulnerable de enemigos (`mask = 0`). |
| 6 | `32` | `PlayerHitbox` | `AttackHitbox`, `AttackHitboxB` y `Projectile` del jugador (`mask = 16` / `17`). |
| 7 | `64` | `EnemyHitbox` | `Enemy/AttackHitbox` (`mask = 8`), flechas enemigas (`mask = 9`) y `ParryBox` (`layer = 0, mask = 64`). |

---

## Ejecucion y Verificacion

### Requisitos
- **Godot 4.7+ (.NET / Mono)**
- **.NET SDK 8.0+**
- **Python 3.10+** con `Pillow` (opcional, para la suite de verificación y regeneración de GIFs)

### Compilar y ejecutar tests

```powershell
# 1. Compilar proyecto C#
dotnet build "One Thunder.csproj" --nologo -v minimal

# 2. Ejecutar suite automatizada (referencias res://, piso/cámara, HUD, grupos, frames de impacto e invariantes de combate)
python tools/verify_project.py

# 3. Validar carga sin errores en modo headless de Godot 4.7 Mono
godot --headless --path . --quit-after 30 "res://Scenes/Level/Level1_Valley.tscn"
godot --headless --path . --quit-after 30 "res://Scenes/Level/Level7_BossArena.tscn"
```

### Regenerar las animaciones del README

Si actualizas sprites o agregas nuevos enemigos, puedes regenerar todas las animaciones de `docs/media/` directamente desde las escenas del proyecto:

```powershell
python tools/generate_readme_media.py
```
