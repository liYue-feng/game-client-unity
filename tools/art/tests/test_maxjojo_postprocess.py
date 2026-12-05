"""白底反乘后处理的朱砂判定回归测试。

曾经的问题：朱砂判定使用反推还原后的颜色比例，深墨里轻微偏暖的噪声
（例如 RGB 12,8,8）会被放大判成朱砂，导致浓墨块里出现红色噪点。
"""
import sys
import tempfile
import unittest
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import maxjojo_image  # noqa: E402


class VermilionDetectionTests(unittest.TestCase):
    def _process(self, color):
        with tempfile.TemporaryDirectory() as directory:
            source = Path(directory) / "source.png"
            output = Path(directory) / "output.png"
            image = Image.new("RGB", (4, 4), (255, 255, 255))
            image.putpixel((1, 1), color)
            image.save(source)
            maxjojo_image.remove_white_background(source, output)
            return Image.open(output).convert("RGBA").getpixel((1, 1))

    def test_warm_near_black_ink_stays_ink(self):
        red, green, blue, alpha = self._process((12, 8, 8))
        self.assertGreater(alpha, 200)
        self.assertLess(red - max(green, blue), 30, "深墨里的暖色噪声不应被判成朱砂")

    def test_true_vermilion_is_kept(self):
        red, green, blue, alpha = self._process((184, 50, 42))
        self.assertGreater(red - max(green, blue), 80, "真正的朱砂应当保留")


if __name__ == "__main__":
    unittest.main()
