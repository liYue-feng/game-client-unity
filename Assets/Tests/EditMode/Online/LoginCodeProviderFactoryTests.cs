using Game.Core;
using Game.Online;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode.Online
{
    public sealed class LoginCodeProviderFactoryTests
    {
        private GameRuntimeSettings _settings;

        [TearDown]
        public void TearDown()
        {
            if (_settings != null)
            {
                Object.DestroyImmediate(_settings);
            }
        }

        [Test]
        public void CreateRejectsMissingSettings()
        {
            Assert.Throws<System.ArgumentNullException>(() => LoginCodeProviderFactory.Create(null));
        }

        [Test]
        public void EditorFactoryReturnsDevCodeWithoutChangingTheConfiguredIdentity()
        {
            _settings = ScriptableObject.CreateInstance<GameRuntimeSettings>();
            var serialized = new SerializedObject(_settings);
            serialized.FindProperty("_editorLoginIdentity").stringValue = "dev: editor-001 ";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var provider = LoginCodeProviderFactory.Create(_settings);
            string code = null;

            Assert.That(provider, Is.TypeOf<EditorLoginCodeProvider>());
            provider.RequestCode(value => code = value, _ => Assert.Fail("configured identity must not fail"));
            Assert.That(code, Is.EqualTo("dev:editor-001"));
        }

        [Test]
        public void PlatformPublisherTrimsCodeAndRejectsEmptyCodeWithoutDevPrefix()
        {
            string code = null;
            string error = null;

            LoginCodePublisher.Publish("  wx-code  ", value => code = value, _ => Assert.Fail("code must succeed"));
            Assert.That(code, Is.EqualTo("wx-code"));
            Assert.That(code, Does.Not.StartWith("dev:"));

            LoginCodePublisher.Publish("   ", _ => Assert.Fail("blank code must fail"), value => error = value);
            Assert.That(error, Is.EqualTo(LoginCodePublisher.EmptyCodeError));

            error = null;
            LoginCodePublisher.Publish(null, _ => Assert.Fail("null code must fail"), value => error = value);
            Assert.That(error, Is.EqualTo(LoginCodePublisher.EmptyCodeError));
        }
    }
}
