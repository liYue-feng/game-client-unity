using System;

namespace Game.Online
{
    public static class LoginCodePublisher
    {
        public const string EmptyCodeError = "Platform login code is empty.";

        public static void Publish(string code, Action<string> succeeded, Action<string> failed)
        {
            var trimmed = code == null ? null : code.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                failed?.Invoke(EmptyCodeError);
                return;
            }

            succeeded?.Invoke(trimmed);
        }
    }
}
