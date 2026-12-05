#if UNITY_WEBGL && WEIXINMINIGAME
using System;
using WeChatWASM;

namespace Game.Online
{
    public sealed class WeChatMiniGameLoginCodeProvider : ILoginCodeProvider
    {
        public const int LoginTimeoutMilliseconds = 10000;

        public void RequestCode(Action<string> succeeded, Action<string> failed)
        {
            WX.InitSDK(_ =>
            {
                WX.Login(new LoginOption
                {
                    timeout = LoginTimeoutMilliseconds,
                    success = result => LoginCodePublisher.Publish(
                        result == null ? null : result.code,
                        succeeded,
                        failed),
                    fail = error => failed?.Invoke(
                        error == null || string.IsNullOrWhiteSpace(error.errMsg)
                            ? "wx.login failed."
                            : error.errMsg)
                });
            });
        }
    }
}
#endif
