using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class StyleHudEvidenceTests
    {
        [TearDown]
        public void TearDown()
        {
            string[] names =
            {
                "StyleManagerEvidence",
                "StyleEvidenceCanvas",
                "StyleEvidenceCamera",
                "StyleEvidencePlayer",
                "PoisonCloud",
                "[StyleManager]"
            };
            for (int i = 0; i < names.Length; i++)
            {
                var item = GameObject.Find(names[i]);
                if (item != null)
                {
                    UnityEngine.Object.DestroyImmediate(item);
                }
            }
        }

        [UnityTest]
        public IEnumerator StyleSealAndPoisonCloud_Write960x540Frames()
        {
            var styles = Create("StyleManager");
            Invoke(styles, "PrepareForBattle");
            var canvasObject = new GameObject("StyleEvidenceCanvas");
            var canvas = canvasObject.AddComponent<Canvas>();
            var cameraObject = new GameObject("StyleEvidenceCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 3f;
            camera.backgroundColor = new Color(0.95f, 0.93f, 0.88f, 1f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5f;

            var indicator = FindType("StyleIndicator");
            indicator.GetMethod("CreateSealBar").Invoke(null, new object[] { canvasObject.transform });
            yield return null;
            SaveFrame(camera, "style-indicator.png");

            InvokeStatic("StyleUnlockStore", "SetOfflineGold", 100);
            object[] unlockArgs = { Enum.Parse(FindType("CombatStyleID"), "Poison"), null };
            FindType("StyleUnlockStore").GetMethod("TryUnlock").Invoke(null, unlockArgs);
            styles.GetType().GetMethod("SwitchStyle").Invoke(styles, new[] { unlockArgs[0] });
            styles.GetType().GetMethod("AddSpecialResource").Invoke(styles, new object[] { 9999 });
            var player = new GameObject("StyleEvidencePlayer");
            player.transform.position = Vector3.zero;
            styles.GetType().GetMethod("TryUseSpecial").Invoke(styles, new object[] { player });
            yield return null;
            SaveFrame(camera, "style-special.png");

            Assert.That(GameObject.Find("PoisonCloud"), Is.Not.Null);
            Assert.That(File.Exists(Path.Combine(OutputDir(), "style-indicator.png")), Is.True);
            Assert.That(File.Exists(Path.Combine(OutputDir(), "style-special.png")), Is.True);
        }

        static void SaveFrame(Camera camera, string fileName)
        {
            var texture = new RenderTexture(960, 540, 24);
            var previous = camera.targetTexture;
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(960, 540, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            image.Apply();
            camera.targetTexture = previous;
            RenderTexture.active = null;
            var directory = OutputDir();
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, fileName), EncodePng(image));
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(texture);
        }

        static byte[] EncodePng(Texture2D texture)
        {
            var imageConversionType = Type.GetType(
                "UnityEngine.ImageConversion, UnityEngine.ImageConversionModule",
                false);
            var encodeMethod = imageConversionType.GetMethod(
                "EncodeToPNG",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(Texture2D) },
                null);
            return (byte[])encodeMethod.Invoke(null, new object[] { texture });
        }

        static string OutputDir()
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, "docs", "style-screenshots");
        }

        static Component Create(string typeName)
        {
            var host = new GameObject(typeName + "Evidence");
            return host.AddComponent(FindType(typeName));
        }

        static void Invoke(Component component, string method)
        {
            component.GetType().GetMethod(method).Invoke(component, null);
        }

        static void InvokeStatic(string typeName, string method, int value)
        {
            FindType(typeName).GetMethod(method).Invoke(null, new object[] { value });
        }

        static Type FindType(string typeName)
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(typeName))
                .Single(type => type != null);
        }
    }
}
