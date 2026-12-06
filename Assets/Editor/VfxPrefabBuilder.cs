using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// 从已导入的水墨贴图批量构建可复用粒子特效预制体。
    /// </summary>
    public static class VfxPrefabBuilder
    {
        private sealed class EffectConfig
        {
            public string id;
            public float duration;
            public float lifetime;
            public float startSize;
            public int burstCount;
        }

        private static readonly EffectConfig[] Effects =
        {
            new EffectConfig { id = "ink-slash-light", duration = 0.24f, lifetime = 0.24f, startSize = 2.0f, burstCount = 1 },
            new EffectConfig { id = "ink-ripple", duration = 0.22f, lifetime = 0.22f, startSize = 2.8f, burstCount = 1 },
            new EffectConfig { id = "ink-splash-a", duration = 0.20f, lifetime = 0.20f, startSize = 1.25f, burstCount = 1 },
            new EffectConfig { id = "ink-drops", duration = 0.32f, lifetime = 0.32f, startSize = 0.45f, burstCount = 8 },
            new EffectConfig { id = "ink-slash-heavy", duration = 0.30f, lifetime = 0.30f, startSize = 2.5f, burstCount = 1 },
            new EffectConfig { id = "ink-splash-b", duration = 0.20f, lifetime = 0.20f, startSize = 1.4f, burstCount = 1 },
            new EffectConfig { id = "ink-dash-trail", duration = 0.25f, lifetime = 0.25f, startSize = 1.6f, burstCount = 2 },
            new EffectConfig { id = "ink-parry-bloom", duration = 0.20f, lifetime = 0.20f, startSize = 1.7f, burstCount = 1 },
            new EffectConfig { id = "boss-telegraph-ring", duration = 0.24f, lifetime = 0.24f, startSize = 3.2f, burstCount = 1 },
            new EffectConfig { id = "ink-swirl", duration = 0.32f, lifetime = 0.32f, startSize = 1.8f, burstCount = 3 },
            new EffectConfig { id = "ink-bolt", duration = 0.30f, lifetime = 0.30f, startSize = 0.75f, burstCount = 4 },
            new EffectConfig { id = "enemy-death-dissolve", duration = 0.40f, lifetime = 0.40f, startSize = 1.2f, burstCount = 10 },
            new EffectConfig { id = "level-up-ink-glow", duration = 0.24f, lifetime = 0.24f, startSize = 2.1f, burstCount = 1 },
            new EffectConfig { id = "xp-pickup-spark", duration = 0.18f, lifetime = 0.18f, startSize = 0.5f, burstCount = 5 },
            new EffectConfig { id = "boss-ground-ink-wave", duration = 0.35f, lifetime = 0.35f, startSize = 3.4f, burstCount = 1 }
        };

        /// <summary>
        /// 导入白底反乘成品并创建可池化的粒子 Prefab。
        /// </summary>
        [MenuItem("Tools/Game/Build Ink VFX Prefabs")]
        public static void Build()
        {
            const string outputDirectory = "Assets/DeferredAssets/VFX";
            const string textureDirectory = "Assets/Art/InkVfx";
            Directory.CreateDirectory(outputDirectory);
            Directory.CreateDirectory(textureDirectory);
            AssetDatabase.Refresh();
            foreach (var effect in Effects)
            {
                var effectId = effect.id;
                var sourcePath = $"SourceArt/Generated/VFX/{effectId}-alpha.png";
                if (!File.Exists(sourcePath))
                {
                    sourcePath = $"SourceArt/Generated/VFX/{effectId}.png";
                }

                // Unity 不会自动导入 Assets 之外的 SourceArt。
                var texturePath = $"{textureDirectory}/{effectId}.png";
                File.Copy(sourcePath, texturePath, true);
                AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

                var materialPath = $"{textureDirectory}/{effectId}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    material = new Material(Shader.Find("Sprites/Default"));
                    AssetDatabase.CreateAsset(material, materialPath);
                }
                material.mainTexture = texture;
                EditorUtility.SetDirty(material);

                var root = new GameObject(effectId);
                var particles = root.AddComponent<ParticleSystem>();
                var renderer = root.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.sortingOrder = 30;
                var main = particles.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = effect.duration;
                main.startLifetime = effect.lifetime;
                main.startSpeed = effect.burstCount > 1 ? new ParticleSystem.MinMaxCurve(0.35f, 1.8f) : 0f;
                main.startSize3D = true;
                main.startSizeX = effect.startSize;
                main.startSizeY = effect.startSize * texture.height / texture.width;
                main.startSizeZ = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var emission = particles.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)effect.burstCount) });
                var shape = particles.shape;
                shape.enabled = effect.burstCount > 1;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.06f;
                var color = root.GetComponent<ParticleSystem>().colorOverLifetime;
                color.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                color.color = gradient;
                PrefabUtility.SaveAsPrefabAsset(root, $"{outputDirectory}/{effectId}.prefab");
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
