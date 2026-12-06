using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// 音效管理器：管理BGM和SFX播放。
/// 单例模式，支持音量控制、音效池化。
///
/// 音效加载优先级:
/// 1. Resources/Sounds/*.wav （小森平免费音效库，免费可商用）
/// 2. 程序化生成占位音效（正弦波/噪声）
///
/// 正式素材由 tools/audio/generate_ink_audio.py 按固定种子合成，
/// 登记见 docs/sounds/CREDITS.md。缺失文件仍退回下方占位音。
/// </summary>
public class AudioManager : MonoBehaviour, IGameService
{
    private static AudioManager _instance;
    public static AudioManager Instance
    {
        get
        {
            if (_instance == null)
            {
                Debug.LogError("[AudioManager] Service is not installed by GameApplication.");
            }

            return _instance;
        }
    }

    public string ServiceName => nameof(AudioManager);

    public const string MasterVolumePrefKey = "audio_master";
    public const string BgmVolumePrefKey = "audio_bgm";
    public const string SfxVolumePrefKey = "audio_sfx";

    [Header("音量")]
    [Range(0f, 1f)] public float masterVolume = 0.8f;
    [Range(0f, 1f)] public float bgmVolume = 0.6f;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;

    private AudioSource _bgmA;
    private AudioSource _bgmB;
    private AudioSource _bgmActive;
    private AudioSource _bgmIncoming;
    private readonly BgmCueState _cues = new BgmCueState();
    private WaveSpawner _battleSpawner;
    private bool _watchBattleSpawner;
    private bool _sceneHooksRegistered;
    private string _currentBgmKey;
    private string _targetBgmKey;
    private bool _menuMusicLoading;
    private float _fadeDuration;
    private float _fadeElapsed;
    private bool _fading;
    private readonly Queue<AudioSource> _sfxPool = new Queue<AudioSource>();
    private const int MaxSfxSources = 16;
    private const string SoundsResourcePath = "Sounds";

    // 音频缓存: clipName → AudioClip
    private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    private AudioSource _ambient;

    public void PlayBattleAmbience(string key)
    {
        if (!_initialized) return;
        TryResolveDeferredClip(key);
        if (!_clips.TryGetValue(key, out var clip) || clip == null) return;
        if (_ambient == null) _ambient = gameObject.AddComponent<AudioSource>();
        _ambient.playOnAwake = false;
        _ambient.loop = true;
        _ambient.spatialBlend = 0f;
        _ambient.volume = masterVolume * sfxVolume * 0.3f;
        _ambient.clip = clip;
        _ambient.Play();
    }
    // 记录哪些音效已从Resources加载成功
    private readonly HashSet<string> _loadedFromResources = new HashSet<string>();
    private readonly HashSet<AudioClip> _generatedRuntimeClips = new HashSet<AudioClip>();
    private bool _initialized;
    private bool _initializing;

    /// <summary>已加载的clip名称列表</summary>
    public IReadOnlyCollection<string> LoadedClipNames => _clips.Keys;

    /// <summary>最近一次请求的 BGM key。淡入过程中就已经是目标曲，而不是仍在淡出的那首。</summary>
    public string RequestedBgmKey => _targetBgmKey;

    public bool IsBgmCrossfading => _fading;

    public BgmCueState Cues => _cues;

    /// <summary>服务未安装时静默跳过，避免 UI 在测试里打出缺失日志。只用于 BGM。</summary>
    public static void PlayIfReady(string clipName)
    {
        if (_instance == null || string.IsNullOrEmpty(clipName))
        {
            return;
        }

        _instance.PlayBGM(clipName);
    }

    /// <summary>服务未安装时静默跳过。不要走 Instance 属性，那个属性在未安装时会打错误日志。</summary>
    public static void PlaySfxIfReady(string clipName)
    {
        if (_instance == null || string.IsNullOrEmpty(clipName))
        {
            return;
        }

        _instance.PlaySFX(clipName);
    }

    /// <summary>
    /// 设置界面写入音量。静态引用可能被 SubsystemRegistration 清掉，组件还在。
    /// 这里重新绑上，并且服务缺失时不打错误日志。
    /// </summary>
    public static void SetMasterVolumeIfReady(float v)
    {
        var audio = ResolveInstalled();
        if (audio == null)
        {
            return;
        }

        audio.SetMasterVolume(v);
    }

    public static void SetBgmVolumeIfReady(float v)
    {
        var audio = ResolveInstalled();
        if (audio == null)
        {
            return;
        }

        audio.SetBgmVolume(v);
    }

    public static void SetSfxVolumeIfReady(float v)
    {
        var audio = ResolveInstalled();
        if (audio == null)
        {
            return;
        }

        audio.SetSfxVolume(v);
    }

    private static AudioManager ResolveInstalled()
    {
        if (_instance != null)
        {
            return _instance;
        }

        var found = FindObjectOfType<AudioManager>();
        if (found != null)
        {
            _instance = found;
        }

        return found;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    internal static AudioManager Install(Transform parent)
    {
        if (_instance != null)
        {
            return _instance;
        }

        var serviceObject = new GameObject("[AudioManager]");
        serviceObject.transform.SetParent(parent, false);
        return serviceObject.AddComponent<AudioManager>();
    }

    public void Initialize()
    {
        if (_initialized || _initializing)
        {
            return;
        }

        _initializing = true;
        try
        {
            if (_instance == null)
            {
                _instance = this;
            }

            ApplySavedVolumes();
            _bgmA = CreateBgmSource();
            _bgmB = CreateBgmSource();

            for (int i = 0; i < MaxSfxSources; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.loop = false;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sfxPool.Enqueue(src);
            }

            LoadAllSounds();
            RegisterSceneHooks();
            _initialized = true;
        }
        catch
        {
            CleanupRuntimeState();
            throw;
        }
        finally
        {
            _initializing = false;
        }
    }

    public void Shutdown()
    {
        CleanupRuntimeState();
    }

    private void CleanupRuntimeState()
    {
        DestroyBgmSource(ref _ambient);
        _fading = false;
        _bgmIncoming = null;
        _bgmActive = null;
        _currentBgmKey = null;
        _targetBgmKey = null;
        DestroyBgmSource(ref _bgmA);
        DestroyBgmSource(ref _bgmB);
        DetachBattleSpawner();
        UnregisterSceneHooks();

        foreach (var source in _sfxPool)
        {
            if (source != null)
            {
                source.Stop();
                source.clip = null;
                DestroyUnityObject(source);
            }
        }

        foreach (var clip in _generatedRuntimeClips)
        {
            if (clip != null)
            {
                DestroyUnityObject(clip);
            }
        }

        _sfxPool.Clear();
        _clips.Clear();
        _loadedFromResources.Clear();
        _generatedRuntimeClips.Clear();
        _initialized = false;
    }

    private void Update()
    {
        TickBgmFade(Time.unscaledDeltaTime);
        if (_watchBattleSpawner && _battleSpawner == null)
        {
            TryBindBattleSpawner();
        }
    }

    private AudioSource CreateBgmSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = bgmVolume * masterVolume;
        return source;
    }

    private void DestroyBgmSource(ref AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        source.Stop();
        source.clip = null;
        DestroyUnityObject(source);
        source = null;
    }

    private void ApplySavedVolumes()
    {
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumePrefKey, masterVolume));
        bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumePrefKey, bgmVolume));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumePrefKey, sfxVolume));
    }

    private static void DestroyUnityObject(Object obj)
    {
        if (Application.isPlaying)
        {
            Destroy(obj);
        }
        else
        {
            DestroyImmediate(obj);
        }
    }

    internal static void ResetStaticState()
    {
        _instance = null;
    }

    private void OnDestroy()
    {
        if (ReferenceEquals(_instance, this))
        {
            _instance = null;
        }

        Shutdown();
    }

    /// <summary>
    /// 加载所有音效：优先从 Resources/Sounds/ 加载真实音频，
    /// 没有的用程序化占位音效。
    /// </summary>
    public void LoadAllSounds()
    {
        foreach (var kv in SoundCatalog.Catalog)
        {
            string clipName = kv.Key;
            string suggestedFile = kv.Value.suggestedFile;
            // 去掉 .wav 后缀作为 Resources 路径
            string resourceName = suggestedFile.Replace(".wav", "").Replace(".mp3", "");

            // 尝试从 Resources/Sounds/ 加载
            var clip = DeferredGameAssets.Load<AudioClip>($"{SoundsResourcePath}/{resourceName}");

            if (clip != null)
            {
                _clips[clipName] = clip;
                _loadedFromResources.Add(clipName);
            }
        }

        // 对没有找到真实音频的clip，生成程序化占位音效
        GeneratePlaceholderClips();

        int realCount = _loadedFromResources.Count;
        int totalCount = _clips.Count;
        Debug.Log($"[AudioManager] 音效加载完成: {realCount}/{totalCount} 来自Resources, {totalCount - realCount} 使用占位音效");
        if (realCount == 0)
        {
            Debug.Log("[AudioManager] 提示: 运行 python tools/audio/generate_ink_audio.py 重新生成本地音效");
        }
    }

    /// <summary>生成占位音效（仅对未从Resources加载的clip）</summary>
    private void GeneratePlaceholderClips()
    {
        // 战斗
        TryAddPlaceholder("hit", () => GenerateToneClip(440f, 0.08f, 0.3f));
        TryAddPlaceholder("slash", () => GenerateNoiseClip(0.1f, 0.4f));
        TryAddPlaceholder("parry", () => GenerateToneClip(880f, 0.12f, 0.5f));
        TryAddPlaceholder("heavy_hit", () => GenerateToneClip(180f, 0.15f, 0.5f));
        TryAddPlaceholder("punch", () => GenerateNoiseClip(0.06f, 0.3f));
        TryAddPlaceholder("damage_taken", () => GenerateToneClip(300f, 0.15f, 0.3f));

        // 死亡
        TryAddPlaceholder("death", () => GenerateToneClip(220f, 0.3f, 0.4f));
        TryAddPlaceholder("boss_death", () => GenerateToneClip(80f, 0.5f, 0.7f));

        // 移动
        TryAddPlaceholder("dash", () => GenerateSweepClip(200f, 600f, 0.15f));
        TryAddPlaceholder("footstep", () => GenerateNoiseClip(0.03f, 0.15f));

        // UI
        TryAddPlaceholder("ui_click", () => GenerateToneClip(520f, 0.04f, 0.15f));
        TryAddPlaceholder("ui_confirm", () => GenerateToneClip(660f, 0.06f, 0.2f));
        TryAddPlaceholder("ui_cancel", () => GenerateToneClip(200f, 0.06f, 0.15f));
        TryAddPlaceholder("ui_coin", () => GenerateToneClip(1200f, 0.05f, 0.15f));

        // 升级/奖励
        TryAddPlaceholder("levelup", () => GenerateSweepClip(400f, 1200f, 0.25f));
        TryAddPlaceholder("exp_pickup", () => GenerateToneClip(660f, 0.05f, 0.2f));

        // 技能
        TryAddPlaceholder("special_skill", () => GenerateSweepClip(100f, 800f, 0.3f));
        TryAddPlaceholder("buff_activate", () => GenerateSweepClip(500f, 1500f, 0.2f));

        // 环境
        TryAddPlaceholder("ambient_wind", () => GenerateNoiseClip(1.5f, 0.1f));
        TryAddPlaceholder("ambient_rain", () => GenerateNoiseClip(2f, 0.08f));


        // 结束
        TryAddPlaceholder("game_over", () => GenerateToneClip(160f, 0.5f, 0.5f));
        TryAddPlaceholder("victory", () => GenerateSweepClip(400f, 1200f, 0.5f));
    }

    private void TryAddPlaceholder(string name, System.Func<AudioClip> generator)
    {
        if (!_clips.ContainsKey(name))
        {
            var clip = generator();
            _clips[name] = clip;
            _generatedRuntimeClips.Add(clip);
        }
    }

    // ========== BGM ==========

    public void PlayBGM(string clipName)
    {
        PlayBGM(clipName, BgmCueState.DefaultCrossfadeSeconds);
    }

    public void PlayBGM(string clipName, float fadeSeconds)
    {
        if (clipName == BgmCueState.Menu)
        {
            _cues.EnterMenu();
        }
        else if (clipName == BgmCueState.Battle)
        {
            _cues.EnterBattle();
        }

        if (_bgmA == null || string.IsNullOrEmpty(clipName)) return;
        if (!_clips.TryGetValue(clipName, out var clip) || clip == null)
        {
            var resource = SoundsResourcePath + "/" + clipName;
            clip = DeferredGameAssets.Load<AudioClip>(resource);
            if (clip == null)
            {
                if (clipName == BgmCueState.Menu && !_menuMusicLoading && !DeferredGameAssets.IsReady(DeferredGameAssets.MenuMusic))
                    StartCoroutine(LoadMenuMusic(fadeSeconds));
                return;
            }
            _clips[clipName] = clip;
            _loadedFromResources.Add(clipName);
        }
        if (_targetBgmKey == clipName && (_fading || (_bgmActive != null && _bgmActive.clip != null)))
        {
            return;
        }

        if (_fading)
        {
            FinishFadeImmediate();
        }

        fadeSeconds = Mathf.Max(0f, fadeSeconds);
        var incoming = _bgmActive == _bgmA ? _bgmB : _bgmA;
        var gain = bgmVolume * masterVolume;
        var canFade = fadeSeconds > 0.0001f && _bgmActive != null && _bgmActive.clip != null && _bgmActive != incoming;
        if (!canFade)
        {
            StopAndClear(_bgmActive);
            if (_bgmActive != null && _bgmActive != incoming)
            {
                _bgmActive.clip = null;
            }

            incoming.clip = clip;
            incoming.loop = true;
            incoming.volume = gain;
            incoming.Play();
            _bgmActive = incoming;
            _bgmIncoming = null;
            _currentBgmKey = clipName;
            _targetBgmKey = clipName;
            _fading = false;
            return;
        }

        incoming.clip = clip;
        incoming.loop = true;
        incoming.volume = 0f;
        incoming.Play();
        _bgmIncoming = incoming;
        _targetBgmKey = clipName;
        _fadeDuration = fadeSeconds;
        _fadeElapsed = 0f;
        _fading = true;
    }

    private IEnumerator LoadMenuMusic(float fadeSeconds)
    {
        _menuMusicLoading = true;
        try { yield return DeferredGameAssets.Ensure(DeferredGameAssets.MenuMusic); }
        finally { _menuMusicLoading = false; }
        if (DeferredGameAssets.IsReady(DeferredGameAssets.MenuMusic) && SceneManager.GetActiveScene().name == "MenuScene")
            PlayBGM(BgmCueState.Menu, fadeSeconds);
    }

    public void TickBgmFade(float deltaTime)
    {
        if (!_fading || _bgmActive == null || _bgmIncoming == null)
        {
            return;
        }

        _fadeElapsed += Mathf.Max(0f, deltaTime);
        var t = _fadeDuration <= 0f ? 1f : Mathf.Clamp01(_fadeElapsed / _fadeDuration);
        var gain = bgmVolume * masterVolume;
        _bgmActive.volume = gain * Mathf.Cos(t * Mathf.PI * 0.5f);
        _bgmIncoming.volume = gain * Mathf.Sin(t * Mathf.PI * 0.5f);
        if (t < 1f)
        {
            return;
        }

        FinishFadeImmediate();
    }

    public void NotifyBossSpawned()
    {
        PlayBGM(_cues.NotifyBossSpawned());
    }

    public void NotifyBossRemoved(bool battleSceneActive)
    {
        var cue = _cues.NotifyBossRemoved();
        if (battleSceneActive)
        {
            PlayBGM(cue);
        }
    }

    public void StopBGM()
    {
        _fading = false;
        _bgmIncoming = null;
        StopAndClear(_bgmA);
        StopAndClear(_bgmB);
        _bgmActive = null;
        _currentBgmKey = null;
        _targetBgmKey = null;
    }

    private void FinishFadeImmediate()
    {
        if (_bgmIncoming != null)
        {
            StopAndClear(_bgmActive);
            _bgmActive = _bgmIncoming;
            _bgmActive.volume = bgmVolume * masterVolume;
            _currentBgmKey = _targetBgmKey;
        }

        _bgmIncoming = null;
        _fading = false;
    }

    private void ApplyIdleBgmGain()
    {
        if (_fading || _bgmActive == null)
        {
            return;
        }

        _bgmActive.volume = bgmVolume * masterVolume;
    }

    private static void StopAndClear(AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        source.Stop();
        source.clip = null;
    }

    private void RegisterSceneHooks()
    {
        if (_sceneHooksRegistered)
        {
            return;
        }

        SceneManager.sceneLoaded += HandleSceneLoaded;
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
        _sceneHooksRegistered = true;
        if (SceneManager.GetActiveScene().name == "BattleScene")
        {
            _watchBattleSpawner = true;
        }
    }

    private void UnregisterSceneHooks()
    {
        if (!_sceneHooksRegistered)
        {
            return;
        }

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        _sceneHooksRegistered = false;
        _watchBattleSpawner = false;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        DetachBattleSpawner();
        _watchBattleSpawner = scene.name == "BattleScene";
    }

    private void HandleSceneUnloaded(Scene scene)
    {
        if (scene.name == "BattleScene")
        {
            if (_ambient != null)
            {
                _ambient.Stop();
                _ambient.clip = null;
            }
            DetachBattleSpawner();
            _watchBattleSpawner = false;
        }
    }

    private void TryBindBattleSpawner()
    {
        var spawner = FindObjectOfType<WaveSpawner>();
        if (spawner == null)
        {
            return;
        }

        _battleSpawner = spawner;
        _cues.ClearBosses();
        _battleSpawner.OnBossSpawned += HandleBossSpawned;
        _battleSpawner.OnBossRemoved += HandleBossRemoved;
        _battleSpawner.OnBellSoulSpawned += HandleBellSoulSpawned;
        _battleSpawner.OnBellSoulRemoved += HandleBellSoulRemoved;
        _watchBattleSpawner = false;
    }

    private void DetachBattleSpawner()
    {
        if (_battleSpawner != null)
        {
            _battleSpawner.OnBossSpawned -= HandleBossSpawned;
            _battleSpawner.OnBossRemoved -= HandleBossRemoved;
            _battleSpawner.OnBellSoulSpawned -= HandleBellSoulSpawned;
            _battleSpawner.OnBellSoulRemoved -= HandleBellSoulRemoved;
        }

        _battleSpawner = null;
        _cues.ClearBosses();
    }

    private void HandleBossSpawned(Boss boss)
    {
        if (boss == null)
        {
            return;
        }

        NotifyBossSpawned();
    }

    private void HandleBossRemoved(Boss boss)
    {
        NotifyBossRemoved(SceneManager.GetActiveScene().name == "BattleScene");
    }

    private void HandleBellSoulSpawned(BellSoul bell) => NotifyBossSpawned();
    private void HandleBellSoulRemoved(BellSoul bell) => NotifyBossRemoved(SceneManager.GetActiveScene().name == "BattleScene");

    // ========== SFX ==========

    public void PlaySFX(string clipName, float pitchVariation = 0.05f)
    {
        TryResolveDeferredClip(clipName);
        if (!_clips.TryGetValue(clipName, out var clip)) return;

        var src = GetFreeSfxSource();
        if (src == null) return;

        src.clip = clip;
        src.volume = sfxVolume * masterVolume;
        src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        src.Play();
    }

    private void TryResolveDeferredClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName) || _loadedFromResources.Contains(clipName)) return;
        if (!SoundCatalog.Catalog.TryGetValue(clipName, out var entry)) return;
        string resourceName = entry.suggestedFile.Replace(".wav", "").Replace(".mp3", "");
        var loaded = DeferredGameAssets.Load<AudioClip>($"{SoundsResourcePath}/{resourceName}");
        if (loaded == null) return;
        _clips[clipName] = loaded;
        _loadedFromResources.Add(clipName);
    }

    private AudioSource GetFreeSfxSource()
    {
        int count = _sfxPool.Count;
        if (count == 0) return null;
        for (int i = 0; i < count; i++)
        {
            var src = _sfxPool.Dequeue();
            _sfxPool.Enqueue(src);
            if (src != null && !src.isPlaying) return src;
        }
        return _sfxPool.Peek();
    }

    // ========== 音量控制 ==========

    public void SetMasterVolume(float v)
    {
        masterVolume = Mathf.Clamp01(v);
        ApplyIdleBgmGain();
        if (_ambient != null) _ambient.volume = masterVolume * sfxVolume * 0.3f;
    }

    public void SetBgmVolume(float v)
    {
        bgmVolume = Mathf.Clamp01(v);
        ApplyIdleBgmGain();
    }

    public void SetSfxVolume(float v)
    {
        sfxVolume = Mathf.Clamp01(v);
        if (_ambient != null) _ambient.volume = masterVolume * sfxVolume * 0.3f;
    }

    /// <summary>手动加载外部音频文件</summary>
    public void LoadClip(string name, AudioClip clip)
    {
        _clips[name] = clip;
    }

    /// <summary>检查某个音效是否已从Resources加载真实文件</summary>
    public bool IsLoadedFromResources(string clipName)
    {
        return _loadedFromResources.Contains(clipName);
    }

    // ========== 程序化音频生成（占位用） ==========

    private AudioClip GenerateToneClip(float freq, float duration, float amplitude)
    {
        int sampleRate = 44100;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 20f) * amplitude;
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env;
        }

        var clip = AudioClip.Create("tone_" + freq, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private AudioClip GenerateSweepClip(float startFreq, float endFreq, float duration)
    {
        int sampleRate = 44100;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float freq = Mathf.Lerp(startFreq, endFreq, t / duration);
            float env = Mathf.Exp(-t * 8f) * 0.3f;
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env;
        }

        var clip = AudioClip.Create("sweep_" + startFreq, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private AudioClip GenerateNoiseClip(float duration, float amplitude)
    {
        int sampleRate = 44100;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 15f) * amplitude;
            data[i] = (Random.value * 2f - 1f) * env;
        }

        var clip = AudioClip.Create("noise", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

#if UNITY_EDITOR
/// <summary>编辑器菜单：重新加载音效</summary>
public static class AudioManagerMenu
{
    [UnityEditor.MenuItem("Tools/Reload Sound Catalog")]
    public static void ReloadSounds()
    {
        if (Application.isPlaying && AudioManager.Instance != null)
        {
            AudioManager.Instance.LoadAllSounds();
            Debug.Log("[AudioManager] 音效已重新加载");
        }
        else
        {
            Debug.Log("[AudioManager] 请在 Play 模式下使用此功能");
        }
    }

    [UnityEditor.MenuItem("Tools/Open Sound Download Guide")]
    public static void OpenDownloadGuide()
    {
        Application.OpenURL("https://taira-komori.net/freesounden.html");
    }
}
#endif
