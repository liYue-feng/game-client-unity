using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// 把重画后的战斗角色和标题画成 960x540 证据图。不进入玩法场景。
    /// 用法：Unity -executeMethod Game.Editor.RedrawEvidenceCapture.Capture
    /// </summary>
    public static class RedrawEvidenceCapture
    {
        private const int Width = 960;
        private const int Height = 540;

        public static void Capture()
        {
            try
            {
                Directory.CreateDirectory("SourceArt/Review");
                CaptureCombat("SourceArt/Review/redraw-combat-960x540.png");
                CaptureTitle("SourceArt/Review/redraw-title-960x540.png");
                Debug.Log("Redraw evidence written.");
                EditorApplication.Exit(0);
            }
            catch (System.Exception error)
            {
                Debug.LogError(error);
                EditorApplication.Exit(1);
            }
        }

        private static void CaptureCombat(string path)
        {
            var paper = new Color(242f / 255f, 236f / 255f, 224f / 255f, 1f);
            var camera = CreateCamera(paper, 3.4f);
            var root = new GameObject("RedrawEvidence");
            try
            {
                Place(root.transform, "Assets/Resources/Sprites/Environment/BG_FarMountains.png", new Vector3(0f, 2.4f, 2f), 12f);
                Place(root.transform, "Assets/Resources/Sprites/Environment/BG_MidForest.png", new Vector3(0f, 1.5f, 1f), 12f);
                Place(root.transform, "Assets/Resources/Sprites/Environment/BG_NearGround.png", new Vector3(0f, 0.35f, 0f), 12f);
                Place(root.transform, "Assets/Resources/Sprites/Environment/GroundTiles.png", new Vector3(0f, -0.15f, -1f), 12f);
                PlaceFrame(root.transform, "Assets/DeferredAssets/CombatArt/Player/Idle.png", new Vector3(-4.2f, 0f, -2f));
                PlaceFrame(root.transform, "Assets/DeferredAssets/CombatArt/Enemies/Grunt/Idle.png", new Vector3(-2.2f, 0f, -2f));
                PlaceFrame(root.transform, "Assets/DeferredAssets/CombatArt/Enemies/Archer/Idle.png", new Vector3(-0.4f, 0f, -2f));
                PlaceFrame(root.transform, "Assets/DeferredAssets/CombatArt/Enemies/Elite/Idle.png", new Vector3(1.6f, 0f, -2f));
                PlaceFrame(root.transform, "Assets/DeferredAssets/CombatArt/Enemies/Boss/Idle.png", new Vector3(4.0f, 0f, -2f));
                Save(camera, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        private static void CaptureTitle(string path)
        {
            var paper = new Color(242f / 255f, 236f / 255f, 224f / 255f, 1f);
            var sprite = LoadSprite("Assets/ArchiveArt/TitleCharacter.png");
            var worldHeight = sprite.rect.height / sprite.pixelsPerUnit;
            var camera = CreateCamera(paper, worldHeight * 0.5f);
            var root = new GameObject("TitleEvidence");
            try
            {
                var view = root.AddComponent<SpriteRenderer>();
                view.sprite = sprite;
                view.sortingOrder = 1;
                Save(camera, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        private static void Place(Transform parent, string assetPath, Vector3 position, float worldWidth)
        {
            var sprite = LoadSprite(assetPath);
            var renderer = CreateRenderer(parent, sprite, position);
            var width = sprite.rect.width / sprite.pixelsPerUnit;
            if (width > 0.001f)
            {
                var scale = worldWidth / width;
                renderer.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private static void PlaceFrame(Transform parent, string assetPath, Vector3 position)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().OrderBy(sprite => sprite.name).ToArray();
            if (sprites.Length == 0)
            {
                throw new FileNotFoundException(assetPath);
            }

            CreateRenderer(parent, sprites[0], position);
        }

        private static SpriteRenderer CreateRenderer(Transform parent, Sprite sprite, Vector3 position)
        {
            var host = new GameObject(sprite.name);
            host.transform.SetParent(parent, false);
            host.transform.position = position;
            var renderer = host.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            return renderer;
        }

        private static Sprite LoadSprite(string assetPath)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().ToArray();
            if (sprites.Length == 0)
            {
                var single = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (single != null)
                {
                    return single;
                }

                throw new FileNotFoundException(assetPath);
            }

            return sprites.OrderBy(sprite => sprite.name).First();
        }

        private static Camera CreateCamera(Color background, float orthographicSize)
        {
            var host = new GameObject("RedrawEvidenceCamera");
            var camera = host.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = orthographicSize;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            camera.transform.position = new Vector3(0f, 1.6f, -10f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 30f;
            return camera;
        }

        private static void Save(Camera camera, string path)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
            texture.Apply(false, false);
            RenderTexture.active = previous;
            File.WriteAllBytes(path, texture.EncodeToPNG());
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(texture);
        }
    }
}
