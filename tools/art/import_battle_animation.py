"""导入用户提供的白底横排动作稿（Pillow）。用 --help 查看重复生成命令。"""
from __future__ import annotations

import argparse
import uuid
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageOps

try:
    from .ink_postprocess import is_source_cinnabar, luma, sample_ink_ramp, shade_pigment, CINNABAR, uncomposite_white
except ImportError:
    from ink_postprocess import is_source_cinnabar, luma, sample_ink_ramp, shade_pigment, CINNABAR, uncomposite_white

# 仅指定原稿帧数和跨列武器容易错选的间隔搜索中心（不是裁切线）。
SHEETS = {
    'player': ('Player', 512, 1.48, {'idle': 4, 'run': 6, 'attack': 6, 'heavy': 6,
                                      'dash': 4, 'hurt': 2, 'die': 6, 'parry': 4, 'parry-success': 4}),
    'grunt': ('Enemies/Grunt', 512, 0.65, {'idle': 4, 'walk': 4, 'attack': 4, 'hurt': 2, 'die': 4}),
    'archer': ('Enemies/Archer', 512, 1.16, {'idle': 4, 'attack': 4, 'hurt': 2, 'die': 4}),
    'elite': ('Enemies/Elite', 512, 1.35, {'idle': 4, 'attack': 6, 'hurt': 2, 'die': 4}),
    'boss': ('Enemies/Boss', 768, 2.25, {'idle': 4, 'attack': 6, 'hurt': 2, 'die': 6}),
    'paper': ('Enemies/Paper', 512, 1.0, {'idle': 4, 'walk': 4, 'attack': 4, 'die': 4}),
    'monk': ('Enemies/Monk', 512, 1.35, {'idle': 4, 'attack': 6, 'block': 2, 'hurt': 2, 'die': 4}),
    'bell': ('Enemies/Bell', 768, 2.25, {'idle': 4, 'charge': 4, 'ring': 6, 'hurt': 2, 'die': 6}),
}
ANCHORS = {'elite-attack': (235, 464, 734, 987, 1260), 'bell-ring': (231, 473, 719, 974, 1294),
           'monk-attack': (250, 470, 719, 1030, 1295)}
ACTION_NAMES = {'heavy': 'HeavyAttack', 'parry-success': 'ParrySuccess'}
# 从切帧原稿量取圆团躯干（不含烟尾、飞墨及手脚）的代表高度，单位为像素。
# 死亡只量第一帧；整条沿用这一倍率，保留其余帧的塌陷和消散。
GRUNT_BODY_HEIGHTS = {'idle': 202, 'walk': 160, 'attack': 190, 'hurt': 324, 'die': 190}


def split_row(source: Image.Image, count: int, anchors: tuple[int, ...] = ()) -> list[Image.Image]:
    """优先垂直留白；武器与披风跨列时，沿白底找低代价曲线。"""
    source = source.convert('RGB')
    width, height = source.size
    if count < 1 or width < count * 3 or (anchors and len(anchors) != count - 1):
        raise ValueError('无效的帧间隔参数')
    r, g, b = source.split()
    shade = ImageOps.invert(ImageChops.darker(ImageChops.darker(r, g), b))
    # 半分辨率已足以找谷底；真正切割永远在原分辨率进行。
    grid = shade.resize(((width + 1) // 2, (height + 1) // 2), Image.Resampling.BOX)
    gw, gh = grid.size
    pixels = grid.tobytes()
    step = width / count
    seams = [[0] * height]
    for i, anchor in enumerate(anchors or tuple(round(step * j) for j in range(1, count)), 1):
        lo, hi = max(1, round((anchor - step * 0.28) / 2)), min(gw - 2, round((anchor + step * 0.28) / 2))
        xs = range(lo, hi + 1)
        n = len(xs)
        if n < 3:
            raise ValueError(f'第 {i} 处没有可搜索的间隔')
        preference = [abs(2*x - anchor) * 0.018 for x in xs]
        previous = preference[:]
        back = []
        for y in range(gh):
            current = []
            parents = []
            for k, x in enumerate(xs):
                j = min(range(max(0, k-2), min(n, k+3)), key=lambda j: previous[j] + abs(j-k) * 1.5)
                darkness = pixels[y * gw + x]
                current.append(previous[j] + abs(j-k) * 1.5 + preference[k] + max(0, darkness - 12) ** 2 / 42)
                parents.append(j)
            previous = current
            back.append(parents)
        k = min(range(n), key=previous.__getitem__)
        half_seam = [0] * gh
        for y in reversed(range(gh)):
            half_seam[y] = xs[k] * 2
            k = back[y][k]
        path = [half_seam[min(gh-1, y // 2)] for y in range(height)]
        seams.append(path)
    seams.append([width] * height)

    frames = []
    for lo, hi in zip(seams, seams[1:]):
        left, right = min(lo), max(hi)
        image = source.crop((left, 0, right, height))
        mask = Image.new('L', image.size)
        draw = ImageDraw.Draw(mask)
        for y, (a, b) in enumerate(zip(lo, hi)):
            if a >= b:
                raise ValueError('帧间隔交叉')
            draw.line((a-left, y, b-left-1, y), fill=255)
        image = Image.composite(image, Image.new('RGB', image.size, 'white'), mask)
        if ImageOps.invert(image.convert('L')).point([0]*46 + [255]*210).getbbox() is None:
            raise ValueError('帧间隔产生了空帧；请检查原图帧数或搜索中心')
        frames.append(image)
    return frames


def remove_white(source: Image.Image) -> Image.Image:
    source = source.convert('RGB')
    white = uncomposite_white(source, cutoff=12)
    # 白眼、脸部纸白等被墨轮廓封闭的高光不能与外部白纸一起被去掉。
    foreground = white.getchannel('A').point([0]*33 + [255]*223)
    exterior = ImageOps.expand(foreground, border=1, fill=0)
    ImageDraw.floodfill(exterior, (0, 0), 128)
    exterior = exterior.crop((1, 1, source.width + 1, source.height + 1)).tobytes()
    raw = source.tobytes()
    out = bytearray(white.tobytes())
    for p, mask in enumerate(exterior):
        i = p * 4
        r, g, b = raw[p*3:p*3+3]
        if mask == 0 and min(r, g, b) > 160:
            out[i:i+4] = bytes((r, g, b, 255))
        elif out[i+3] and is_source_cinnabar(r, g, b):
            out[i:i+3] = bytes(shade_pigment(CINNABAR, luma(r, g, b)))
        elif out[i+3] and out[i] - max(out[i+1], out[i+2]) > 25:
            out[i:i+3] = bytes(sample_ink_ramp(luma(*out[i:i+3])))
    return Image.frombytes('RGBA', source.size, bytes(out))


def align_frames(frames: list[Image.Image], height: int, *, scales: list[float] | None = None) -> list[Image.Image]:
    """共享画布与脚底基线，可先应用按动作测出的原稿比例修正。"""
    if scales is not None and (len(scales) != len(frames) or any(scale <= 0 for scale in scales)):
        raise ValueError('每帧必须有一个正的比例修正值')
    entries = []
    for i, frame in enumerate(frames):
        alpha = frame.getchannel('A')
        bounds = alpha.point([0]*21 + [255]*235).getbbox()
        if bounds is None:
            raise ValueError('去背后无可见像素')
        left, top, right, bottom = bounds
        # 腰部墨量中心不随横向剑光改变；倒地/消散仍沿用自身接地范围。
        band = alpha.crop((left, top + (bottom-top)//3, right, top + (bottom-top)*4//5))
        band_pixels = band.tobytes()
        weights = [sum(band_pixels[x::band.width]) for x in range(band.width)]
        center = left + round(sum(x*w for x, w in enumerate(weights))/max(1, sum(weights)))
        correction = scales[i] if scales is not None else 1
        entries.append((frame.crop(bounds), (center-left)*correction, (right-center)*correction,
                        (bottom-top)*correction))
    max_half = max(max(left, right) for _, left, right, _ in entries)
    max_height = max(h for _, _, _, h in entries)
    scale = height / max_height
    width = 2 * max_half
    output = []
    for image, left, right, content_height in entries:
        if scales is not None:
            # 直接缩放到成品像素，避免不同原稿的缩放被重采样两次。
            canvas = Image.new('RGBA', (2 * round(max_half*scale), height))
            left_px, right_px = round(left*scale), round(right*scale)
            content_px = round(content_height*scale)
            image = image.resize((left_px+right_px, content_px), Image.Resampling.LANCZOS)
            canvas.paste(image, (canvas.width//2-left_px, height-content_px))
            output.append(canvas)
            continue
        canvas = Image.new('RGBA', (width, max_height))
        canvas.paste(image, (max_half-left, max_height-content_height))
        output.append(canvas.resize((round(width*scale), height), Image.Resampling.LANCZOS))
    return output


def guid(path: Path) -> str:
    return uuid.uuid5(uuid.NAMESPACE_URL, 'ink-sword/battle-animation/' + path.as_posix()).hex


def save_meta(meta: Path, text: str) -> None:
    # 重新生成时保留既有 GUID，避免破坏 Unity 引用。
    if meta.exists():
        existing_guid = next(line for line in meta.read_text().splitlines() if line.startswith('guid: '))
        text = text.replace('guid: ' + guid(meta), existing_guid)
    meta.write_text(text, encoding='utf-8')


def write_sprite(path: Path, sprite: Image.Image, ppu: float) -> None:
    sprite.save(path, optimize=True)
    meta = path.with_suffix('.png.meta')
    save_meta(meta, f'''fileFormatVersion: 2
guid: {guid(meta)}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 0
    sRGBTexture: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: 1
  spriteMeshType: 0
  alignment: 9
  spritePivot: {{x: 0.5, y: 0}}
  spritePixelsToUnits: {ppu:.4f}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    textureFormat: -1
    textureCompression: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
''')


def write_review(path: Path, source: Path, role: str, actions: dict, clips: dict) -> None:
    display_height, row_height = 130, 305
    board = Image.new('RGB', (1100, row_height * len(actions)), (231, 222, 205))
    draw = ImageDraw.Draw(board)
    base = clips['idle'][0]
    scale = min(1050 / max(actions.values()) / base.width, display_height / base.height)
    for i, (action, count) in enumerate(actions.items()):
        y = i * row_height
        draw.text((10, y+5), f'{role}-{action}  |  {count}  |  source / clear', fill=(32, 29, 26))
        original = Image.open(source / f'{role}-{action}.png').convert('RGB')
        original.thumbnail((1080, display_height))
        board.paste(original, ((1100-original.width)//2, y+24))
        for j, frame in enumerate(clips[action]):
            view = frame.resize((round(frame.width*scale), round(frame.height*scale)), Image.Resampling.LANCZOS)
            center = round(1100*(j+0.5)/count)
            board.paste(view, (center-view.width//2, y+278-view.height), view)
            draw.text((center, y+280), str(j+1), fill=(32, 29, 26))
        draw.line((0, y+278, 1100, y+278), fill=(164, 120, 99))
    board.save(path, optimize=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--concepts', type=Path, default=Path('F:/ui-concepts'))
    parser.add_argument('--role', choices=SHEETS, action='append')
    args = parser.parse_args()
    output = Path('Assets/DeferredAssets/BattleAnimation')
    review = Path('SourceArt/Review')
    review.mkdir(parents=True, exist_ok=True)
    for role in args.role or SHEETS:
        path, height, world_height, actions = SHEETS[role]
        source = args.concepts / {'player': 'anim-player', 'grunt': 'anim-agy'}.get(role, 'anim-enemy')
        decoded = []
        for action, count in actions.items():
            name = f'{role}-{action}'
            with Image.open(source / f'{name}.png') as strip:
                decoded.extend(remove_white(frame) for frame in split_row(strip, count, ANCHORS.get(name, ())))
        scales = None
        if role == 'grunt':
            scales = [GRUNT_BODY_HEIGHTS['idle'] / GRUNT_BODY_HEIGHTS[action]
                      for action, count in actions.items() for _ in range(count)]
        frames = align_frames(decoded, height, scales=scales)
        idle_heights = []
        for frame in frames[:actions['idle']]:
            box = frame.getchannel('A').point([0]*41 + [255]*215).getbbox()
            if box is None:
                raise ValueError(f'{role} 的待机帧缺少可见像素')
            idle_heights.append(box[3] - box[1])
        ppu = sorted(idle_heights)[len(idle_heights) // 2] / world_height
        aligned = iter(frames)
        clips = {}
        for action, count in actions.items():
            directory = output / path / ACTION_NAMES.get(action, action.capitalize())
            directory.mkdir(parents=True, exist_ok=True)
            for folder in (directory, *directory.parents):
                if folder == output.parent:
                    break
                meta = folder.with_suffix('.meta')
                save_meta(meta, f'fileFormatVersion: 2\nguid: {guid(meta)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n')
            clips[action] = [next(aligned) for _ in range(count)]
            for i, sprite in enumerate(clips[action]):
                write_sprite(directory / f'{i:02}.png', sprite, ppu)
        write_review(review / f'anim-{role}.png', source, role, actions, clips)
        print(f'{role}: {len(decoded)} frames / {ppu:.2f} PPU')


if __name__ == '__main__':
    main()
