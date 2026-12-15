using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-time project configuration: folder structure, layers, tags, sorting
/// layers, 2D physics materials, gravity and the physics collision matrix.
///
/// Everything the game relies on is created here as a real asset, so the
/// Inspector never shows an unassigned reference.
/// </summary>
public static class ProjectSettingsSetup
{
    public const string Root = "Assets";
    public const string ArtFolder = Root + "/Art";
    public const string PlayerArtFolder = ArtFolder + "/Player";
    public const string EnvironmentArtFolder = ArtFolder + "/Environment";
    public const string BackgroundArtFolder = ArtFolder + "/Background";
    public const string UIArtFolder = ArtFolder + "/UI";
    public const string AudioFolder = Root + "/Audio";
    public const string MaterialsFolder = Root + "/Materials";
    public const string PrefabsFolder = Root + "/Prefabs";
    public const string ScenesFolder = Root + "/Scenes";
    public const string AnimationsFolder = Root + "/Animations";
    public const string MainScenePath = ScenesFolder + "/Main.unity";

    // Layer indices. Unity reserves 0-7 (Default, TransparentFX, Ignore Raycast, ...),
    // so the game's layers start at 8. They are read back from TagManager.asset
    // during setup, which keeps the builder independent of when Unity refreshes
    // its own project settings cache.
    public static int LayerGround = 8;
    public static int LayerObstacle = 9;
    public static int LayerHazard = 10;
    public static int LayerPhysicsObject = 11;
    public static int LayerFinish = 12;
    public static int LayerPlayer = 6;
    public const int LayerDefault = 0;

    public static readonly string[] RequiredLayers =
    {
        "Ground", "Obstacle", "Hazard", "PhysicsObject", "Finish"
    };

    public static readonly string[] RequiredTags =
    {
        "Player", "Finish", "Hazard", "Checkpoint", "SpawnPoint", "Crate", "Platform"
    };

    public static readonly string[] RequiredSortingLayers =
    {
        "Background", "Midground", "Main", "Player", "Hazards", "Foreground"
    };

    public const float Gravity = -40f;

    [MenuItem("Tools/Platformer/1 - Configure Project")]
    public static void Configure()
    {
        ConfigureProductSettings();
        EnsureFolders();
        EnsureLayersAndTags();
        EnsureSortingLayers();
        EnsurePhysicsMaterials();

        // Persist the new layers before anything asks for their indices.
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        ConfigurePhysics();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ProjectSetup] Project configuration complete.");
    }

    /// <summary>Names, resolution and splash behaviour for the built game.</summary>
    private static void ConfigureProductSettings()
    {
        PlayerSettings.productName = "Run Jump Prince";
        PlayerSettings.companyName = "Student Game";
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.runInBackground = true;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
            new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
    }

    // ------------------------------------------------------------------
    public static void EnsureFolders()
    {
        string[] folders =
        {
            ArtFolder, PlayerArtFolder, EnvironmentArtFolder, BackgroundArtFolder, UIArtFolder,
            AudioFolder, MaterialsFolder, PrefabsFolder, ScenesFolder,
            AnimationsFolder, AnimationsFolder + "/Player"
        };

        bool changed = false;

        foreach (string folder in folders)
        {
            if (AssetDatabase.IsValidFolder(folder)) continue;

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            string leaf = Path.GetFileName(folder);

            if (!AssetDatabase.IsValidFolder(parent))
            {
                Debug.LogError($"[ProjectSetup] Missing parent folder '{parent}' for '{folder}'.");
                continue;
            }

            string guid = AssetDatabase.CreateFolder(parent, leaf);
            if (string.IsNullOrEmpty(guid))
            {
                Debug.LogWarning($"[ProjectSetup] AssetDatabase could not create '{folder}', "
                                 + "creating it on disk instead.");
                System.IO.Directory.CreateDirectory(folder);
            }

            changed = true;
        }

        if (changed) AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
    }

    // ------------------------------------------------------------------
    public static void EnsureLayersAndTags()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0)
        {
            Debug.LogError("[ProjectSetup] Could not open TagManager.asset.");
            return;
        }

        SerializedObject tagManager = new SerializedObject(assets[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        SerializedProperty tags = tagManager.FindProperty("tags");

        for (int i = 0; i < RequiredLayers.Length; i++)
        {
            EnsureLayer(layers, RequiredLayers[i]);
        }

        foreach (string tag in RequiredTags)
        {
            EnsureTag(tags, tag);
        }

        ResolveLayerIndices(layers);

        tagManager.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// Reads the layer indices straight out of TagManager.asset so the rest of the
    /// build never has to rely on LayerMask.NameToLayer seeing the new values in the
    /// same editor session.
    /// </summary>
    private static void ResolveLayerIndices(SerializedProperty layers)
    {
        for (int i = 0; i < layers.arraySize; i++)
        {
            int index = i;
            switch (layers.GetArrayElementAtIndex(i).stringValue)
            {
                case "Ground": LayerGround = index; break;
                case "Obstacle": LayerObstacle = index; break;
                case "Hazard": LayerHazard = index; break;
                case "PhysicsObject": LayerPhysicsObject = index; break;
                case "Finish": LayerFinish = index; break;
                case "Player": LayerPlayer = index; break;
            }
        }

        Debug.Log($"[ProjectSetup] Layer indices - Player:{LayerPlayer} Ground:{LayerGround} "
                  + $"Obstacle:{LayerObstacle} Hazard:{LayerHazard} "
                  + $"PhysicsObject:{LayerPhysicsObject} Finish:{LayerFinish}");
    }

    private static void EnsureLayer(SerializedProperty layers, string name)
    {
        for (int i = 0; i < layers.arraySize; i++)
        {
            if (layers.GetArrayElementAtIndex(i).stringValue == name) return;
        }

        // First free slot at or after the built-in layers.
        for (int i = 8; i < layers.arraySize; i++)
        {
            SerializedProperty element = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(element.stringValue))
            {
                element.stringValue = name;
                Debug.Log($"[ProjectSetup] Created layer '{name}' at index {i}.");
                return;
            }
        }

        Debug.LogError($"[ProjectSetup] No free layer slot for '{name}'.");
    }

    private static void EnsureTag(SerializedProperty tags, string name)
    {
        for (int i = 0; i < tags.arraySize; i++)
        {
            if (tags.GetArrayElementAtIndex(i).stringValue == name) return;
        }

        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = name;
        Debug.Log($"[ProjectSetup] Created tag '{name}'.");
    }

    public static int GetLayer(string name)
    {
        return LayerMask.NameToLayer(name);
    }

    /// <summary>Bit mask of every layer the player is allowed to stand on.</summary>
    public static int GroundMask()
    {
        return (1 << LayerGround) | (1 << LayerPhysicsObject);
    }

    // ------------------------------------------------------------------
    public static void EnsureSortingLayers()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        SerializedObject tagManager = new SerializedObject(assets[0]);
        SerializedProperty sortingLayers = tagManager.FindProperty("m_SortingLayers");

        if (sortingLayers == null)
        {
            Debug.LogError("[ProjectSetup] Could not find m_SortingLayers in TagManager.asset.");
            return;
        }

        for (int i = 0; i < RequiredSortingLayers.Length; i++)
        {
            bool found = false;
            for (int j = 0; j < sortingLayers.arraySize; j++)
            {
                if (sortingLayers.GetArrayElementAtIndex(j).FindPropertyRelative("name")
                        .stringValue == RequiredSortingLayers[i])
                {
                    found = true;
                    break;
                }
            }

            if (found) continue;

            sortingLayers.InsertArrayElementAtIndex(sortingLayers.arraySize);
            SerializedProperty element = sortingLayers.GetArrayElementAtIndex(sortingLayers.arraySize - 1);
            element.FindPropertyRelative("name").stringValue = RequiredSortingLayers[i];
            element.FindPropertyRelative("uniqueID").intValue = 1000 + i * 137;
            element.FindPropertyRelative("locked").boolValue = false;
            Debug.Log($"[ProjectSetup] Created sorting layer '{RequiredSortingLayers[i]}'.");
        }

        tagManager.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------
    public static void EnsurePhysicsMaterials()
    {
        CreatePhysicsMaterial("Mat_Ground", friction: 0.35f, bounciness: 0f);
        CreatePhysicsMaterial("Mat_Player", friction: 0.0f, bounciness: 0f);
        CreatePhysicsMaterial("Mat_Crate", friction: 0.4f, bounciness: 0.05f);
        CreatePhysicsMaterial("Mat_Slick", friction: 0.02f, bounciness: 0f);
        CreatePhysicsMaterial("Mat_Metal", friction: 0.6f, bounciness: 0f);
    }

    public static PhysicsMaterial2D CreatePhysicsMaterial(string name, float friction, float bounciness)
    {
        string path = $"{MaterialsFolder}/{name}.physicMaterial";
        PhysicsMaterial2D existing = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (existing != null)
        {
            existing.friction = friction;
            existing.bounciness = bounciness;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        PhysicsMaterial2D material = new PhysicsMaterial2D(name)
        {
            friction = friction,
            bounciness = bounciness
        };

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    public static PhysicsMaterial2D LoadMaterial(string name)
    {
        return AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>($"{MaterialsFolder}/{name}.physicMaterial");
    }

    // ------------------------------------------------------------------
    public static void ConfigurePhysics()
    {
        Physics2D.gravity = new Vector2(0f, Gravity);
        Physics2D.velocityIterations = 8;
        Physics2D.positionIterations = 4;

        int player = LayerPlayer;
        int ground = LayerGround;
        int obstacle = LayerObstacle;
        int hazard = LayerHazard;
        int physicsObject = LayerPhysicsObject;
        int finish = LayerFinish;

        if (player < 0 || ground < 0 || obstacle < 0 || physicsObject < 0)
        {
            Debug.LogError("[ProjectSetup] Required layers are missing - run "
                           + "'Tools > Platformer > 1 - Configure Project' first.");
            return;
        }

        // Everything in the game collides with everything else. The spike strips,
        // saw blades and the finish zone are trigger colliders, so they report
        // contact to the player without ever blocking movement - and because the
        // layer pairs are left enabled, OnTriggerEnter2D fires for all of them.
        SetCollision(ground, ground, false);
        SetCollision(ground, obstacle, false);
        SetCollision(ground, physicsObject, false);
        SetCollision(ground, hazard, false);
        SetCollision(ground, finish, false);
        SetCollision(obstacle, obstacle, false);
        SetCollision(obstacle, physicsObject, false);
        SetCollision(physicsObject, physicsObject, false);
        SetCollision(player, ground, false);
        SetCollision(player, obstacle, false);
        SetCollision(player, physicsObject, false);
        SetCollision(player, hazard, false);
        SetCollision(player, finish, false);

        AssetDatabase.SaveAssets();
    }

    private static void SetCollision(int layerA, int layerB, bool ignore)
    {
        if (layerA < 0 || layerB < 0 || layerA > 31 || layerB > 31) return;
        Physics2D.IgnoreLayerCollision(layerA, layerB, ignore);
    }

    // ------------------------------------------------------------------
    /// <summary>Adds the level to the build scene list, index 0, enabled.</summary>
    public static void RegisterMainScene()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MainScenePath, true)
        };

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    /// <summary>Small helper: a sprite loaded by file name from a folder.</summary>
    public static Sprite LoadSprite(string folder, string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/{fileName}.png");
    }

    public static IEnumerable<string> PlayerFrameNames()
    {
        string[] files = Directory.GetFiles(PlayerArtFolder, "fighter_*.png");
        List<string> names = new List<string>();
        foreach (string file in files) names.Add(Path.GetFileNameWithoutExtension(file));
        names.Sort(StringComparer.Ordinal);
        return names;
    }
}
