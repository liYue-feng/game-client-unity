"""Redraw jobs in audit order. UI sheets and the remaining AiRes files are absent on purpose."""

from __future__ import annotations

PALETTE = (
    "Use only these colors: #1A1917, #2E2B28, #4A4642, #8A857E, #C9C3B8, "
    "#F2ECE0, #E6DDCB, #B8322A, #9C6B3C, #3D5A6C."
)
NEGATIVE = (
    "No plastic shine, no specular highlight, no bloom, no neon, no 3D lighting, "
    "no depth of field, no text, no letters, no seal, no watermark, no magenta, "
    "no extra fingers, no melted weapon, no uniform vector outlines."
)
PLAYER = (
    "The same chibi ink swordsman: black topknot, narrow dark eyes, dark ink cross-collar robe, "
    "gray sash, black boots, thin straight jian held in the right hand, left fist clenched. "
    "Big head and short body. Flat ink wash with changing brush pressure and dry-brush edges."
)
PLAYER_REF = "SourceArt/Generated/Player/anchor-high-alpha.png"
ARCHER_REF = "SourceArt/Generated/Archer/anchor-high-alpha.png"
BOSS_REF = "SourceArt/Generated/Boss/anchor-high-alpha.png"

GRUNT = (
    "A different person from the reference swordsman: a smaller chibi ink foot soldier. "
    "Simple dark robe, cloth shoes, short wooden staff in both hands. No jian and no sword. "
    "Face is paper and ink, not yellow skin. No blue-gray uniform."
)
ARCHER = (
    "Keep the conical hat, bow, and quiver, but recolor the reference. "
    "Hood and robe are indigo #3D5A6C mixed with ink. No green cloth anywhere. "
    "Face is paper #F2ECE0 with ink lines, not peach or yellow skin. "
    "A little cinnabar only on the arrow fletching."
)
ELITE = (
    "A taller chibi than the reference swordsman, same brush. Long ink cloak, a few flat ochre armor plates, "
    "one straight sword. No gold, no full-body red, no polished metal."
)
BOSS = (
    "Only one creature: a large round ink-spirit boss. Dark ink body, smoky ink hem, "
    "flat paper-colored eyes with no glow. Only a few thin cinnabar lines. No lava cracks, no orange light, no bloom. "
    "Do not draw a human, a swordsman, or a second character."
)


def _sheet(identity: str, action: str, rows: int, columns: int, frames: int) -> str:
    return " ".join(
        (
            f"Sprite sheet on a plain pure white background. {rows} rows by {columns} columns of equal squares.",
            f"Draw {frames} frames in reading order, left to right then top to bottom.",
            identity,
            action,
            "Every frame shows the complete body. Costume, face, and line weight stay the same.",
            "Feet are the lowest pixels and sit just above the bottom of the square.",
            "Leave a clear white margin on all four edges. Nothing touches the border.",
            "No scenery and no floor line.",
            PALETTE,
            "Cinnabar covers only a small accent.",
            NEGATIVE,
        )
    )


def _icon(detail: str) -> str:
    return " ".join(
        (
            "One object icon centered on a plain pure white background.",
            "No person, no face, no body, and no character.",
            detail,
            "Leave a clear white margin. Nothing touches the canvas edge.",
            PALETTE,
            "Use cinnabar on only a few pixels.",
            NEGATIVE,
        )
    )


def _still(identity: str, detail: str) -> str:
    return " ".join(
        (
            "One character on a plain pure white background, centered, full body.",
            identity,
            detail,
            "Leave a clear white margin. Nothing touches the canvas edge.",
            PALETTE,
            NEGATIVE,
        )
    )


def _plate(detail: str) -> str:
    return " ".join(
        (
            "A full-bleed Chinese ink painting on rice paper #F2ECE0.",
            detail,
            "Large empty paper. Brush pressure, dry brush, and wash. No plastic shine, no bloom, no 3D clouds, no text, no seal, no watermark.",
            PALETTE,
        )
    )


def _action(name: str, text: str, frames: int, rows: int, columns: int, quality: str) -> tuple:
    return (name.lower(), name, frames, rows, columns, quality, text)


def _sheets(group: str, folder: str, identity: str, reference: str, actions: list[tuple], *, large: bool) -> list[dict]:
    cell = 384 if large else 256
    jobs = []
    for slug, name, frames, rows, columns, quality, text in actions:
        size = "1536x1024" if columns == 3 else "1024x1024"
        jobs.append(
            {
                "id": f"{group}-{slug}",
                "group": group,
                "kind": "strip",
                "target": f"{folder}/{name}.png",
                "frames": frames,
                "rows": rows,
                "columns": columns,
                "cell": cell,
                "large": large,
                "size": size,
                "quality": quality,
                "preset": "character",
                "align": "feet",
                "reference": reference,
                "scale_meta": True,
                "prompt": _sheet(identity, text, rows, columns, frames),
            }
        )
    return jobs


_FOUR = (4, 2, 2)
_SIX = (6, 2, 3)
_TWO = (2, 2, 2)


def build_jobs() -> list[dict]:
    """Return the redraw list. Order is the audit order the budget must follow."""
    player_actions = [
        _action("Idle", "Idle breathing. The robe and topknot sway a little. The sword stays low.", *_FOUR, "medium"),
        _action("Run", "A six-frame run cycle with a readable stride. The sword is held back.", *_SIX, "high"),
        _action("Attack", "A slash: windup, cut, and follow-through. The sword stays straight.", *_SIX, "high"),
        _action("HeavyAttack", "A heavier slash with a lower stance. The sword stays straight.", *_SIX, "high"),
        _action("Dash", "A short dash with an ink afterimage. The body stays the same size.", *_FOUR, "high"),
        _action("Hurt", "A recoil. One small cinnabar wound on the chest. The robe stays ink black, not red.", *_TWO, "high"),
        _action("Die", "The body sinks and dissolves into ink. It does not turn red.", *_SIX, "high"),
        _action("Parry", "The sword meets a blow and holds. The blade stays thin and straight.", *_FOUR, "high"),
        _action("ParrySuccess", "Ink dots burst outward from the blade. Not a star and not straight rays.", *_FOUR, "high"),
    ]
    jobs = _sheets("player", "Assets/DeferredAssets/CombatArt/Player", PLAYER, PLAYER_REF, player_actions, large=False)
    jobs.append(
        {
            "id": "player-static",
            "group": "player",
            "kind": "still",
            "target": "Assets/Resources/Sprites/Characters/Player.png",
            "frames": 1,
            "rows": 1,
            "columns": 1,
            "cell": 256,
            "large": False,
            "size": "1024x1024",
            "quality": "high",
            "preset": "character",
            "align": "center",
            "reference": PLAYER_REF,
            "scale_meta": True,
            "prompt": _still(PLAYER, "Standing idle, sword low, facing slightly to the side."),
        }
    )

    def enemy(group, folder, identity, reference, names, large, static_target, static_cell):
        actions = []
        for name in names:
            frames, rows, columns = {"Hurt": _TWO, "Attack": _SIX if name == "Attack" and group == "boss" else _FOUR, "Die": _SIX if group == "boss" else _FOUR}.get(
                name, _FOUR
            )
            if group != "boss" and name in {"Attack", "Die", "Idle", "Walk"}:
                frames, rows, columns = _FOUR
            if group == "boss" and name in {"Attack", "Die"}:
                frames, rows, columns = _SIX
            if group == "boss" and name == "Idle":
                frames, rows, columns = _FOUR
            text = {
                "Idle": "Idle breathing, weight shifting slightly.",
                "Walk": "A four-frame walk cycle.",
                "Attack": "An attack with a readable windup and strike. The weapon stays straight.",
                "Hurt": "A recoil with one small cinnabar wound. The body does not turn red.",
                "Die": "A collapse into ink. The body does not turn red.",
            }[name]
            if group == "boss":
                text = {
                    "Idle": "Only this one ink spirit breathes. The smoke hem shifts. No human and no second figure in any square.",
                    "Attack": "Only this one ink spirit lunges and swipes with an ink arm. No sword, no human, no second figure.",
                    "Hurt": "Only this one ink spirit recoils. One thin cinnabar line. The body stays dark ink, not red. No human.",
                    "Die": "Only this one ink spirit sinks into smoke. No human and no second figure.",
                }[name]
            if group == "archer":
                text = {
                    "Idle": "Only this archer. The conical hat stays on and the bow is held low. No sword and no jian.",
                    "Attack": "Only this archer draws the bow and looses one arrow. The weapon is a bow, never a sword. The hat stays on.",
                    "Hurt": "Only this archer recoils. The hat stays on and the bow stays in hand. One small cinnabar wound. No sword.",
                    "Die": "Only this archer sinks into ink. The hat and bow stay readable until the body dissolves. No sword. The body does not turn red.",
                }[name]
            quality = "high" if group == "boss" else "medium"
            actions.append(_action(name, text, frames, rows, columns, quality))
        action_reference = reference
        if group == "boss":
            action_reference = "Assets/Resources/Sprites/Enemies/Boss.png"
        elif group == "archer":
            action_reference = "Assets/Resources/Sprites/Enemies/Archer.png"
        elif group == "elite":
            action_reference = "Assets/Resources/Sprites/Enemies/Elite.png"
        made = _sheets(group, folder, identity, action_reference, actions, large=large)
        made.append(
            {
                "id": f"{group}-static",
                "group": group,
                "kind": "still",
                "target": static_target,
                "frames": 1,
                "rows": 1,
                "columns": 1,
                "cell": static_cell,
                "large": large,
                "size": "1024x1024",
                "quality": "high" if group == "boss" else "medium",
                "preset": "character",
                "align": "center",
                "reference": reference,
                "scale_meta": True,
                "prompt": _still(identity, "Standing pose, full body, facing slightly to the side."),
            }
        )
        return made

    jobs += enemy("grunt", "Assets/DeferredAssets/CombatArt/Enemies/Grunt", GRUNT, PLAYER_REF, ["Idle", "Walk", "Attack", "Hurt", "Die"], False, "Assets/Resources/Sprites/Enemies/Grunt.png", 256)
    jobs += enemy("archer", "Assets/DeferredAssets/CombatArt/Enemies/Archer", ARCHER, ARCHER_REF, ["Idle", "Attack", "Hurt", "Die"], False, "Assets/Resources/Sprites/Enemies/Archer.png", 256)
    jobs += enemy("elite", "Assets/DeferredAssets/CombatArt/Enemies/Elite", ELITE, PLAYER_REF, ["Idle", "Attack", "Hurt", "Die"], True, "Assets/Resources/Sprites/Enemies/Elite.png", 384)
    jobs += enemy("boss", "Assets/DeferredAssets/CombatArt/Enemies/Boss", BOSS, BOSS_REF, ["Idle", "Attack", "Hurt", "Die"], True, "Assets/Resources/Sprites/Enemies/Boss.png", 384)

    jobs.append(
        {
            "id": "title",
            "group": "title",
            "kind": "plate",
            "target": "Assets/ArchiveArt/TitleCharacter.png",
            "size": "1024x1024",
            "output_size": [2048, 2048],
            "quality": "high",
            "preset": "background",
            "matte": "none",
            "reference": PLAYER_REF,
            "scale_meta": False,
            "prompt": _plate(
                "A wide quiet confrontation on paper. Left: one chibi male swordsman with a black topknot, not a ponytail and not long hair, "
                "dark ink cross-collar robe, thin straight jian. Right: one large round ink spirit, not a dragon and not a beast, "
                "dark ink body, a few thin cinnabar lines, no glow. Lots of empty paper, pale distant hills, a few bamboo strokes. "
                "No rain sparkles, no glossy water, no smooth rendered face, no volumetric clouds, no text."
            ),
        }
    )

    items = [
        ("arrow", "Arrow.png", "One arrow lying diagonally. The shaft and head are ink. Only three tiny cinnabar barbs. No glow."),
        ("arrow-deflected", "ArrowDeflected.png", "One bent ink arrow. No red, no cyan glow, and no white shine."),
        ("exp-crystal", "ExpCrystal.png", "A small ochre seal stamp or one ink drop. Not a person, not a gem, and not a gold highlight."),
        ("ink-bolt", "InkBolt.png", "A flying black ink dash with dry-brush edges. No red and not a cone of light."),
        ("ink-swirl", "InkSwirl.png", "A loose black ink swirl, uneven, with a dry-brush tail. No red and not a perfect ring."),
        ("ink-strike", "InkStrike.png", "A vertical black ink stroke that breaks and spatters. No red and not a light beam."),
        ("ink-slash", "InkSlash.png", "A wide black ink slash with a broken edge. No red and not a geometric blade."),
    ]
    for slug, filename, detail in items:
        jobs.append(
            {
                "id": f"item-{slug}",
                "group": "items",
                "kind": "still",
                "target": f"Assets/Resources/Sprites/Items/{filename}",
                "frames": 1,
                "rows": 1,
                "columns": 1,
                "cell": 64,
                "large": False,
                "size": "1024x1024",
                "quality": "medium",
                "preset": "effect",
                "align": "center",
                "reference": PLAYER_REF,
                "scale_meta": False,
                "prompt": _icon(detail),
            }
        )

    plates = [
        ("env-far", "BG_FarMountains.png", [1024, 256], "1536x1024", "Pale distant mountains in light ink. Most of the picture is empty paper. No volumetric clouds. Put the mountains in a horizontal band."),
        ("env-mid", "BG_MidForest.png", [1024, 256], "1536x1024", "A bamboo grove. Stalks and leaves go from black ink to pale ink, with dry-brush breaks. The left and right edges can repeat. Put the grove in a horizontal band."),
        ("env-near", "BG_NearGround.png", [1024, 128], "1536x1024", "Foreground grass, stones, and a low earth bank. Ochre is only the soil. Not a single straight line. Put it in a thin horizontal band."),
        ("env-sky", "BG_SkyGradient.png", [1024, 512], "1024x1024", "The whole picture is empty rice paper. Only a very pale ink wash near the top. No tree, no mountain, no red, no bird, no sun."),
        ("env-ground", "GroundTiles.png", [256, 64], "1536x1024", "Exactly four equal square ground tiles in one row. Each tile is only earth, moss, or stone strokes and does not continue into the next tile. No landscape, no red leaves, no plants crossing the seams."),
        ("env-wall", "WallTiles.png", [256, 64], "1536x1024", "Exactly four equal square wall tiles in one row. Each tile is vertical ink strokes, cracks, and dry brush, and does not continue into the next tile. No landscape, no waterfall, no red leaves."),
    ]
    for slug, filename, output_size, size, detail in plates:
        jobs.append(
            {
                "id": slug,
                "group": "environment",
                "kind": "plate",
                "target": f"Assets/Resources/Sprites/Environment/{filename}",
                "size": size,
                "output_size": output_size,
                "quality": "medium",
                "preset": "background",
                "matte": "none",
                "reference": PLAYER_REF,
                "scale_meta": False,
                "prompt": _plate(detail),
            }
        )
    return jobs
