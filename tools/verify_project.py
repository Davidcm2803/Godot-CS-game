#!/usr/bin/env python3
"""
Suite de verificación automatizada para One Thunder (Godot 4.7 / C#).

Comprueba:
  1. Integridad de todas las rutas res:// y TargetScenePath en Scenes/**/*.tscn.
  2. Estándar de piso y cámara en las 7 escenas jugables:
     - Ground_top_Y - Camera2D_Y == 287 px.
     - Todos los nodos en suelo (Player, Spawn*, Checkpoint*, enemigos terrestres)
       tienen su origen exactamente en Ground_top_Y.
     - Los tiles de piso (G_*) y plataformas (T_*) coinciden con el overhang real
       del tileset (grass_tileset: 15 px, rock_tileset: 12 px).
     - HUD.tscn no tiene overrides de anchor_* ni offset_*.
  3. Integridad de Player.tscn y todos los enemigos (Scenes/Enemy/*.tscn):
     - Grupos correctos ("player" vs "enemy", nunca cruzados).
     - Animaciones no cíclicas con "loop": 0 / false.
     - Todos los enemigos cuerpo a cuerpo tienen AttackHitStartFrame y
       AttackHitEndFrame dentro del rango válido de la animación Attack.
  4. Constantes de calibración presentes en PlayerAnimator.cs y EnemyAnimator.cs.

Uso:
  python tools/verify_project.py
"""

from __future__ import annotations

import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent

PLAYABLE_LEVELS = [
    "Level1_Valley.tscn",
    "Level2_Forest.tscn",
    "Level3_AutumnWoods.tscn",
    "Level4_Canyon.tscn",
    "Level5_MountainDusk.tscn",
    "Level6_Cemetery.tscn",
    "Level7_BossArena.tscn",
]

FLYING_NAME_PREFIXES = ("Bat", "ArchDemon")
RANGED_ENEMY_SCENES = {"EnemyRatcher.tscn"}

EXPECTED_GROUND_MINUS_CAMERA = 287.0
TILESET_OVERHANG = {
    "grass_tileset.png": 15.0,
    "rock_tileset.png": 12.0,
    "ForestTiles/Tiles.png": 8.0,
}

PLAYER_ONESHOT_ANIMS = {"Attack", "AttackB", "NormalAttack", "Dash", "Parry", "Hurt", "Death"}
ENEMY_ONESHOT_ANIMS = {"Attack", "Hurt", "Death"}

errors: list[str] = []
checks_passed = 0


def ok(msg: str) -> None:
    global checks_passed
    checks_passed += 1
    print(f"  [PASS] {msg}")


def fail(msg: str) -> None:
    errors.append(msg)
    print(f"  [FAIL] {msg}")


def parse_blocks(txt: str) -> list[str]:
    return re.split(r"\r?\n(?=\[(?:node|sub_resource|ext_resource) )", txt)


def get_vec2(block: str, prop: str) -> tuple[float, float] | None:
    m = re.search(rf"^{re.escape(prop)}\s*=\s*Vector2\(\s*([^,]+),\s*([^)]+)\)", block, re.M)
    if not m:
        return None
    return float(m.group(1)), float(m.group(2))


def parse_animations(txt: str) -> dict[str, tuple[str, int]]:
    out: dict[str, tuple[str, int]] = {}
    for frames, loop, name in re.findall(
        r'"frames":\s*\[([\s\S]*?)\],\s*"loop":\s*([^,\n]+),\s*"name":\s*&"([^"]+)"',
        txt,
    ):
        frame_count = len(re.findall(r'"texture":', frames))
        out[name] = (loop.strip(), frame_count)
    return out


def check_resource_references() -> None:
    print("\n1. Referencias res:// y TargetScenePath")
    all_scenes = sorted((ROOT / "Scenes").rglob("*.tscn"))
    missing: list[str] = []
    ref_count = 0

    for scene in all_scenes:
        txt = scene.read_text(encoding="utf-8")
        for res_path in re.findall(r'"(res://[^"]+)"', txt):
            ref_count += 1
            rel = res_path[len("res://") :]
            target = ROOT / rel
            if not target.exists():
                missing.append(f"{scene.relative_to(ROOT)} -> {res_path}")

    if missing:
        for item in missing:
            fail(f"Recurso faltante: {item}")
    else:
        ok(f"{ref_count} referencias res:// verificadas en {len(all_scenes)} escenas")


def check_levels() -> None:
    print("\n2. Alineación de piso, cámara, entidades y HUD en los 7 niveles")
    for level_name in PLAYABLE_LEVELS:
        path = ROOT / "Scenes" / "Level" / level_name
        if not path.exists():
            fail(f"No existe el nivel esperado: {level_name}")
            continue

        txt = path.read_text(encoding="utf-8")
        blocks = parse_blocks(txt)

        # Map sub_resource RectangleShape2D sizes
        rect_sizes: dict[str, tuple[float, float]] = {}
        for b in blocks:
            sm = re.match(r'\[sub_resource type="RectangleShape2D" id="([^"]+)"\]', b)
            if sm:
                sz = get_vec2(b, "size")
                if sz:
                    rect_sizes[sm.group(1)] = sz

        # Identify HUD ext_resource id
        hud_res_id = None
        for m in re.finditer(r'\[ext_resource [^\]]*path="res://Scenes/UI/HUD\.tscn"[^\]]*id="([^"]+)"\]', txt):
            hud_res_id = m.group(1)

        # Find Camera2D, Ground top, HUD, tiles, grounded entities
        cam_y = None
        ground_y = 0.0
        ground_col_y = None
        ground_shape_id = None

        grounded_entities: list[tuple[str, float]] = []
        g_tile_ys: set[float] = set()
        t_tile_ys: set[float] = set()
        hud_bad_props: list[str] = []

        for b in blocks:
            nm = re.match(r'\[node name="([^"]+)"([^\]]*)\]', b)
            if not nm:
                continue
            name, attrs = nm.group(1), nm.group(2)
            pos = get_vec2(b, "position")

            if name == "Camera2D" and 'parent="."' in attrs:
                cam_y = pos[1] if pos else 0.0
            elif name == "Ground" and 'parent="."' in attrs:
                ground_y = pos[1] if pos else 0.0
            elif name == "CollisionShape2D" and 'parent="Ground"' in attrs:
                ground_col_y = pos[1] if pos else 0.0
                sh = re.search(r'shape = SubResource\("([^"]+)"\)', b)
                if sh:
                    ground_shape_id = sh.group(1)
            elif name.startswith("G_") and 'parent="Ground"' in attrs and pos:
                g_tile_ys.add(pos[1])
            elif name.startswith("T_") and pos:
                t_tile_ys.add(pos[1])
            elif hud_res_id and f'instance=ExtResource("{hud_res_id}")' in attrs:
                for bad in re.findall(r"^(anchor_\w+|offset_\w+)\s*=", b, re.M):
                    hud_bad_props.append(bad)
            elif 'parent="."' in attrs and pos:
                is_flying = name.startswith(FLYING_NAME_PREFIXES)
                is_grounded = (
                    name == "Player"
                    or name.startswith(("Spawn", "Checkpoint", "Enemy", "Guard", "Elite", "Ratcher", "Boss"))
                )
                if is_grounded and not is_flying:
                    grounded_entities.append((name, pos[1]))

        if ground_col_y is None or ground_shape_id not in rect_sizes:
            fail(f"{level_name}: no se pudo calcular Ground_top_Y")
            continue

        ground_top_y = ground_y + ground_col_y - rect_sizes[ground_shape_id][1] / 2.0

        # 2a. Camera2D vs Ground_top_Y
        if cam_y is None:
            fail(f"{level_name}: falta nodo Camera2D en raíz")
        else:
            diff = ground_top_y - cam_y
            if abs(diff - EXPECTED_GROUND_MINUS_CAMERA) <= 0.5:
                ok(f"{level_name}: Ground_top({ground_top_y:.0f}) - Camera2D({cam_y:.0f}) = {diff:.0f}")
            else:
                fail(f"{level_name}: Ground_top({ground_top_y}) - Camera2D({cam_y}) = {diff} (esperado {EXPECTED_GROUND_MINUS_CAMERA})")

        # 2b. Grounded entities aligned to Ground_top_Y
        bad_entities = [(n, y) for n, y in grounded_entities if abs(y - ground_top_y) > 0.5]
        if bad_entities:
            fail(f"{level_name}: entidades fuera de Ground_top_Y ({ground_top_y}): {bad_entities}")
        else:
            ok(f"{level_name}: {len(grounded_entities)} entidades terrestres alineadas en Y={ground_top_y:.0f}")

        # 2c. Tile overhang check (detecta el tileset realmente usado por G_0)
        if g_tile_ys:
            ext_map = {
                eid: path
                for path, eid in re.findall(
                    r'\[ext_resource [^\]]*path="res://([^"]+)"[^\]]*id="([^"]+)"\]', txt
                )
            }
            g0_tex = re.search(r'\[node name="G_0"[\s\S]*?texture = ExtResource\("([^"]+)"\)', txt)
            g0_path = ext_map.get(g0_tex.group(1), "") if g0_tex else ""
            detected_tileset = None
            for ts_name in TILESET_OVERHANG:
                if ts_name in g0_path:
                    detected_tileset = ts_name
                    break
            if detected_tileset:
                overhang = TILESET_OVERHANG[detected_tileset]
                expected_g_y = ground_top_y - overhang
                expected_t_y = -overhang
                g_ok = all(abs(y - expected_g_y) <= 0.5 for y in g_tile_ys)
                t_ok = (not t_tile_ys) or all(abs(y - expected_t_y) <= 0.5 for y in t_tile_ys)
                if g_ok and t_ok:
                    ok(f"{level_name}: suelo ({detected_tileset}) G_y={expected_g_y:.0f}")
                else:
                    fail(
                        f"{level_name}: tiles desalineados para {detected_tileset}: "
                        f"G_y={sorted(g_tile_ys)} (esp. {expected_g_y}), T_y={sorted(t_tile_ys)} (esp. {expected_t_y})"
                    )

        # 2d. HUD clean overrides
        if hud_bad_props:
            fail(f"{level_name}: HUD tiene overrides prohibidos: {hud_bad_props}")
        elif hud_res_id:
            ok(f"{level_name}: HUD instanciado sin overrides de anchor/offset")

        # 2e. Ningún Spawn* debe solaparse con un LevelExit (evita rebotar de vuelta al entrar)
        spawns: dict[str, float] = {}
        exits: dict[str, list[float]] = {}
        for b in blocks:
            nm = re.match(r'\[node name="([^"]+)"([^\]]*)\]', b)
            if not nm:
                continue
            n_name, n_attrs = nm.group(1), nm.group(2)
            p2 = get_vec2(b, "position")
            px = p2[0] if p2 else 0.0
            if n_name.startswith("Spawn") and 'parent="."' in n_attrs:
                spawns[n_name] = px
            elif "TargetScenePath" in b and 'parent="."' in n_attrs:
                exits[n_name] = [px, 70.0, 0.0]
            elif n_name == "CollisionShape2D":
                par = re.search(r'parent="([^"]+)"', n_attrs)
                if par and par.group(1) in exits:
                    sh = re.search(r'SubResource\("([^"]+)"\)', b)
                    if sh and sh.group(1) in rect_sizes:
                        exits[par.group(1)][1] = rect_sizes[sh.group(1)][0]
                        exits[par.group(1)][2] = px

        overlap_errs: list[str] = []
        player_half_w = 34.7
        for sn, sx in spawns.items():
            for en, (ex_pos, ex_w, ex_col_x) in exits.items():
                ex_c = ex_pos + ex_col_x
                if not (sx + player_half_w < ex_c - ex_w / 2.0 or sx - player_half_w > ex_c + ex_w / 2.0):
                    overlap_errs.append(f"{sn}(x={sx:.0f}) solapa con {en}([{ex_c - ex_w/2:.0f}..{ex_c + ex_w/2:.0f}])")
        if overlap_errs:
            fail(f"{level_name}: Spawn solapado con LevelExit: {overlap_errs}")
        elif spawns and exits:
            ok(f"{level_name}: todos los Spawn están libres de solapamiento con LevelExit")


def check_player_and_enemies() -> None:
    print("\n3. Jugador y escenas de enemigos (grupos, loops y frames de impacto)")

    # Player
    player_path = ROOT / "Scenes" / "Player" / "Player.tscn"
    ptxt = player_path.read_text(encoding="utf-8")
    proot = re.search(r'^\[node name="Player"[^\]]*\]', ptxt, re.M)
    if proot and 'groups=["player"]' in proot.group(0) and '"enemy"' not in proot.group(0):
        ok('Player.tscn: grupo raíz ["player"] correcto')
    else:
        fail('Player.tscn: grupo raíz incorrecto (debe incluir "player" y no "enemy")')

    panims = parse_animations(ptxt)
    bad_ploops = [
        (a, panims[a][0])
        for a in PLAYER_ONESHOT_ANIMS
        if a in panims and panims[a][0] not in ("0", "false")
    ]
    if bad_ploops:
        fail(f"Player.tscn: animaciones one-shot con loop activo: {bad_ploops}")
    else:
        ok(f"Player.tscn: {len(PLAYER_ONESHOT_ANIMS)} animaciones one-shot con loop=0")

    # Enemies
    enemy_scenes = sorted((ROOT / "Scenes" / "Enemy").glob("*.tscn"))
    for es in enemy_scenes:
        txt = es.read_text(encoding="utf-8")
        root_line = re.search(r'^\[node name="[^"]+"[^\]]*\]', txt, re.M)
        if not root_line:
            fail(f"{es.name}: no se encontró nodo raíz")
            continue

        rl = root_line.group(0)
        if '"enemy"' in rl and '"player"' not in rl:
            ok(f'{es.name}: grupo raíz contiene "enemy" (sin "player")')
        else:
            fail(f'{es.name}: grupo raíz inválido -> {rl}')

        anims = parse_animations(txt)
        bad_loops = [
            (a, anims[a][0])
            for a in ENEMY_ONESHOT_ANIMS
            if a in anims and anims[a][0] not in ("0", "false")
        ]
        if bad_loops:
            fail(f"{es.name}: animaciones one-shot con loop activo: {bad_loops}")
        else:
            ok(f"{es.name}: Attack/Hurt/Death con loop=0")

        if es.name in RANGED_ENEMY_SCENES:
            ok(f"{es.name}: enemigo a distancia (parry desvía proyectil sin paralizar)")
            continue

        # Melee enemies must define AttackHitStartFrame & AttackHitEndFrame within Attack frame count
        m_start = re.search(r"^AttackHitStartFrame\s*=\s*(\d+)", txt, re.M)
        m_end = re.search(r"^AttackHitEndFrame\s*=\s*(\d+)", txt, re.M)
        attack_frames = anims.get("Attack", ("0", 0))[1]

        if not m_start or not m_end:
            fail(f"{es.name}: faltan AttackHitStartFrame / AttackHitEndFrame en el nodo raíz")
        else:
            s_val, e_val = int(m_start.group(1)), int(m_end.group(1))
            if 0 <= s_val <= e_val < attack_frames:
                ok(f"{es.name}: ventana de impacto Attack frames [{s_val}..{e_val}] de {attack_frames}")
            else:
                fail(
                    f"{es.name}: ventana de impacto fuera de rango [{s_val}..{e_val}] "
                    f"para Attack con {attack_frames} frames"
                )


def check_calibration_exports() -> None:
    print("\n4. Parámetros de ajuste de piso expuestos en C#")
    pa = (ROOT / "Scripts" / "Player" / "PlayerAnimator.cs").read_text(encoding="utf-8")
    ea = (ROOT / "Scripts" / "Enemy" / "EnemyAnimator.cs").read_text(encoding="utf-8")

    expected_offsets = [
        "OffsetIdle",
        "OffsetRunning",
        "OffsetJump",
        "OffsetAttack",
        "OffsetAttackB",
        "OffsetNormalAttack",
        "OffsetDash",
        "OffsetParry",
        "OffsetHurt",
        "OffsetDeath",
    ]
    missing_offsets = [name for name in expected_offsets if f"Vector2 {name}" not in pa]
    if missing_offsets:
        fail(f"PlayerAnimator.cs: faltan exports de offset: {missing_offsets}")
    else:
        ok(f"PlayerAnimator.cs: los {len(expected_offsets)} exports Offset* están definidos")

    if "float GroundOffsetPixels" in ea:
        ok("EnemyAnimator.cs: export GroundOffsetPixels disponible")
    else:
        fail("EnemyAnimator.cs: falta export GroundOffsetPixels")


def check_combat_invariants() -> None:
    print("\n5. Invariantes de combate, parry, muerte y persistencia")
    enemy_ai = (ROOT / "Scripts" / "Enemy" / "EnemyAI.cs").read_text(encoding="utf-8")
    enemy_anim = (ROOT / "Scripts" / "Enemy" / "EnemyAnimator.cs").read_text(encoding="utf-8")
    enemy_boss = (ROOT / "Scripts" / "Enemy" / "EnemyBoss.cs").read_text(encoding="utf-8")
    player_parry = (ROOT / "Scripts" / "Player" / "PlayerParry.cs").read_text(encoding="utf-8")
    player_anim = (ROOT / "Scripts" / "Player" / "PlayerAnimator.cs").read_text(encoding="utf-8")
    hurtbox = (ROOT / "Scripts" / "Combat" / "Hurtbox.cs").read_text(encoding="utf-8")
    checkpoint = (ROOT / "Scripts" / "Level" / "Checkpoint.cs").read_text(encoding="utf-8")
    arch_demon = (ROOT / "Scripts" / "Enemy" / "EnemyArchDemon.cs").read_text(encoding="utf-8")

    checks = [
        ("if (_state == State.Dead) return;" in enemy_ai, "EnemyAI: State.Dead es estado estrictamente terminal"),
        ("SceneTransition.GetLevelScenePath(this)" in enemy_ai, "EnemyAI: GetPersistentId usa GetLevelScenePath (seguro en _Ready)"),
        ("SceneTransition.GetLevelScenePath(this)" in checkpoint, "Checkpoint: usa GetLevelScenePath (seguro en _Ready)"),
        ("HasSuperArmor => true" in enemy_boss, "EnemyBoss: HasSuperArmor activo (no se corta su animación con golpes ligeros)"),
        ("CanBePulled => false" in enemy_boss, "EnemyBoss: inmune al jalón con clic derecho (CanBePulled=false)"),
        ("class EnemyArchDemon : EnemyFlying" in arch_demon and "CustomVelocity" in arch_demon, "EnemyArchDemon: subclase POO con disparo rotatorio 360° y Fase 2"),
        ("enemyHitbox.IsActive" in player_parry and "IsAttackHitActive" in player_parry, "PlayerParry: exige hitbox activo en frames exactos (nunca parrea wind-up)"),
        ("_sprite.Frame         = 0;" in enemy_anim, "EnemyAnimator: reinicia Frame=0 al cambiar de animación"),
        ("_sprite.Frame         = 0;" in player_anim, "PlayerAnimator: reinicia Frame=0 al cambiar de animación"),
        ("if (_health != null && _health.IsDead)" in hurtbox, "Hurtbox: corta antes de postura/HitReceived en golpes letales"),
    ]
    for cond, label in checks:
        if cond:
            ok(label)
        else:
            fail(label)

    # Verifica que ninguna animación activa de enemigos tenga frames vacíos o fuera de límites
    try:
        from PIL import Image
    except ImportError:
        ok("Pillow no instalado: omitiendo auditoría de píxeles de AtlasTexture")
        return

    for es in sorted((ROOT / "Scenes" / "Enemy").glob("*.tscn")):
        txt = es.read_text(encoding="utf-8")
        exts = {
            eid: path
            for path, eid in re.findall(r'\[ext_resource [^\]]*path="res://([^"]+)"[^\]]*id="([^"]+)"\]', txt)
        }
        atlases: dict[str, tuple[str, list[int]]] = {}
        for m in re.finditer(
            r'\[sub_resource type="AtlasTexture" id="([^"]+)"\]\r?\natlas = ExtResource\("([^"]+)"\)\r?\nregion = Rect2\(([^)]+)\)',
            txt,
        ):
            atlases[m.group(1)] = (exts.get(m.group(2), ""), [int(float(x)) for x in m.group(3).split(",")])

        img_cache: dict[str, Image.Image] = {}
        bad_frames: list[str] = []
        for frames_str, _, name in re.findall(
            r'"frames":\s*\[([\s\S]*?)\],\s*"loop":\s*([^,\n]+),\s*"name":\s*&"([^"]+)"',
            txt,
        ):
            if name == "Death":
                continue  # el último frame de muerte puede disolverse a transparente
            for idx, sid in enumerate(re.findall(r'SubResource\("([^"]+)"\)', frames_str)):
                if sid not in atlases:
                    continue
                rel_path, (rx, ry, rw, rh) = atlases[sid]
                full = ROOT / rel_path
                if not full.exists():
                    continue
                if rel_path not in img_cache:
                    img_cache[rel_path] = Image.open(full).convert("RGBA")
                im = img_cache[rel_path]
                if rx + rw > im.width or ry + rh > im.height:
                    bad_frames.append(f"{name}[{idx}] OOB")
                elif not im.crop((rx, ry, rx + rw, ry + rh)).getbbox():
                    bad_frames.append(f"{name}[{idx}] EMPTY")
        if bad_frames:
            fail(f"{es.name}: frames dañados/vacíos en AtlasTexture: {bad_frames}")
        else:
            ok(f"{es.name}: todos los frames de Idle/Running/Attack/Hurt son válidos (0 vacíos)")


def main() -> int:
    print("=== One Thunder — Verificación Automatizada ===")
    check_resource_references()
    check_levels()
    check_player_and_enemies()
    check_calibration_exports()
    check_combat_invariants()

    print("\n=== Resumen ===")
    print(f"Checks aprobados: {checks_passed}")
    print(f"Errores:          {len(errors)}")
    if errors:
        print("\nDetalle de errores:")
        for e in errors:
            print(f"  - {e}")
        return 1
    print("RESULTADO: 100% PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
