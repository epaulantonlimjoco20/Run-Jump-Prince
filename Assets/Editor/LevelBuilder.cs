using System.Collections.Generic;
using Platformer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the whole game: a vertical Icy Tower style climb.
///
/// The tower is generated from a fixed seed, so the layout is identical on every
/// attempt - the challenge comes from learning it, not from randomness. The
/// generator guarantees that every floor is reachable: the platform centres on
/// each floor are spaced no more than <see cref="MaxCentreStep"/> apart, so any
/// platform on floor N is within half a step of a platform on floor N+1, and
/// floors are only <see cref="FloorHeight"/> apart vertically.
///
/// Run from the menu ("Tools > Platformer > Build Everything") or head-less with
/// -executeMethod LevelBuilder.BuildEverythingBatch.
/// </summary>
public static class LevelBuilder
{
    // ---- tower geometry --------------------------------------------------
    public const float TowerLeft = 0f;
    public const float TowerRight = 18f;
    public const float TowerWidth = TowerRight - TowerLeft;
    public const float TowerCentreX = (TowerLeft + TowerRight) * 0.5f;
    public const float WallThickness = 1.2f;

    /// <summary>Vertical distance between floors.</summary>
    public const float FloorHeight = 4f;

    /// <summary>Floors 0 to TotalFloors inclusive. The last one is the summit.</summary>
    public const int TotalFloors = 50;

    /// <summary>
    /// The tower is split down the middle. Even floors build their ledges in the
    /// LEFT half, odd floors in the RIGHT half, and the halves never overlap.
    ///
    /// That is the whole anti-bumping guarantee: the ledge above you is always in
    /// the opposite half of the tower from the ledge you are standing on, so
    /// there is never anything solid over your head and you can never clip a
    /// ceiling on the way up.
    /// </summary>
    public const float HalfGap = 1.6f;                 // open channel down the middle
    public const float LeftHalfRight = TowerCentreX - HalfGap * 0.5f;    // 8.2
    public const float RightHalfLeft = TowerCentreX + HalfGap * 0.5f;   // 9.8
    public const float LedgeInset = 0.4f;              // clear of the wall

    /// <summary>Ledge widths vary per floor, so no two floors look the same.</summary>
    public const float SmallestLedge = 2.6f;
    public const float NarrowLedge = 4.2f;
    public const float WideLedge = 7.6f;

    /// <summary>Clear air kept between two ledges that share a floor.</summary>
    public const float MinPlatformGap = 1.2f;

    public const float CameraSize = 5.2f;
    public const float PlatformThickness = 0.9f;

    /// <summary>
    /// The lowest floor of the tower, and the one the player starts on.
    ///
    /// There is deliberately nothing below it. Anywhere the character falls off
    /// the tower drops past the bottom into the void and back to the starting
    /// line, rather than onto a lower ledge they would have to climb back out of.
    /// A ground floor to land on was the "I am on floor 0 and cannot fall" bug.
    /// </summary>
    public const int FirstFloor = 1;

    /// <summary>
    /// The starting line, on the wide shelf of <see cref="FirstFloor"/> with open
    /// sky above it and the open channel right beside it.
    /// </summary>
    public const float StartingLineX = 13.5f;

    private const int Seed = 20260928;

    // ---- art -------------------------------------------------------------
    private static Sprite _tileGrass, _tileWood, _tileIce, _tileMetal, _tileWall;
    private static Sprite _crate, _ball, _spring, _spikes, _flag, _spark;
    private static Sprite _bgSky, _bgClouds, _bgHills;

    private static PhysicsMaterial2D _matGround, _matCrate, _matSlick, _matMetal;
    private static RuntimeAnimatorController _animator;
    private static AudioClip _music;

    /// <summary>Held so every hazard in the tower can be wired at build time.</summary>
    private static RespawnManager _respawn;

    /// <summary>Held so the camera and the HUD can be pointed at the player.</summary>
    private static GameObject _player;

    private struct ZoneDef
    {
        public string Name;
        public int FirstFloor;
        public int LastFloor;
        public float BaseWidth;
        public float MovingChance;
        public float CrumbleChance;
        public float SpringChance;

        /// <summary>
        /// Chance of a slippery icy ledge. Slippery is a texture, not a hazard:
        /// it is decided on its own so removing the spikes does not silently
        /// remove the ice as well.
        /// </summary>
        public float IceChance;


        public int MinPlatforms;
        public int MaxPlatforms;

        public ZoneDef(string name, int first, int last, float width, float moving,
                       float crumble, float spring, float ice,
                       int minPlatforms, int maxPlatforms)
        {
            Name = name;
            FirstFloor = first;
            LastFloor = last;
            BaseWidth = width;
            MovingChance = moving;
            CrumbleChance = crumble;
            SpringChance = spring;
            IceChance = ice;
            MinPlatforms = minPlatforms;
            MaxPlatforms = maxPlatforms;
        }
    }

    // There is nothing in this tower that can kill you. Spikes went first: a small
    // grey triangle half sunk in the grass is the least readable hazard there is,
    // and being lethal on contact it turned an ordinary landing into a death. The
    // saw blades went next, and with them the last way to lose a life.
    //
    // The only things that can stop a run are the walls, and the drop off the
    // bottom of the tower - and a drop is never fatal, it just puts you back on
    // the starting line.
    //
    // Everything here is decided by feel, not by a dice roll the player cannot see
    // coming: a ledge is either ordinary, sliding, crumbling, a launch pad, or
    // occasionally slippery.
    private static readonly ZoneDef[] Zones =
    {
        new ZoneDef("ZONE 1 - WARM UP", FirstFloor, 14, 6.4f, 0.00f, 0.00f, 0.00f, 0.00f, 1, 2),
        new ZoneDef("ZONE 2 - MOVING FLOORS", 15, 26, 6.0f, 0.45f, 0.00f, 0.10f, 0.00f, 1, 2),
        new ZoneDef("ZONE 3 - CRUMBLING & SPRINGS", 27, 37, 5.6f, 0.14f, 0.45f, 0.45f, 0.00f, 1, 2),
        new ZoneDef("ZONE 4 - ICE", 38, 45, 5.2f, 0.18f, 0.32f, 0.30f, 0.40f, 1, 2),
        new ZoneDef("ZONE 5 - THE SUMMIT", 46, TotalFloors - 1, 4.8f, 0.22f, 0.30f, 0.26f, 0.35f, 1, 2),
    };

    // ==================================================================
    // Entry points
    // ==================================================================
    [MenuItem("Tools/Platformer/2 - Build Scene")]
    public static void BuildScene()
    {
        LoadArt();
        LoadMaterials();
        LoadAnimator();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        BuildBackground();
        BuildSystems();           // first, so everything else can be wired to it
        BuildTower();
        BuildPlayer();
        BuildCamera();
        BuildFallDetector();
        BuildUI();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ProjectSettingsSetup.MainScenePath);
        ProjectSettingsSetup.RegisterMainScene();

        Debug.Log($"[LevelBuilder] Tower built and saved to {ProjectSettingsSetup.MainScenePath}");
    }

    [MenuItem("Tools/Platformer/Build Everything")]
    public static void BuildEverything()
    {
        ProjectSettingsSetup.Configure();
        AssetDatabase.Refresh();
        // Always re-read the character frames: a straight file swap does not always
        // register with the import pipeline, and stale sprites are very hard to spot.
        PlayerAnimationBuilder.ReimportFrames();
        PlayerAnimationBuilder.Build();
        AssetDatabase.Refresh();
        BuildPrefabs();
        BuildScene();
        Debug.Log("[LevelBuilder] Full rebuild finished.");
    }

    /// <summary>Batch mode entry point.</summary>
    public static void BuildEverythingBatch()
    {
        BuildEverything();
        AssetDatabase.SaveAssets();
    }

    private static void BuildPrefabs()
    {
        PrefabFactory.Rebuild();
    }

    // ==================================================================
    // Asset loading
    // ==================================================================
    private static void LoadArt()
    {
        string env = ProjectSettingsSetup.EnvironmentArtFolder;
        string bg = ProjectSettingsSetup.BackgroundArtFolder;
        string ui = ProjectSettingsSetup.UIArtFolder;

        _tileGrass = ProjectSettingsSetup.LoadSprite(env, "tile_grass");
        _tileWood = ProjectSettingsSetup.LoadSprite(env, "tile_wood");
        _tileIce = ProjectSettingsSetup.LoadSprite(env, "tile_ice");
        _tileMetal = ProjectSettingsSetup.LoadSprite(env, "tile_metal");
        _tileWall = ProjectSettingsSetup.LoadSprite(env, "tile_wall");
        _crate = ProjectSettingsSetup.LoadSprite(env, "crate");
        _ball = ProjectSettingsSetup.LoadSprite(env, "ball");
        _spring = ProjectSettingsSetup.LoadSprite(env, "spring");
        _spikes = ProjectSettingsSetup.LoadSprite(env, "spikes");
        _flag = ProjectSettingsSetup.LoadSprite(env, "flag");
        _spark = ProjectSettingsSetup.LoadSprite(ui, "spark");

        _bgSky = ProjectSettingsSetup.LoadSprite(bg, "bg_sky");
        _bgClouds = ProjectSettingsSetup.LoadSprite(bg, "bg_clouds");
        _bgHills = ProjectSettingsSetup.LoadSprite(bg, "bg_hills");

        List<string> missing = new List<string>();
        if (_tileGrass == null) missing.Add("tile_grass");
        if (_tileWood == null) missing.Add("tile_wood");
        if (_tileWall == null) missing.Add("tile_wall");
        if (_spring == null) missing.Add("spring");
        if (_spikes == null) missing.Add("spikes");
        if (_bgSky == null) missing.Add("bg_sky");
        if (missing.Count > 0) Debug.LogError("[LevelBuilder] Missing art: " + string.Join(", ", missing));
    }

    private static void LoadMaterials()
    {
        _matGround = ProjectSettingsSetup.LoadMaterial("Mat_Ground");
        _matCrate = ProjectSettingsSetup.LoadMaterial("Mat_Crate");
        _matSlick = ProjectSettingsSetup.LoadMaterial("Mat_Slick");
        _matMetal = ProjectSettingsSetup.LoadMaterial("Mat_Metal");
    }

    private static void LoadAnimator()
    {
        _animator = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            PlayerAnimationBuilder.ControllerPath);
        _music = AssetDatabase.LoadAssetAtPath<AudioClip>(
            ProjectSettingsSetup.AudioFolder + "/AshfallTheme.wav");
    }

    // ==================================================================
    // Generic helpers
    // ==================================================================
    private static GameObject NewObject(string name, Transform parent, Vector3 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        return go;
    }

    private static GameObject NewRoot(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.position = Vector3.zero;
        return go;
    }

    /// <summary>Child positioned in the parent's local space.</summary>
    private static GameObject NewChild(string name, Transform parent, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static Transform NewSection(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = Vector3.zero;
        return go.transform;
    }

    private static SpriteRenderer AddSprite(GameObject go, Sprite sprite, string sortingLayer,
                                          int order, Vector2 localSize, bool sliced)
    {
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = order;
        if (sliced && sprite != null)
        {
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = localSize;
        }
        return renderer;
    }

    private static PhysicsMaterial2D MaterialFor(string tile)
    {
        switch (tile)
        {
            case "ice": return _matSlick;
            case "metal": return _matMetal;
            default: return _matGround;
        }
    }

    private static Sprite TileSprite(string tile)
    {
        switch (tile)
        {
            case "wood": return _tileWood;
            case "ice": return _tileIce;
            case "metal": return _tileMetal;
            case "wall": return _tileWall;
            default: return _tileGrass;
        }
    }

    // ==================================================================
    // Terrain
    // ==================================================================
    /// <summary>A solid platform. (leftX, topY) is the top-left corner in world units.</summary>
    private static GameObject Solid(string name, Transform parent, float leftX, float topY,
                                    float width, float height, string tile)
    {
        GameObject go = NewObject(name, parent,
            new Vector3(leftX + width * 0.5f, topY - height * 0.5f, 0f));

        go.layer = ProjectSettingsSetup.LayerGround;
        go.tag = "Platform";
        AddSprite(go, TileSprite(tile), "Main", 0, new Vector2(width, height), true);

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(width, height);
        box.sharedMaterial = MaterialFor(tile);
        return go;
    }

    /// <summary>A strip of lethal spikes. (leftX, bottomY) is the bottom-left corner.</summary>
    private static GameObject Spikes(string name, Transform parent, float leftX, float bottomY,
                                     float width)
    {
        GameObject root = NewObject(name, parent, new Vector3(leftX, bottomY, 0f));
        root.layer = ProjectSettingsSetup.LayerHazard;

        int tiles = Mathf.Max(1, Mathf.RoundToInt(width / 2f));
        float pieceWidth = width / tiles;

        for (int i = 0; i < tiles; i++)
        {
            GameObject piece = NewChild($"{name}_{i:00}", root.transform,
                new Vector3(pieceWidth * (i + 0.5f), 0f, 0f));
            piece.layer = ProjectSettingsSetup.LayerHazard;

            AddSprite(piece, _spikes, "Hazards", 5, Vector2.zero, false);

            BoxCollider2D box = piece.AddComponent<BoxCollider2D>();
            box.size = new Vector2(pieceWidth * 0.95f, 0.7f);
            box.offset = new Vector2(0f, 0.2f);
            box.isTrigger = true;

            SetPrivateField(piece.AddComponent<Hazard>(), "respawnManager", _respawn);
        }
        return root;
    }

    // ==================================================================
    // Prefab instances
    // ==================================================================
    private static GameObject PhysicsProp(string prefabName, string name, Transform parent,
                                          Vector3 position, float worldSize)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            $"{ProjectSettingsSetup.PrefabsFolder}/{prefabName}.prefab");
        if (prefab == null)
        {
            Debug.LogError($"[LevelBuilder] Missing prefab '{prefabName}'.");
            return null;
        }

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * (worldSize / 2f);   // 64px props are 2 units
        return go;
    }

    private static GameObject Crate(string name, Transform parent, float x, float topY)
    {
        // Sits ON the surface: half the collider height above the ledge top. Placing
        // it below sank the crate into the platform, which is what made props look
        // like they were clipping through the floor.
        GameObject go = PhysicsProp("PhysicsCrate", name, parent,
                                     new Vector3(x, topY + 0.74f, 0f), 1.6f);
        if (go != null) go.GetComponent<SpriteRenderer>().sortingOrder = 2;
        return go;
    }

    private static GameObject Ball(string name, Transform parent, float x, float topY)
    {
        // Rests on the surface rather than sinking into it.
        GameObject go = PhysicsProp("PhysicsBall", name, parent,
                                     new Vector3(x, topY + 1.05f, 0f), 2.2f);
        if (go != null) go.GetComponent<SpriteRenderer>().sortingOrder = 2;
        return go;
    }

    private static GameObject MovingFloor(string name, Transform parent, Vector2 from,
                                           Vector2 to, float speed, float ledgeWidth)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            $"{ProjectSettingsSetup.PrefabsFolder}/MovingPlatform.prefab");
        if (prefab == null) return null;

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = from;
        ScaleToWidth(go, ledgeWidth);
        go.GetComponent<MovingPlatform>()
          .Configure(MovingPlatform.MoveMode.PingPong, to, speed, 0.3f);
        return go;
    }

    private static GameObject CrumbleFloor(string name, Transform parent, Vector2 centre, float width)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            $"{ProjectSettingsSetup.PrefabsFolder}/FallingPlatform.prefab");
        if (prefab == null) return null;

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(centre.x, centre.y - 0.45f, 0f);
        ScaleToWidth(go, width);
        return go;
    }

    /// <summary>
    /// Stretch a platform prefab to exactly <paramref name="width"/> world units.
    ///
    /// The scale is read off the prefab's own collider rather than a hard coded
    /// number, because the two had drifted apart: a prefab 5 units wide was being
    /// divided by 4, so every sliding and crumbling floor came out a quarter too
    /// wide and ate into the clear air beside it.
    /// </summary>
    private static void ScaleToWidth(GameObject go, float width)
    {
        BoxCollider2D box = go.GetComponent<BoxCollider2D>();
        float native = box != null ? box.size.x : 4f;
        go.transform.localScale = new Vector3(width / native, 1f, 1f);
    }

    private static GameObject SpringPad(string name, Transform parent, float x, float topY)
    {
        // Sits ON the surface rather than straddling it, so it never looks
        // buried in the ledge it is mounted on.
        GameObject go = NewObject(name, parent, new Vector3(x, topY + 0.5f, 0f));
        go.layer = ProjectSettingsSetup.LayerGround;
        AddSprite(go, _spring, "Main", 2, Vector2.zero, false);

        // Set here as well as in SpringPad.Awake: Awake does not run while the
        // scene is being authored, and a solid collider here would make the pad
        // look like it overlaps the floor it sits on.
        BoxCollider2D trigger = go.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(1.8f, 0.9f);
        trigger.offset = new Vector2(0f, -0.05f);

        go.AddComponent<SpringPad>();
        return go;
    }

    // ==================================================================
    // Background
    // ==================================================================
    private static void BuildBackground()
    {
        GameObject root = NewRoot("Background");

        // The tower camera never moves horizontally and only rises, so the
        // backdrop is a painted set of camera-locked layers: a stretched sky
        // gradient, a band of clouds and a band of hills. Each band is exactly
        // its own sprite height so a tiled sprite never repeats into stripes.
        GameObject sky = NewObject("BG_Sky", root.transform, Vector3.zero);
        sky.layer = ProjectSettingsSetup.LayerDefault;
        SpriteRenderer skyRenderer = sky.AddComponent<SpriteRenderer>();
        skyRenderer.sprite = _bgSky;
        skyRenderer.sortingLayerName = "Background";
        skyRenderer.sortingOrder = 0;
        // Sliced, not Simple: SpriteRenderer.size is ignored in Simple mode, which
        // would leave the sky as a narrow sliver at its native size.
        skyRenderer.drawMode = SpriteDrawMode.Sliced;
        skyRenderer.size = new Vector2(70f, 34f);
        sky.AddComponent<ParallaxLayer>().SetFactor(0f, 0f, 0f);

        AddParallaxLayer(root.transform, "BG_Clouds", _bgClouds, 1, 3.4f);
        AddParallaxLayer(root.transform, "BG_Hills", _bgHills, 2, -2.6f);
    }

    /// <summary>
    /// A horizontally tiling band that follows the camera vertically so it is
    /// always on screen. The renderer's height is the sprite's own world height,
    /// which is what stops a tiled sprite repeating into stripes.
    /// </summary>
    private static void AddParallaxLayer(Transform parent, string name, Sprite sprite,
                                          int order, float verticalOffset)
    {
        if (sprite == null) return;

        GameObject go = NewObject(name, parent, new Vector3(TowerCentreX, 0f, 0f));
        go.layer = ProjectSettingsSetup.LayerDefault;

        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerName = "Background";
        renderer.sortingOrder = order;
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.tileMode = SpriteTileMode.Continuous;
        renderer.size = new Vector2(TowerWidth + 40f, sprite.bounds.size.y);

        // factor 0 / verticalFactor 0 keeps the band locked to the camera.
        go.AddComponent<ParallaxLayer>().SetFactor(0f, 0f, verticalOffset);
    }

    // ==================================================================
    // The tower
    // ==================================================================
    /// <summary>
    /// <summary>One ledge of a floor, plus how far it is allowed to slide.</summary>
    private struct Ledge
    {
        public float Centre;
        public float Width;

        /// <summary>
        /// Signed slide distance. Negative slides left, positive slides right.
        ///
        /// A ledge anchored to the middle line can only travel one way, back
        /// towards its wall, so this is an offset from <see cref="Centre"/> to the
        /// far end of its run rather than a half range. It is clamped so the
        /// ledge can never reach the wall or close up against its neighbour.
        /// </summary>
        public float Travel;
    }

    private static void LedgesForFloor(int floor, ZoneDef zone, ref System.Random rng,
                                       List<Ledge> ledges)
    {
        ledges.Clear();

        bool onLeft = (floor & 1) == 0;
        float innerEdge = onLeft ? LeftHalfRight : RightHalfLeft;
        float wallInner = onLeft ? TowerLeft + LedgeInset : TowerRight - LedgeInset;
        float halfWidth = Mathf.Abs(wallInner - innerEdge);

        // How far a ledge may pull back from the middle before the step across to
        // the next floor gets wide. The jump reaches further than this, so a
        // sliding floor can still always be left.
        const float maxBackOff = 2f;

        bool wantsShelf = zone.MaxPlatforms > 1 && rng.NextDouble() < 0.5f;

        // A floor is either one generous ledge, or a main ledge at the middle line
        // plus a smaller shelf against the wall. Widths are drawn fresh every
        // floor, so no two floors are the same size.
        float inner = wantsShelf
            ? Mathf.Lerp(3f, 4.6f, (float)rng.NextDouble())
            : Mathf.Lerp(4.6f, Mathf.Min(WideLedge, halfWidth), (float)rng.NextDouble());

        Ledge main = new Ledge
        {
            Width = inner,
            Centre = onLeft ? innerEdge - inner * 0.5f : innerEdge + inner * 0.5f
        };

        Ledge shelf = new Ledge();
        if (wantsShelf)
        {
            float shelfWidth = Mathf.Clamp(halfWidth - inner - MinPlatformGap, 2f, 4f);
            shelf.Width = shelfWidth;
            shelf.Centre = onLeft ? wallInner + shelfWidth * 0.5f
                                  : wallInner - shelfWidth * 0.5f;
        }

        // Slide room: the run a ledge makes back towards its wall. Enough to be
        // worth riding, never enough to reach the wall or to close up against the
        // ledge beside it.
        float mainLow = onLeft
            ? Mathf.Max(wallInner + inner * 0.5f, innerEdge - maxBackOff - inner * 0.5f)
            : Mathf.Min(wallInner - inner * 0.5f, innerEdge + maxBackOff + inner * 0.5f);

        if (wantsShelf)
        {
            // The main ledge also has to keep clear of the shelf behind it.
            float behind = onLeft
                ? shelf.Centre + MinPlatformGap + inner * 0.5f
                : shelf.Centre - MinPlatformGap - inner * 0.5f;
            mainLow = onLeft ? Mathf.Max(mainLow, behind) : Mathf.Min(mainLow, behind);
        }

        main.Travel = mainLow - main.Centre;

        if (wantsShelf)
        {
            // The shelf runs the other way, from the wall towards the middle.
            float shelfHigh = onLeft
                ? main.Centre - MinPlatformGap - shelf.Width * 0.5f
                : main.Centre + MinPlatformGap + shelf.Width * 0.5f;
            shelf.Travel = shelfHigh - shelf.Centre;

            // Both ledges slide at the same time, so they each get only half of
            // the spare room between them. Otherwise they close the gap in to
            // nothing and the floor becomes one unrecognisable smear.
            float spare = Mathf.Abs(main.Centre - shelf.Centre)
                        - (main.Width + shelf.Width) * 0.5f - MinPlatformGap;
            float share = Mathf.Max(0f, spare) * 0.5f;
            main.Travel = Mathf.Clamp(main.Travel, -share, share);
            shelf.Travel = Mathf.Clamp(shelf.Travel, -share, share);
        }

        ledges.Add(main);
        if (wantsShelf) ledges.Add(shelf);
    }

    private static void BuildTower()
    {
        GameObject towerRoot = NewRoot("Tower");
        Transform tower = towerRoot.transform;

        // Side walls: solid, visible, and they stop the player leaving the tower.
        float towerTop = TotalFloors * FloorHeight + 12f;
        float wallHeight = towerTop + 8f;
        Solid("Tower_Wall_Left", tower, TowerLeft - WallThickness, towerTop, WallThickness,
              wallHeight, "wall");
        Solid("Tower_Wall_Right", tower, TowerRight, towerTop, WallThickness, wallHeight, "wall");

        System.Random rng = new System.Random(Seed);
        Transform[] zoneTransforms = new Transform[Zones.Length];
        for (int i = 0; i < Zones.Length; i++)
        {
            zoneTransforms[i] = NewSection(tower, Zones[i].Name);
        }

        List<Ledge> ledges = new List<Ledge>();

        for (int floor = FirstFloor; floor <= TotalFloors; floor++)
        {
            int zoneIndex = ZoneIndexFor(floor);
            ZoneDef zone = Zones[zoneIndex];
            Transform parent = NewSection(zoneTransforms[zoneIndex],
                                          "Floor " + floor.ToString("00"));
            float y = floor * FloorHeight;

            if (floor == TotalFloors)
            {
                BuildSummit(parent, y);
                continue;
            }

            // The starting floor is laid out by hand: a full half of the tower, so
            // there is room to build speed, with open sky above it and the open
            // channel right beside it.
            //
            // There is deliberately NO floor below this one. Anywhere you fall off
            // the tower drops you all the way past the bottom into the void and
            // back to the starting line, instead of onto a lower ledge you have to
            // climb back out of. That was the "I am stuck on floor 0 and cannot
            // fall" bug.
            if (floor == FirstFloor)
            {
                // Solid takes the LEFT edge, not the centre.
                float left = RightHalfLeft;
                float right = TowerRight - LedgeInset;
                Solid($"Platform_F{floor:00}_Main", parent, left, y,
                      right - left, PlatformThickness, "grass");
                continue;
            }

            LedgesForFloor(floor, zone, ref rng, ledges);

            for (int i = 0; i < ledges.Count; i++)
            {
                BuildFloorPlatform(parent, floor, y, ledges[i].Centre, ledges[i].Width,
                                   zone, ref rng, i, ledges[i].Travel);
            }
        }
    }

    private static int ZoneIndexFor(int floor)
    {
        for (int i = 0; i < Zones.Length; i++)
        {
            if (floor >= Zones[i].FirstFloor && floor <= Zones[i].LastFloor) return i;
        }
        return Zones.Length - 1;
    }

    /// <summary>
    /// Turns one ledge into whatever that floor calls for: a launch pad, a ledge
    /// that drops out, a sliding ledge, or a plain one. Which it is is drawn from
    /// the zone table, so the difficulty curve is a property of the floor number
    /// rather than of luck.
    /// </summary>
    private static void BuildFloorPlatform(Transform parent, int floor, float y, float centreX,
                                           float width, ZoneDef zone, ref System.Random rng,
                                           int index, float maxTravel)
    {
        string id = $"F{floor:00}_{index}";
        float top = y;

        bool wantsSpring = rng.NextDouble() < zone.SpringChance;
        double roll = rng.NextDouble();

        if (wantsSpring)
        {
            // A spring always sits on a solid wooden floor, so there is always
            // something to launch off.
            Solid($"Platform_{id}", parent, centreX - width * 0.5f, top, width,
                  PlatformThickness, "wood");
            SpringPad($"Spring_{id}", parent, centreX, top);
        }
        else if (roll < zone.CrumbleChance)
        {
            CrumbleFloor($"Crumble_{id}", parent, new Vector2(centreX, top), width);
        }
        else if (roll < zone.CrumbleChance + zone.MovingChance)
        {
            // Slides back along its own run and returns. The run was worked out in
            // LedgesForFloor and is already signed, so it can never reach the wall
            // or close up against the ledge beside it. With no room to slide it is
            // simply a solid ledge instead.
            float run = Mathf.Min(Mathf.Abs(maxTravel), (width - 1.2f) * 0.5f);
            if (run < 0.35f)
            {
                Solid($"Platform_{id}", parent, centreX - width * 0.5f, top, width,
                      PlatformThickness, "wood");
            }
            else
            {
                float direction = Mathf.Sign(maxTravel == 0f ? 1f : maxTravel);
                MovingFloor($"Moving_{id}", parent,
                            new Vector2(centreX, top - 0.45f),
                            new Vector2(centreX + direction * run, top - 0.45f),
                            2.4f, width);
            }
        }
        else
        {
            // Ice is decided on its own, not as a side effect of the spikes: a
            // slippery ledge is a surface, and it should still appear now that
            // the spikes are gone.
            bool icy = rng.NextDouble() < zone.IceChance;
            Solid($"Platform_{id}", parent, centreX - width * 0.5f, top, width,
                  PlatformThickness, icy ? "ice" : "grass");
        }

        // A crate now and then, never on a launch pad. The old heavy ball prop is
        // gone: at a glance it read as a saw blade, and a ball that rolled into the
        // player was pure confusion.
        bool propAllowed = floor > FirstFloor && width >= SmallestLedge && !wantsSpring;
        if (propAllowed && rng.NextDouble() < 0.3f)
        {
            Crate($"Crate_{id}", parent, centreX, top);
        }
    }
    /// <summary>
    /// The top of the tower: the landing floor, the goal flag, and the finish trigger.
    ///
    /// The summit obeys the same rule as every other floor - it lives in ONE half
    /// of the tower, the half opposite the floor below it.
    ///
    /// It used to be a single slab spanning almost the whole width, which put 1.6
    /// units of solid rock directly over the top floor. The character would step
    /// under it, jump, clip the underside after barely leaving the ground and have
    /// nowhere to go. The final jump of the game was physically impossible, so the
    /// level could not be finished at all.
    /// </summary>
    private static void BuildSummit(Transform parent, float y)
    {
        bool onLeft = (TotalFloors & 1) == 0;
        float left = onLeft ? TowerLeft + LedgeInset : RightHalfLeft;
        float right = onLeft ? LeftHalfRight : TowerRight - LedgeInset;
        float centre = (left + right) * 0.5f;

        Solid("Platform_SUMMIT", parent, left, y, right - left, PlatformThickness, "grass");

        // The flag stands ON the summit floor.
        //
        // A sprite is drawn centred on its transform, so putting the transform on
        // the floor surface buries the bottom half of it in the dirt - which is
        // exactly what the flag used to look like: a pole driven through the
        // ground with the banner underground. Raising it by half its own height
        // puts its base exactly on the grass.
        GameObject flag = NewObject("GoalFlag", parent, Vector3.zero);
        flag.layer = ProjectSettingsSetup.LayerFinish;
        flag.tag = "Finish";
        AddSprite(flag, _flag, "Main", 3, Vector2.zero, false);

        float flagHeight = _flag != null ? _flag.bounds.size.y : 6f;
        flag.transform.position = new Vector3(centre, y + flagHeight * 0.5f, 0f);

        // The finish trigger sits on the landing floor, so simply arriving on the
        // summit ends the run.
        GameObject finish = NewObject("FinishPoint", parent, new Vector3(centre, y + 1.2f, 0f));
        finish.layer = ProjectSettingsSetup.LayerFinish;
        finish.tag = "Finish";
        BoxCollider2D box = finish.AddComponent<BoxCollider2D>();
        box.size = new Vector2(right - left, 2.4f);
        box.isTrigger = true;
        finish.AddComponent<FinishPoint>();
    }

    // ==================================================================
    // Systems, player, camera, UI
    // ==================================================================
    private static void BuildSystems()
    {
        GameObject systems = NewRoot("GameSystems");

        GameObject spawnObject = NewObject("PlayerSpawnPoint", systems.transform,
            new Vector3(StartingLineX, FirstFloor * FloorHeight, 0f));
        spawnObject.layer = ProjectSettingsSetup.LayerGround;
        spawnObject.tag = "SpawnPoint";
        PlayerSpawnPoint spawnPoint = spawnObject.AddComponent<PlayerSpawnPoint>();
        SetPrivateField(spawnPoint, "spawnClearance", 1.2f);

        RespawnManager respawn = spawnObject.AddComponent<RespawnManager>();
        SetPrivateField(respawn, "spawnPoint", spawnPoint);
        SetPrivateField(respawn, "playerMask",
            (LayerMask)(1 << ProjectSettingsSetup.LayerPlayer));
        SetPrivateField(respawn, "absoluteKillY", -14f);
        SetPrivateField(respawn, "useCheckpoints", true);
        _respawn = respawn;

        BuildAudio();
    }

    private static void BuildAudio()
    {
        GameObject audio = NewRoot("AudioManager");
        AudioManager manager = audio.AddComponent<AudioManager>();
        SetPrivateField(manager, "musicClip", _music);
        if (_music == null)
        {
            Debug.LogWarning("[LevelBuilder] Assets/Audio/AshfallTheme.wav was not found - the game "
                             + "will run silently.");
        }

        GameObject music = new GameObject("MusicSource");
        music.transform.SetParent(audio.transform, false);
        AudioSource source = music.AddComponent<AudioSource>();
        source.clip = _music;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0.35f;
    }

    private static void BuildPlayer()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            $"{ProjectSettingsSetup.PrefabsFolder}/Player.prefab");
        if (prefab == null)
        {
            Debug.LogError("[LevelBuilder] Missing Player prefab.");
            return;
        }

        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        player.name = "Player";
        player.transform.SetParent(null, false);
        player.tag = "Player";
        player.layer = ProjectSettingsSetup.LayerPlayer;

        PlayerController controller = player.GetComponent<PlayerController>();
        controller.ScriptedInput = null;

        // Sit the player exactly on the spawn point's standing position.
        PlayerSpawnPoint spawn = Object.FindAnyObjectByType<PlayerSpawnPoint>();
        player.transform.position = spawn != null ? spawn.SpawnPosition
                                                 : new Vector3(StartingLineX, FirstFloor * FloorHeight + 1.2f, 0f);

        _player = player;
    }

    private static void BuildCamera()
    {
        GameObject go = NewObject("MainCamera", null,
            new Vector3(TowerCentreX, CameraSize, -10f));
        go.tag = "MainCamera";

        Camera cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = CameraSize;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.53f, 0.80f, 0.94f);
        cam.nearClipPlane = -10f;
        cam.farClipPlane = 10f;

        // Without an AudioListener there is no audio output at all. An AudioSource
        // will still report isPlaying, so this failure is completely silent - the
        // music simply never comes out - which is exactly how it went unnoticed.
        // Exactly one listener is allowed, so it lives on the main camera.
        go.AddComponent<AudioListener>();

        TowerCamera follow = go.AddComponent<TowerCamera>();
        SetPrivateField(follow, "target", _player != null ? _player.transform : null);
        SetPrivateField(follow, "centreX", TowerCentreX);
        // Only just above the character. Anything larger and the character ends up
        // jammed against the bottom of the screen with nothing visible below them.
        SetPrivateField(follow, "heightAbovePlayer", 0.6f);
        SetPrivateField(follow, "smoothTime", 0.2f);
        SetPrivateField(follow, "lookAhead", 0.6f);
        SetPrivateField(follow, "fallLookAhead", 2.4f);
        SetPrivateField(follow, "fallSmoothTime", 0.35f);
        // Low enough to see the whole of the starting floor and a little air under it.
        SetPrivateField(follow, "minimumY", FirstFloor * FloorHeight + 1.8f);
    }

    private static void BuildFallDetector()
    {
        GameObject go = NewObject("FallDetector", null, new Vector3(TowerCentreX, -14f, 0f));
        go.layer = ProjectSettingsSetup.LayerDefault;
        FallDetector detector = go.AddComponent<FallDetector>();
        SetPrivateField(detector, "respawnManager", _respawn);
    }

    private static void BuildUI()
    {
        GameObject canvasObject = NewRoot("UI_Canvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        Font font = BuiltinFont();

        // ---- floor counter, top left, small but readable -------------------
        // Deliberately quiet. A big number in the middle of the screen fights the
        // game for attention; 20pt in the corner is readable at a glance and stays
        // out of the way.
        GameObject counterObject = NewPanel("FloorCounter", canvasObject.transform);
        Text floorLabel = NewLabel("FloorLabel", counterObject.transform, font,
            "FLOOR 1", 20, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(300f, 34f));
        floorLabel.color = new Color(1f, 1f, 1f, 0.85f);

        FloorCounter counter = counterObject.AddComponent<FloorCounter>();
        SetPrivateField(counter, "player", _player != null ? _player.transform : null);
        SetPrivateField(counter, "label", floorLabel);
        SetPrivateField(counter, "baseY", 0f);
        SetPrivateField(counter, "floorHeight", FloorHeight);

        // ---- controls hint, bottom centre, fades itself out --------------
        // A full screen panel, so the text can anchor to the real bottom edge of
        // the canvas instead of the middle of a default sized box.
        GameObject controls = NewPanel("ControlsHint", canvasObject.transform);
        Text controlsText = NewLabel("ControlsText", controls.transform, font,
            "A / D or ARROW KEYS to move      SPACE or W to jump",
            24, TextAnchor.LowerCenter,
            new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(1200f, 50f));
        controlsText.color = new Color(1f, 1f, 1f, 0.75f);
        CanvasGroup controlsGroup = controls.AddComponent<CanvasGroup>();

        // ---- level complete panel, switched off to start -----------------
        GameObject complete = NewPanel("LevelCompletePanel", canvasObject.transform);
        CanvasGroup completeGroup = complete.AddComponent<CanvasGroup>();
        completeGroup.alpha = 0f;

        Text completeTitle = NewLabel("CompleteTitle", complete.transform, font,
            "LEVEL COMPLETE!", 74, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1100f, 100f));
        completeTitle.color = new Color(1f, 0.97f, 0.9f, 1f);

        Text completeStats = NewLabel("CompleteStats", complete.transform, font,
            "", 30, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1100f, 60f));
        completeStats.color = new Color(1f, 1f, 1f, 0.95f);

        Text restartHint = NewLabel("RestartHint", complete.transform, font,
            "press R to climb again", 26, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1100f, 50f));
        restartHint.color = new Color(1f, 1f, 1f, 0.8f);

        complete.SetActive(false);

        // ---- wire the HUD ------------------------------------------------
        HUDController hud = canvasObject.AddComponent<HUDController>();
        SetPrivateField(hud, "controlsLabel", controlsText);
        SetPrivateField(hud, "controlsGroup", controlsGroup);
        SetPrivateField(hud, "completePanel", complete);
        SetPrivateField(hud, "completeTitle", completeTitle);
        SetPrivateField(hud, "completeStats", completeStats);
        SetPrivateField(hud, "restartHint", restartHint);
        SetPrivateField(hud, "completeGroup", completeGroup);

        // ---- game manager, last, so it can see all of the above -----------
        GameObject managerObject = NewChild("GameManager", canvasObject.transform, Vector3.zero);
        GameManager game = managerObject.AddComponent<GameManager>();
        SetPrivateField(game, "respawnManager", _respawn);
        SetPrivateField(game, "audioManager", Object.FindAnyObjectByType<AudioManager>());
        SetPrivateField(game, "hud", hud);
        SetPrivateField(game, "levelName", LevelBuilder.TotalFloors + " FLOORS");
        SetPrivateField(game, "gameTitle", PlayerSettings.productName);

        // The goal flag is built with the tower, long before the game manager
        // exists, so wire it up last.
        FinishPoint[] finishes = Object.FindObjectsByType<FinishPoint>(
            FindObjectsInactive.Include);
        for (int i = 0; i < finishes.Length; i++)
        {
            SetPrivateField(finishes[i], "gameManager", game);
        }
    }

    /// <summary>
    /// A container that fills the whole canvas, so its children can anchor to the
    /// real screen edges. A plain child object gets a default sized RectTransform
    /// in the middle of the canvas, which quietly throws every anchored label off
    /// position.
    /// </summary>
    private static GameObject NewPanel(string name, Transform parent)
    {
        GameObject go = NewChild(name, parent, Vector3.zero);

        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        return go;
    }

    private static Text NewLabel(string name, Transform parent, Font font, string text,
                                 int size, TextAnchor anchor, Vector2 anchorPoint,
                                 Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        GameObject go = NewChild(name, parent, Vector2.zero);

        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchorPoint;
        rect.anchorMax = anchorPoint;
        rect.pivot = anchorPoint;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Text label = go.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.alignment = anchor;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    /// <summary>
    /// A font that is guaranteed to exist. Unity replaced the built-in Arial with
    /// LegacyRuntime.ttf, so try the new name first and fall back for older
    /// editors rather than shipping UI text that renders nothing.
    /// </summary>
    private static Font BuiltinFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) Debug.LogError("[LevelBuilder] No built-in font available; UI will not render.");
        return font;
    }

    // ==================================================================
    // Reflection helper, shared with the other editor tools
    // ==================================================================
    /// <summary>
    /// Assigns a private [SerializeField] on a component. The level is built in
    /// code rather than by hand, so this is how the Inspector references get wired
    /// - and it fails loudly rather than silently leaving a field null.
    /// </summary>
    public static void SetPrivateField(object target, string fieldName, object value)
    {
        if (target == null)
        {
            Debug.LogError($"[LevelBuilder] Cannot set '{fieldName}' on a null object.");
            return;
        }

        System.Type type = target.GetType();
        System.Reflection.FieldInfo field = null;
        while (type != null && field == null)
        {
            field = type.GetField(fieldName,
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Public);
            type = type.BaseType;
        }

        if (field == null)
        {
            Debug.LogError($"[LevelBuilder] {target.GetType().Name} has no field '{fieldName}'.");
            return;
        }

        field.SetValue(target, value);
    }
}
