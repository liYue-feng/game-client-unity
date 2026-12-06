using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class StageSelectDeferredArtTests
    {
        private static Type FindRuntimeType(string typeName)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(typeName))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, $"Runtime type '{typeName}' not found.");
            return type;
        }

        [UnityTest]
        public IEnumerator ChapterOneMap_ShowsLoadingHintRefreshesPlateAndSupportsRetryAndStaleIgnore()
        {
            var deferredType = FindRuntimeType("DeferredGameAssets");
            var uiKitType = FindRuntimeType("InkUiKitAssets");
            var stageSelectType = FindRuntimeType("StageSelectUI");

            var readyField = deferredType.GetField("EditorReadyOverride", BindingFlags.Static | BindingFlags.NonPublic);
            var ensureField = deferredType.GetField("EditorEnsureOverride", BindingFlags.Static | BindingFlags.NonPublic);
            var clearCache = uiKitType.GetMethod("ClearCache", BindingFlags.Static | BindingFlags.Public);
            var showMethod = stageSelectType.GetMethod("Show", BindingFlags.Static | BindingFlags.Public);
            var closeMethod = stageSelectType.GetMethod("Close", BindingFlags.Static | BindingFlags.Public);
            var selectStageMethod = stageSelectType.GetMethod("SelectStage", BindingFlags.Instance | BindingFlags.Public);
            var selectChapterMethod = stageSelectType.GetMethod("SelectChapter", BindingFlags.Instance | BindingFlags.Public);
            var selectedProp = stageSelectType.GetProperty("SelectedStageIndex", BindingFlags.Instance | BindingFlags.Public);

            Assert.That(readyField, Is.Not.Null);
            Assert.That(ensureField, Is.Not.Null);
            Assert.That(clearCache, Is.Not.Null);

            bool ch1Ready = false;
            bool ch2Ready = false;
            bool failNextCh1 = true;
            bool allowCompleteCh1 = false;
            bool allowCompleteCh2 = false;
            int ch1Requests = 0;

            IEnumerator FakeEnsure(string group)
            {
                if (group == "chapter-one-map")
                {
                    ch1Requests++;
                    while (!allowCompleteCh1) yield return null;
                    if (failNextCh1)
                    {
                        failNextCh1 = false;
                        yield break;
                    }
                    ch1Ready = true;
                }
                else if (group == "chapter-two-map")
                {
                    while (!allowCompleteCh2) yield return null;
                    ch2Ready = true;
                }
            }

            try
            {
                clearCache.Invoke(null, null);
                readyField.SetValue(null, (Func<string, bool>)(group =>
                    group == "chapter-one-map" ? ch1Ready :
                    group == "chapter-two-map" ? ch2Ready : true));
                ensureField.SetValue(null, (Func<string, IEnumerator>)FakeEnsure);

                var ui = showMethod.Invoke(null, new object[] { 1 }) as MonoBehaviour;
                Assert.That(ui, Is.Not.Null);

                var plateImg = ui.transform.Find("StageSelectCanvas/Chapter1Plate")?.GetComponent<Image>();
                var loadingHint = ui.transform.Find("StageSelectCanvas/ChapterArtLoadingHint")?.gameObject;
                var retryBtn = ui.transform.Find("StageSelectCanvas/ChapterArtLoadingHint/BtnRetryChapterArt")?.GetComponent<Button>();
                Assert.That(plateImg, Is.Not.Null);
                Assert.That(loadingHint, Is.Not.Null);
                Assert.That(retryBtn, Is.Not.Null);

                // 1. Waiting state: rice paper + loading hint visible, plate hidden
                Assert.That(loadingHint.activeSelf, Is.True);
                Assert.That(plateImg.gameObject.activeSelf, Is.False);
                Assert.That(retryBtn.gameObject.activeSelf, Is.False);
                Assert.That(ch1Requests, Is.EqualTo(1));

                // 2. First load fails -> retry button shown
                allowCompleteCh1 = true;
                yield return null;
                yield return null;
                Assert.That(ch1Ready, Is.False);
                Assert.That(loadingHint.activeSelf, Is.True);
                Assert.That(retryBtn.gameObject.activeSelf, Is.True);

                // 3. Player changes selected stage while retrying; retry succeeds and preserves selection
                allowCompleteCh1 = false;
                selectStageMethod.Invoke(ui, new object[] { 2 });
                retryBtn.onClick.Invoke();
                Assert.That(ch1Requests, Is.EqualTo(2));
                Assert.That(retryBtn.gameObject.activeSelf, Is.False);

                allowCompleteCh1 = true;
                yield return null;
                yield return null;
                Assert.That(ch1Ready, Is.True);
                Assert.That(loadingHint.activeSelf, Is.False);
                Assert.That(plateImg.gameObject.activeSelf, Is.True);
                Assert.That(plateImg.sprite, Is.Not.Null);
                Assert.That((int)selectedProp.GetValue(ui), Is.EqualTo(2));

                // 4. Switch to ch2 (pending), then back to ch1 before ch2 finishes -> stale ch2 callback ignored
                allowCompleteCh2 = false;
                selectChapterMethod.Invoke(ui, new object[] { 2 });
                Assert.That(loadingHint.activeSelf, Is.True);
                selectChapterMethod.Invoke(ui, new object[] { 1 });
                Assert.That(loadingHint.activeSelf, Is.False);
                Assert.That(plateImg.gameObject.activeSelf, Is.True);

                allowCompleteCh2 = true;
                yield return null;
                yield return null;
                Assert.That(plateImg.gameObject.activeSelf, Is.True);
                var ch2Backdrop = ui.transform.Find("StageSelectCanvas/Chapter2Backdrop")?.gameObject;
                Assert.That(ch2Backdrop != null && ch2Backdrop.activeSelf, Is.False);
            }
            finally
            {
                closeMethod.Invoke(null, null);
                readyField.SetValue(null, null);
                ensureField.SetValue(null, null);
                clearCache.Invoke(null, null);
                var leftovers = Object.FindObjectsOfType<Canvas>();
                foreach (var c in leftovers)
                {
                    if (c != null && c.gameObject.name == "StageSelectCanvas")
                        Object.Destroy(c.gameObject);
                }
            }
        }
    }
}
