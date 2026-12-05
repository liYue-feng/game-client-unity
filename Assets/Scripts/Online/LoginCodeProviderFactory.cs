using System;
using Game.Core;

namespace Game.Online
{
    public static class LoginCodeProviderFactory
    {
        public static ILoginCodeProvider Create(GameRuntimeSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

#if UNITY_WEBGL && WEIXINMINIGAME
            return new WeChatMiniGameLoginCodeProvider();
#else
            return new EditorLoginCodeProvider(settings);
#endif
        }
    }
}
