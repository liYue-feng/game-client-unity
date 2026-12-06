from PIL import Image, ImageDraw
import pytest

from tools.art.import_battle_animation import align_frames, remove_white, split_row


def test_gutters_preserve_left_to_right_order_despite_a_faint_mark():
    strip = Image.new('RGB', (120, 50), 'white')
    draw = ImageDraw.Draw(strip)
    draw.rectangle((8, 8, 31, 41), fill=(20, 20, 20))
    draw.rectangle((76, 11, 104, 35), fill=(170, 35, 40))
    draw.point((50, 20), fill=(246, 245, 244))
    frames = split_row(strip, 2)
    assert len(frames) == 2
    assert frames[0].getpixel((8, 8)) == (20, 20, 20)
    assert (170, 35, 40) in frames[1].get_flattened_data()
    with pytest.raises(ValueError, match='间隔'):
        split_row(strip, 4)


def test_white_matte_uses_original_absolute_red_difference():
    source = Image.new('RGB', (4, 1))
    source.putdata([(255, 255, 255), (235, 213, 213), (190, 40, 35), (70, 70, 70)])
    cleared = remove_white(source)
    assert cleared.getpixel((0, 0))[3] == 0
    r, g, b, a = cleared.getpixel((1, 0))
    assert max(r, g, b) - min(r, g, b) < 30 and a > 0
    r, g, b, a = cleared.getpixel((2, 0))
    assert r - max(g, b) > 80 and a == 220


def test_canvas_uses_union_scale_and_a_shared_baseline():
    tall = Image.new('RGBA', (70, 100))
    low = Image.new('RGBA', (100, 100))
    ImageDraw.Draw(tall).rectangle((14, 5, 55, 74), fill=(10, 10, 10, 255))
    ImageDraw.Draw(low).rectangle((15, 44, 84, 83), fill=(10, 10, 10, 255))
    first, second = align_frames([tall, low], 512)
    assert first.size == second.size
    assert first.height == 512
    assert first.getbbox()[3] == second.getbbox()[3] == 512
    assert second.getbbox()[1] > 170


def test_body_scale_preserves_collapse_and_ground_line():
    def frame(size, box):
        image = Image.new('RGBA', size)
        ImageDraw.Draw(image).rectangle(box, fill=(10, 10, 10, 255))
        return image

    idle = frame((60, 75), (20, 10, 39, 49))
    hurt = frame((90, 110), (18, 30, 57, 109))
    ink = frame((80, 120), (10, 90, 69, 109))
    output = align_frames([idle, hurt, ink], 512, scales=[1.0, 0.5, 0.5])
    assert len({sprite.size for sprite in output}) == 1
    bounds = [sprite.getchannel('A').getbbox() for sprite in output]
    assert bounds[0] == bounds[1]
    assert [bottom for _, _, _, bottom in bounds] == [512, 512, 512]
    assert [bottom - top for _, top, _, bottom in bounds] == [512, 512, 128]
    assert [right - left for left, _, right, _ in bounds] == [256, 256, 384]
