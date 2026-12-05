import pathlib
import sys
import unittest

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import subset_source_han_serif as mod


class SubsetSourceHanSerifTests(unittest.TestCase):
    def test_gb2312_level1_contains_3755_hanzi_including_common_ui_chars(self) -> None:
        chars = mod.generate_gb2312_level1_chars()
        self.assertEqual(len(chars), 3755)
        self.assertEqual(len(set(chars)), 3755)
        for sample in ("剑", "胜", "利", "落", "败", "气", "弹", "反", "破", "设", "置"):
            self.assertIn(sample, chars)

    def test_extract_chars_from_csharp_handles_regular_verbatim_and_unicode_escapes(self) -> None:
        source = r'''
        string a = "\u80dc \u5229";
        string b = @"行囊\n无尽";
        string c = $"波次 {n} \u9636\u6bb5";
        '''
        chars = mod.extract_chars_from_csharp(source)
        for ch in ("胜", "利", "行", "囊", "无", "尽", "波", "次", "阶", "段"):
            self.assertIn(ch, chars)

    def test_extract_chars_from_unity_yaml_decodes_unicode_escapes(self) -> None:
        yaml_text = '  displayName: "\\u75be\\u98ce\\u5251"\n  desc: "水墨武侠"'
        chars = mod.extract_chars_from_unity_yaml(yaml_text)
        for ch in ("疾", "风", "剑", "水", "墨", "武", "侠"):
            self.assertIn(ch, chars)

    def test_build_merged_charset_on_project_includes_base_and_project_chars(self) -> None:
        project_root = pathlib.Path(__file__).resolve().parents[3]
        merged, stats, project_chars = mod.build_merged_charset(project_root)
        self.assertEqual(stats["gb2312_level1_count"], 3755)
        self.assertEqual(stats["ascii_count"], 95)
        self.assertGreaterEqual(stats["merged_total_chars"], 3900)
        self.assertIn("剑", project_chars)
        self.assertIn("胜", merged)
        self.assertIn("A", merged)


if __name__ == "__main__":
    unittest.main()
