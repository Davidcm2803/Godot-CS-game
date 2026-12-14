#!/usr/bin/env python3
"""
Genera las animaciones GIF y banners pixel-art para README.md en docs/media/
usando directamente los sprites PNG y definiciones de frames de las escenas .tscn.
"""

from __future__ import annotations

import math
import pathlib
import re
from PIL import Image, ImageDraw, ImageFont

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "docs" / "media"
OUT.mkdir(parents=True, exist_ok=True)


def load_font(size: int, bold: bool = True) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    candidates = [
        "C:/Windows/Fonts/consolab.ttf" if bold else "C:/Windows/Fonts/consola.ttf",
        "C:/Windows/Fonts/seguisb.ttf" if bold else "C:/Windows/Fonts/segoeui.ttf",
        "C:/Windows/Fonts/arialbd.ttf" if bold else "C:/Windows/Fonts/arial.ttf",
    ]
    for path in candidates:
        if pathlib.Path(path).exists():
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def parse_scene_animations(tscn_rel: str) -> dict[str, list[Image.Image]]:
    txt = (ROOT / tscn_rel).read_text(encoding="utf-8")
    exts = {
        eid: path
        for path, eid in re.findall(
            r'\[ext_resource [^\]]*path="res://([^"]+)"[^\]]*id="([^"]+)"\]', txt
        )
    }
    atlases: dict[str, tuple[str, tuple[int, int, int, int]]] = {}
    for m in re.finditer(
        r'\[sub_resource type="AtlasTexture" id="([^"]+)"\]\r?\natlas = ExtResource\("([^"]+)"\)\r?\nregion = Rect2\(([^)]+)\)',
        txt,
    ):
        sid, eid = m.group(1), m.group(2)
        rect = tuple(int(float(x)) for x in m.group(3).split(","))
        atlases[sid] = (exts.get(eid, ""), rect)  # type: ignore[arg-type]

    img_cache: dict[str, Image.Image] = {}
    out: dict[str, list[Image.Image]] = {}
    for frames_str, name in re.findall(
        r'"frames":\s*\[([\s\S]*?)\],\s*"loop":\s*[^,\n]+,\s*"name":\s*&"([^"]+)"',
        txt,
    ):
        frames: list[Image.Image] = []
        for sid in re.findall(r'SubResource\("([^"]+)"\)', frames_str):
            if sid not in atlases:
                continue
            rel_path, (rx, ry, rw, rh) = atlases[sid]
            if rel_path not in img_cache:
                img_cache[rel_path] = Image.open(ROOT / rel_path).convert("RGBA")
            frames.append(img_cache[rel_path].crop((rx, ry, rx + rw, ry + rh)))
        if frames:
            out[name] = frames
    return out


def measure_bounds(im: Image.Image) -> tuple[int, int, int, int]:
    bb = im.getbbox()
    if not bb:
        return (0, 0, im.width, im.height)
    return bb


def feet_center_x(im: Image.Image) -> float:
    bb = im.getbbox()
    if not bb:
        return im.width * 0.5
    x0, y0, x1, y1 = bb
    band = max(4, int((y1 - y0) * 0.18))
    sub = im.crop((0, max(y0, y1 - band), im.width, y1)).getbbox()
    if not sub:
        return (x0 + x1) * 0.5
    return (sub[0] + sub[2]) * 0.5


def scale_pixel(im: Image.Image, scale: float) -> Image.Image:
    w = max(1, int(round(im.width * scale)))
    h = max(1, int(round(im.height * scale)))
    return im.resize((w, h), Image.Resampling.NEAREST)


def tint_image(im: Image.Image, rgba_mult: tuple[float, float, float, float]) -> Image.Image:
    r, g, b, a = im.split()
    mr, mg, mb, ma = rgba_mult
    r = r.point(lambda p: min(255, int(p * mr)))
    g = g.point(lambda p: min(255, int(p * mg)))
    b = b.point(lambda p: min(255, int(p * mb)))
    a = a.point(lambda p: min(255, int(p * ma)))
    return Image.merge("RGBA", (r, g, b, a))


def paste_anchored(
    canvas: Image.Image,
    sprite: Image.Image,
    anchor_x: int,
    ground_y: int,
    scale: float,
    flip_h: bool = False,
    ref_feet_x: float | None = None,
    ref_bottom_y: int | None = None,
) -> None:
    spr = sprite.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if flip_h else sprite
    bb = measure_bounds(spr)
    bottom_y = ref_bottom_y if ref_bottom_y is not None else bb[3]
    cx = (
        (sprite.width - ref_feet_x) if (flip_h and ref_feet_x is not None)
        else (ref_feet_x if ref_feet_x is not None else feet_center_x(spr))
    )
    scaled = scale_pixel(spr, scale)
    px = int(round(anchor_x - cx * scale))
    py = int(round(ground_y - bottom_y * scale))
    canvas.alpha_composite(scaled, (px, py))


def draw_card_base(w: int, h: int, accent: tuple[int, int, int], ground_y: int) -> Image.Image:
    bg = Image.new("RGBA", (w, h), (13, 17, 23, 255))
    draw = ImageDraw.Draw(bg)
    # Sutil degradado vertical oscuro
    for y in range(h):
        t = y / max(1, h - 1)
        r = int(13 + 11 * t)
        g = int(16 + 10 * t)
        b = int(24 + 14 * t)
        draw.line([(0, y), (w, y)], fill=(r, g, b, 255))
    # Suelo sutil
    draw.rectangle([1, ground_y, w - 2, h - 2], fill=(22, 24, 34, 255))
    draw.line([(10, ground_y), (w - 10, ground_y)], fill=(*accent, 170), width=2)
    # Borde limpio
    draw.rounded_rectangle([1, 1, w - 2, h - 2], radius=8, outline=(48, 54, 68, 255), width=1)
    return bg


def save_gif(frames: list[Image.Image], path: pathlib.Path, duration_ms: int) -> None:
    pal_frames = [
        f.convert("RGB").quantize(colors=256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        for f in frames
    ]
    pal_frames[0].save(
        path,
        save_all=True,
        append_images=pal_frames[1:],
        duration=duration_ms,
        loop=0,
        optimize=True,
    )
    print(f"  [OK] {path.relative_to(ROOT)} ({len(frames)}f, {frames[0].size[0]}x{frames[0].size[1]}, {path.stat().st_size // 1024} KB)")


def generate_bestiary_card(
    tscn_rel: str,
    out_name: str,
    target_h: float,
    accent: tuple[int, int, int],
    w: int = 168,
    h: int = 136,
    ground_y: int = 114,
    faces_left: bool = False,
    flying: bool = False,
    shadow_trail: bool = False,
    shoot_arrow: bool = False,
    title: str = "",
) -> None:
    anims = parse_scene_animations(tscn_rel)
    idle_f = anims.get("Idle", [])
    run_f = anims.get("Running", idle_f)
    atk_f = anims.get("Attack", idle_f)

    ref_im = idle_f[0]
    ref_bb = measure_bounds(ref_im)
    content_h = max(1, ref_bb[3] - ref_bb[1])
    scale = target_h / content_h

    # Referencia estable de pies para Idle / Running / Attack
    anim_metrics = {}
    for k, lst in (("Idle", idle_f), ("Running", run_f), ("Attack", atk_f)):
        if lst:
            bb = measure_bounds(lst[0])
            anim_metrics[k] = (feet_center_x(lst[0]), bb[3])

    arrow_im = None
    if shoot_arrow:
        arrow_im = Image.open(ROOT / "Resources/Characters/Enemies/Ratcher/ratcher_arrow.png").convert("RGBA")

    font_tag = load_font(11, bold=True)
    base_card = draw_card_base(w, h, accent, ground_y)
    if title:
        d = ImageDraw.Draw(base_card)
        d.text((10, 7), title, fill=(215, 222, 235, 255), font=font_tag)

    # Secuencia: 6 frames de Running/Idle + animación Attack completa + 3 frames Idle
    seq: list[tuple[str, Image.Image, int]] = []
    if not flying and not shoot_arrow and run_f:
        for i in range(min(8, len(run_f))):
            seq.append(("Running", run_f[i % len(run_f)], i))
    else:
        for i in range(min(6, len(idle_f))):
            seq.append(("Idle", idle_f[i % len(idle_f)], i))
    for i, im in enumerate(atk_f):
        seq.append(("Attack", im, i))
    for i in range(3):
        seq.append(("Idle", idle_f[i % len(idle_f)], i))

    frames: list[Image.Image] = []
    anchor_x = w // 2 - (14 if not faces_left else -14)
    if shoot_arrow:
        anchor_x = w // 2 - 26
    if "bat" in out_name:
        anchor_x = w // 2 + 12
    if "archdemon" in out_name:
        anchor_x = 50
    if "boss" in out_name:
        anchor_x = w // 2 + 34

    for idx, (aname, im, fidx) in enumerate(seq):
        canvas = base_card.copy()
        fx, fy = anim_metrics.get(aname, (feet_center_x(im), measure_bounds(im)[3]))
        y_pos = ground_y
        if flying:
            y_pos = (ground_y - 34 if "bat" in out_name else ground_y - 22) + int(round(math.sin(idx * 0.55) * 5))

        # Estela ninja morada durante Running en NightBorne
        if shadow_trail and aname == "Running":
            for back in (2, 1):
                ghost = tint_image(im, (0.52, 0.22, 0.96, 0.28 * (3 - back) * 0.5))
                paste_anchored(canvas, ghost, anchor_x - back * 14, y_pos, scale, flip_h=False, ref_feet_x=fx, ref_bottom_y=fy)

        paste_anchored(canvas, im, anchor_x, y_pos, scale, flip_h=False, ref_feet_x=fx, ref_bottom_y=fy)

        # Flecha saliendo del arco de Ratcher en frames >= 7
        if shoot_arrow and arrow_im is not None and aname == "Attack" and fidx >= 7:
            step = fidx - 7
            arr_s = scale_pixel(arrow_im, 2.0)
            ax = anchor_x + 28 + step * 30
            ay = ground_y - 40 + step * 4
            if ax < w - 8:
                canvas.alpha_composite(arr_s, (ax, ay))

        frames.append(canvas)

    save_gif(frames, OUT / out_name, duration_ms=90)


def generate_player_moveset() -> None:
    anims = parse_scene_animations("Scenes/Player/Player.tscn")
    onda_sheet = Image.open(ROOT / "Resources/Characters/Onda.png").convert("RGBA")
    onda_frames = [onda_sheet.crop((i * 256, 0, (i + 1) * 256, 100)) for i in range(min(11, onda_sheet.width // 256))]

    pw, ph = 190, 148
    gap = 8
    total_w = pw * 4 + gap * 3
    ground_y = 122

    panels = [
        ("ONDA  [Clic Izq.]", "Attack", (220, 68, 72), True, False),
        ("JALON [Clic Der.]", "AttackB", (168, 92, 235), False, False),
        ("PARRY [Q]", "Parry", (236, 192, 72), False, True),
        ("DASH  [L]", "Dash", (72, 188, 240), False, False),
    ]

    font_lbl = load_font(12, bold=True)
    n_frames = 22
    frames: list[Image.Image] = []

    for f in range(n_frames):
        strip = Image.new("RGBA", (total_w, ph), (13, 17, 23, 255))
        for idx, (label, anim_name, accent, with_onda, parry_spark) in enumerate(panels):
            card = draw_card_base(pw, ph, accent, ground_y)
            d = ImageDraw.Draw(card)
            d.text((10, 8), label, fill=(230, 235, 244, 255), font=font_lbl)

            lst = anims[anim_name]
            spr = lst[f % len(lst)]
            # Escala uniforme nítida para el protagonista (~78px de alto) y anclaje propio de cada animación
            scale = 1.12 if anim_name in ("Attack", "AttackB") else 1.05
            ref_im = lst[0]
            bb = measure_bounds(ref_im)
            cx = feet_center_x(ref_im)

            # Destello dorado en el frame pico del Parry
            if parry_spark and (f % len(lst)) in (4, 5):
                spr = tint_image(spr, (1.45, 1.30, 0.72, 1.0))
                d.ellipse([pw // 2 + 8, ground_y - 68, pw // 2 + 44, ground_y - 32], outline=(255, 224, 110, 210), width=2)

            anchor_x = pw // 2 - (44 if with_onda else 0)
            paste_anchored(card, spr, anchor_x, ground_y, scale, flip_h=False, ref_feet_x=cx, ref_bottom_y=bb[3])

            # Onda de energía saliendo en Attack
            if with_onda and (f % len(lst)) >= 5:
                step = (f % len(lst)) - 5
                of = scale_pixel(onda_frames[step % len(onda_frames)], 0.52)
                ox = anchor_x + 30 + step * 16
                if ox < pw - 22:
                    card.alpha_composite(of, (ox, ground_y - 60))

            strip.alpha_composite(card, (idx * (pw + gap), 0))
        frames.append(strip)

    save_gif(frames, OUT / "player_moveset.gif", duration_ms=85)


def generate_shrine_gif() -> None:
    anims = parse_scene_animations("Scenes/Level/CheckpointFlame.tscn")
    flame_f = anims["Idle"]
    potion = Image.open(ROOT / "Resources/Ui/Potions/potion_red.png").convert("RGBA")
    potion_s = scale_pixel(potion, 3.0)

    w, h, ground_y = 200, 144, 122
    base = draw_card_base(w, h, (68, 228, 218), ground_y)
    font_lbl = load_font(11, bold=True)
    ImageDraw.Draw(base).text((10, 7), "SANTUARIO  +  POCION", fill=(185, 240, 236, 255), font=font_lbl)

    ref_bb = measure_bounds(flame_f[0])
    ref_cx = feet_center_x(flame_f[0])
    frames: list[Image.Image] = []
    for i, im in enumerate(flame_f):
        c = base.copy()
        paste_anchored(c, im, 76, ground_y + 2, 1.05, ref_feet_x=ref_cx, ref_bottom_y=ref_bb[3])
        bob = int(round(math.sin(i * 0.5) * 3))
        c.alpha_composite(potion_s, (144, ground_y - potion_s.height - 14 + bob))
        frames.append(c)

    save_gif(frames, OUT / "shrine_rest.gif", duration_ms=95)


def generate_hero_banner() -> None:
    w, h = 860, 270
    ground_y = 236

    # Capas parallax de Mountain Dusk (version A) — el cielo cubre el ancho sin duplicar la luna
    layers_dir = ROOT / "Resources/Themes/MountainDusk/version A/Layers"
    sky_im = Image.open(layers_dir / "sky.png").convert("RGBA").resize((w, h), Image.Resampling.NEAREST)
    layer_specs = [
        ("far-clouds.png", 0.35),
        ("far-mountains.png", 0.7),
        ("mountains.png", 1.2),
        ("trees.png", 2.0),
    ]
    loaded_layers: list[tuple[Image.Image, float]] = []
    for fname, spd in layer_specs:
        im = Image.open(layers_dir / fname).convert("RGBA")
        sc = h / im.height
        loaded_layers.append((scale_pixel(im, sc), spd))

    # Tiles de suelo (rock_tileset)
    rock_sheet = Image.open(ROOT / "Resources/Themes/GroundTiles/rock_tileset.png").convert("RGBA")
    rock_tile = scale_pixel(rock_sheet.crop((48, 0, 64, 19)), 3.0)

    player_anims = parse_scene_animations("Scenes/Player/Player.tscn")
    nb_anims = parse_scene_animations("Scenes/Enemy/Enemy.tscn")
    boss_anims = parse_scene_animations("Scenes/Enemy/BossDemonSlime.tscn")
    shrine_anims = parse_scene_animations("Scenes/Level/CheckpointFlame.tscn")
    onda_sheet = Image.open(ROOT / "Resources/Characters/Onda.png").convert("RGBA")
    onda_f = [onda_sheet.crop((i * 256, 0, (i + 1) * 256, 100)) for i in range(11)]

    def metrics_map(anims_dict: dict[str, list[Image.Image]]) -> dict[str, tuple[float, int]]:
        return {k: (feet_center_x(v[0]), measure_bounds(v[0])[3]) for k, v in anims_dict.items() if v}

    p_m = metrics_map(player_anims)
    nb_m = metrics_map(nb_anims)
    b_m = metrics_map(boss_anims)
    s_m = metrics_map(shrine_anims)

    nb_idle_bb = measure_bounds(nb_anims["Idle"][0])
    nb_scale = 82.0 / max(1, nb_idle_bb[3] - nb_idle_bb[1])

    b_idle_bb = measure_bounds(boss_anims["Idle"][0])
    b_scale = 160.0 / max(1, b_idle_bb[3] - b_idle_bb[1])

    font_title = load_font(42, bold=True)
    font_sub = load_font(12, bold=True)

    n_frames = 30
    frames: list[Image.Image] = []

    for f in range(n_frames):
        canvas = sky_im.copy()

        # Fondo parallax animado
        for lim, spd in loaded_layers:
            tw = lim.width
            shift = int(round(f * spd)) % tw
            x = -shift
            while x < w:
                canvas.alpha_composite(lim, (x, 0))
                x += tw

        # Viñeta superior oscura para legibilidad del título
        overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        od = ImageDraw.Draw(overlay)
        for y in range(106):
            alpha = int(195 * (1.0 - y / 106.0))
            od.line([(0, y), (w, y)], fill=(10, 8, 18, alpha))
        canvas.alpha_composite(overlay)

        # Suelo continuo de piedra
        tx = 0
        while tx < w:
            canvas.alpha_composite(rock_tile, (tx, ground_y - 12))
            tx += rock_tile.width

        # Santuario Checkpoint a la izquierda
        shrine_im = shrine_anims["Idle"][f % len(shrine_anims["Idle"])]
        paste_anchored(canvas, shrine_im, 108, ground_y + 4, 1.15, ref_feet_x=s_m["Idle"][0], ref_bottom_y=s_m["Idle"][1])

        # Protagonista (cicla NormalIdle -> Attack con Onda -> Parry dorado)
        if f < 8:
            p_im = player_anims["NormalIdle"][f % len(player_anims["NormalIdle"])]
            paste_anchored(canvas, p_im, 265, ground_y + 2, 1.05, ref_feet_x=p_m["NormalIdle"][0], ref_bottom_y=p_m["NormalIdle"][1])
        elif f < 19:
            af = f - 8
            p_im = player_anims["Attack"][af % len(player_anims["Attack"])]
            paste_anchored(canvas, p_im, 275, ground_y + 2, 1.18, ref_feet_x=p_m["Attack"][0], ref_bottom_y=p_m["Attack"][1])
            if af >= 5:
                of = scale_pixel(onda_f[(af - 5) % len(onda_f)], 0.72)
                canvas.alpha_composite(of, (335 + (af - 5) * 24, ground_y - 72))
        else:
            pf = (f - 19) % len(player_anims["Parry"])
            p_im = player_anims["Parry"][pf]
            if pf in (4, 5):
                p_im = tint_image(p_im, (1.45, 1.30, 0.75, 1.0))
            paste_anchored(canvas, p_im, 265, ground_y + 2, 1.10, ref_feet_x=p_m["Parry"][0], ref_bottom_y=p_m["Parry"][1])

        # NightBorne en el centro-derecha (mirando a la izquierda, pies anclados por animación)
        nb_run = nb_anims["Running"]
        nb_atk = nb_anims["Attack"]
        if f < 14:
            nb_im = nb_run[f % len(nb_run)]
            nb_x = 530 - int(math.sin(f / 14.0 * math.pi) * 44)
            for back in (2, 1):
                g = tint_image(nb_im, (0.50, 0.20, 0.92, 0.25 * (3 - back) * 0.5))
                paste_anchored(canvas, g, nb_x + back * 16, ground_y + 2, nb_scale, flip_h=True, ref_feet_x=nb_m["Running"][0], ref_bottom_y=nb_m["Running"][1])
            paste_anchored(canvas, nb_im, nb_x, ground_y + 2, nb_scale, flip_h=True, ref_feet_x=nb_m["Running"][0], ref_bottom_y=nb_m["Running"][1])
        else:
            af = (f - 14) % len(nb_atk)
            nb_im = nb_atk[af]
            paste_anchored(canvas, nb_im, 515, ground_y + 2, nb_scale, flip_h=True, ref_feet_x=nb_m["Attack"][0], ref_bottom_y=nb_m["Attack"][1])

        # Demon Slime Boss imponente a la derecha (ya mira a la izquierda por defecto)
        if f < 15:
            b_im = boss_anims["Idle"][f % len(boss_anims["Idle"])]
            paste_anchored(canvas, b_im, 728, ground_y + 2, b_scale, flip_h=False, ref_feet_x=b_m["Idle"][0], ref_bottom_y=b_m["Idle"][1])
        else:
            b_im = boss_anims["Attack"][(f - 15) % len(boss_anims["Attack"])]
            paste_anchored(canvas, b_im, 728, ground_y + 2, b_scale, flip_h=False, ref_feet_x=b_m["Attack"][0], ref_bottom_y=b_m["Attack"][1])

        # Título limpio centrado arriba + pastilla oscura tras el subtítulo
        draw = ImageDraw.Draw(canvas)
        title = "ONE THUNDER"
        tb = draw.textbbox((0, 0), title, font=font_title)
        tw_txt = tb[2] - tb[0]
        tx_txt = (w - tw_txt) // 2
        draw.text((tx_txt + 3, 19), title, fill=(18, 6, 16, 235), font=font_title)
        draw.text((tx_txt, 16), title, fill=(246, 236, 214, 255), font=font_title)

        sub = "2D PIXEL-ART ACTION COMBAT   |   GODOT 4.7 MONO / C#   |   SEKIRO-STYLE PARRY"
        sb = draw.textbbox((0, 0), sub, font=font_sub)
        sw_txt = sb[2] - sb[0]
        sx_txt = (w - sw_txt) // 2
        pill = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        pd = ImageDraw.Draw(pill)
        pd.rounded_rectangle([sx_txt - 14, 64, sx_txt + sw_txt + 14, 85], radius=6, fill=(12, 10, 20, 175), outline=(140, 82, 92, 180), width=1)
        canvas.alpha_composite(pill)
        draw = ImageDraw.Draw(canvas)
        draw.text((sx_txt, 68), sub, fill=(240, 184, 134, 255), font=font_sub)

        # Marco sutil
        draw.rectangle([0, 0, w - 1, h - 1], outline=(78, 52, 74, 255), width=2)
        frames.append(canvas)

    save_gif(frames, OUT / "hero_banner.gif", duration_ms=85)


def generate_biomes_strip() -> None:
    specs = [
        ("1. VALLE CASCADAS", "Resources/Themes/Background.jpg"),
        ("2. BOSQUE DORADO", "Resources/Themes/ParallaxForest/v1/previewpng.png"),
        ("3. BOSQUE OCASO", "Resources/Themes/ParallaxForest/v2/preview.png"),
        ("4. CANON ATARDECER", "Resources/Themes/MountainDusk/Version C/preview.png"),
        ("5. CORDILLERA", "Resources/Themes/MountainDusk/version A/Previews/Mountain-Dusk.png"),
        ("6. CEMENTERIO", "Resources/Themes/Level2.png"),
    ]
    cw, ch = 138, 104
    gap = 6
    total_w = cw * len(specs) + gap * (len(specs) - 1)
    strip = Image.new("RGBA", (total_w, ch), (13, 17, 23, 255))
    font = load_font(10, bold=True)

    for i, (name, rel) in enumerate(specs):
        im = Image.open(ROOT / rel).convert("RGBA")
        # Crop proporcional centrado y resize pixel-art
        target_ratio = cw / ch
        src_ratio = im.width / im.height
        if src_ratio > target_ratio:
            nw = int(im.height * target_ratio)
            x0 = (im.width - nw) // 2
            im = im.crop((x0, 0, x0 + nw, im.height))
        else:
            nh = int(im.width / target_ratio)
            y0 = (im.height - nh) // 2
            im = im.crop((0, y0, im.width, y0 + nh))
        im = im.resize((cw, ch), Image.Resampling.NEAREST)

        bar = Image.new("RGBA", (cw, 20), (10, 12, 18, 210))
        im.alpha_composite(bar, (0, ch - 20))
        d = ImageDraw.Draw(im)
        d.text((6, ch - 16), name, fill=(235, 238, 245, 255), font=font)
        d.rectangle([0, 0, cw - 1, ch - 1], outline=(56, 62, 78, 255), width=1)
        strip.alpha_composite(im, (i * (cw + gap), 0))

    out_path = OUT / "biomes_strip.png"
    strip.save(out_path)
    print(f"  [OK] {out_path.relative_to(ROOT)} ({strip.size[0]}x{strip.size[1]}, {out_path.stat().st_size // 1024} KB)")


def main() -> None:
    print("=== Generando media pixel-art para README.md ===")
    generate_hero_banner()
    generate_player_moveset()
    generate_shrine_gif()
    generate_biomes_strip()

    generate_bestiary_card(
        "Scenes/Enemy/Enemy.tscn", "enemy_nightborne.gif",
        target_h=78, accent=(168, 72, 245), shadow_trail=True, title="NIGHTBORNE"
    )
    generate_bestiary_card(
        "Scenes/Enemy/EnemyGuard.tscn", "enemy_guard.gif",
        target_h=72, accent=(210, 128, 66), title="GUARD"
    )
    generate_bestiary_card(
        "Scenes/Enemy/EnemyElite.tscn", "enemy_elite.gif",
        target_h=78, accent=(220, 74, 74), title="ELITE"
    )
    generate_bestiary_card(
        "Scenes/Enemy/EnemyRatcher.tscn", "enemy_ratcher.gif",
        target_h=68, accent=(130, 198, 92), shoot_arrow=True, title="RATCHER"
    )
    generate_bestiary_card(
        "Scenes/Enemy/EnemyBat.tscn", "enemy_bat.gif",
        target_h=48, accent=(110, 178, 240), flying=True, title="BAT"
    )
    generate_bestiary_card(
        "Scenes/Enemy/EnemyArchDemon.tscn", "enemy_archdemon.gif",
        target_h=64, accent=(235, 86, 146), flying=True, title="ARCHDEMON"
    )
    generate_bestiary_card(
        "Scenes/Enemy/BossDemonSlime.tscn", "boss_demon_slime.gif",
        target_h=112, accent=(235, 58, 48), w=248, h=168, ground_y=146,
        faces_left=True, title="BOSS: DEMON SLIME"
    )
    print("Listo.")


if __name__ == "__main__":
    main()
