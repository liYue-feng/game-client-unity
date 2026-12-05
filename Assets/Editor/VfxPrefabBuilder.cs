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
        /// 为存在的贴图创建含 SpriteRenderer 与 ParticleSystem 的特效 Prefab。
        /// </summary>
        [MenuItem("Tools/Game/Build Ink VFX Prefabs")]
        public static void Build()
        {
            const string outputDirectory = "Assets/Resources/VFX";
            Directory.CreateDirectory(outputDirectory);
            foreach (var effect in Effects)
            {
                var effectId = effect.id;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"SourceArt/Generated/VFX/{effectId}-alpha.png");
                if (sprite == null)
                {
                    sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"SourceArt/Generated/VFX/{effectId}.png");
                }

                if (sprite == null)
                {
                    continue;
                }

                var root = new GameObject(effectId);
                var renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = 30;
                var particles = root.AddComponent<ParticleSystem>();
                var main = particles.main;
                main.loop = false;
                main.duration = effect.duration;
                main.startLifetime = effect.lifetime;
                main.startSpeed = 0f;
                main.startSize = effect.startSize;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var emission = particles.emission;
                emission.enabled = true;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)effect.burstCount) });
                var shape = root.GetComponent<ParticleSystem>().shape;
                shape.enabled = false;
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

            AssetDatabase.Refresh();
        }
    }
}
