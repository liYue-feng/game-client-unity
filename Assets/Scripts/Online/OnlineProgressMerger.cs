using System;
using System.Collections.Generic;
using Game.Protocol;

namespace Game.Online
{
    /// <summary>
    /// 本地存档快照（用于在线登录后首次从本机向服务器迁移合并）。
    /// </summary>
    public readonly struct LocalProgressSnapshot
    {
        private readonly int[] _unlockedStyles;

        public LocalProgressSnapshot(
            int availableTalentPoints,
            int spentTalentPoints,
            IReadOnlyList<int> unlockedStyles,
            int lastStyleId,
            bool hasMigrated)
        {
            AvailableTalentPoints = Math.Max(0, availableTalentPoints);
            SpentTalentPoints = Math.Max(0, spentTalentPoints);
            _unlockedStyles = NormalizeStyles(unlockedStyles);
            LastStyleId = lastStyleId;
            HasMigrated = hasMigrated;
        }

        public int AvailableTalentPoints { get; }
        public int SpentTalentPoints { get; }
        public IReadOnlyList<int> UnlockedStyles => _unlockedStyles ?? Array.Empty<int>();
        public int LastStyleId { get; }
        public bool HasMigrated { get; }

        internal static int[] NormalizeStyles(IReadOnlyList<int> styles)
        {
            if (styles == null || styles.Count == 0)
            {
                return Array.Empty<int>();
            }

            var set = new SortedSet<int>();
            for (var i = 0; i < styles.Count; i++)
            {
                if (styles[i] > 0)
                {
                    set.Add(styles[i]);
                }
            }

            var result = new int[set.Count];
            set.CopyTo(result);
            return result;
        }
    }

    /// <summary>
    /// 在线与本机进度合并结果。
    /// </summary>
    public readonly struct ProgressMergeResult
    {
        private readonly int[] _mergedUnlockedStyles;

        public ProgressMergeResult(
            int mergedTalentPoints,
            int[] mergedUnlockedStyles,
            int mergedLastStyleId,
            bool shouldSaveToServer,
            bool shouldMarkMigrated)
        {
            MergedTalentPoints = Math.Max(0, mergedTalentPoints);
            _mergedUnlockedStyles = mergedUnlockedStyles ?? new[] { OnlineProgressMerger.DefaultStyleId };
            MergedLastStyleId = mergedLastStyleId > 0 ? mergedLastStyleId : OnlineProgressMerger.DefaultStyleId;
            ShouldSaveToServer = shouldSaveToServer;
            ShouldMarkMigrated = shouldMarkMigrated;
        }

        public int MergedTalentPoints { get; }
        public IReadOnlyList<int> MergedUnlockedStyles => Array.AsReadOnly(_mergedUnlockedStyles);
        public int MergedLastStyleId { get; }
        public bool ShouldSaveToServer { get; }
        public bool ShouldMarkMigrated { get; }
    }

    /// <summary>
    /// 在线进度合并与客户端可写字段回写工具。
    /// 服务端权威字段（Gold/Exp/BestScore/TotalKills/TotalGames/HighestClearedDungeon）保持服务端值不变；
    /// 客户端可写字段（TalentPoints/UnlockedStyles/LastStyleId）在线模式以服务器为准，首次登录执行一次性合并。
    /// </summary>
    public static class OnlineProgressMerger
    {
        public const int DefaultStyleId = 1;

        public static ProgressMergeResult Merge(
            PlayerProgressState serverProgress,
            LocalProgressSnapshot localSnapshot)
        {
            var server = serverProgress ?? PlayerProgressState.Empty;
            var serverPoints = Math.Max(0, server.TalentPoints);
            var serverStyles = LocalProgressSnapshot.NormalizeStyles(server.UnlockedStyles);

            int mergedPoints;
            int[] mergedStyles;
            bool shouldMarkMigrated;

            if (!localSnapshot.HasMigrated)
            {
                mergedPoints = Math.Max(serverPoints, localSnapshot.AvailableTalentPoints);
                var styleSet = new SortedSet<int>(serverStyles);
                var localStyles = localSnapshot.UnlockedStyles;
                for (var i = 0; i < localStyles.Count; i++)
                {
                    if (localStyles[i] > 0)
                    {
                        styleSet.Add(localStyles[i]);
                    }
                }

                if (styleSet.Count == 0)
                {
                    styleSet.Add(DefaultStyleId);
                }

                mergedStyles = new int[styleSet.Count];
                styleSet.CopyTo(mergedStyles);
                shouldMarkMigrated = true;
            }
            else
            {
                mergedPoints = serverPoints;
                mergedStyles = serverStyles.Length > 0
                    ? serverStyles
                    : new[] { DefaultStyleId };
                shouldMarkMigrated = false;
            }

            var mergedLastStyleId = ResolveLastStyleId(server.LastStyleId, localSnapshot.LastStyleId, mergedStyles);
            var shouldSaveToServer =
                mergedPoints != server.TalentPoints ||
                mergedLastStyleId != server.LastStyleId ||
                !StylesEqual(serverStyles, mergedStyles);

            return new ProgressMergeResult(
                mergedPoints,
                mergedStyles,
                mergedLastStyleId,
                shouldSaveToServer,
                shouldMarkMigrated);
        }

        public static PlayerArchive BuildClientArchiveUpdate(
            PlayerArchive serverBaseArchive,
            int talentPoints,
            IReadOnlyList<int> unlockedStyles,
            int lastStyleId)
        {
            var updated = serverBaseArchive != null
                ? serverBaseArchive.Clone()
                : new PlayerArchive();
            // 首次同步也必须生成可识别的存档，不要把空快照的版本 0 写回服务器。
            if (updated.SchemaVersion == 0) updated.SchemaVersion = 1;

            var normalizedStyles = LocalProgressSnapshot.NormalizeStyles(unlockedStyles);
            if (normalizedStyles.Length == 0)
            {
                normalizedStyles = new[] { DefaultStyleId };
            }

            updated.TalentPoints = Math.Max(0, talentPoints);
            updated.UnlockedStyles.Clear();
            updated.UnlockedStyles.Add(normalizedStyles);
            updated.LastStyleId = ResolveLastStyleId(lastStyleId, updated.LastStyleId, normalizedStyles);
            return updated;
        }

        private static int ResolveLastStyleId(int primaryStyleId, int fallbackStyleId, int[] unlockedStyles)
        {
            if (primaryStyleId > 0 && Array.IndexOf(unlockedStyles, primaryStyleId) >= 0)
            {
                return primaryStyleId;
            }

            if (fallbackStyleId > 0 && Array.IndexOf(unlockedStyles, fallbackStyleId) >= 0)
            {
                return fallbackStyleId;
            }

            return unlockedStyles.Length > 0 ? unlockedStyles[0] : DefaultStyleId;
        }

        private static bool StylesEqual(int[] left, int[] right)
        {
            if (left.Length != right.Length)
            {
                return false;
            }

            for (var i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
