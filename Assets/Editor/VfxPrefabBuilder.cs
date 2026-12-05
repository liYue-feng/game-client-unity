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
        private static readonly string[] EffectIds =
        {
            "ink-slash-light", "ink-ripple", "ink-splash-a", "ink-drops"
        };

        /// <summary>
        /// 为存在的贴图创建含 SpriteRenderer 与 ParticleSystem 的特效 Prefab。
        /// </summary>
        [MenuItem("Tools/Game/Build Ink VFX Prefabs")]
        public static void Build()
        {
            const string outputDirectory = "Assets/Resources/VFX";
            Directory.CreateDirectory(outputDirectory);
            foreach (var effectId in EffectIds)
            {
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
                main.duration = 0.35f;
                main.startLifetime = 0.35f;
                main.startSpeed = 0f;
                main.startSize = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var emission = particles.emission;
                emission.enabled = false;
                PrefabUtility.SaveAsPrefabAsset(root, $"{outputDirectory}/{effectId}.prefab");
                Object.DestroyImmediate(root);
            }

            AssetDatabase.Refresh();
        }
    }
}
