using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Renders PNG screenshots of the built level so the visuals can be checked
/// without launching the game.
///
/// Menu:  Tools > Platformer > Capture Screenshots
/// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod ScreenshotTool.CaptureAll
/// </summary>
public static class ScreenshotTool
{
    private const int Width = 1280;
    private const int Height = 720;

    [MenuItem("Tools/Platformer/Capture Screenshots")]
    public static void CaptureFromMenu()
    {
        CaptureAll();
    }

    private static void Save(RenderTexture target, string output, string name)
    {
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        Texture2D image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;

        string path = Path.Combine(output, name + ".png");
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        Debug.Log($"[Screenshots] wrote {path}");
    }

    /// <summary>Lists every renderer with its bounds, to spot stray objects or bad
    /// sprites. Head-less: -executeMethod ScreenshotTool.Probe</summary>
    public static void Probe()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            ProjectSettingsSetup.MainScenePath,
            UnityEditor.SceneManagement.OpenSceneMode.Single);

        System.Text.StringBuilder report = new System.Text.StringBuilder();
        report.AppendLine("=== renderer probe ===");

        foreach (SpriteRenderer renderer in Object.FindObjectsByType<SpriteRenderer>())
        {
            Bounds bounds = renderer.bounds;
            // Anything narrow but very tall is a rendering artefact candidate.
            if (bounds.size.y > 8f && bounds.size.x < 1.5f)
            {
                report.AppendLine($"  TALL+NARROW '{renderer.gameObject.name}' " +
                                  $"sprite={(renderer.sprite == null ? "NULL" : renderer.sprite.name)} " +
                                  $"w={bounds.size.x:F2} h={bounds.size.y:F2} " +
                                  $"pos={bounds.center} sorting={renderer.sortingLayerName} " +
                                  $"order={renderer.sortingOrder} mode={renderer.drawMode} " +
                                  $"size={renderer.size}");
            }
        }

        report.AppendLine("--- background objects ---");
        foreach (SpriteRenderer renderer in Object.FindObjectsByType<SpriteRenderer>())
        {
            if (renderer.transform.parent == null ||
                renderer.transform.parent.name != "Background") continue;
            report.AppendLine($"  '{renderer.gameObject.name}' sprite=" +
                              $"{(renderer.sprite == null ? "NULL" : renderer.sprite.name)} " +
                              $"mode={renderer.drawMode} size={renderer.size} " +
                              $"pos={renderer.transform.position}");
        }

        Debug.Log(report.ToString());
    }

    public static void CaptureAll()
    {
        string output = Path.Combine(Application.dataPath, "..", "Screenshots");
        Directory.CreateDirectory(output);

        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            ProjectSettingsSetup.MainScenePath,
            UnityEditor.SceneManagement.OpenSceneMode.Single);

        // One shot per zone, framed on that part of the climb.
        Vector3[] shots =
        {
            new Vector3(9f, 5f, -10f),        // the starting line and its gap
            new Vector3(9f, 40f, -10f),       // zone 2 - moving floors
            new Vector3(9f, 80f, -10f),       // zone 3 - crumbling & springs
            new Vector3(9f, 125f, -10f),      // zone 4 - ice and spikes
            new Vector3(9f, 180f, -10f),      // zone 5 - the summit approach
            new Vector3(9f, 196f, -10f),      // finish
        };

        Camera source = Camera.main;
        if (source == null)
        {
            Debug.LogError("[Screenshots] No main camera in the scene.");
            EditorApplication.Exit(1);
            return;
        }

        GameObject holder = new GameObject("ScreenshotCamera");
        Camera camera = holder.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 6f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.42f, 0.68f, 0.91f, 1f);
        camera.nearClipPlane = -50f;
        camera.farClipPlane = 50f;

        RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        camera.targetTexture = target;

        // Close-up of the character first, so its appearance can be judged.
        SpriteRenderer playerRenderer = null;
        foreach (SpriteRenderer candidate in Object.FindObjectsByType<SpriteRenderer>())
        {
            if (candidate.sortingLayerName == "Player") { playerRenderer = candidate; break; }
        }

        if (playerRenderer != null)
        {
            Vector3 focus = playerRenderer.transform.position;
            camera.orthographicSize = 1.6f;
            for (int i = 0; i < 2; i++)
            {
                camera.transform.position = focus + new Vector3(0f, 0f, -10f);
                camera.Render();
                Save(target, output, "character_closeup");
            }
            camera.orthographicSize = 6f;
        }

        for (int i = 0; i < shots.Length; i++)
        {
            holder.transform.position = shots[i];
            // LateUpdate does not run outside play mode, so push the parallax
            // layers to where the camera would actually put them.
            foreach (Platformer.ParallaxLayer layer in
                     Object.FindObjectsByType<Platformer.ParallaxLayer>())
            {
                layer.ApplyNow(shots[i]);
            }
            camera.Render();
            Save(target, output, $"level_{i:00}");
        }

        camera.targetTexture = null;
        target.Release();
        Object.DestroyImmediate(target);

        // ---- close-up of the character, plus its live renderer state --------
        Debug.Log("[Screenshots] ---- character state ----");
        foreach (SpriteRenderer renderer in Object.FindObjectsByType<SpriteRenderer>())
        {
            if (renderer.sortingLayerName != "Player") continue;
            string spriteName = renderer.sprite == null ? "NULL" : renderer.sprite.name;
            string layer = LayerMask.LayerToName(renderer.gameObject.layer);
            Debug.Log($"  player renderer: '{renderer.gameObject.name}' " +
                      $"active={renderer.gameObject.activeInHierarchy} " +
                      $"enabled={renderer.enabled} sprite={spriteName} " +
                      $"color={renderer.color} layer={layer} " +
                      $"sorting={renderer.sortingLayerName} order={renderer.sortingOrder} " +
                      $"bounds={renderer.bounds} scale={renderer.transform.localScale}");
        }

        foreach (Animator animator in Object.FindObjectsByType<Animator>())
        {
            string controllerName = animator.runtimeAnimatorController == null
                ? "NULL"
                : animator.runtimeAnimatorController.name;
            Debug.Log($"  animator: '{animator.gameObject.name}' controller={controllerName} " +
                      $"enabled={animator.enabled} culling={animator.cullingMode} " +
                      $"updateMode={animator.updateMode} speed={animator.speed}");
        }

        Debug.Log("[Screenshots] done");
    }
}
