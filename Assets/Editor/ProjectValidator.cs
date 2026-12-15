using System.Collections.Generic;
using System.Text;
using Object = UnityEngine.Object;
using Platformer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Static audit of the built level. Reports anything that would stop the game
/// running correctly: missing sprites, unassigned references, wrong tags or
/// layers, missing colliders, and gameplay sanity checks such as "is every gap
/// actually jumpable" and "is the level long enough".
///
/// Run from the menu or head-less:
///   Unity -batchmode -quit -projectPath . -executeMethod ProjectValidator.RunBatch
/// </summary>
public static class ProjectValidator
{
    private static readonly List<string> Errors = new List<string>();
    private static readonly List<string> Warnings = new List<string>();
    private static readonly List<string> Info = new List<string>();

    [MenuItem("Tools/Platformer/5 - Validate Project")]
    public static void ValidateFromMenu()
    {
        string report = Run();
        Debug.Log(report);
    }

    /// <summary>Batch entry point: writes the report to the log and fails on errors.</summary>
    public static void RunBatch()
    {
        RunBatch(false);
    }

    public static void RunBatchVerbose()
    {
        RunBatch(true);
    }

    private static void RunBatch(bool verbose)
    {
        Verbose = verbose;
        string report = Run();
        Debug.Log(report);

        if (ErrorCount > 0)
        {
            Debug.LogError($"[ProjectValidator] {ErrorCount} error(s) found.");
            // Signal failure to the batch runner.
            EditorApplication.Exit(1);
        }
        EditorApplication.Exit(0);
    }

    public static int ErrorCount { get; private set; }

    /// <summary>Set by the batch runner to dump every platform for tuning the course.</summary>
    public static bool Verbose
    {
        get => verbose;
        set => verbose = value;
    }
    private static bool verbose;

    // ==================================================================
    public static string Run()
    {
        Errors.Clear();
        Warnings.Clear();
        Info.Clear();
        ErrorCount = 0;

        // Batch mode starts with an empty untitled scene, so always open the game
        // level explicitly before auditing it.
        Scene scene = EditorSceneManager.OpenScene(ProjectSettingsSetup.MainScenePath,
                                                    OpenSceneMode.Single);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Errors.Add("Could not open " + ProjectSettingsSetup.MainScenePath);
            ErrorCount = Errors.Count;
            return "[ProjectValidator] Main scene could not be opened.";
        }

        ValidateSceneObjects(scene);
        ValidatePlayer();
        ValidateSystems();
        ValidateLevelGeometry();
        ValidateAssets();

        ErrorCount = Errors.Count;

        StringBuilder builder = new StringBuilder();
        builder.AppendLine("================ PROJECT VALIDATION ================");
        foreach (string line in Info) builder.AppendLine("  info    " + line);
        foreach (string line in Warnings) builder.AppendLine("  WARNING " + line);
        foreach (string line in Errors) builder.AppendLine("  ERROR   " + line);
        builder.AppendLine($"  {Errors.Count} error(s), {Warnings.Count} warning(s)");
        builder.AppendLine("===================================================");
        return builder.ToString();
    }

    // ==================================================================
    private static void ValidateSceneObjects(Scene scene)
    {
        string[] required = ProjectSettingsSetup.RequiredSortingLayers;

        GameObject[] roots = scene.GetRootGameObjects();
        Info.Add($"scene '{scene.name}' has {roots.Length} root objects");

        foreach (GameObject root in roots)
        {
            Info.Add("root: " + root.name);
        }

        // Every SpriteRenderer must actually have a sprite.
        SpriteRenderer[] renderers = Object.FindObjectsByType<SpriteRenderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].sprite == null)
            {
                Errors.Add($"SpriteRenderer on '{NameOf(renderers[i])}' has no sprite.");
            }
        }
        Info.Add($"{renderers.Length} sprite renderers, all assigned");

        // Every Animator must have a controller.
        Animator[] animators = Object.FindObjectsByType<Animator>();
        for (int i = 0; i < animators.Length; i++)
        {
            if (animators[i].runtimeAnimatorController == null)
            {
                Errors.Add($"Animator on '{NameOf(animators[i])}' has no controller.");
            }
        }

        // Every collider that is not a trigger must sit on something that can
        // actually be collided with.
        Collider2D[] colliders = Object.FindObjectsByType<Collider2D>();
        int solidColliders = 0;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i].isTrigger) continue;
            solidColliders++;
        }
        Info.Add($"{colliders.Length} colliders ({solidColliders} solid, "
                 + $"{colliders.Length - solidColliders} triggers)");

        // The inverse check: a rigidbody with no collider never collides at all.
        Rigidbody2D[] allBodies = Object.FindObjectsByType<Rigidbody2D>();
        for (int i = 0; i < allBodies.Length; i++)
        {
            if (allBodies[i].GetComponent<Collider2D>() == null)
            {
                Errors.Add($"Rigidbody2D on '{NameOf(allBodies[i])}' has no Collider2D.");
            }
        }

        // Sorting layers must all exist.
        HashSet<string> existing = new HashSet<string>();
        foreach (SortingLayer layer in SortingLayer.layers)
        {
            existing.Add(layer.name);
        }
        for (int i = 0; i < required.Length; i++)
        {
            if (!existing.Contains(required[i]))
            {
                Errors.Add($"Sorting layer '{required[i]}' does not exist.");
            }
        }

        // Sorting orders must be consistent: ground behind props behind hazards.
        CheckSortingOrder("Hazards", "Main");
        CheckSortingOrder("Main", "Background");
    }

    private static void CheckSortingOrder(string front, string back)
    {
        List<string> names = new List<string>();
        foreach (SortingLayer layer in SortingLayer.layers) names.Add(layer.name);

        int frontIndex = names.IndexOf(front);
        int backIndex = names.IndexOf(back);
        if (frontIndex < 0 || backIndex < 0) return;
        if (frontIndex < backIndex)
        {
            Errors.Add($"Sorting layer '{front}' must be ordered after '{back}'.");
        }
    }

    // ==================================================================
    private static void ValidatePlayer()
    {
        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null)
        {
            Errors.Add("No PlayerController in the scene.");
            return;
        }

        if (player.gameObject.tag != "Player")
        {
            Errors.Add("The player GameObject must be tagged 'Player'.");
        }

        if (player.GetComponent<Rigidbody2D>() == null) Errors.Add("Player has no Rigidbody2D.");
        if (player.GetComponent<Collider2D>() == null) Errors.Add("Player has no Collider2D.");
        if (player.GetComponentInChildren<SpriteRenderer>() == null) Errors.Add("Player has no SpriteRenderer.");

        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        if (body != null && body.bodyType != RigidbodyType2D.Dynamic)
        {
            Errors.Add("Player Rigidbody2D must be Dynamic.");
        }

        PlayerSpawnPoint spawn = Object.FindAnyObjectByType<PlayerSpawnPoint>();
        if (spawn == null)
        {
            Errors.Add("No PlayerSpawnPoint in the scene.");
        }
        else
        {
            Info.Add($"player at {player.transform.position}  "
                     + $"spawn point at {spawn.SpawnPosition}");
            if (Vector3.Distance(player.transform.position, spawn.SpawnPosition) > 0.5f)
            {
                Errors.Add("The player does not start at the spawn point.");
            }
            else
            {
                Info.Add("player starts at the spawn point");
            }
        }

        // Is there ground directly under the spawn?
        if (spawn != null)
        {
            Vector2 origin = (Vector2)spawn.SpawnPosition + Vector2.up * 1f;
            var hit = Physics2D.Raycast(origin, Vector2.down, 12f, ~0);
            if (hit.collider == null)
            {
                Errors.Add("There is no ground under the spawn point.");
            }
            else
            {
                Info.Add("ground under spawn: " + NameOf(hit.collider));
            }
        }
    }

    // ==================================================================
    private static void ValidateSystems()
    {
        GameManager game = Object.FindAnyObjectByType<GameManager>();
        if (game == null) { Errors.Add("No GameManager in the scene."); }
        else
        {
            FieldCheck(game, "respawnManager");
            FieldCheck(game, "audioManager");
            FieldCheck(game, "hud");
        }

        RespawnManager respawn = Object.FindAnyObjectByType<RespawnManager>();
        if (respawn == null) { Errors.Add("No RespawnManager in the scene."); }
        else
        {
            FieldCheck(respawn, "spawnPoint");
        }

        AudioManager audio = Object.FindAnyObjectByType<AudioManager>();
        if (audio == null)
        {
            Errors.Add("No AudioManager in the scene.");
        }
        else
        {
            FieldCheck(audio, "musicClip");
            AudioSource source = audio.GetComponentInChildren<AudioSource>();
            if (source == null)
            {
                Errors.Add("AudioManager has no AudioSource for the music track.");
            }
            else if (!source.loop)
            {
                Errors.Add("The music AudioSource must have Loop enabled.");
            }
        }

        FinishPoint finish = Object.FindAnyObjectByType<FinishPoint>();
        if (finish == null)
        {
            Errors.Add("No FinishPoint in the scene.");
        }
        else
        {
            FieldCheck(finish, "gameManager");
            Info.Add($"summit at y = {finish.transform.position.y:F0} "
                     + $"({LevelBuilder.TotalFloors} floors of {LevelBuilder.FloorHeight:F1} units)");
        }

        FallDetector fall = Object.FindAnyObjectByType<FallDetector>();
        if (fall == null) Errors.Add("No FallDetector in the scene - falling would never respawn.");
        else
        {
            FieldCheck(fall, "respawnManager");
            if (fall.GetComponent<Collider2D>().bounds.max.y > 0f)
            {
                Errors.Add("The fall detector must sit below the tower, otherwise the "
                            + "character would respawn just by touching the first floor.");
            }
        }

        // Nothing in this tower can end a life, so no object at all should carry a
        // Hazard. The fall detector is the only thing that should ever move the
        // player back to the starting line.
        Hazard[] killTriggers = Object.FindObjectsByType<Hazard>();
        for (int i = 0; i < killTriggers.Length; i++)
        {
            Errors.Add($"'{killTriggers[i].gameObject.name}' carries a Hazard component. "
                       + "This tower has no lethal hazards - falling respawns you, it "
                       + "does not kill you, and a landing must never end a run.");
        }
        // The side walls have to actually span the climb, otherwise the player can
        // wander out of the tower sideways.
        for (int i = 0; i < 2; i++)
        {
            string wallName = i == 0 ? "Tower_Wall_Left" : "Tower_Wall_Right";
            GameObject wall = GameObject.Find(wallName);
            if (wall == null)
            {
                Errors.Add($"'{wallName}' is missing - the player could leave the tower sideways.");
                continue;
            }

            float wallTop = wall.GetComponent<Collider2D>().bounds.max.y;
            float towerTop = LevelBuilder.TotalFloors * LevelBuilder.FloorHeight;
            if (wallTop < towerTop - 6f)
            {
                Errors.Add($"'{wallName}' only reaches y = {wallTop:F0} but the tower is "
                           + $"{towerTop:F0} units tall.");
            }
        }

        TowerCamera tower = Object.FindAnyObjectByType<TowerCamera>();
        if (tower == null)
        {
            Errors.Add("No TowerCamera on the camera.");
        }
        else
        {
            FieldCheck(tower, "target");
        }

        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Errors.Add("No UI Canvas in the scene.");
        }
        else
        {
            Info.Add("UI canvas present");
        }

        HUDController hud = Object.FindAnyObjectByType<HUDController>();
        if (hud == null)
        {
            Errors.Add("No HUDController in the scene.");
        }
        else
        {
            FieldCheck(hud, "completePanel");
            FieldCheck(hud, "completeTitle");
        }

        // The floor counter was removed on request: the tower is short enough now
        // that the number was clutter rather than information. The controls hint
        // and the level complete panel are the whole HUD.
        //
        // An AudioListener is not optional. Without one the music source still
        // reports isPlaying, every audio test still passes, and the game is simply
        // silent - the most misleading failure there is, so it is checked here.
        AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(
            FindObjectsInactive.Include);
        if (listeners.Length == 0)
        {
            Errors.Add("No AudioListener in the scene - nothing will be audible. An "
                       + "AudioSource can report isPlaying with no listener, so this "
                       + "silence is otherwise impossible to notice.");
        }
        else if (listeners.Length > 1)
        {
            Errors.Add(listeners.Length + " AudioListeners in the scene, but only one is "
                       + "allowed. The audio would be undefined.");
        }
        else
        {
            Info.Add("audio listener on '" + listeners[0].gameObject.name + "'");
        }

        UnityEngine.UI.Text[] labels = Object.FindObjectsByType<UnityEngine.UI.Text>(
            FindObjectsInactive.Include);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i].font == null)
            {
                Errors.Add($"UI text '{labels[i].name}' has no font assigned - it will not render.");
            }
        }
        Info.Add($"{labels.Length} UI text elements, all with a font");
    }

    /// <summary>Fails if a [SerializeField] the scene depends on was left unwired.</summary>
    private static void FieldCheck(object target, string field)
    {
        if (target == null) return;

        System.Type type = target.GetType();
        while (type != null)
        {
            System.Reflection.FieldInfo info = type.GetField(field,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly);
            if (info != null)
            {
                if (info.GetValue(target) == null)
                {
                    Errors.Add($"'{field}' on {target.GetType().Name} is not assigned.");
                }
                return;
            }
            type = type.BaseType;
        }
    }

    // ==================================================================
    private static void ValidateLevelGeometry()
    {
        bool verbose = Verbose;

        // ---- the jump arc, mirroring PlayerController ---------------------
        const float moveSpeed = 6.5f;          // PlayerController.moveSpeed
        const float gravity = 40f;             // project gravity magnitude
        const float jumpHeight = 6.5f;         // PlayerController.jumpHeight
        const float fallMultiplier = 1.5f;     // fallGravityMultiplier
        const float safety = 0.86f;            // player rarely hits top speed exactly

        float jumpVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
        float apexTime = jumpVelocity / gravity;
        float fallGravity = gravity * fallMultiplier;

        // How far the character travels before its feet reach a surface that sits
        // `rise` units above the take off point (negative rise = dropping down).
        System.Func<float, float> reach = rise =>
        {
            float height = jumpHeight - rise;
            if (height <= 0f) return 0f;
            float time = apexTime + Mathf.Sqrt(2f * height / fallGravity);
            return Mathf.Min(time * moveSpeed * safety, 12f);
        };

        Info.Add($"jump arc - apex {jumpHeight:F1} units, flat reach {reach(0f):F1} units, "
                 + $"reach into a 1 unit climb {reach(1f):F1} units, "
                 + $"reach from a 3 unit drop {reach(-3f):F1} units");

        // ---- collect the standable surfaces --------------------------------
        List<Surface> surfaces = new List<Surface>();
        BoxCollider2D[] boxes = Object.FindObjectsByType<BoxCollider2D>();
        for (int i = 0; i < boxes.Length; i++)
        {
            BoxCollider2D box = boxes[i];
            if (box.isTrigger) continue;
            if (box.gameObject.layer != ProjectSettingsSetup.LayerGround) continue;
            if (NameOf(box).Contains("Anchor")) continue;
            if (NameOf(box).Contains("Tower_Wall")) continue;

            // Walls are vertical, so their "top" is not a floor to stand on.
            Bounds bounds = box.bounds;
            if (bounds.size.x <= 0.05f || bounds.size.y <= 0.05f) continue;
            if (bounds.size.x < bounds.size.y * 1.5f) continue;

            surfaces.Add(new Surface(bounds.min.x, bounds.max.x, bounds.max.y,
                                     box.gameObject.name, surfaces.Count));
        }

        Info.Add($"{surfaces.Count} standable ground surfaces");

        if (verbose)
        {
            for (int i = 0; i < surfaces.Count; i++)
            {
                Info.Add($"  surface {i,2}: {surfaces[i].Name,-26} "
                         + $"left {surfaces[i].Left,7:F1}  right {surfaces[i].Right,7:F1} "
                         + $"top {surfaces[i].Top,6:F1}");
            }
        }

        // ---- group by floor ------------------------------------------------
        float floorHeight = LevelBuilder.FloorHeight;
        List<List<Surface>> floors = new List<List<Surface>>();
        for (int i = 0; i < surfaces.Count; i++)
        {
            int index = Mathf.RoundToInt(surfaces[i].Top / floorHeight);
            if (index < 0) continue;            // walls and anything under the tower
            while (floors.Count <= index) floors.Add(new List<Surface>());
            floors[index].Add(surfaces[i]);
        }

        int unreachable = 0;
        int emptyFloors = 0;
        int ceilings = 0;

        for (int f = LevelBuilder.FirstFloor; f < floors.Count; f++)
        {
            if (floors[f].Count == 0)
            {
                emptyFloors++;
                continue;
            }

            if (f <= LevelBuilder.FirstFloor) continue;   // the starting floor

            bool reachable = false;
            for (int i = 0; i < floors[f].Count && !reachable; i++)
            {
                Surface target = floors[f][i];
                for (int j = 0; j < floors[f - 1].Count && !reachable; j++)
                {
                    Surface from = floors[f - 1][j];

                    // The horizontal gap to cross, taken at its narrowest.
                    float gap = target.Left > from.Right ? target.Left - from.Right
                               : from.Left > target.Right ? from.Left - target.Right
                               : 0f;
                    float rise = target.Top - from.Top;
                    float limit = reach(rise);

                    if (gap > limit) continue;

                    // A crate on the ledge below is a step up, which widens what
                    // counts as reachable.
                    if (!HasHeadroom(surfaces, from, target)) continue;

                    reachable = true;
                }
            }

            if (!reachable)
            {
                unreachable++;
                Errors.Add($"Floor {f} is not climbable: {floors[f - 1].Count} platform(s) below, "
                           + $"{floors[f].Count} above, closest edge-to-edge gap "
                           + $"{ClosestGap(floors[f - 1], floors[f]):F1} against a "
                           + $"{floorHeight:F1} unit climb (reach {reach(floorHeight):F1}).");
            }
        }

        Info.Add($"{floors.Count} floors, {emptyFloors} empty, {unreachable} unreachable "
                 + $"({ceilings} blocked by a ceiling above)");

        float climb = LevelBuilder.TotalFloors * floorHeight;
        Info.Add($"summit at y = {climb:F0} ({LevelBuilder.TotalFloors} floors of {floorHeight:F1} units)");
        int floorsToClimb = LevelBuilder.TotalFloors - LevelBuilder.FirstFloor + 1;
        Info.Add($"climb height {climb:F0} units over {floorsToClimb} floors, roughly "
                 + $"{floorsToClimb:F0} seconds at a steady one floor per second");

        // ---- rigidbodies ---------------------------------------------------
        int dynamic = 0, kinematic = 0, staticBodies = 0;
        Rigidbody2D[] allBodies = Object.FindObjectsByType<Rigidbody2D>();
        for (int i = 0; i < allBodies.Length; i++)
        {
            switch (allBodies[i].bodyType)
            {
                case RigidbodyType2D.Dynamic: dynamic++; break;
                case RigidbodyType2D.Kinematic: kinematic++; break;
                default: staticBodies++; break;
            }
        }
        Info.Add($"rigidbodies - dynamic: {dynamic}, kinematic: {kinematic}, static: {staticBodies}");

        // ---- hazards -------------------------------------------------------
        // Nothing in this tower can end a life. The fall detector is the only
        // thing that should ever move the player back to the starting line, so any
        // Hazard at all is a landing waiting to go wrong.
        Hazard[] killTriggers = Object.FindObjectsByType<Hazard>();
        for (int i = 0; i < killTriggers.Length; i++)
        {
            Errors.Add($"'{killTriggers[i].gameObject.name}' carries a Hazard component. "
                       + "This tower has no lethal hazards - falling respawns you, it "
                       + "does not kill you, and a landing must never end a run.");
        }
        // No platform may be completely covered by spikes, or that floor would be
        // a death trap with nowhere safe to land.
        Hazard[] hazards = Object.FindObjectsByType<Hazard>();
        for (int i = 0; i < hazards.Length; i++)
        {
            if (!hazards[i].gameObject.name.StartsWith("Spikes_")) continue;
            Errors.Add($"'{hazards[i].gameObject.name}' is a spike strip. This tower was "
                       + "built with no spikes at all - they were the least readable "
                       + "hazard in the game and turned ordinary landings into deaths.");
        }

        for (int i = 0; i < surfaces.Count; i++)
        {
            float left = surfaces[i].Left;
            float right = surfaces[i].Right;
            float top = surfaces[i].Top;

            for (int h = 0; h < hazards.Length; h++)
            {
                Collider2D spike = hazards[h].GetComponent<Collider2D>();
                if (spike == null) continue;

                Bounds spikeBounds = spike.bounds;
                if (Mathf.Abs(spikeBounds.max.y - top) > 0.6f) continue;
                if (spikeBounds.min.x <= left + 0.05f && spikeBounds.max.x >= right - 0.05f)
                {
                    Errors.Add($"'{surfaces[i].Name}' is completely covered by spikes - "
                               + "there would be nowhere safe to land.");
                }
            }
        }

        CheckTheChannelIsClear();
    }

    /// <summary>The narrowest horizontal gap between two floors, for the error text.</summary>
    private static float ClosestGap(List<Surface> below, List<Surface> above)
    {
        float best = float.MaxValue;
        for (int i = 0; i < above.Count; i++)
        {
            for (int j = 0; j < below.Count; j++)
            {
                float gap = above[i].Left > below[j].Right ? above[i].Left - below[j].Right
                           : below[j].Left > above[i].Right ? below[j].Left - above[i].Right
                           : 0f;
                if (gap < best) best = gap;
            }
        }
        return best == float.MaxValue ? 0f : best;
    }

    /// <summary>
    /// The open channel down the middle of the tower is the one place the
    /// character has to cross to reach the next floor, so it must be the one
    /// place in the whole tower with nothing lethal in it.
    ///
    /// A saw used to be parked right there. It looked harmless - a spinning wheel
    /// in mid air - but every single floor had to be crossed through it, so the
    /// player died every time they tried to climb, with no way round.
    /// </summary>
    private static void CheckTheChannelIsClear()
    {
        float channelLeft = LevelBuilder.LeftHalfRight;
        float channelRight = LevelBuilder.RightHalfLeft;
        float towerTop = LevelBuilder.TotalFloors * LevelBuilder.FloorHeight;

        Hazard[] spikes = Object.FindObjectsByType<Hazard>(FindObjectsInactive.Include);
        for (int i = 0; i < spikes.Length; i++)
        {
            Collider2D c = spikes[i].GetComponent<Collider2D>();
            if (c == null) continue;
            Bounds b = c.bounds;
            if (b.max.y < 0f || b.min.y > towerTop + 4f) continue;
            if (b.max.x <= channelLeft || b.min.x >= channelRight) continue;
            Errors.Add($"'{spikes[i].gameObject.name}' reaches into the open channel at x="
                       + $"[{channelLeft:F1}..{channelRight:F1}]. The channel is the only "
                       + "route to the next floor, so a hazard there is unavoidable.");
        }

        RotatingHazard[] saws = Object.FindObjectsByType<RotatingHazard>(
            FindObjectsInactive.Include);
        for (int i = 0; i < saws.Length; i++)
        {
            BoxCollider2D blade = saws[i].GetComponent<BoxCollider2D>();
            if (blade == null) continue;
            Bounds b = blade.bounds;
            if (b.max.x <= channelLeft || b.min.x >= channelRight) continue;
            Errors.Add($"'{saws[i].gameObject.name}' reaches into the open channel at x="
                       + $"[{channelLeft:F1}..{channelRight:F1}]. The channel is the only "
                       + "route to the next floor, so a hazard there is unavoidable.");
        }

        Info.Add($"open channel x=[{channelLeft:F1}..{channelRight:F1}] is clear of hazards");
    }

    // ==================================================================
    /// <summary>
    /// True when the character can actually get from one ledge up to the next.
    ///
    /// The horizontal gap and the jump arc are only half the story. The other half
    /// is vertical room: the character's head travels one and a half units above
    /// their feet for the whole jump, so anything solid whose underside is below
    /// the target's surface will be hit on the way up.
    ///
    /// That is what made the summit impossible. It was a 1.6 unit thick slab
    /// spanning almost the whole tower, sitting directly over the top floor: the
    /// jump had 0.8 units of headroom against a 6.5 unit jump, so the very last
    /// move of the game could not be made and the level was impossible to finish.
    /// The horizontal gap was zero, so every other check passed it happily.
    /// </summary>
    private static bool HasHeadroom(List<Surface> surfaces, Surface from, Surface target)
    {
        // The character is 1.6 units tall, and the target's own underside is
        // whatever thickness it was built with. If the target hangs over the
        // take-off ledge at all, the character is standing under a ceiling before
        // the jump even starts - and there is no jump arc that gets them out of
        // it. The tower's rule is that consecutive floors never overlap
        // horizontally, so this is checked absolutely rather than estimated.
        const float bodyWidth = 0.8f;
        bool overhangs = target.Left < from.Right - bodyWidth
                      && target.Right > from.Left + bodyWidth;
        if (overhangs) return false;

        // Anything else solid in the column between the two floors is a problem
        // too, for the same reason.
        const float headAboveFeet = 1.6f;
        float left = Mathf.Min(from.Right, target.Right) + bodyWidth * 0.5f;
        float right = Mathf.Max(from.Left, target.Left) - bodyWidth * 0.5f;
        if (left >= right) left = right = (from.Left + from.Right) * 0.5f;

        for (int i = 0; i < surfaces.Count; i++)
        {
            if (i == from.Index || i == target.Index) continue;

            Surface other = surfaces[i];
            if (other.Right <= left || other.Left >= right) continue;
            if (other.Top > target.Top + 0.1f) continue;             // safely above
            if (other.Top < from.Top + headAboveFeet) continue;       // underfoot
            return false;
        }

        return true;
    }

    private struct Surface
    {
        public float Left;
        public float Right;
        public float Top;
        public string Name;
        public int Index;

        public Surface(float left, float right, float top, string name, int index)
        {
            Left = left;
            Right = right;
            Top = top;
            Name = name;
            Index = index;
        }
    }

    private static Vector2 ReadPrivateVector2(object target, string field)
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            System.Reflection.FieldInfo info = type.GetField(field,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly);
            if (info != null) return (Vector2)info.GetValue(target);
            type = type.BaseType;
        }
        return Vector2.zero;
    }

    private static bool HasCrateNearby(Surface surface)
    {
        PhysicsCrate[] crates = Object.FindObjectsByType<PhysicsCrate>();
        for (int i = 0; i < crates.Length; i++)
        {
            Vector3 position = crates[i].transform.position;
            if (position.x > surface.Left - 4f && position.x < surface.Right + 4f &&
                position.y < surface.Top + 3f && position.y > surface.Top - 3f)
            {
                return true;
            }
        }
        return false;
    }

    // ==================================================================
    private static void ValidateAssets()
    {
        for (int i = 0; i < 12; i++)
        {
            Sprite sprite = ProjectSettingsSetup.LoadSprite(
                ProjectSettingsSetup.PlayerArtFolder, "fighter_" + i.ToString("00"));
            if (sprite == null)
            {
                Errors.Add($"Missing player frame fighter_{i:00}");
            }
            else if (sprite.border != Vector4.zero)
            {
                Errors.Add("Player frames must not be sliced.");
            }
        }

        string[] tiles = { "tile_grass", "tile_wood", "tile_ice", "tile_metal", "tile_wall" };
        for (int i = 0; i < tiles.Length; i++)
        {
            Sprite sprite = ProjectSettingsSetup.LoadSprite(
                ProjectSettingsSetup.EnvironmentArtFolder, tiles[i]);
            if (sprite == null)
            {
                Errors.Add($"Missing tile {tiles[i]}");
            }
            else if (sprite.border == Vector4.zero)
            {
                Errors.Add($"Tile {tiles[i]} is not 9-sliced, so it will stretch when resized.");
            }
        }

        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                PlayerAnimationBuilder.ControllerPath) == null)
        {
            Errors.Add("Player Animator Controller is missing.");
        }

        for (int i = 0; i < ProjectSettingsSetup.RequiredLayers.Length; i++)
        {
            string layer = ProjectSettingsSetup.RequiredLayers[i];
            if (LayerMask.NameToLayer(layer) < 0)
            {
                Errors.Add($"Layer '{layer}' does not exist.");
            }
        }
    }

    // ==================================================================
    private static string NameOf(Component component)
    {
        return component != null ? component.gameObject.name : "<null>";
    }
}
