using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 《剑》美术规范第 2 节的固定色板。第 2 章占位剪影只从这里取色。
    /// </summary>
    public static class Chapter2ArtPalette
    {
        public static readonly Color32 ScorchedInk = new Color32(0x1A, 0x19, 0x17, 0xFF);
        public static readonly Color32 ThickInk = new Color32(0x2E, 0x2B, 0x28, 0xFF);
        public static readonly Color32 HeavyInk = new Color32(0x4A, 0x46, 0x42, 0xFF);
        public static readonly Color32 LightInk = new Color32(0x8A, 0x85, 0x7E, 0xFF);
        public static readonly Color32 ClearInk = new Color32(0xC9, 0xC3, 0xB8, 0xFF);
        public static readonly Color32 RicePaper = new Color32(0xF2, 0xEC, 0xE0, 0xFF);
        public static readonly Color32 AgedPaper = new Color32(0xE6, 0xDD, 0xCB, 0xFF);
        public static readonly Color32 Cinnabar = new Color32(0xB8, 0x32, 0x2A, 0xFF);
        public static readonly Color32 Ochre = new Color32(0x9C, 0x6B, 0x3C, 0xFF);
        public static readonly Color32 Cyanine = new Color32(0x3D, 0x5A, 0x6C, 0xFF);

        public static Color ScorchedInkColor => ScorchedInk;
        public static Color ThickInkColor => ThickInk;
        public static Color HeavyInkColor => HeavyInk;
        public static Color LightInkColor => LightInk;
        public static Color ClearInkColor => ClearInk;
        public static Color CinnabarColor => Cinnabar;
        public static Color OchreColor => Ochre;

        /// <summary>规范允许的全部色值。花青在色板内，但第 2 章剪影不使用它。</summary>
        public static readonly Color32[] Allowed =
        {
            ScorchedInk,
            ThickInk,
            HeavyInk,
            LightInk,
            ClearInk,
            RicePaper,
            AgedPaper,
            Cinnabar,
            Ochre,
            Cyanine
        };
    }
}
