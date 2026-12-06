using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 以特效 ID 播放 Resources 中的水墨特效，并在播放结束后回收到对象池。
/// </summary>
public sealed class VfxLibrary : MonoBehaviour
{
    private static VfxLibrary _instance;
    private readonly Dictionary<string, Queue<GameObject>> _pool = new Dictionary<string, Queue<GameObject>>();
    private readonly Dictionary<GameObject, string> _identifiers = new Dictionary<GameObject, string>();

    public static VfxLibrary Instance => _instance;

    public static bool PlayIfReady(string id, Vector3 position, float lifetime = 0.5f, int facing = 1)
        => _instance != null && _instance.Play(id, position, lifetime, facing);

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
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

    /// <summary>
    /// 播放指定 ID 的特效，资源缺失时返回 false。
    /// </summary>
    public bool Play(string effectId, Vector3 position, float lifetime = 0.5f, int facing = 1)
    {
        if (string.IsNullOrWhiteSpace(effectId))
        {
            return false;
        }

        var resourcePath = "VFX/" + effectId;
        var prefab = DeferredGameAssets.Load<GameObject>(resourcePath);
        if (prefab == null)
        {
            return false;
        }

        if (!_pool.TryGetValue(effectId, out var available))
        {
            available = new Queue<GameObject>();
            _pool.Add(effectId, available);
        }

        var instance = available.Count > 0 ? available.Dequeue() : Instantiate(prefab, transform);
        _identifiers[instance] = effectId;
        instance.transform.position = position;
        instance.transform.localScale = new Vector3(facing < 0 ? -1f : 1f, 1f, 1f);
        instance.SetActive(true);
        foreach (var particles in instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            particles.Play(true);
        }

        StartCoroutine(ReturnAfter(instance, Mathf.Max(0.05f, lifetime)));
        return true;
    }

    private IEnumerator ReturnAfter(GameObject instance, float lifetime)
    {
        yield return new WaitForSeconds(lifetime);
        if (instance == null || !_identifiers.TryGetValue(instance, out var effectId))
        {
            yield break;
        }

        foreach (var particles in instance.GetComponentsInChildren<ParticleSystem>(true))
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        instance.SetActive(false);
        if (_pool.TryGetValue(effectId, out var available))
        {
            available.Enqueue(instance);
        }
    }
}
