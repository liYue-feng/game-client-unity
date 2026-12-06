using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Gameplay.Onboarding;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格新手引导统一展示层（战斗与局外共用）：
/// - 宣纸撕边 + 淡墨描边提示纸条，文字使用 CombatUiFontProvider 的 Calligraphy 角色（20px >= 18px）；
/// - 左侧师父头像位：优先加载 Resources/Onboarding/mentor-{neutral|approve|warn}，缺图时以朱砂方印「师」占位；
/// - 毛笔不闭合墨圈指向目标控件（轻微呼吸缩放，无射线拦截），目标不存在时仅显示纸条不报错；
/// - 战斗中严格避让 spec-1to1.md 第 2 节的头像、血气条、波次卷轴、主角、摇杆与技能键，且不暂停战斗。
/// </summary>
public sealed class OnboardingOverlayView : MonoBehaviour
{
    public const string MentorNeutralResource = "Onboarding/mentor-neutral";
    public const string MentorApproveResource = "Onboarding/mentor-approve";
    public const string MentorWarnResource = "Onboarding/mentor-warn";

    private const float StripWidth = 368f;
    private const float StripHeightNormal = 72f;
    private const float StripHeightWithSub = 94f;
    private const float FadeDurationSeconds = 0.20f;
    private const float SafeMargin = 16f;
    private const float HintLeftPadding = 72f;
    private const float HintRightPadding = 22f;

    private enum MentorMood
    {
        Neutral = 0,
        Approve = 1,
        Warn = 2
    }

    private string _canvasName = "OnboardingCanvas";
    private int _sortingOrder = 160;
    private bool _isBattleView;
    private bool _built;

    private OnboardingHost _host;
    private OnboardingDirector _director;
    private bool _subscribed;

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private CanvasGroup _rootGroup;
    private RectTransform _stripRect;
    private GameObject _stripObj;
    private RawImage _paperImage;
    private RectTransform _avatarRect;
    private Image _avatarImage;
    private Text _avatarSealGlyph;
    private Text _speakerText;
    private Text _hintText;
    private Text _subInfoText;
    private Button _skipButton;

    private GameObject _keycapsObj;
    private RectTransform _keycapsRect;
    private readonly List<GameObject> _keycapItems = new List<GameObject>();

    private RectTransform _pointerRingRect;
    private RawImage _pointerRingImage;
    private RectTransform _secondaryRingRect;
    private RawImage _secondaryRingImage;
    private RectTransform _eliteMarkerRect;

    private Texture2D _paperTex;
    private Texture2D _keycapTex;
    private Texture2D _ringTex;
    private Texture2D _warnRingTex;
    private Texture2D _wideRingTex;
    private Texture2D _warnWideRingTex;
    private Sprite _sealNeutralSprite;
    private Sprite _sealApproveSprite;
    private Sprite _sealWarnSprite;

    private Sprite _mentorNeutralSprite;
    private Sprite _mentorApproveSprite;
    private Sprite _mentorWarnSprite;
    private bool _mentorSpritesLoaded;

    private OnboardingStep _activeStep;
    private bool _visibleTarget;
    private float _currentAlpha;
    private InputScheme _lastScheme = InputScheme.Keyboard;
    private bool _lastLingering;
    private string _lastStyleSubText = string.Empty;
    private bool _lastSpecialReady;
    private float _targetRefreshTimer;
    private RectTransform _resolvedTarget;
    private RectTransform _resolvedSecondaryTarget;

    public Canvas Canvas => _canvas;
    public bool UsesPlaceholderMentorSeal => !HasFormalMentorPortrait();
    public bool IsPresented => _visibleTarget && _stripObj != null && _stripObj.activeInHierarchy && _currentAlpha > 0.05f;

    /// <summary>配置展示层模式与画布名称（战斗侧沿用 TutorialCanvas 以兼容既有测试）。</summary>
    public void Configure(string canvasName, int sortingOrder, bool isBattleView)
    {
        _canvasName = string.IsNullOrEmpty(canvasName) ? "OnboardingCanvas" : canvasName;
        _sortingOrder = sortingOrder;
        _isBattleView = isBattleView;
        EnsureBuilt();
        BindDirector();
        RefreshAll(forceRebuildKeycaps: true);
    }

    /// <summary>用于自动化截图：立刻完成淡入并强制刷新目标指向与布局。</summary>
    public void SnapVisibleForCapture()
    {
        EnsureBuilt();
        BindDirector();
        RefreshAll(forceRebuildKeycaps: true);
        if (_visibleTarget && _rootGroup != null)
        {
            _currentAlpha = 1f;
            _rootGroup.alpha = 1f;
        }

        UpdateEliteMarkerProjection();
        UpdatePointerRingGeometry();
        Canvas.ForceUpdateCanvases();
    }

    private void Start()
    {
        EnsureBuilt();
        BindDirector();
        RefreshAll(forceRebuildKeycaps: true);
    }

    private void OnDestroy()
    {
        UnbindDirector();
        DestroyOwnedResources();
    }

    private void Update()
    {
        if (!_built)
        {
            return;
        }

        if (_host == null || _director == null)
        {
            BindDirector();
            RefreshAll(forceRebuildKeycaps: true);
        }

        // 仅当展示层与当前场景上下文匹配时工作，避免局外与战斗双份重叠显示。
        if (!MatchesActiveSceneContext())
        {
            SetHiddenImmediate();
            return;
        }

        var scheme = InkTouchControls.PreferTouchHints ? InputScheme.Touch : InputScheme.Keyboard;
        bool lingering = _director != null && _director.IsTutorialLingering;
        if (scheme != _lastScheme || lingering != _lastLingering)
        {
            RefreshAll(forceRebuildKeycaps: scheme != _lastScheme);
        }

        if (_visibleTarget && _activeStep != null)
        {
            if (_activeStep.Id == OnboardingStepId.FirstStyleSwitch)
            {
                RefreshStyleSwitchDynamicState();
            }

            // 定期重查目标控件，适应页面动态构建、精英刷新或分辨率切换。
            _targetRefreshTimer -= Time.unscaledDeltaTime;
            if (_targetRefreshTimer <= 0f || _resolvedTarget == null)
            {
                _targetRefreshTimer = 0.15f;
                RebindTargetControls();
                ApplyStripPlacement();
            }

            UpdateEliteMarkerProjection();
            UpdatePointerRingGeometry();
            AnimateBreathing();
        }

        UpdateFade(Time.unscaledDeltaTime);

        if (_visibleTarget && _activeStep != null && _currentAlpha > 0.05f && CanTickVisibleTimer())
        {
            _director.TickVisibleHint(Time.unscaledDeltaTime);
        }
    }

    private bool MatchesActiveSceneContext()
    {
        if (_host == null)
        {
            return false;
        }

        return _isBattleView ? _host.InBattle : !_host.InBattle;
    }

    private bool CanTickVisibleTimer()
    {
        if (_host == null || _activeStep == null)
        {
            return false;
        }

        if (_activeStep.Id == OnboardingStepId.ChapterCleared && !_host.StageSelectMapReady)
        {
            return false;
        }

        return true;
    }

    private void BindDirector()
    {
        if (_subscribed && _host != null && _director != null)
        {
            return;
        }

        _host = OnboardingHost.Instance;
        _director = _host.Director;
        _director.HintChanged += HandleHintChanged;
        _host.TargetContextChanged += HandleTargetContextChanged;
        _subscribed = true;
    }

    private void UnbindDirector()
    {
        if (!_subscribed)
        {
            return;
        }

        if (_director != null)
        {
            _director.HintChanged -= HandleHintChanged;
        }

        if (_host != null)
        {
            _host.TargetContextChanged -= HandleTargetContextChanged;
        }

        _subscribed = false;
    }

    private void HandleHintChanged(OnboardingStep _)
    {
        RefreshAll(forceRebuildKeycaps: true);
    }

    private void HandleTargetContextChanged()
    {
        RefreshAll(forceRebuildKeycaps: false);
    }

    public void RefreshAll(bool forceRebuildKeycaps = false)
    {
        if (!_built || _director == null || _host == null)
        {
            return;
        }

        if (!MatchesActiveSceneContext() || _host.IsAutomated)
        {
            SetHiddenImmediate();
            return;
        }

        var step = _director.CurrentHint;
        bool stepChanged = !ReferenceEquals(step, _activeStep);
        _activeStep = step;

        if (step == null)
        {
            _visibleTarget = false;
            _resolvedTarget = null;
            _resolvedSecondaryTarget = null;
            if (_pointerRingRect != null) _pointerRingRect.gameObject.SetActive(false);
            if (_secondaryRingRect != null) _secondaryRingRect.gameObject.SetActive(false);
            if (_keycapsObj != null) _keycapsObj.SetActive(false);
            return;
        }

        _visibleTarget = true;
        if (!_stripObj.activeSelf)
        {
            _stripObj.SetActive(true);
        }

        _lastScheme = InkTouchControls.PreferTouchHints ? InputScheme.Touch : InputScheme.Keyboard;
        _lastLingering = _director.IsTutorialLingering;

        string baseText = step.TextFor(_lastScheme);
        _hintText.text = _lastLingering ? baseText + "  已成" : baseText;
        CombatUiFontProvider.ApplyRole(_hintText, UiFontRole.Calligraphy);

        MentorMood mood = ResolveMood(step, _lastLingering);
        ApplyMentorAvatar(mood);

        bool showSub = step.Id == OnboardingStepId.FirstStyleSwitch;
        _subInfoText.gameObject.SetActive(showSub);
        if (showSub)
        {
            RefreshStyleSwitchDynamicState();
        }
        UpdateStripSize(showSub);

        if (forceRebuildKeycaps || stepChanged)
        {
            RebuildKeycaps(step, _lastScheme);
        }

        RebindTargetControls();
        ApplyStripPlacement();
        UpdateEliteMarkerProjection();
        UpdatePointerRingGeometry();
    }

    private void SetHiddenImmediate()
    {
        _visibleTarget = false;
        _activeStep = null;
        _currentAlpha = 0f;
        if (_rootGroup != null) _rootGroup.alpha = 0f;
        if (_stripObj != null && _stripObj.activeSelf) _stripObj.SetActive(false);
        if (_keycapsObj != null && _keycapsObj.activeSelf) _keycapsObj.SetActive(false);
        if (_pointerRingRect != null && _pointerRingRect.gameObject.activeSelf) _pointerRingRect.gameObject.SetActive(false);
        if (_secondaryRingRect != null && _secondaryRingRect.gameObject.activeSelf) _secondaryRingRect.gameObject.SetActive(false);
    }

    private void UpdateFade(float unscaledDeltaTime)
    {
        if (_rootGroup == null)
        {
            return;
        }

        float target = _visibleTarget ? 1f : 0f;
        if (Mathf.Approximately(_currentAlpha, target))
        {
            if (!_visibleTarget && _stripObj != null && _stripObj.activeSelf)
            {
                _stripObj.SetActive(false);
            }
            return;
        }

        float step = Mathf.Max(0.001f, unscaledDeltaTime) / FadeDurationSeconds;
        _currentAlpha = Mathf.MoveTowards(_currentAlpha, target, step);
        _rootGroup.alpha = _currentAlpha;
        if (!_visibleTarget && _currentAlpha <= 0.001f && _stripObj != null)
        {
            _stripObj.SetActive(false);
        }
    }

    private void AnimateBreathing()
    {
        float t = Time.unscaledTime;
        float ringScale = 1f + 0.055f * Mathf.Sin(t * 3.0f);
        float ringAlpha = 0.82f + 0.14f * (0.5f + 0.5f * Mathf.Sin(t * 3.0f));

        if (_pointerRingRect != null && _pointerRingRect.gameObject.activeSelf)
        {
            _pointerRingRect.localScale = new Vector3(ringScale, ringScale, 1f);
            if (_pointerRingImage != null)
            {
                var c = _pointerRingImage.color;
                c.a = ringAlpha;
                _pointerRingImage.color = c;
            }
        }

        if (_secondaryRingRect != null && _secondaryRingRect.gameObject.activeSelf)
        {
            float s2 = 1f + 0.045f * Mathf.Sin(t * 3.0f + 1.2f);
            _secondaryRingRect.localScale = new Vector3(s2, s2, 1f);
            if (_secondaryRingImage != null)
            {
                var c = _secondaryRingImage.color;
                c.a = ringAlpha * 0.85f;
                _secondaryRingImage.color = c;
            }
        }

        if (_avatarRect != null && _activeStep != null && ResolveMood(_activeStep, _lastLingering) == MentorMood.Warn)
        {
            float pulse = 1f + 0.04f * Mathf.Sin(t * 4.2f);
            _avatarRect.localScale = new Vector3(pulse, pulse, 1f);
        }
        else if (_avatarRect != null)
        {
            _avatarRect.localScale = Vector3.one;
        }
    }

    private static MentorMood ResolveMood(OnboardingStep step, bool lingering)
    {
        if (lingering)
        {
            return MentorMood.Approve;
        }

        if (step == null)
        {
            return MentorMood.Neutral;
        }

        if (step.Id == OnboardingStepId.FirstElite
            || step.Id == OnboardingStepId.FirstBoss
            || step.Id == OnboardingStepId.LowHealth)
        {
            return MentorMood.Warn;
        }

        return MentorMood.Neutral;
    }

    private void RefreshStyleSwitchDynamicState()
    {
        var styles = StyleManager.ExistingInstance;
        var data = styles != null ? styles.CurrentStyleData : StyleDatabase.GetStyle(CombatStyleID.Blade);
        int current = styles != null ? styles.SpecialResource : 0;
        int max = data != null ? Mathf.Max(1, data.specialResourceMax) : 100;
        string resName = data != null ? data.specialResourceName : "怒气";
        bool ready = current >= max;
        string text = ready
            ? $"专精：{resName} {current}/{max}（绝招已满）"
            : $"专精：{resName} {current}/{max}";

        if (!string.Equals(text, _lastStyleSubText, StringComparison.Ordinal))
        {
            _lastStyleSubText = text;
            _subInfoText.text = text;
            _subInfoText.color = ready ? (Color)InkArtColors.Cinnabar : (Color)InkArtColors.Mid;
            if (_stripRect != null)
            {
                UpdateStripSize(showSub: true);
                ApplyStripPlacement();
            }
        }

        if (ready != _lastSpecialReady && _lastScheme == InputScheme.Keyboard)
        {
            _lastSpecialReady = ready;
            RebuildKeycaps(_activeStep, _lastScheme);
        }
    }

    private void RebuildKeycaps(OnboardingStep step, InputScheme scheme)
    {
        for (int i = 0; i < _keycapItems.Count; i++)
        {
            if (_keycapItems[i] != null)
            {
                Destroy(_keycapItems[i]);
            }
        }
        _keycapItems.Clear();

        if (step == null || scheme == InputScheme.Touch || !_isBattleView)
        {
            if (_keycapsObj != null) _keycapsObj.SetActive(false);
            return;
        }

        var items = GetKeycapsForStep(step.Id);
        if (items == null || items.Length == 0)
        {
            _keycapsObj.SetActive(false);
            return;
        }

        _keycapsObj.SetActive(true);
        for (int i = 0; i < items.Length; i++)
        {
            var spec = items[i];
            var cap = CreateKeycapChip(_keycapsObj.transform, spec.KeyText, spec.Caption, spec.Bright);
            _keycapItems.Add(cap);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(_keycapsRect);
    }

    private struct KeycapSpec
    {
        public string KeyText;
        public string Caption;
        public bool Bright;
    }

    private KeycapSpec[] GetKeycapsForStep(OnboardingStepId id)
    {
        switch (id)
        {
            case OnboardingStepId.Move:
                return new[]
                {
                    new KeycapSpec { KeyText = "A / D", Caption = "左右移动", Bright = true },
                    new KeycapSpec { KeyText = "← / →", Caption = "方向键", Bright = true }
                };
            case OnboardingStepId.Attack:
                return new[] { new KeycapSpec { KeyText = "J", Caption = "出剑", Bright = true } };
            case OnboardingStepId.Dash:
                return new[] { new KeycapSpec { KeyText = "L", Caption = "闪身", Bright = true } };
            case OnboardingStepId.Parry:
                return new[] { new KeycapSpec { KeyText = "K", Caption = "弹反", Bright = true } };
            case OnboardingStepId.FirstStyleSwitch:
                bool ready = IsSpecialReady();
                return new[]
                {
                    new KeycapSpec { KeyText = "1-5", Caption = "换流派", Bright = true },
                    new KeycapSpec { KeyText = "U", Caption = ready ? "绝招就绪" : "蓄足绝招", Bright = ready }
                };
            case OnboardingStepId.FirstElite:
            case OnboardingStepId.FirstBoss:
                return new[] { new KeycapSpec { KeyText = "L", Caption = "闪身避锋", Bright = true } };
            case OnboardingStepId.LowHealth:
                return new[]
                {
                    new KeycapSpec { KeyText = "L", Caption = "闪身", Bright = true },
                    new KeycapSpec { KeyText = "K", Caption = "弹反", Bright = true }
                };
            default:
                return null;
        }
    }

    private static bool IsSpecialReady()
    {
        var styles = StyleManager.ExistingInstance;
        if (styles == null || styles.CurrentStyleData == null)
        {
            return false;
        }

        return styles.SpecialResource >= styles.CurrentStyleData.specialResourceMax;
    }

    private GameObject CreateKeycapChip(Transform parent, string keyLabel, string caption, bool bright)
    {
        var row = new GameObject("Keycap_" + keyLabel);
        row.transform.SetParent(parent, false);
        var rowRt = row.AddComponent<RectTransform>();
        var hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var box = new GameObject("KeyBox");
        box.transform.SetParent(row.transform, false);
        var boxImg = box.AddComponent<RawImage>();
        boxImg.texture = _keycapTex;
        boxImg.color = bright
            ? Color.white
            : new Color(0.86f, 0.83f, 0.78f, 0.72f);
        boxImg.raycastTarget = false;
        var boxLe = box.AddComponent<LayoutElement>();
        boxLe.minWidth = Mathf.Max(32f, keyLabel.Length * 11f + 16f);
        boxLe.preferredWidth = boxLe.minWidth;
        boxLe.minHeight = 28f;
        boxLe.preferredHeight = 28f;

        var keyTxtObj = new GameObject("KeyText");
        keyTxtObj.transform.SetParent(box.transform, false);
        var keyTxtRt = keyTxtObj.AddComponent<RectTransform>();
        keyTxtRt.anchorMin = Vector2.zero;
        keyTxtRt.anchorMax = Vector2.one;
        keyTxtRt.offsetMin = new Vector2(4f, 0f);
        keyTxtRt.offsetMax = new Vector2(-4f, 0f);
        var keyTxt = keyTxtObj.AddComponent<Text>();
        keyTxt.text = keyLabel;
        keyTxt.fontSize = 16;
        keyTxt.alignment = TextAnchor.MiddleCenter;
        keyTxt.color = bright ? (Color)InkArtColors.Sumi : (Color)InkArtColors.Pale;
        keyTxt.raycastTarget = false;
        keyTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(keyTxt, UiFontRole.BodyBold);

        if (!string.IsNullOrEmpty(caption))
        {
            var capObj = new GameObject("KeyCaption");
            capObj.transform.SetParent(row.transform, false);
            var capTxt = capObj.AddComponent<Text>();
            capTxt.text = caption;
            capTxt.fontSize = 16;
            capTxt.alignment = TextAnchor.MiddleLeft;
            capTxt.color = bright ? (Color)InkArtColors.Dense : (Color)InkArtColors.Pale;
            capTxt.raycastTarget = false;
            capTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            CombatUiFontProvider.ApplyRole(capTxt, UiFontRole.Body);
            var capLe = capObj.AddComponent<LayoutElement>();
            capLe.minHeight = 28f;
            capLe.preferredHeight = 28f;
        }

        return row;
    }

    private void RebindTargetControls()
    {
        _resolvedTarget = null;
        _resolvedSecondaryTarget = null;

        if (_activeStep == null)
        {
            return;
        }

        string targetKey = _activeStep.TargetControl;
        switch (targetKey)
        {
            case "MoveControl":
                _resolvedTarget = _lastScheme == InputScheme.Touch
                    ? FindActiveRect("JoystickOrigin")
                    : (_keycapsObj != null && _keycapsObj.activeInHierarchy ? _keycapsRect : null);
                break;
            case "AttackControl":
                _resolvedTarget = _lastScheme == InputScheme.Touch
                    ? FindActiveRect("BtnSkillSlash")
                    : (_keycapsObj != null && _keycapsObj.activeInHierarchy ? _keycapsRect : null);
                break;
            case "DashControl":
                _resolvedTarget = _lastScheme == InputScheme.Touch
                    ? FindActiveRect("BtnSkillDash")
                    : (_keycapsObj != null && _keycapsObj.activeInHierarchy ? _keycapsRect : null);
                break;
            case "ParryControl":
                _resolvedTarget = _lastScheme == InputScheme.Touch
                    ? null
                    : (_keycapsObj != null && _keycapsObj.activeInHierarchy ? _keycapsRect : null);
                break;
            case "UpgradeChoice":
                _resolvedTarget = FindActiveRect("OptionContainer");
                break;
            case "StyleSwitch":
                _resolvedTarget = FindCurrentStyleSealRect() ?? FindActiveRect("StyleSealBar");
                _resolvedSecondaryTarget = FindActiveRect("BtnSkillSwirl");
                break;
            case "EliteHealth":
                _resolvedTarget = _eliteMarkerRect;
                break;
            case "BossHealth":
                _resolvedTarget = FindActiveRect("BossHPBar");
                break;
            case "PlayerHealth":
                _resolvedTarget = FindActiveRect("HPBar");
                break;
            case "StartBattle":
                _resolvedTarget = FindActiveRect("BtnStart");
                break;
            case "TalentButton":
                _resolvedTarget = FindActiveRect("BtnTalent");
                break;
            case "AchievementButton":
                _resolvedTarget = FindActiveRect("BtnAchievement");
                break;
            case "TalentNode":
                _resolvedTarget = ResolveTalentTreeTarget();
                break;
            case "StyleButton":
                _resolvedTarget = ResolveStyleTarget();
                break;
            case "ChapterUnlocks":
                _resolvedTarget = ResolveChapterTarget();
                break;
            case "EndlessEntry":
                _resolvedTarget = FindActiveRect("BtnEndless");
                break;
            default:
                _resolvedTarget = FindActiveRect(targetKey);
                break;
        }
    }

    private RectTransform FindCurrentStyleSealRect()
    {
        var bar = FindActiveRect("StyleSealBar");
        if (bar == null)
        {
            return null;
        }

        var styles = StyleManager.ExistingInstance;
        if (styles != null)
        {
            string[] names = { "Seal刃", "Seal印", "Seal毒", "Seal血", "Seal剑" };
            int idx = Mathf.Clamp((int)styles.CurrentStyleID - 1, 0, names.Length - 1);
            var seal = bar.Find(names[idx]) as RectTransform;
            if (seal != null && seal.gameObject.activeInHierarchy)
            {
                return seal;
            }
        }

        return bar;
    }

    private RectTransform ResolveTalentTreeTarget()
    {
        var ui = FindObjectOfType<TalentTreeUI>();
        var mgr = TalentManager.Instance;
        if (ui != null && mgr != null)
        {
            string selectedId = ui.SelectedTalentId;
            if (!string.IsNullOrEmpty(selectedId))
            {
                var selNode = mgr.AllTalents.Find(t => t.id == selectedId);
                if (selNode != null && !selNode.IsMaxLevel && mgr.CanUnlock(selNode.id) && mgr.AvailablePoints >= selNode.costPerLevel)
                {
                    var learnBtn = FindActiveRect("BtnLearnTalent");
                    if (learnBtn != null)
                    {
                        return learnBtn;
                    }
                }
            }

            var affordable = OnboardingHost.FindFirstAffordableUnlockableTalent();
            if (affordable != null)
            {
                return FindActiveRect("TalentNode_" + affordable.id);
            }
        }

        return FindActiveRect("BtnLearnTalent");
    }

    private RectTransform ResolveStyleTarget()
    {
        if (_host != null && _host.CurrentMenuScreen == OnboardingCatalog.StylesScreen)
        {
            var targetStyle = _host.NewlyUnlockedStyle;
            if (!targetStyle.HasValue)
            {
                var all = StyleDatabase.AllStyles;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].styleID != CombatStyleID.Blade && StyleUnlockStore.IsUnlocked(all[i].styleID))
                    {
                        targetStyle = all[i].styleID;
                        break;
                    }
                }
            }

            if (targetStyle.HasValue)
            {
                var card = FindActiveRect("StyleCard_" + targetStyle.Value);
                if (card != null)
                {
                    return card;
                }
            }
        }

        return FindActiveRect("BtnStyles");
    }

    private RectTransform ResolveChapterTarget()
    {
        if (_host != null && _host.CurrentMenuScreen == OnboardingCatalog.StageSelectScreen)
        {
            if (_host.ViewedChapter >= 2)
            {
                return FindActiveRect("ChapterTitleScroll");
            }

            return FindActiveRect("BtnNextChapter");
        }

        return FindActiveRect("BtnStageSelect");
    }

    private void UpdateStripSize(bool showSub)
    {
        if (_stripRect == null)
        {
            return;
        }

        float cw = _canvasRect != null && _canvasRect.rect.width > 1f
            ? _canvasRect.rect.width
            : InkUiLayout.ReferenceWidth;
        float textWidth = _hintText != null ? _hintText.preferredWidth : 0f;
        if (showSub && _subInfoText != null)
        {
            textWidth = Mathf.Max(textWidth, _subInfoText.preferredWidth);
        }

        float maxWidth = Mathf.Max(StripWidth, cw - SafeMargin * 2f);
        float width = Mathf.Clamp(
            Mathf.Ceil(Mathf.Max(StripWidth, HintLeftPadding + textWidth + HintRightPadding)),
            StripWidth,
            maxWidth);
        _stripRect.sizeDelta = new Vector2(width, showSub ? StripHeightWithSub : StripHeightNormal);
    }

    private void ApplyStripPlacement()
    {
        if (_stripRect == null || _canvasRect == null || _activeStep == null)
        {
            return;
        }

        float cw = _canvasRect.rect.width > 1f ? _canvasRect.rect.width : InkUiLayout.ReferenceWidth;
        float ch = _canvasRect.rect.height > 1f ? _canvasRect.rect.height : InkUiLayout.ReferenceHeight;
        Vector2 size = _stripRect.sizeDelta;

        // 统一使用左上锚点定位（单位：Canvas 逻辑像素，y 为负值向下）
        _stripRect.anchorMin = new Vector2(0f, 1f);
        _stripRect.anchorMax = new Vector2(0f, 1f);
        _stripRect.pivot = new Vector2(0f, 1f);

        Vector2 topLeftPos;
        if (_activeStep.Id == OnboardingStepId.FirstUpgrade)
        {
            // 升级三选一：位于弹窗标题下方与卡片容器上方之间（水平居中）
            topLeftPos = new Vector2((cw - size.x) * 0.5f, 84f);
        }
        else if (_activeStep.Id == OnboardingStepId.FirstBoss)
        {
            // 墨兽登场：右上安全位，紧贴 Boss 血条右下方，避开 Boss 血条、暂停印章与主角，并留出 >= 24px(1080p) 右边距
            topLeftPos = new Vector2(cw - size.x - SafeMargin, 138f);
        }
        else if (_activeStep.Id == OnboardingStepId.FirstStyleSwitch)
        {
            // 换流派：避开左侧流派印章列及右侧「毒液 XX」浮标
            topLeftPos = new Vector2(148f, 88f);
        }
        else if (_activeStep.Id == OnboardingStepId.LowHealth)
        {
            // 低血量：若场上同时存在 Boss 血条则移至其下方左侧，避免压住 Boss 血条
            bool bossBarVisible = FindActiveRect("BossHPBar") != null;
            topLeftPos = bossBarVisible ? new Vector2(128f, 144f) : new Vector2(80f, 84f);
        }
        else if (_isBattleView)
        {
            // 战斗常规位：严格避让 spec-1to1 第 2 节全部元素
            // 左上血气条 y<=78，左侧流派印章 x<=60，主角发髻 y>=215，左下摇杆 y>=368，右下技能 x>=787
            topLeftPos = new Vector2(80f, 84f);
        }
        else
        {
            topLeftPos = ComputeMetaStripPosition(cw, ch, size);
        }

        // 严格钳制在画布安全区，杜绝裁切与越界
        float minX = SafeMargin;
        float maxX = Mathf.Max(SafeMargin, cw - SafeMargin - size.x);
        float minY = SafeMargin;
        float maxY = Mathf.Max(SafeMargin, ch - SafeMargin - size.y);
        topLeftPos.x = Mathf.Clamp(topLeftPos.x, minX, maxX);
        topLeftPos.y = Mathf.Clamp(topLeftPos.y, minY, maxY);

        _stripRect.anchoredPosition = new Vector2(Mathf.Round(topLeftPos.x), -Mathf.Round(topLeftPos.y));

        if (_keycapsRect != null)
        {
            _keycapsRect.anchorMin = new Vector2(0f, 1f);
            _keycapsRect.anchorMax = new Vector2(0f, 1f);
            _keycapsRect.pivot = new Vector2(0f, 1f);
            _keycapsRect.anchoredPosition = new Vector2(
                Mathf.Round(topLeftPos.x + 8f),
                -Mathf.Round(topLeftPos.y + size.y + 6f));
        }
    }

    private Vector2 ComputeMetaStripPosition(float cw, float ch, Vector2 size)
    {
        string screen = _host != null ? _host.CurrentMenuScreen : string.Empty;
        if (screen == OnboardingCatalog.TalentTreeScreen)
        {
            // 天赋树：贴在右侧详情竖挂轴外缘左下（或顶部下方留白），不压天赋节点与研习按钮
            if (_resolvedTarget != null && _resolvedTarget.name == "BtnLearnTalent")
            {
                return new Vector2(cw - 316f - size.x - 24f, ch - size.y - 24f);
            }
            return new Vector2(24f, ch - size.y - 16f);
        }

        if (screen == OnboardingCatalog.StylesScreen)
        {
            // 流派页：底部居中偏右或顶部右侧，不遮挡 5 张流派卡和行动按钮
            return new Vector2(24f, ch - size.y - 16f);
        }

        if (screen == OnboardingCatalog.StageSelectScreen)
        {
            if (_host != null && _host.ViewedChapter >= 2)
            {
                return new Vector2((cw - size.x) * 0.5f, 108f);
            }
            return new Vector2(cw - size.x - 24f, 100f);
        }

        // 主菜单：置于中下石坡留白区，完整露出小剑客面部与长剑、红日、标题及右侧全部按钮
        return new Vector2(184f, ch - size.y - 56f);
    }

    private void UpdateEliteMarkerProjection()
    {
        if (_eliteMarkerRect == null)
        {
            return;
        }

        if (_activeStep == null || _activeStep.Id != OnboardingStepId.FirstElite)
        {
            _eliteMarkerRect.gameObject.SetActive(false);
            return;
        }

        var elite = _host != null ? _host.GetPrimaryActiveElite() : null;
        var cam = Camera.main;
        if (elite == null || cam == null || !elite.gameObject.activeInHierarchy || elite.IsDead)
        {
            _eliteMarkerRect.gameObject.SetActive(false);
            return;
        }

        Vector3 worldPos = elite.transform.position + new Vector3(0f, 0.55f, 0f);
        Vector3 vp = cam.WorldToViewportPoint(worldPos);
        bool onScreen = vp.z > 0f && vp.x >= 0.04f && vp.x <= 0.96f && vp.y >= 0.06f && vp.y <= 0.94f;
        if (!onScreen)
        {
            _eliteMarkerRect.gameObject.SetActive(false);
            return;
        }

        Vector3 screenPt = cam.WorldToScreenPoint(worldPos);
        var uiCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPt, uiCam, out var localPt))
        {
            _eliteMarkerRect.gameObject.SetActive(true);
            _eliteMarkerRect.anchoredPosition = localPt;
            _eliteMarkerRect.sizeDelta = new Vector2(72f, 92f);
        }
        else
        {
            _eliteMarkerRect.gameObject.SetActive(false);
        }
    }

    private void UpdatePointerRingGeometry()
    {
        if (_pointerRingRect == null)
        {
            return;
        }

        bool warnRing = _activeStep != null && (ResolveMood(_activeStep, _lastLingering) == MentorMood.Warn
            || _activeStep.Id == OnboardingStepId.MainMenu);

        ApplyRingToTarget(_pointerRingRect, _pointerRingImage, _resolvedTarget, pad: 14f, warnRing);
        ApplyRingToTarget(_secondaryRingRect, _secondaryRingImage, _resolvedSecondaryTarget, pad: 10f, warnRing: false);
    }

    private void ApplyRingToTarget(RectTransform ringRect, RawImage ringImage, RectTransform target, float pad, bool warnRing)
    {
        if (ringRect == null)
        {
            return;
        }

        if (!_visibleTarget || target == null || !target.gameObject.activeInHierarchy
            || !TryGetTargetRectInCanvas(target, out var bounds))
        {
            if (ringRect.gameObject.activeSelf)
            {
                ringRect.gameObject.SetActive(false);
            }
            return;
        }

        // 目标不在屏幕内则不显示指向圈，只留纸条。
        var canvasBounds = _canvasRect.rect;
        if (!bounds.Overlaps(canvasBounds))
        {
            if (ringRect.gameObject.activeSelf)
            {
                ringRect.gameObject.SetActive(false);
            }
            return;
        }

        bool isWide = bounds.width > bounds.height * 1.65f;
        if (ringImage != null)
        {
            if (isWide)
            {
                ringImage.texture = warnRing ? _warnWideRingTex : _wideRingTex;
            }
            else
            {
                ringImage.texture = warnRing ? _warnRingTex : _ringTex;
            }
        }

        float padX = isWide ? pad + 10f : pad;
        float padY = isWide ? pad + 6f : pad;
        float w = Mathf.Clamp(bounds.width + padX * 2f, 44f, canvasBounds.width * 0.92f);
        float h = Mathf.Clamp(bounds.height + padY * 2f, 38f, canvasBounds.height * 0.72f);
        ringRect.anchoredPosition = bounds.center;
        ringRect.sizeDelta = new Vector2(w, h);
        if (!ringRect.gameObject.activeSelf)
        {
            ringRect.gameObject.SetActive(true);
        }
    }

    private bool TryGetTargetRectInCanvas(RectTransform target, out Rect rect)
    {
        rect = default;
        if (target == null || _canvasRect == null)
        {
            return false;
        }

        var corners = new Vector3[4];
        target.GetWorldCorners(corners);

        var targetCanvas = target.GetComponentInParent<Canvas>();
        Camera srcCam = null;
        if (targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            srcCam = targetCanvas.worldCamera != null ? targetCanvas.worldCamera : Camera.main;
        }

        Camera dstCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);

        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(srcCam, corners[i]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPt, dstCam, out var local))
            {
                return false;
            }

            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }

        if (max.x - min.x < 1f || max.y - min.y < 1f)
        {
            return false;
        }

        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    private static RectTransform FindActiveRect(string objectName)
    {
        if (string.IsNullOrEmpty(objectName))
        {
            return null;
        }

        var direct = GameObject.Find(objectName);
        if (direct != null && direct.activeInHierarchy)
        {
            var rt = direct.GetComponent<RectTransform>();
            if (rt != null)
            {
                return rt;
            }
        }

        var allRects = FindObjectsOfType<RectTransform>();
        for (int i = 0; i < allRects.Length; i++)
        {
            var rt = allRects[i];
            if (rt != null && rt.gameObject.activeInHierarchy && string.Equals(rt.name, objectName, StringComparison.Ordinal))
            {
                return rt;
            }
        }

        return null;
    }

    private bool HasFormalMentorPortrait()
    {
        EnsureMentorSpritesLoaded();
        return _mentorNeutralSprite != null || _mentorApproveSprite != null || _mentorWarnSprite != null;
    }

    private void EnsureMentorSpritesLoaded()
    {
        if (_mentorSpritesLoaded)
        {
            return;
        }

        _mentorSpritesLoaded = true;
        _mentorNeutralSprite = Resources.Load<Sprite>(MentorNeutralResource);
        _mentorApproveSprite = Resources.Load<Sprite>(MentorApproveResource);
        _mentorWarnSprite = Resources.Load<Sprite>(MentorWarnResource);
    }

    private void ApplyMentorAvatar(MentorMood mood)
    {
        if (_avatarImage == null || _avatarSealGlyph == null)
        {
            return;
        }

        EnsureMentorSpritesLoaded();
        Sprite portrait = mood == MentorMood.Approve
            ? (_mentorApproveSprite ?? _mentorNeutralSprite)
            : mood == MentorMood.Warn
                ? (_mentorWarnSprite ?? _mentorNeutralSprite)
                : _mentorNeutralSprite;

        if (portrait != null)
        {
            _avatarImage.sprite = portrait;
            _avatarImage.color = Color.white;
            _avatarImage.preserveAspect = true;
            _avatarSealGlyph.gameObject.SetActive(false);
        }
        else
        {
            _avatarImage.sprite = mood == MentorMood.Approve
                ? _sealApproveSprite
                : mood == MentorMood.Warn
                    ? _sealWarnSprite
                    : _sealNeutralSprite;
            _avatarImage.color = Color.white;
            _avatarImage.preserveAspect = true;
            _avatarSealGlyph.gameObject.SetActive(true);
            _avatarSealGlyph.text = "师";
            CombatUiFontProvider.ApplyRole(_avatarSealGlyph, UiFontRole.Calligraphy);
        }
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;

        var canvasObject = new GameObject(_canvasName);
        canvasObject.transform.SetParent(transform, false);
        _canvas = canvasObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = _sortingOrder;
        InkUiLayout.EnsureCanvasScaler(canvasObject);
        canvasObject.AddComponent<GraphicRaycaster>();
        _canvasRect = canvasObject.GetComponent<RectTransform>();

        var containerObj = new GameObject("OnboardingRoot");
        containerObj.transform.SetParent(canvasObject.transform, false);
        var containerRt = containerObj.AddComponent<RectTransform>();
        containerRt.anchorMin = Vector2.zero;
        containerRt.anchorMax = Vector2.one;
        containerRt.offsetMin = Vector2.zero;
        containerRt.offsetMax = Vector2.zero;
        _rootGroup = containerObj.AddComponent<CanvasGroup>();
        _rootGroup.alpha = 0f;
        _rootGroup.blocksRaycasts = true;
        _rootGroup.interactable = true;

        BuildTextures();

        // 精英屏幕投影占位标记（无可视化内容，仅供指向圈追踪）
        var eliteMarkerObj = new GameObject("OnboardingEliteMarker");
        eliteMarkerObj.transform.SetParent(containerObj.transform, false);
        _eliteMarkerRect = eliteMarkerObj.AddComponent<RectTransform>();
        _eliteMarkerRect.anchorMin = new Vector2(0.5f, 0.5f);
        _eliteMarkerRect.anchorMax = new Vector2(0.5f, 0.5f);
        _eliteMarkerRect.pivot = new Vector2(0.5f, 0.5f);
        _eliteMarkerRect.sizeDelta = new Vector2(72f, 92f);
        eliteMarkerObj.SetActive(false);

        // 指向圈（主圈 + 副圈，置于纸条之下，绝不阻挡点击）
        _pointerRingRect = CreatePointerRing(containerObj.transform, "OnboardingPointerRing", _ringTex, out _pointerRingImage);
        _secondaryRingRect = CreatePointerRing(containerObj.transform, "OnboardingSecondaryRing", _ringTex, out _secondaryRingImage);

        // 宣纸撕边提示纸条（沿用 TutorialStrip 名称兼容既有结构）
        _stripObj = new GameObject("TutorialStrip");
        _stripObj.transform.SetParent(containerObj.transform, false);
        _stripRect = _stripObj.AddComponent<RectTransform>();
        _stripRect.anchorMin = new Vector2(0f, 1f);
        _stripRect.anchorMax = new Vector2(0f, 1f);
        _stripRect.pivot = new Vector2(0f, 1f);
        _stripRect.sizeDelta = new Vector2(StripWidth, StripHeightNormal);
        _paperImage = _stripObj.AddComponent<RawImage>();
        _paperImage.texture = _paperTex;
        _paperImage.color = Color.white;
        _paperImage.raycastTarget = false;

        // 左侧师父头像 / 朱砂「师」印章占位（48x48）
        var avatarObj = new GameObject("MentorAvatar");
        avatarObj.transform.SetParent(_stripObj.transform, false);
        _avatarRect = avatarObj.AddComponent<RectTransform>();
        _avatarRect.anchorMin = new Vector2(0f, 0.5f);
        _avatarRect.anchorMax = new Vector2(0f, 0.5f);
        _avatarRect.pivot = new Vector2(0f, 0.5f);
        _avatarRect.anchoredPosition = new Vector2(16f, 0f);
        _avatarRect.sizeDelta = new Vector2(46f, 46f);
        _avatarImage = avatarObj.AddComponent<Image>();
        _avatarImage.sprite = _sealNeutralSprite;
        _avatarImage.raycastTarget = false;

        var sealGlyphObj = new GameObject("MentorSealGlyph");
        sealGlyphObj.transform.SetParent(avatarObj.transform, false);
        var sealGlyphRt = sealGlyphObj.AddComponent<RectTransform>();
        sealGlyphRt.anchorMin = Vector2.zero;
        sealGlyphRt.anchorMax = Vector2.one;
        sealGlyphRt.offsetMin = Vector2.zero;
        sealGlyphRt.offsetMax = Vector2.zero;
        _avatarSealGlyph = sealGlyphObj.AddComponent<Text>();
        _avatarSealGlyph.text = "师";
        _avatarSealGlyph.fontSize = 26;
        _avatarSealGlyph.alignment = TextAnchor.MiddleCenter;
        _avatarSealGlyph.color = InkArtColors.Paper;
        _avatarSealGlyph.raycastTarget = false;
        CombatUiFontProvider.ApplyRole(_avatarSealGlyph, UiFontRole.Calligraphy);

        // 顶部署名「师父」
        var speakerObj = new GameObject("MentorName");
        speakerObj.transform.SetParent(_stripObj.transform, false);
        var speakerRt = speakerObj.AddComponent<RectTransform>();
        speakerRt.anchorMin = new Vector2(0f, 1f);
        speakerRt.anchorMax = new Vector2(0f, 1f);
        speakerRt.pivot = new Vector2(0f, 1f);
        speakerRt.anchoredPosition = new Vector2(72f, -8f);
        speakerRt.sizeDelta = new Vector2(72f, 20f);
        _speakerText = speakerObj.AddComponent<Text>();
        _speakerText.text = "师父";
        _speakerText.fontSize = 16;
        _speakerText.alignment = TextAnchor.MiddleLeft;
        _speakerText.color = InkArtColors.Mid;
        _speakerText.raycastTarget = false;
        CombatUiFontProvider.ApplyRole(_speakerText, UiFontRole.Calligraphy);

        // 右上角「跳过引导」极简水墨按钮（仅此元素可点击）
        var skipObj = new GameObject("BtnSkipOnboardingHint");
        skipObj.transform.SetParent(_stripObj.transform, false);
        var skipRt = skipObj.AddComponent<RectTransform>();
        skipRt.anchorMin = new Vector2(1f, 1f);
        skipRt.anchorMax = new Vector2(1f, 1f);
        skipRt.pivot = new Vector2(1f, 1f);
        skipRt.anchoredPosition = new Vector2(-12f, -6f);
        skipRt.sizeDelta = new Vector2(76f, 24f);
        var skipHit = skipObj.AddComponent<Image>();
        skipHit.color = new Color(0f, 0f, 0f, 0.001f);
        skipHit.raycastTarget = true;
        _skipButton = skipObj.AddComponent<Button>();
        _skipButton.targetGraphic = skipHit;
        _skipButton.transition = Selectable.Transition.None;
        _skipButton.onClick.AddListener(() =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            OnboardingHost.Instance.SkipAll();
        });

        var skipTxtObj = new GameObject("SkipLabel");
        skipTxtObj.transform.SetParent(skipObj.transform, false);
        var skipTxtRt = skipTxtObj.AddComponent<RectTransform>();
        skipTxtRt.anchorMin = Vector2.zero;
        skipTxtRt.anchorMax = Vector2.one;
        skipTxtRt.offsetMin = Vector2.zero;
        skipTxtRt.offsetMax = Vector2.zero;
        var skipTxt = skipTxtObj.AddComponent<Text>();
        skipTxt.text = "跳过引导";
        skipTxt.fontSize = 16;
        skipTxt.alignment = TextAnchor.MiddleRight;
        skipTxt.color = InkArtColors.Pale;
        skipTxt.raycastTarget = false;
        CombatUiFontProvider.ApplyRole(skipTxt, UiFontRole.Body);

        // 主对白正文（毛笔字体 20px >= 18px，命名为 Hint 以兼容测试查找）
        var hintObj = new GameObject("Hint");
        hintObj.transform.SetParent(_stripObj.transform, false);
        var hintRt = hintObj.AddComponent<RectTransform>();
        hintRt.anchorMin = new Vector2(0f, 1f);
        hintRt.anchorMax = new Vector2(1f, 1f);
        hintRt.pivot = new Vector2(0f, 1f);
        hintRt.offsetMin = new Vector2(HintLeftPadding, -62f);
        hintRt.offsetMax = new Vector2(-HintRightPadding, -30f);
        _hintText = hintObj.AddComponent<Text>();
        _hintText.text = string.Empty;
        _hintText.fontSize = 20;
        _hintText.alignment = TextAnchor.MiddleLeft;
        _hintText.color = InkArtColors.Sumi;
        _hintText.raycastTarget = false;
        _hintText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _hintText.verticalOverflow = VerticalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(_hintText, UiFontRole.Calligraphy);

        // 副信息行（换流派专属资源实时数值）
        var subObj = new GameObject("StyleResourceLine");
        subObj.transform.SetParent(_stripObj.transform, false);
        var subRt = subObj.AddComponent<RectTransform>();
        subRt.anchorMin = new Vector2(0f, 0f);
        subRt.anchorMax = new Vector2(1f, 0f);
        subRt.pivot = new Vector2(0f, 0f);
        subRt.offsetMin = new Vector2(HintLeftPadding, 8f);
        subRt.offsetMax = new Vector2(-HintRightPadding, 34f);
        _subInfoText = subObj.AddComponent<Text>();
        _subInfoText.text = string.Empty;
        _subInfoText.fontSize = 16;
        _subInfoText.alignment = TextAnchor.MiddleLeft;
        _subInfoText.color = InkArtColors.Mid;
        _subInfoText.raycastTarget = false;
        _subInfoText.horizontalOverflow = HorizontalWrapMode.Overflow;
        _subInfoText.verticalOverflow = VerticalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(_subInfoText, UiFontRole.BodyBold);
        subObj.SetActive(false);

        // 独立键盘键帽条 OnboardingKeycaps
        _keycapsObj = new GameObject("OnboardingKeycaps");
        _keycapsObj.transform.SetParent(containerObj.transform, false);
        _keycapsRect = _keycapsObj.AddComponent<RectTransform>();
        _keycapsRect.anchorMin = new Vector2(0f, 1f);
        _keycapsRect.anchorMax = new Vector2(0f, 1f);
        _keycapsRect.pivot = new Vector2(0f, 1f);
        var keyLayout = _keycapsObj.AddComponent<HorizontalLayoutGroup>();
        keyLayout.spacing = 12f;
        keyLayout.padding = new RectOffset(8, 8, 4, 4);
        keyLayout.childAlignment = TextAnchor.MiddleLeft;
        keyLayout.childControlWidth = true;
        keyLayout.childControlHeight = true;
        keyLayout.childForceExpandWidth = false;
        keyLayout.childForceExpandHeight = false;
        var keyFitter = _keycapsObj.AddComponent<ContentSizeFitter>();
        keyFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        keyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var keyBg = _keycapsObj.AddComponent<Image>();
        keyBg.color = new Color(
            InkArtColors.Paper.r / 255f,
            InkArtColors.Paper.g / 255f,
            InkArtColors.Paper.b / 255f,
            0.84f);
        keyBg.raycastTarget = false;
        _keycapsObj.SetActive(false);

        _stripObj.SetActive(false);
    }

    private static RectTransform CreatePointerRing(Transform parent, string name, Texture2D tex, out RawImage img)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(96f, 96f);
        img = go.AddComponent<RawImage>();
        img.texture = tex;
        img.color = Color.white;
        img.raycastTarget = false;
        go.SetActive(false);
        return rt;
    }

    private void BuildTextures()
    {
        _paperTex = CreateTornRicePaperTexture(384, 96);
        _keycapTex = CreateInkKeycapTexture(96, 40);
        _ringTex = CreateOpenInkBrushRingTexture(128, InkArtColors.Dense, accentVermilion: false);
        _warnRingTex = CreateOpenInkBrushRingTexture(128, InkArtColors.Dense, accentVermilion: true);
        _wideRingTex = CreateOpenInkRoundedStrokeTexture(256, 96, InkArtColors.Dense, accentVermilion: false);
        _warnWideRingTex = CreateOpenInkRoundedStrokeTexture(256, 96, InkArtColors.Dense, accentVermilion: true);

        _sealNeutralSprite = InkUiArtFactory.CreateSealSprite(96, ShuiMoPalette.Vermillion);
        _sealApproveSprite = InkUiArtFactory.CreateSealSprite(96, Color.Lerp(ShuiMoPalette.Vermillion, ShuiMoPalette.BurntSienna, 0.22f));
        _sealWarnSprite = InkUiArtFactory.CreateSealSprite(96, new Color32(0xA6, 0x24, 0x1E, 0xFF));
    }

    /// <summary>生成宣纸色 + 毛笔手撕边 + 淡墨枯笔描边的提示纸条纹理（无塑料感、无高光）。</summary>
    private static Texture2D CreateTornRicePaperTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[width * height];

        Color paper = InkArtColors.Paper;
        Color aged = InkArtColors.Aged;
        Color inkPale = InkArtColors.Pale;
        Color inkMid = InkArtColors.Mid;

        for (int y = 0; y < height; y++)
        {
            float ny = y / (float)(height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)(width - 1);

                // 四边有机手撕起伏（毛笔撕边）
                float tearL = 0.014f + 0.009f * Mathf.PerlinNoise(ny * 7.5f + 1.1f, 0.3f) + 0.004f * Mathf.Sin(ny * 19f);
                float tearR = 0.014f + 0.009f * Mathf.PerlinNoise(ny * 7.5f + 5.7f, 2.1f) + 0.004f * Mathf.Cos(ny * 17f);
                float tearB = 0.048f + 0.028f * Mathf.PerlinNoise(nx * 12.0f + 3.4f, 4.2f) + 0.012f * Mathf.Sin(nx * 23f);
                float tearT = 0.048f + 0.028f * Mathf.PerlinNoise(nx * 12.0f + 8.9f, 6.8f) + 0.012f * Mathf.Cos(nx * 21f);

                float dL = (nx - tearL) * width;
                float dR = (1f - tearR - nx) * width;
                float dB = (ny - tearB) * height;
                float dT = (1f - tearT - ny) * height;
                float distToEdge = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dB, dT));

                if (distToEdge <= 0f)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float edgeAlpha = Mathf.Clamp01(distToEdge / 1.8f);
                // 宣纸细微纤维层次
                float fiber = Mathf.PerlinNoise(nx * 26f + 2.3f, ny * 10f + 4.1f);
                float warmTint = (fiber - 0.5f) * 0.24f + (ny > 0.78f ? 0.14f : 0f);
                Color col = Color.Lerp(paper, aged, Mathf.Clamp01(0.18f + warmTint));

                // 淡墨描边（带提按与飞白）
                float strokeNoise = Mathf.PerlinNoise(nx * 16f + 9.2f, ny * 9.5f + 1.7f);
                float borderCenter = 3.2f + (strokeNoise - 0.5f) * 1.4f;
                float borderHalfWidth = 1.25f + strokeNoise * 0.65f;
                float distToStroke = Mathf.Abs(distToEdge - borderCenter);
                if (distToStroke < borderHalfWidth)
                {
                    float dryBrush = Mathf.PerlinNoise(nx * 44f, ny * 22f);
                    float strokeT = (1f - distToStroke / borderHalfWidth) * Mathf.Clamp01(0.55f + dryBrush * 0.55f);
                    Color strokeCol = Color.Lerp(inkPale, inkMid, dryBrush * 0.55f);
                    col = Color.Lerp(col, strokeCol, strokeT * 0.72f);
                }

                // 纸边轻微做旧墨晕
                if (distToEdge < 2.2f)
                {
                    col = Color.Lerp(col, aged, 0.35f);
                }

                pixels[y * width + x] = new Color32(
                    (byte)Mathf.RoundToInt(col.r * 255f),
                    (byte)Mathf.RoundToInt(col.g * 255f),
                    (byte)Mathf.RoundToInt(col.b * 255f),
                    (byte)Mathf.RoundToInt(edgeAlpha * 246f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>生成旧纸淡墨手绘键帽底图。</summary>
    private static Texture2D CreateInkKeycapTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[width * height];

        Color paper = InkArtColors.Aged;
        Color ink = InkArtColors.Mid;

        for (int y = 0; y < height; y++)
        {
            float ny = y / (float)(height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)(width - 1);
                float jitter = (Mathf.PerlinNoise(nx * 9f + 2f, ny * 9f + 5f) - 0.5f) * 1.6f;
                float d = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y)) + jitter;
                if (d < 1.2f)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float a = Mathf.Clamp01((d - 1.2f) / 1.4f);
                bool isStroke = d < 3.6f;
                Color c = isStroke ? Color.Lerp(paper, ink, 0.72f) : paper;
                pixels[y * width + x] = new Color32(
                    (byte)Mathf.RoundToInt(c.r * 255f),
                    (byte)Mathf.RoundToInt(c.g * 255f),
                    (byte)Mathf.RoundToInt(c.b * 255f),
                    (byte)Mathf.RoundToInt(a * 242f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>生成毛笔画的不闭合墨圈（约 300 度，起笔顿、中段稳、收笔枯笔飞白）。</summary>
    private static Texture2D CreateOpenInkBrushRingTexture(int size, Color32 baseInk, bool accentVermilion)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];

        Color inkCol = baseInk;
        Color cinnabar = InkArtColors.Cinnabar;
        float half = (size - 1) * 0.5f;

        // 开口位于右上方约 28°..86°（留白约 58°）
        const float startDeg = 86f;
        const float sweepDeg = 302f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float angleDeg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (angleDeg < 0f) angleDeg += 360f;

                float along = angleDeg - startDeg;
                if (along < 0f) along += 360f;

                if (along > sweepDeg)
                {
                    pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float progress = along / sweepDeg; // 0 起笔 -> 1 收笔
                // 毛笔手绘轻微不规则半径
                float radWobble = 0.032f * Mathf.Sin(angleDeg * Mathf.Deg2Rad * 3f + 0.7f)
                    + 0.018f * (Mathf.PerlinNoise(dx * 3.5f + 4f, dy * 3.5f + 2f) - 0.5f);
                float targetR = 0.80f + radWobble;

                // 起笔顿粗、中段沉稳、末段提笔渐细
                float widthProfile = progress < 0.08f
                    ? Mathf.Lerp(0.055f, 0.088f, progress / 0.08f)
                    : progress > 0.76f
                        ? Mathf.Lerp(0.072f, 0.022f, (progress - 0.76f) / 0.24f)
                        : 0.076f + 0.014f * Mathf.Sin(progress * Mathf.PI * 3f);

                float dist = Mathf.Abs(r - targetR);
                if (dist >= widthProfile)
                {
                    pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float radialAlpha = Mathf.Clamp01(1f - dist / widthProfile);
                radialAlpha = Mathf.SmoothStep(0f, 1f, radialAlpha);

                // 末段与边缘飞白枯笔质感
                float dryGrain = Mathf.PerlinNoise(dx * 16f + 6.1f, dy * 16f + 3.7f);
                float flyingWhite = progress > 0.65f
                    ? Mathf.Clamp01(1f - (progress - 0.65f) / 0.35f * (1.15f - dryGrain))
                    : Mathf.Clamp01(0.75f + dryGrain * 0.35f);

                // 两端柔化笔锋
                float endTaper = progress < 0.03f
                    ? progress / 0.03f
                    : progress > 0.94f
                        ? (1f - progress) / 0.06f
                        : 1f;

                float alpha = Mathf.Clamp01(radialAlpha * flyingWhite * endTaper * 0.94f);
                Color col = accentVermilion
                    ? Color.Lerp(inkCol, cinnabar, 0.58f)
                    : inkCol;

                pixels[y * size + x] = new Color32(
                    (byte)Mathf.RoundToInt(col.r * 255f),
                    (byte)Mathf.RoundToInt(col.g * 255f),
                    (byte)Mathf.RoundToInt(col.b * 255f),
                    (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>生成宽条形目标专用的毛笔不闭合圆角墨圈，沿外缘勾勒不压挡内部卡片或数值。</summary>
    private static Texture2D CreateOpenInkRoundedStrokeTexture(int width, int height, Color32 baseInk, bool accentVermilion)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[width * height];

        Color inkCol = baseInk;
        Color cinnabar = InkArtColors.Cinnabar;
        float halfW = (width - 1) * 0.5f;
        float halfH = (height - 1) * 0.5f;
        float boxHalfW = halfW - 10f;
        float boxHalfH = halfH - 10f;
        float cornerR = Mathf.Min(boxHalfW, boxHalfH) * 0.42f;

        const float startDeg = 68f;
        const float sweepDeg = 310f;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float px = x - halfW;
                float py = y - halfH;
                float angleDeg = Mathf.Atan2(py / Mathf.Max(1f, halfH), px / Mathf.Max(1f, halfW)) * Mathf.Rad2Deg;
                if (angleDeg < 0f) angleDeg += 360f;
                float along = angleDeg - startDeg;
                if (along < 0f) along += 360f;
                if (along > sweepDeg)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float qx = Mathf.Abs(px) - (boxHalfW - cornerR);
                float qy = Mathf.Abs(py) - (boxHalfH - cornerR);
                float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                float sdf = outside + inside - cornerR;

                float nx = x / (float)(width - 1);
                float ny = y / (float)(height - 1);
                float wobble = (Mathf.PerlinNoise(nx * 10f + 2.3f, ny * 6f + 4.1f) - 0.5f) * 3.0f;
                float progress = along / sweepDeg;
                float halfStroke = progress < 0.08f
                    ? Mathf.Lerp(2.2f, 3.8f, progress / 0.08f)
                    : progress > 0.78f
                        ? Mathf.Lerp(3.2f, 1.3f, (progress - 0.78f) / 0.22f)
                        : 3.1f + 0.6f * Mathf.Sin(progress * Mathf.PI * 4f);

                float dist = Mathf.Abs(sdf + wobble);
                if (dist >= halfStroke)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float radialAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - dist / halfStroke));
                float dryGrain = Mathf.PerlinNoise(nx * 28f + 5.1f, ny * 16f + 1.9f);
                float flyingWhite = progress > 0.68f
                    ? Mathf.Clamp01(1f - (progress - 0.68f) / 0.32f * (1.1f - dryGrain))
                    : Mathf.Clamp01(0.76f + dryGrain * 0.32f);
                float endTaper = progress < 0.03f
                    ? progress / 0.03f
                    : progress > 0.94f
                        ? (1f - progress) / 0.06f
                        : 1f;

                float alpha = Mathf.Clamp01(radialAlpha * flyingWhite * endTaper * 0.92f);
                Color col = accentVermilion ? Color.Lerp(inkCol, cinnabar, 0.56f) : inkCol;
                pixels[y * width + x] = new Color32(
                    (byte)Mathf.RoundToInt(col.r * 255f),
                    (byte)Mathf.RoundToInt(col.g * 255f),
                    (byte)Mathf.RoundToInt(col.b * 255f),
                    (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private void DestroyOwnedResources()
    {
        if (_paperTex != null) { Destroy(_paperTex); _paperTex = null; }
        if (_keycapTex != null) { Destroy(_keycapTex); _keycapTex = null; }
        if (_ringTex != null) { Destroy(_ringTex); _ringTex = null; }
        if (_warnRingTex != null) { Destroy(_warnRingTex); _warnRingTex = null; }
        if (_wideRingTex != null) { Destroy(_wideRingTex); _wideRingTex = null; }
        if (_warnWideRingTex != null) { Destroy(_warnWideRingTex); _warnWideRingTex = null; }
        DestroySprite(ref _sealNeutralSprite);
        DestroySprite(ref _sealApproveSprite);
        DestroySprite(ref _sealWarnSprite);
    }

    private static void DestroySprite(ref Sprite sprite)
    {
        if (sprite != null)
        {
            if (sprite.texture != null) Destroy(sprite.texture);
            Destroy(sprite);
            sprite = null;
        }
    }
}
