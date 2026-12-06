using Game.Gameplay;
using UnityEngine;

/// <summary>横向跟随；CameraShaker 只修改子相机局部偏移。</summary>
public sealed class BattleCameraRig : MonoBehaviour
{
    private const float GroundFromTop = 0.726f;
    private const float PlayerFromLeft = 0.34f;
    private const float Parallax = 0.15f;

    private Transform _target;
    private Camera _camera;
    private BattleArenaBounds _bounds;
    private Transform _plate;
    private SpriteRenderer _paper;
    private SpriteRenderer[] _tiles;
    private float _plateOriginX;

    public bool IsFollowing { get; private set; }

    public void Configure(Transform target, BattleArenaBounds bounds, Camera camera)
    {
        _target = target;
        _bounds = bounds;
        _camera = camera;
        IsFollowing = target != null && camera != null;
        SnapToTarget();
    }

    public void SetFollowEnabled(bool enabled)
    {
        IsFollowing = enabled && _target != null && _camera != null;
    }

    public void ConfigureBackdrop(int chapter)
    {
        var path = chapter == 2 ? "plate-hud-ch2-final" : "plate-hud";
        var art = DeferredGameAssets.Load<Sprite>($"BattlePlates/{path}");
        _paper = MakeLayer("BattlePaper", transform, DeferredGameAssets.Load<Sprite>("BattlePlates/paper"), -41);
        _plate = new GameObject("BattlePlateLayers").transform;
        _plate.SetParent(transform, false);
        _plateOriginX = transform.position.x;
        _tiles = new[]
        {
            MakeLayer("BattlePlate", _plate, art, -40),
            MakeLayer("BattlePlateLeft", _plate, art, -40),
            MakeLayer("BattlePlateRight", _plate, art, -40)
        };
        _tiles[1].flipX = _tiles[2].flipX = true;
        // 第一章以浅雾衬前景；略收底图纸色，避免新增的纸质 HUD 淹没墨景层次。
        if (chapter != 2)
            foreach (var tile in _tiles) tile.color = new Color(0.93f, 0.93f, 0.93f, 1f);
        FrameBackdrop();
    }

    private static SpriteRenderer MakeLayer(string name, Transform parent, Sprite sprite, int order)
    {
        var layer = new GameObject(name).AddComponent<SpriteRenderer>();
        layer.transform.SetParent(parent, false);
        layer.sprite = sprite;
        layer.sortingOrder = order;
        return layer;
    }

    private void LateUpdate()
    {
        if (IsFollowing) SnapToTarget();
        FrameBackdrop();
    }

    private void SnapToTarget()
    {
        if (_target == null || _camera == null)
        {
            IsFollowing = false;
            return;
        }

        var halfWidth = _camera.orthographicSize * _camera.aspect;
        var minimum = _bounds.MinX + halfWidth;
        var maximum = _bounds.MaxX - halfWidth;
        var x = minimum > maximum
            ? _bounds.CenterX
            : Mathf.Clamp(_target.position.x + halfWidth * (1f - 2f * PlayerFromLeft), minimum, maximum);
        transform.position = new Vector3(x, (GroundFromTop - 0.5f) * _camera.orthographicSize * 2f, 0f);
    }

    private void FrameBackdrop()
    {
        if (_plate == null || _camera == null) return;
        var height = _camera.orthographicSize * 2f;
        var width = height * _camera.aspect;
        Fit(_paper, width + 0.6f, height + 0.6f);
        // 屏幕中反向移动 15%；两侧镜像补边，避免拉宽整幅画而改变概念构图。
        _plate.localPosition = new Vector3(-Parallax * (transform.position.x - _plateOriginX), 0f, 0f);
        var plateWidth = Mathf.Max(width, height * 16f / 9f) * 1.02f;
        for (var i = 0; i < _tiles.Length; i++)
        {
            Fit(_tiles[i], plateWidth, height + 0.08f);
            _tiles[i].transform.localPosition = new Vector3(i == 1 ? -plateWidth : i == 2 ? plateWidth : 0f, 0f, 0f);
        }
    }

    private static void Fit(SpriteRenderer layer, float width, float height)
    {
        if (layer.sprite == null) return;
        var size = layer.sprite.bounds.size;
        layer.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
    }
}
