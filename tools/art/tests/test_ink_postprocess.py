import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from PIL import Image, ImageDraw

from tools.art.ink_postprocess import (
    CINNABAR,
    DAN,
    INDIGO,
    JIAO,
    NONG,
    OCHRE,
    OLD_PAPER,
    PAPER,
    QING,
    ZHONG,
    generate_paper,
    luma,
    map_rgb,
    palette_distance,
    process_image,
    set_bilinear_meta,
    uncomposite_white,
)


def _paper():
    return generate_paper(32, seed=3)


class InkPostprocessTests(unittest.TestCase):
    def test_white_uncomposite_recovers_ink_density_and_color(self):
        image = Image.new("RGB", (24, 24), (255, 255, 255))
        image.putpixel((12, 12), (128, 128, 128))
        image.putpixel((4, 4), (0, 0, 0))
        result = uncomposite_white(image, cutoff=12)
        self.assertEqual(result.getpixel((0, 0))[3], 0)
        center = result.getpixel((12, 12))
        self.assertLess(abs(center[3] - 127), 2)
        self.assertLess(center[0], 4)
        self.assertEqual(result.getpixel((4, 4)), (0, 0, 0, 255))

    def test_warm_ink_noise_on_white_is_not_cinnabar_but_true_cinnabar_stays(self):
        image = Image.new("RGB", (8, 8), (255, 255, 255))
        image.putpixel((1, 1), (12, 8, 8))
        image.putpixel((3, 3), (220, 200, 196))
        image.putpixel((5, 5), (184, 50, 42))
        result = process_image(
            image,
            matte="white",
            palette_strength=1,
            paper_strength=0,
            edge_strength=0,
            paper=_paper(),
        )
        near_black = result.getpixel((1, 1))
        warm_wash = result.getpixel((3, 3))
        vermilion = result.getpixel((5, 5))
        self.assertGreater(near_black[3], 200)
        self.assertLess(near_black[0] - max(near_black[1], near_black[2]), 30)
        self.assertGreater(warm_wash[3], 20)
        self.assertLess(warm_wash[0] - max(warm_wash[1], warm_wash[2]), 30)
        self.assertGreater(vermilion[3], 200)
        self.assertGreater(vermilion[0] - max(vermilion[1], vermilion[2]), 80)

    def test_palette_matches_shuimo_palette_hex(self):
        # ShuiMoPalette.cs：InkBlack, InkDeep, InkMedium, InkLight, InkPale,
        # RicePaper, AgedPaper, Vermillion, BurntSienna, FlowerBlue.
        self.assertEqual(
            (JIAO, NONG, ZHONG, DAN, QING, PAPER, OLD_PAPER, CINNABAR, OCHRE, INDIGO),
            (
                (0x1A, 0x19, 0x17),
                (0x2E, 0x2B, 0x28),
                (0x4A, 0x46, 0x42),
                (0x8A, 0x85, 0x7E),
                (0xC9, 0xC3, 0xB8),
                (0xF2, 0xEC, 0xE0),
                (0xE6, 0xDD, 0xCB),
                (0xB8, 0x32, 0x2A),
                (0x9C, 0x6B, 0x3C),
                (0x3D, 0x5A, 0x6C),
            ),
        )

    def test_palette_keeps_cinnabar_and_snaps_neon_without_posterizing(self):
        self.assertEqual(map_rgb(*CINNABAR, 1.0), CINNABAR)
        green = map_rgb(0, 255, 0, 1.0)
        self.assertLess(palette_distance(*green), 1.0)
        self.assertLess(max(green) - min(green), 40)
        self.assertLess(green[1], 210)

        ramp = Image.new("RGBA", (256, 1))
        for x in range(256):
            ramp.putpixel((x, 0), (x, x, x, 255))
        mapped = process_image(ramp, matte="none", paper_strength=0, edge_strength=0, palette_strength=1, paper=_paper())
        colors = [mapped.getpixel((x, 0))[:3] for x in range(256)]
        self.assertGreater(len(set(colors)), 64)
        self.assertLess(luma(*colors[0]), luma(*colors[200]))

    def test_transparent_input_skips_knockout_and_paper_leaves_clear_pixels(self):
        image = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        image.putpixel((8, 8), (0, 220, 40, 255))
        result = process_image(image, preset="effect", matte="auto", paper=_paper())
        self.assertEqual(result.size, (16, 16))
        self.assertEqual(result.getpixel((0, 0))[3], 0)
        self.assertGreater(result.getpixel((8, 8))[3], 200)
        self.assertLess(palette_distance(*result.getpixel((8, 8))[:3]), 32)

    def test_magenta_matte_clears_border(self):
        image = Image.new("RGB", (32, 32), (255, 0, 255))
        draw = ImageDraw.Draw(image)
        draw.ellipse((8, 8, 24, 24), fill=(20, 18, 16))
        result = process_image(image, matte="magenta", palette_strength=0, paper_strength=0, edge_strength=0, paper=_paper())
        self.assertEqual(result.getpixel((0, 0))[3], 0)
        self.assertGreater(result.getpixel((16, 16))[3], 200)

    def test_committed_paper_matches_generator(self):
        path = Path(__file__).resolve().parents[3] / "SourceArt" / "Shared" / "paper.png"
        self.assertTrue(path.is_file(), "SourceArt/Shared/paper.png 需要跟生成器一起提交")
        with Image.open(path) as image:
            self.assertEqual(image.size, (256, 256))
            self.assertEqual(image.convert("RGB").tobytes(), generate_paper().tobytes())

    def test_paper_is_deterministic_and_tile_seam_matches_interior(self):
        first = generate_paper(64, seed=20261205).tobytes()
        second = generate_paper(64, seed=20261205).tobytes()
        self.assertEqual(first, second)
        paper = generate_paper(64, seed=20261205)
        width, height = paper.size

        def column(x):
            return [paper.getpixel((x % width, y)) for y in range(height)]

        def mad(left, right):
            total = 0
            for a, b in zip(left, right):
                total += sum(abs(a[i] - b[i]) for i in range(3))
            return total / height

        seam = mad(column(width - 1), column(0))
        interior = [mad(column(x), column(x + 1)) for x in range(0, width - 1, 3)]
        self.assertLess(seam, max(interior) * 1.35 + 1)

    def test_sprite_strip_edge_does_not_touch_cell_border(self):
        image = Image.new("RGBA", (64, 32), (0, 0, 0, 0))
        image.putpixel((16, 16), (12, 12, 12, 255))
        image.putpixel((48, 16), (12, 12, 12, 255))
        result = process_image(
            image,
            matte="none",
            palette_strength=0,
            paper_strength=0,
            edge_strength=0.9,
            paper=_paper(),
        )
        for x in (0, 31, 32, 63):
            self.assertEqual(result.getpixel((x, 0))[3], 0, x)
        self.assertGreater(result.getpixel((16, 16))[3], 200)

    def test_bilinear_meta_only_changes_point_filter(self):
        text = "    enableMipMap: 0\n    filterMode: 0\n    mipBias: 0\n    filterMode: 1\n"
        updated = set_bilinear_meta(text)
        self.assertIn("filterMode: 1", updated)
        self.assertNotIn("filterMode: 0", updated)
        self.assertIn("enableMipMap: 0", updated)
        self.assertIn("mipBias: 0", updated)

    def test_cli_batch_and_emit_paper(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            src = root / "in"
            src.mkdir()
            Image.new("RGB", (8, 8), (255, 255, 255)).save(src / "a.png")
            paper = root / "paper.png"
            out = root / "out.png"
            subprocess.check_call([sys.executable, "-m", "tools.art.ink_postprocess", "--emit-paper", str(paper), "--seed", "5"])
            subprocess.check_call(
                [
                    sys.executable,
                    "-m",
                    "tools.art.ink_postprocess",
                    str(src),
                    str(root / "out"),
                    "--preset",
                    "ui",
                    "--paper",
                    str(paper),
                    "--matte",
                    "white",
                ]
            )
            self.assertTrue((root / "out" / "a.png").is_file())
            subprocess.check_call(
                [
                    sys.executable,
                    "-m",
                    "tools.art.ink_postprocess",
                    str(src / "a.png"),
                    str(out),
                    "--preset",
                    "background",
                    "--paper",
                    str(paper),
                    "--edge-strength",
                    "0",
                ]
            )
            with Image.open(out) as image:
                self.assertEqual(image.size, (8, 8))
                self.assertEqual(image.mode, "RGBA")


if __name__ == "__main__":
    unittest.main()
