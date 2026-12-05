using Game.Gameplay;
using UnityEngine;

/// <summary>
/// 第 2 章剪影。只用美术规范色板里的墨、朱砂和赭石，花青留给水，这里不用。
/// </summary>
public static class Chapter2PlaceholderSprites
{
    public static Sprite PaperDollBody()
    {
        return PlaceholderSpriteFactory.CreateInkRect(
            26,
            40,
            Chapter2ArtPalette.ThickInkColor,
            Chapter2ArtPalette.ScorchedInkColor,
            2);
    }

    public static Sprite InkMonkBody()
    {
        return PlaceholderSpriteFactory.CreateInkRect(
            36,
            56,
            Chapter2ArtPalette.HeavyInkColor,
            Chapter2ArtPalette.ScorchedInkColor,
            2);
    }

    public static Sprite BellSoulBody()
    {
        return PlaceholderSpriteFactory.CreateInkRect(
            64,
            84,
            Chapter2ArtPalette.ScorchedInkColor,
            Chapter2ArtPalette.ThickInkColor,
            3);
    }

    public static void AddSeal(GameObject host, Vector3 localPosition, int radius)
    {
        var seal = new GameObject("CinnabarSeal");
        seal.transform.SetParent(host.transform, false);
        seal.transform.localPosition = localPosition;
        var renderer = seal.AddComponent<SpriteRenderer>();
        renderer.sprite = PlaceholderSpriteFactory.CreateCircle(
            radius,
            Chapter2ArtPalette.CinnabarColor,
            0.35f);
        renderer.sortingOrder = 6;
    }

    public static void AddStaff(GameObject host)
    {
        var staff = new GameObject("Staff");
        staff.transform.SetParent(host.transform, false);
        staff.transform.localPosition = new Vector3(0.22f, 0.16f, 0f);
        var renderer = staff.AddComponent<SpriteRenderer>();
        renderer.sprite = PlaceholderSpriteFactory.CreateInkRect(
            6,
            48,
            Chapter2ArtPalette.OchreColor,
            Chapter2ArtPalette.ScorchedInkColor,
            1);
        renderer.sortingOrder = 4;
    }

    public static void AddPhaseMark(GameObject host)
    {
        var mark = new GameObject("PhaseMark");
        mark.transform.SetParent(host.transform, false);
        mark.transform.localPosition = new Vector3(-0.16f, 0.42f, 0f);
        var renderer = mark.AddComponent<SpriteRenderer>();
        renderer.sprite = PlaceholderSpriteFactory.CreateCircle(
            6,
            Chapter2ArtPalette.CinnabarColor,
            0.3f);
        renderer.sortingOrder = 7;
        mark.SetActive(false);
    }
}
