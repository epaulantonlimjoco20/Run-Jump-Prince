using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates every reusable prefab used by the course. Prefabs are built from
/// freshly configured prototypes in a temporary scene, saved to
/// Assets/Prefabs, then the scene is rebuilt so each level object is a real
/// prefab instance that can be tweaked independently.
/// </summary>
public static class PrefabFactory
{
    [MenuItem("Tools/Platformer/4 - Build Prefabs")]
    public static void BuildFromMenu()
    {
        Rebuild();
    }

    public static void Rebuild()
    {
        string previousScene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path;

        UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);

        BuildPlayerPrefab();
        BuildCratePrefabs();
        BuildPlatformPrefabs();
        BuildHazardPrefabs();
        BuildMarkerPrefabs();

        AssetDatabase.SaveAssets();

        if (!string.IsNullOrEmpty(previousScene))
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(previousScene);
        }
    }

    private static GameObject Save(GameObject go, string name)
    {
        string path = $"{ProjectSettingsSetup.PrefabsFolder}/{name}.prefab";
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        if (asset == null) Debug.LogError($"[Prefabs] Failed to save {name}.");
        return asset;
    }

    // ==================================================================
    private static void BuildPlayerPrefab()
    {
        GameObject player = new GameObject("Player");
        player.layer = ProjectSettingsSetup.LayerPlayer;
        player.tag = "Player";

        SpriteRenderer renderer = player.AddComponent<SpriteRenderer>();
        renderer.sprite = ProjectSettingsSetup.LoadSprite(
            ProjectSettingsSetup.PlayerArtFolder, "fighter_00");
        renderer.sortingLayerName = "Player";
        renderer.sortingOrder = 0;

        Animator animator = player.AddComponent<Animator>();
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            PlayerAnimationBuilder.ControllerPath);
        if (controller != null) animator.runtimeAnimatorController = controller;

        Rigidbody2D body = player.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.mass = 1.1f;
        body.gravityScale = 1f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CapsuleCollider2D capsule = player.AddComponent<CapsuleCollider2D>();
        capsule.direction = CapsuleDirection2D.Vertical;
        // Tuned to the supplied 256x255 frames: the character occupies roughly
        // y 44..231 of the texture, which at 110 pixels-per-unit puts its feet at
        // about -0.94 and its head at +0.76.
        capsule.size = new Vector2(0.72f, 1.6f);
        capsule.offset = new Vector2(0f, -0.12f);
        capsule.sharedMaterial = ProjectSettingsSetup.LoadMaterial("Mat_Player");

        Platformer.PlayerVisual visual = player.AddComponent<Platformer.PlayerVisual>();
        Platformer.PlayerController controller2 = player.AddComponent<Platformer.PlayerController>();

        LevelBuilder.SetPrivateField(controller2, "visual", visual);
        LevelBuilder.SetPrivateField(controller2, "groundMask",
            (LayerMask)ProjectSettingsSetup.GroundMask());
        LevelBuilder.SetPrivateField(controller2, "groundCheckOffset", -0.99f);
        LevelBuilder.SetPrivateField(controller2, "groundCheckSize", new Vector2(0.58f, 0.16f));
        // Jump height is derived from this, so the jump always clears a floor plus
        // enough headroom to move sideways onto the next ledge.
        LevelBuilder.SetPrivateField(controller2, "jumpHeight", 6.5f);
        LevelBuilder.SetPrivateField(controller2, "moveSpeed", 6.5f);

        Save(player, "Player");
    }

    // ==================================================================
    private static void BuildCratePrefabs()
    {
        CreateProp("PhysicsCrate", "crate", ProjectSettingsSetup.LayerPhysicsObject,
            2.4f, false, "Crate");

        CreateProp("PhysicsBarrel", "barrel", ProjectSettingsSetup.LayerPhysicsObject,
            3.2f, true, "Barrel");

        // Heavy ball uses a circle collider so it rolls properly.
        GameObject ball = new GameObject("PhysicsBall");
        ball.layer = ProjectSettingsSetup.LayerPhysicsObject;
        ball.tag = "Crate";
        SpriteRenderer renderer = ball.AddComponent<SpriteRenderer>();
        renderer.sprite = ProjectSettingsSetup.LoadSprite(
            ProjectSettingsSetup.EnvironmentArtFolder, "ball");
        renderer.sortingLayerName = "Main";
        renderer.sortingOrder = 1;

        Rigidbody2D body = ball.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.mass = 6f;
        body.angularDamping = 0.4f;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D circle = ball.AddComponent<CircleCollider2D>();
        circle.radius = 0.95f;
        circle.sharedMaterial = ProjectSettingsSetup.LoadMaterial("Mat_Crate");

        Platformer.PhysicsCrate crate = ball.AddComponent<Platformer.PhysicsCrate>();
        LevelBuilder.SetPrivateField(crate, "kind", Platformer.PhysicsCrate.CrateKind.Ball);
        LevelBuilder.SetPrivateField(crate, "mass", 6f);
        LevelBuilder.SetPrivateField(crate, "allowRotation", true);

        Save(ball, "PhysicsBall");
    }

    private static void CreateProp(string prefabName, string spriteName, int layer, float mass,
                                   bool allowRotation, string tag)
    {
        GameObject go = new GameObject(prefabName);
        go.layer = layer;
        go.tag = tag;

        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = ProjectSettingsSetup.LoadSprite(
            ProjectSettingsSetup.EnvironmentArtFolder, spriteName);
        renderer.sortingLayerName = "Main";
        renderer.sortingOrder = 1;

        Rigidbody2D body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.mass = mass;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(1.85f, 1.85f);
        box.sharedMaterial = ProjectSettingsSetup.LoadMaterial("Mat_Crate");

        Platformer.PhysicsCrate crate = go.AddComponent<Platformer.PhysicsCrate>();
        LevelBuilder.SetPrivateField(crate, "kind",
            prefabName == "PhysicsBarrel" ? Platformer.PhysicsCrate.CrateKind.Barrel
                                           : Platformer.PhysicsCrate.CrateKind.Crate);
        LevelBuilder.SetPrivateField(crate, "mass", mass);
        LevelBuilder.SetPrivateField(crate, "allowRotation", allowRotation);

        Save(go, prefabName);
    }

    // ==================================================================
    private static void BuildPlatformPrefabs()
    {
        // ---- falling platform ------------------------------------------
        GameObject falling = new GameObject("FallingPlatform");
        falling.layer = ProjectSettingsSetup.LayerGround;
        falling.tag = "Platform";

        SpriteRenderer fallingRenderer = falling.AddComponent<SpriteRenderer>();
        fallingRenderer.sprite = ProjectSettingsSetup.LoadSprite(
            ProjectSettingsSetup.EnvironmentArtFolder, "tile_wood");
        fallingRenderer.sortingLayerName = "Main";
        fallingRenderer.drawMode = SpriteDrawMode.Sliced;
        fallingRenderer.size = new Vector2(5f, 0.9f);

        BoxCollider2D fallingBox = falling.AddComponent<BoxCollider2D>();
        fallingBox.size = new Vector2(5f, 0.9f);
        fallingBox.sharedMaterial = ProjectSettingsSetup.LoadMaterial("Mat_Ground");

        Rigidbody2D fallingBody = falling.AddComponent<Rigidbody2D>();
        fallingBody.bodyType = RigidbodyType2D.Kinematic;
        fallingBody.useFullKinematicContacts = true;

        Platformer.FallingPlatform fallingPlatform = falling.AddComponent<Platformer.FallingPlatform>();
        LevelBuilder.SetPrivateField(fallingPlatform, "solidLayer", ProjectSettingsSetup.LayerGround);
        LevelBuilder.SetPrivateField(fallingPlatform, "fallingLayer", ProjectSettingsSetup.LayerObstacle);
        LevelBuilder.SetPrivateField(fallingPlatform, "spriteRenderer", fallingRenderer);
        Save(falling, "FallingPlatform");

        // ---- moving platform -------------------------------------------
        GameObject moving = new GameObject("MovingPlatform");
        moving.layer = ProjectSettingsSetup.LayerGround;
        moving.tag = "Platform";

        SpriteRenderer movingRenderer = moving.AddComponent<SpriteRenderer>();
        movingRenderer.sprite = ProjectSettingsSetup.LoadSprite(
            ProjectSettingsSetup.EnvironmentArtFolder, "tile_metal");
        movingRenderer.sortingLayerName = "Main";
        movingRenderer.drawMode = SpriteDrawMode.Sliced;
        movingRenderer.size = new Vector2(4f, 0.9f);

        BoxCollider2D movingBox = moving.AddComponent<BoxCollider2D>();
        movingBox.size = new Vector2(4f, 0.9f);
        movingBox.sharedMaterial = ProjectSettingsSetup.LoadMaterial("Mat_Ground");

        Rigidbody2D movingBody = moving.AddComponent<Rigidbody2D>();
        movingBody.bodyType = RigidbodyType2D.Kinematic;
        movingBody.useFullKinematicContacts = true;
        movingBody.interpolation = RigidbodyInterpolation2D.Interpolate;

        Platformer.MovingPlatform platform = moving.AddComponent<Platformer.MovingPlatform>();
        LevelBuilder.SetPrivateField(platform, "surfaceMaterial",
            ProjectSettingsSetup.LoadMaterial("Mat_Ground"));
        LevelBuilder.SetPrivateField(platform, "platformLayer", ProjectSettingsSetup.LayerGround);
        Save(moving, "MovingPlatform");
    }

    // ==================================================================
    private static void BuildHazardPrefabs()
    {
        // ---- rotating saw ----------------------------------------------
        GameObject saw = new GameObject("RotatingHazard");
        saw.layer = ProjectSettingsSetup.LayerHazard;
        // Scaled down: a full size blade dominated the screen and read as clutter
        // rather than as a hazard.
        saw.transform.localScale = Vector3.one * 0.6f;

        SpriteRenderer sawRenderer = saw.AddComponent<SpriteRenderer>();
        sawRenderer.sprite = ProjectSettingsSetup.LoadSprite(
            ProjectSettingsSetup.EnvironmentArtFolder, "saw");
        sawRenderer.sortingLayerName = "Hazards";
        sawRenderer.sortingOrder = 5;

        BoxCollider2D sawTrigger = saw.AddComponent<BoxCollider2D>();
        sawTrigger.isTrigger = true;
        sawTrigger.size = new Vector2(1.4f, 1.4f);

        saw.AddComponent<Platformer.Hazard>();

        GameObject sawScript = new GameObject("RotatingHazardDriver");
        sawScript.transform.SetParent(saw.transform, false);
        sawScript.transform.localPosition = Vector3.zero;
        sawScript.transform.localScale = Vector3.one;
        Platformer.RotatingHazard driver = sawScript.AddComponent<Platformer.RotatingHazard>();
        LevelBuilder.SetPrivateField(driver, "blade", saw.transform);
        LevelBuilder.SetPrivateField(driver, "bladeRenderer", sawRenderer);

        Save(saw, "RotatingHazard");
    }

    // ==================================================================
    private static void BuildMarkerPrefabs()
    {
        // ---- checkpoint --------------------------------------------------
        GameObject checkpoint = new GameObject("Checkpoint");
        checkpoint.layer = ProjectSettingsSetup.LayerDefault;
        checkpoint.tag = "Checkpoint";

        SpriteRenderer renderer = checkpoint.AddComponent<SpriteRenderer>();
        renderer.sprite = ProjectSettingsSetup.LoadSprite(
            ProjectSettingsSetup.EnvironmentArtFolder, "flag");
        renderer.sortingLayerName = "Main";
        renderer.sortingOrder = 2;
        renderer.color = new Color(0.55f, 0.55f, 0.6f, 1f);

        BoxCollider2D trigger = checkpoint.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(1.6f, 4f);
        trigger.offset = new Vector2(0.4f, 2f);

        checkpoint.AddComponent<Platformer.Checkpoint>();
        Save(checkpoint, "Checkpoint");

        // ---- spawn point -------------------------------------------------
        GameObject spawn = new GameObject("PlayerSpawnPoint");
        spawn.layer = ProjectSettingsSetup.LayerDefault;
        spawn.tag = "SpawnPoint";
        spawn.AddComponent<Platformer.PlayerSpawnPoint>();
        Save(spawn, "PlayerSpawnPoint");
    }
}
