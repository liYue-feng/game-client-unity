using Game.Gameplay;
using UnityEngine;

/// <summary>
/// 第 2 章敌人的创建和对象池入口。波次生成器还没接这三类，关卡侧调用这里或 TryPopulate。
/// </summary>
public static class Chapter2EnemyRegistry
{
    public static void RegisterPools(int paperDollCount = 8, int inkMonkCount = 2, int bellSoulCount = 1)
    {
        var pool = ObjectPool.Instance;
        pool.Register(
            Chapter2EnemyBalance.PaperDollId,
            () => CreatePooledTemplate(Chapter2EnemyBalance.PaperDollId),
            paperDollCount);
        pool.Register(
            Chapter2EnemyBalance.InkMonkId,
            () => CreatePooledTemplate(Chapter2EnemyBalance.InkMonkId),
            inkMonkCount);
        pool.Register(
            Chapter2EnemyBalance.BellSoulId,
            () => CreatePooledTemplate(Chapter2EnemyBalance.BellSoulId),
            bellSoulCount);
    }

    public static EnemyBase Spawn(string enemyType, Vector3 position)
    {
        RegisterPools();
        var enemyObject = ObjectPool.Instance.Get(enemyType);
        if (enemyObject == null)
        {
            return null;
        }

        enemyObject.transform.SetPositionAndRotation(position, Quaternion.identity);
        var enemy = enemyObject.GetComponent<EnemyBase>();
        if (enemy == null)
        {
            return null;
        }

        enemy.InitializeCombatBaseline();
        enemy.PrepareForSpawn(new EnemyWaveStats(
            enemy.Baseline.MaxHp,
            enemy.Baseline.Damage,
            enemy.Baseline.MoveSpeed));
        return enemy;
    }

    public static void SpawnPaperSwarm(Vector3 origin, int perSide)
    {
        var count = Mathf.Max(1, perSide);
        for (var index = 0; index < count; index++)
        {
            var spread = 1.15f * (index + 1);
            Spawn(
                Chapter2EnemyBalance.PaperDollId,
                origin + new Vector3(-3.1f - spread, 0f, 0f));
            Spawn(
                Chapter2EnemyBalance.PaperDollId,
                origin + new Vector3(3.1f + spread, 0.04f, 0f));
        }
    }

    public static GameObject CreatePooledTemplate(string enemyType)
    {
        var enemyObject = new GameObject("Enemy_" + enemyType);
        enemyObject.SetActive(false);
        enemyObject.tag = "Enemy";
        var renderer = enemyObject.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = 5;
        var body = enemyObject.AddComponent<Rigidbody2D>();
        body.freezeRotation = true;
        body.gravityScale = 3f;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        enemyObject.AddComponent<BoxCollider2D>();
        if (!TryPopulate(enemyObject, enemyType))
        {
            Object.Destroy(enemyObject);
            return null;
        }

        enemyObject.GetComponent<EnemyBase>().InitializeCombatBaseline();
        return enemyObject;
    }

    public static bool TryPopulate(GameObject enemyObject, string enemyType)
    {
        if (enemyObject == null)
        {
            return false;
        }

        var renderer = enemyObject.GetComponent<SpriteRenderer>();
        var collider = enemyObject.GetComponent<BoxCollider2D>();
        switch (enemyType)
        {
            case Chapter2EnemyBalance.PaperDollId:
                AssignSprite(renderer, Chapter2PlaceholderSprites.PaperDollBody());
                Fit(collider, new Vector2(0.24f, 0.4f));
                Chapter2PlaceholderSprites.AddSeal(enemyObject, new Vector3(0.02f, 0.66f, 0f), 3);
                var doll = enemyObject.AddComponent<PaperDoll>();
                doll.expValue = Chapter2EnemyBalance.PaperDollExp;
                enemyObject.AddComponent<Chapter2TelegraphTint>();
                enemyObject.AddComponent<Chapter2DashPassage>();
                return true;
            case Chapter2EnemyBalance.InkMonkId:
                AssignSprite(renderer, Chapter2PlaceholderSprites.InkMonkBody());
                Fit(collider, new Vector2(0.36f, 0.56f));
                Chapter2PlaceholderSprites.AddStaff(enemyObject);
                Chapter2PlaceholderSprites.AddSeal(enemyObject, new Vector3(-0.04f, 0.78f, 0f), 4);
                var monk = enemyObject.AddComponent<InkMonk>();
                monk.expValue = Chapter2EnemyBalance.InkMonkExp;
                enemyObject.AddComponent<Chapter2TelegraphTint>();
                enemyObject.AddComponent<Chapter2DashPassage>();
                return true;
            case Chapter2EnemyBalance.BellSoulId:
                AssignSprite(renderer, Chapter2PlaceholderSprites.BellSoulBody());
                Fit(collider, new Vector2(0.72f, 0.9f));
                Chapter2PlaceholderSprites.AddSeal(enemyObject, new Vector3(0.08f, 0.92f, 0f), 5);
                Chapter2PlaceholderSprites.AddPhaseMark(enemyObject);
                var bell = enemyObject.AddComponent<BellSoul>();
                bell.expValue = Chapter2EnemyBalance.BellSoulExp;
                enemyObject.AddComponent<Chapter2TelegraphTint>();
                enemyObject.AddComponent<Chapter2DashPassage>();
                return true;
            default:
                return false;
        }
    }

    private static void AssignSprite(SpriteRenderer renderer, Sprite sprite)
    {
        if (renderer == null)
        {
            return;
        }

        renderer.sprite = sprite;
        renderer.color = Color.white;
        renderer.sortingOrder = 5;
    }

    private static void Fit(BoxCollider2D collider, Vector2 size)
    {
        if (collider == null)
        {
            return;
        }

        collider.size = size;
        collider.offset = new Vector2(0f, size.y * 0.5f);
    }
}
