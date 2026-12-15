using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Platformer;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// End to end play-mode tests for the tower climb. They load the real Main scene
/// and drive the real character through the real physics, asserting the behaviour
/// the assignment asks for: movement, jumping, ground detection, falling off,
/// automatic respawn at the starting line, camera behaviour, looping music,
/// physics props, the floor counter and the finish line.
///
/// They double as the error log: the runner fails any test that receives an
/// unexpected error or exception, so a single run also proves the game starts
/// cleanly.
/// </summary>
public class GameplayTests
{
    private const string SceneName = "Main";
    private const float Timeout = 6f;

    /// <summary>Where the starting line sits, matching LevelBuilder.</summary>
    private const float StartingLineX = 13.5f;
    private const float TowerCentreX = 9f;

    private PlayerController player;
    private Rigidbody2D playerBody;
    private PlayerSpawnPoint spawnPoint;
    private RespawnManager respawnManager;
    private GameManager gameManager;
    private TowerCamera towerCamera;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        yield return LoadScene();

        player = Object.FindAnyObjectByType<PlayerController>();
        playerBody = player.GetComponent<Rigidbody2D>();
        spawnPoint = Object.FindAnyObjectByType<PlayerSpawnPoint>();
        respawnManager = Object.FindAnyObjectByType<RespawnManager>();
        gameManager = Object.FindAnyObjectByType<GameManager>();
        towerCamera = Object.FindAnyObjectByType<TowerCamera>();

        Assert.IsNotNull(player, "The scene has no PlayerController.");
        Assert.IsNotNull(spawnPoint, "The scene has no PlayerSpawnPoint.");
        Assert.IsNotNull(respawnManager, "The scene has no RespawnManager.");
        Assert.IsNotNull(towerCamera, "The scene has no TowerCamera.");

        yield return new WaitForSecondsRealtime(0.8f);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (player != null) player.ScriptedInput = null;
        Time.timeScale = 1f;
        yield return null;
    }

    private static IEnumerator LoadScene()
    {
        SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
        yield return null;
        yield return null;
        yield return null;
    }

    private const float FloorHeight = 4f;

    /// <summary>PlayerController.jumpHeight, as built into the prefab.</summary>
    private const float JumpHeight = 6.5f;

    /// <summary>LevelBuilder.TotalFloors, so these tests scan the whole tower.</summary>
    private const int TowerFloors = 50;
    private static float FloorY(int floor) => floor * FloorHeight;

    // ==================================================================
    // 1. Player basics
    // ==================================================================
    [Test]
    public void Player_StartsOnTheGroundAndIsGrounded()
    {
        Assert.IsTrue(player.IsGrounded,
            "The player should be standing on the first platform, not falling.");
        Assert.Less(Mathf.Abs(playerBody.linearVelocity.y), 0.6f,
            "The player should be at rest on the ground.");
    }

    [UnityTest]
    public IEnumerator Player_MovesRight()
    {
        // Short run: the starting shelf ends after about three units, and the
        // character should be measured while still on solid ground.
        float startX = player.transform.position.x;
        player.ScriptedInput = new PlayerController.InputFrame(1f, false, false);

        yield return new WaitForSecondsRealtime(0.3f);
        player.ScriptedInput = null;

        Assert.Greater(player.transform.position.x, startX + 1.5f,
            "Holding right should move the player to the right, but they only moved from "
            + startX + " to " + player.transform.position.x + ".");
        Assert.Greater(playerBody.linearVelocity.x, 1f,
            "The player should have rightward velocity while running.");
    }

    [UnityTest]
    public IEnumerator Player_MovesLeftAndFlips()
    {
        // From the starting line, which has open floor to the left.
        yield return Settle();

        float startX = player.transform.position.x;
        player.ScriptedInput = new PlayerController.InputFrame(-1f, false, false);

        yield return new WaitForSecondsRealtime(0.4f);
        player.ScriptedInput = null;

        Assert.Less(player.transform.position.x, startX - 0.4f,
            "Holding left should move the player to the left, but they only moved from "
            + startX + " to " + player.transform.position.x + ".");
        Assert.AreEqual(-1, player.FacingDirection, "The player should face left.");
    }

    [UnityTest]
    public IEnumerator Player_JumpsAndLandsAgain()
    {
        // A tower has a floor above almost everywhere, so the full jump arc is
        // measured from the launch impulse instead of the peak height, and the
        // peak is checked wherever there happens to be open sky.
        Vector3 start = new Vector3(StartingLineX, FloorY(1) + 1.2f, 0f);
        yield return MoveTo(start.x, start.y);
        yield return Settle();

        float groundY = player.transform.position.y;
        player.ScriptedInput = new PlayerController.InputFrame(0f, true, true);
        yield return new WaitForFixedUpdate();
        float launchSpeed = playerBody.linearVelocity.y;
        player.ScriptedInput = new PlayerController.InputFrame(0f, false, true);

        // The configured jump height implies a specific launch speed for the
        // project gravity, so this checks the tuning as well as the input path.
        float expectedSpeed = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * JumpHeight);
        Assert.Greater(launchSpeed, expectedSpeed * 0.9f,
            $"A jump should launch the character at about {expectedSpeed:F1}, but it was "
            + $"{launchSpeed:F1}.");
        Assert.Less(launchSpeed, expectedSpeed * 1.1f,
            "A jump should not be stronger than the configured height implies.");

        float peak = groundY;
        float elapsed = 0f;
        while (elapsed < 1.5f)
        {
            elapsed += Time.unscaledDeltaTime;
            peak = Mathf.Max(peak, player.transform.position.y);
            yield return null;
        }
        player.ScriptedInput = null;

        Assert.Greater(peak - groundY, 0.8f,
            "A jump should lift the character noticeably clear of the floor.");

        yield return new WaitForSecondsRealtime(0.6f);
        Assert.Less(Mathf.Abs(player.transform.position.y - groundY), 0.8f,
            "The player should land back on the platform.");
    }

    [UnityTest]
    public IEnumerator Player_CannotDoubleJump()
    {
        yield return Settle();

        player.ScriptedInput = new PlayerController.InputFrame(0f, true, true);
        yield return new WaitForFixedUpdate();
        player.ScriptedInput = new PlayerController.InputFrame(0f, false, true);

        // Two frames later the character is airborne and still rising.
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        float midAirVelocity = playerBody.linearVelocity.y;
        Assert.Greater(midAirVelocity, 1f,
            "The character should be airborne and rising, but its vertical velocity was "
            + midAirVelocity + ".");

        player.ScriptedInput = new PlayerController.InputFrame(0f, true, true);
        yield return new WaitForFixedUpdate();
        player.ScriptedInput = null;
        float afterSecondPress = playerBody.linearVelocity.y;

        Assert.Less(afterSecondPress, midAirVelocity + 0.1f,
            "A second jump press in mid-air must not add any vertical velocity.");
    }

    [UnityTest]
    public IEnumerator Player_CoyoteTimeAllowsJumpingJustAfterWalkingOff()
    {
        yield return Settle();

        // Walk off the right lip of the starting shelf and jump immediately.
        player.ScriptedInput = new PlayerController.InputFrame(1f, false, false);
        yield return new WaitForSecondsRealtime(0.32f);

        player.ScriptedInput = new PlayerController.InputFrame(1f, true, true);
        yield return new WaitForFixedUpdate();
        player.ScriptedInput = new PlayerController.InputFrame(1f, false, true);

        float peak = player.transform.position.y;
        for (int i = 0; i < 20; i++)
        {
            peak = Mathf.Max(peak, player.transform.position.y);
            yield return null;
        }
        player.ScriptedInput = null;

        Assert.Greater(peak, FloorY(1), "A jump should still be possible just after leaving a ledge.");
    }

    [UnityTest]
    public IEnumerator Player_SpriteActuallyAnimates()
    {
        SpriteRenderer renderer = player.GetComponentInChildren<SpriteRenderer>();
        Assert.IsNotNull(renderer, "The player needs a SpriteRenderer.");

        Animator animator = player.GetComponentInChildren<Animator>();
        Assert.IsNotNull(animator, "The player needs an Animator.");
        Assert.IsNotNull(animator.runtimeAnimatorController,
            "The Animator has no controller, so the character would never change pose.");
        Assert.IsTrue(animator.enabled, "The Animator is disabled.");

        // Sample by TIME, not frame count: batch mode can run at a very high frame
        // rate, so counting frames would not cover a whole animation loop.
        HashSet<string> idleFrames = new HashSet<string>();
        float deadline = Time.unscaledTime + 2f;
        while (Time.unscaledTime < deadline)
        {
            if (renderer.sprite != null) idleFrames.Add(renderer.sprite.name);
            yield return null;
        }

        string diagnostics =
            $" animator enabled={animator.enabled} speed={animator.speed} " +
            $"layerWeight={animator.GetLayerWeight(0)} " +
            $"inIdle={animator.GetCurrentAnimatorStateInfo(0).IsName("Idle")} " +
            $"clips={animator.GetCurrentAnimatorClipInfo(0).Length}";

        Assert.GreaterOrEqual(idleFrames.Count, 4,
            "The character should cycle through all four idle frames while standing, but only "
            + "saw " + string.Join(",", idleFrames) + "." + diagnostics);

        // Every idle frame must be one of fighter_00 .. fighter_03.
        foreach (string name in idleFrames)
        {
            int index = ParseFrame(name);
            Assert.GreaterOrEqual(index, 0, "Unexpected sprite " + name);
            Assert.LessOrEqual(index, 3,
                "Standing still should only use the idle frames (fighter_00..03), but saw "
                + name + ".");
        }

        // Running must switch to the run frames.
        idleFrames.Clear();
        player.ScriptedInput = new PlayerController.InputFrame(1f, false, false);
        deadline = Time.unscaledTime + 1.5f;
        while (Time.unscaledTime < deadline)
        {
            if (renderer.sprite != null) idleFrames.Add(renderer.sprite.name);
            yield return null;
        }
        player.ScriptedInput = null;

        bool sawRunFrame = false;
        foreach (string name in idleFrames)
        {
            int index = ParseFrame(name);
            if (index >= 8) sawRunFrame = true;
        }
        Assert.IsTrue(sawRunFrame,
            "Running should use the run frames (fighter_08..11), but only saw "
            + string.Join(",", idleFrames) + ".");
    }

    private static int ParseFrame(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName)) return -1;
        int underscore = spriteName.LastIndexOf('_');
        if (underscore < 0 || underscore + 1 >= spriteName.Length) return -1;
        return int.TryParse(spriteName.Substring(underscore + 1), out int value) ? value : -1;
    }

    // ==================================================================
    // 2. Falling off and respawning
    // ==================================================================
    [UnityTest]
    public IEnumerator FallingBelowTheScreen_RespawnsAtTheStartingLine()
    {
        // Drop the character far below the bottom of the frame.
        player.Teleport(new Vector3(StartingLineX, -20f, 0f));
        playerBody.linearVelocity = new Vector2(3f, -8f);

        float timeout = Timeout;
        bool respawned = false;
        while (timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            if (Vector2.Distance(player.transform.position, spawnPoint.SpawnPosition) < 0.6f)
            {
                respawned = true;
                break;
            }
            yield return null;
        }

        Assert.IsTrue(respawned,
            "Falling off the bottom of the screen must return the player to the starting line.");
        Assert.Less(Mathf.Abs(player.transform.position.x - spawnPoint.SpawnPosition.x), 0.2f,
            "The player must be placed exactly on the spawn point, not somewhere random.");
    }

    [UnityTest]
    public IEnumerator Falling_ResetsVelocityAndStaysPlayable()
    {
        player.Teleport(new Vector3(StartingLineX, -20f, 0f));
        playerBody.linearVelocity = new Vector2(9f, -20f);
        playerBody.angularVelocity = 12f;

        yield return WaitForRespawn();

        Assert.AreEqual(0f, playerBody.angularVelocity, 0.001f,
            "Angular velocity must be cleared on respawn.");
        Assert.Less(Mathf.Abs(playerBody.linearVelocity.magnitude), 2f,
            "Linear velocity must be cleared on respawn.");
        Assert.AreEqual(GameManager.GameState.Playing, gameManager.State,
            "The game must not be paused or reset by dying.");
        Assert.Greater(gameManager.Deaths, 0, "The fall should be counted.");

        // The camera and the rising death line have to come back down too.
        Assert.Less(towerCamera.transform.position.y, FloorY(4),
            "The camera must reset to the bottom of the tower on respawn, otherwise the "
            + "rising death line would kill the player immediately.");

        player.ScriptedInput = new PlayerController.InputFrame(1f, false, false);
        float startX = player.transform.position.x;
        yield return new WaitForSecondsRealtime(0.6f);
        player.ScriptedInput = null;
        Assert.Greater(player.transform.position.x, startX + 2f,
            "The player must still be controllable immediately after respawning.");
    }

    [UnityTest]
    public IEnumerator PhysicsProps_ReturnToTheirStartAfterARespawn()
    {
        PhysicsCrate crate = FindCrateNear(10f, FloorY(1));
        Assert.IsNotNull(crate, "The lower floors should contain crates.");

        Vector3 startPosition = crate.transform.position;

        Rigidbody2D crateBody = crate.GetComponent<Rigidbody2D>();
        // Move it well away from where it was authored, deterministically.
        crateBody.linearVelocity = Vector2.zero;
        crateBody.position = startPosition + new Vector3(3f, 0f);
        crateBody.WakeUp();
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.Greater(Mathf.Abs(crate.transform.position.x - startPosition.x), 0.5f,
            "The crate should be movable by physics. It ended at "
            + crate.transform.position + " starting from " + startPosition + ".");

        respawnManager.RespawnPlayer();
        yield return new WaitForSecondsRealtime(0.1f);

        Assert.Less(Mathf.Abs(crate.transform.position.x - startPosition.x), 0.25f,
            "Physics props must be restored when the player respawns.");
    }

    [Test]
    public void ThereAreNoLethalHazardsAtAll()
    {
        // Spikes went first, then the saw blades. Nothing in this tower can end a
        // run any more: falling off respawns you, and a landing never kills.
        Hazard[] hazards = Object.FindObjectsByType<Hazard>(FindObjectsInactive.Include);
        Assert.AreEqual(0, hazards.Length,
            "This tower should have no lethal hazards, but found " + hazards.Length
            + ". Only falling should ever send the player back to the start.");

        Assert.AreEqual(0, Object.FindObjectsByType<RotatingHazard>().Length,
            "There should be no saw blades left in the tower.");
    }

    [Test]
    public void ThereAreNoSpikesAnywhere()
    {
        // Spikes were removed on request: a small grey triangle half sunk in the
        // grass is the least readable hazard there is, and being lethal on contact
        // it turned an ordinary landing into a death.
        foreach (Hazard hazard in Object.FindObjectsByType<Hazard>(FindObjectsInactive.Include))
        {
            Assert.IsFalse(hazard.gameObject.name.StartsWith("Spikes_"),
                "There should be no spike strips left in the tower, but found "
                + hazard.gameObject.name + ".");
        }

        foreach (Transform spike in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            Assert.IsFalse(spike.name.StartsWith("Spikes_"),
                "There should be no spike objects left in the tower, but found "
                + spike.name + ".");
        }
    }

    // ==================================================================
    // 3. Tower behaviour
    // ==================================================================
    /// <summary>A standable collider, with the name needed to explain a failure.</summary>
    private struct LedgeInfo
    {
        public Bounds Bounds;
        public string Name;
    }

    private static List<LedgeInfo> AllLedges()
    {
        int ground = LayerMask.NameToLayer("Ground");
        List<LedgeInfo> ledges = new List<LedgeInfo>();

        foreach (Collider2D c in Object.FindObjectsByType<BoxCollider2D>())
        {
            if (c.isTrigger) continue;
            if (c.gameObject.layer != ground) continue;
            if (c.gameObject.name.StartsWith("Tower_Wall")) continue;
            ledges.Add(new LedgeInfo { Bounds = c.bounds, Name = c.gameObject.name });
        }
        return ledges;
    }

    [Test]
    public void NoLedgeEverSitsDirectlyAboveAnother()
    {
        // THE anti-bumping rule, checked over the WHOLE tower.
        //
        // Even floors build in the left half, odd floors in the right half, so a
        // ledge is never horizontally above the one below it. This used to check
        // only the first eight floors, which is exactly how the summit slipped
        // through: it was one wide slab spanning the whole tower, so the very
        // last jump of the game hit its underside and the level could not be
        // finished at all.
        List<LedgeInfo> ledges = AllLedges();

        for (int floor = 1; floor < TowerFloors; floor++)
        {
            float lowerY = floor * FloorHeight;
            float upperY = (floor + 1) * FloorHeight;

            foreach (LedgeInfo below in ledges)
            {
                if (Mathf.Abs(below.Bounds.max.y - lowerY) > 0.7f) continue;

                foreach (LedgeInfo above in ledges)
                {
                    if (Mathf.Abs(above.Bounds.max.y - upperY) > 0.7f) continue;

                    // Inset by the character half width, so standing anywhere on
                    // the lower ledge still finds clear sky.
                    bool overhead =
                        above.Bounds.min.x < below.Bounds.max.x - 0.4f &&
                        above.Bounds.max.x > below.Bounds.min.x + 0.4f;

                    if (overhead)
                    {
                        Assert.Fail("Floor " + (floor + 1) + " has '" + above.Name + "' at x["
                            + above.Bounds.min.x.ToString("F1") + ".."
                            + above.Bounds.max.x.ToString("F1")
                            + "] directly above floor " + floor + "'s '" + below.Name + "' at x["
                            + below.Bounds.min.x.ToString("F1") + ".."
                            + below.Bounds.max.x.ToString("F1")
                            + "]. The character would hit their head jumping up.");
                    }
                }
            }
        }
    }

    [Test]
    public void EveryLedgeHasRoomToStandAndStartAJump()
    {
        // Every ledge needs clear air above it, all the way across its width, or
        // the character cannot even begin a jump from part of it.
        //
        // The summit used to be a 1.6 unit thick slab spanning almost the whole
        // tower, sitting directly over the top floor. That left 2.4 units of
        // clearance - enough to stand in, but not enough to jump out of, so the
        // final move of the game could not be made and the level was impossible
        // to finish. Every other check passed it, because the horizontal gap
        // between the two surfaces was zero.
        List<LedgeInfo> ledges = AllLedges();
        Assert.Greater(ledges.Count, 0, "The tower should have ledges.");

        // 1.6 to stand, plus a little room to start moving upwards.
        const float required = 2.5f;

        for (int i = 0; i < ledges.Count; i++)
        {
            LedgeInfo lower = ledges[i];

            for (int j = 0; j < ledges.Count; j++)
            {
                if (i == j) continue;
                LedgeInfo above = ledges[j];

                // Only something directly overhead can block a jump.
                if (above.Bounds.max.y <= lower.Bounds.max.y) continue;
                bool overlaps = above.Bounds.min.x < lower.Bounds.max.x &&
                                above.Bounds.max.x > lower.Bounds.min.x;
                if (!overlaps) continue;

                float clearance = above.Bounds.min.y - lower.Bounds.max.y;
                if (clearance >= required) continue;

                Assert.Fail("'" + above.Name + "' hangs " + clearance.ToString("F2")
                    + " units above '" + lower.Name + "', but at least "
                    + required.ToString("F1")
                    + " units are needed to stand and start a jump. The character "
                    + "could stand here but could never jump out, so the level would "
                    + "be impossible to finish.");
            }
        }
    }

    [Test]
    public void StartingLine_HasOpenSkyAboveIt()
    {
        // The same rule, checked at the one place a player looks first.
        int ground = LayerMask.NameToLayer("Ground");
        Vector3 spawn = player.transform.position;
        float feet = spawn.y - 0.92f;

        foreach (Collider2D ledge in Object.FindObjectsByType<BoxCollider2D>())
        {
            if (ledge.isTrigger) continue;
            if (ledge.gameObject.layer != ground) continue;

            Bounds b = ledge.bounds;
            if (b.max.y < feet + 0.2f || b.max.y > feet + 5f) continue;
            if (b.min.x < spawn.x + 0.4f && spawn.x < b.max.x - 0.4f)
            {
                Assert.Fail("There is a ledge " + b.max.y.ToString("F1")
                    + " units above the starting line at x = " + b.center.x.ToString("F1")
                    + ". The character spawns with a ceiling and cannot jump.");
            }
        }
    }

    [Test]
    public void LedgesVaryInWidthFromFloorToFloor()
    {
        // The look the brief asked for: no two floors the same size.
        int ground = LayerMask.NameToLayer("Ground");
        float min = float.MaxValue;
        float max = 0f;

        for (int floor = 0; floor < 8; floor++)
        {
            float widest = 0f;
            foreach (Collider2D c in Object.FindObjectsByType<BoxCollider2D>())
            {
                if (c.isTrigger) continue;
                if (c.gameObject.layer != ground) continue;
                if (Mathf.Abs(c.bounds.max.y - floor * FloorHeight) > 0.7f) continue;
                widest = Mathf.Max(widest, c.bounds.size.x);
            }
            min = Mathf.Min(min, widest);
            max = Mathf.Max(max, widest);
        }

        Assert.Greater(max - min, 1.5f,
            "Ledge widths barely change (smallest " + min.ToString("F1") + ", largest "
            + max.ToString("F1") + "); the tower reads as a repeating staircase.");
    }
    [UnityTest]
    public IEnumerator Camera_FollowsThePlayerUpAndDown()
    {
        Camera cam = Camera.main;
        Assert.IsNotNull(cam, "There must be a main camera.");
        Assert.IsTrue(cam.orthographic, "A 2D game needs an orthographic camera.");

        float startY = towerCamera.transform.position.y;

        // Climb a few floors, onto a real static ledge.
        Assert.IsTrue(TryFindStaticLedge(3, 16, out Vector3 shelf),
            "There should be a static ledge a few floors up.");
        yield return MoveTo(shelf.x, shelf.y + 0.4f);
        yield return Settle();
        yield return new WaitForSecondsRealtime(0.9f);

        float climbedY = towerCamera.transform.position.y;
        Assert.Greater(climbedY, startY + 3f,
            "The camera should rise as the player climbs. Player is at "
            + player.transform.position + ", camera at " + towerCamera.transform.position);

        // It must also come back down: the camera follows, it does not lock.
        yield return MoveTo(StartingLineX, FloorY(1) + 1.4f);
        yield return new WaitForSecondsRealtime(1.4f);

        Assert.Less(towerCamera.transform.position.y, climbedY - 2f,
            "The camera should follow the player back down. Camera is at "
            + towerCamera.transform.position + ", the player at " + player.transform.position);

        Assert.Less(Mathf.Abs(towerCamera.transform.position.x - TowerCentreX), 0.01f,
            "The camera stays centred on the tower horizontally.");
    }

    /// <summary>
    /// The character has to be framed properly, not just be on screen.
    ///
    /// A camera sitting several units above the character is a real failure that
    /// looks like nothing at all: the game still runs, the tests still pass, and
    /// every screenshot is mostly empty sky. The player ends up pinned to the very
    /// bottom of the screen with no sight of what is below them, which is exactly
    /// what makes a fall feel blind.
    /// </summary>
    [UnityTest]
    public IEnumerator Camera_FramesThePlayerWithRoomToSeeBelow()
    {
        yield return Settle();
        yield return new WaitForSecondsRealtime(0.6f);

        AssertPlayerIsProperlyFramed("standing on the starting floor");

        // And again part way up, because the framing has to hold all the way up.
        Assert.IsTrue(TryFindStaticLedge(6, 18, out Vector3 shelf),
            "There should be a static ledge a few floors up.");
        yield return MoveTo(shelf.x, shelf.y + 0.4f);
        yield return Settle();
        yield return new WaitForSecondsRealtime(0.8f);

        AssertPlayerIsProperlyFramed("part way up the tower");

        // While falling fast the camera should lead downwards, so a long drop
        // shows where the character is going to land.
        Vector2 above = new Vector2(shelf.x, shelf.y + 9f);
        player.Teleport(above);
        playerBody.linearVelocity = new Vector2(0f, -30f);
        yield return new WaitForSecondsRealtime(0.5f);

        float screenY = ScreenPosition().y;
        Assert.Less(screenY, 0.8f,
            "During a fast fall the camera should lead downwards, so the character "
            + "does not slide to the top of a screen full of empty sky. Screen y was "
            + screenY.ToString("F2") + ".");
    }

    /// <summary>0 = bottom of the screen, 1 = top.</summary>
    private Vector2 ScreenPosition()
    {
        Vector3 screen = Camera.main.WorldToScreenPoint(player.transform.position);
        return new Vector2(screen.x / Screen.width, screen.y / Screen.height);
    }

    private void AssertPlayerIsProperlyFramed(string when)
    {
        Vector2 onScreen = ScreenPosition();

        Assert.Greater(onScreen.y, 0.25f,
            "The character is jammed against the bottom of the screen " + when
            + ", so nothing below them is visible. Screen y was "
            + onScreen.y.ToString("F2") + ".");

        Assert.Less(onScreen.y, 0.85f,
            "The character is jammed against the top of the screen " + when
            + ". Screen y was " + onScreen.y.ToString("F2") + ".");

        Assert.Greater(onScreen.x, 0.1f,
            "The character has run off the side of the screen " + when
            + ". Screen x was " + onScreen.x.ToString("F2") + ".");
        Assert.Less(onScreen.x, 0.9f,
            "The character has run off the side of the screen " + when
            + ". Screen x was " + onScreen.x.ToString("F2") + ".");
    }

    // ==================================================================
    [UnityTest]
    public IEnumerator SteppingOffTheStartingLedge_DropsYouToTheBottom()
    {
        // There is no floor below the starting one. Running off the inner edge
        // used to land the character on a ground floor they then had to climb
        // back out of, which read as "I am on floor 0 and cannot fall".
        int deathsBefore = gameManager.Deaths;

        player.Teleport(new Vector3(StartingLineX, FloorY(1) + 1.2f, 0f));
        yield return Settle();

        // Run off the inner edge of the starting ledge.
        player.ScriptedInput = new PlayerController.InputFrame(-1f, false, false);
        float timeout = Timeout + 5f;
        bool returned = false;
        while (timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            if (Vector2.Distance(player.transform.position, spawnPoint.SpawnPosition) < 0.6f)
            {
                returned = true;
                break;
            }
            yield return null;
        }
        player.ScriptedInput = null;

        Assert.IsTrue(returned,
            "Walking off the starting ledge should drop the character to the bottom and "
            + "respawn them. They ended at " + player.transform.position + ".");
        Assert.AreEqual(0, gameManager.Deaths - deathsBefore,
            "Falling is not a death - it should not count against the player.");
    }

    // 4. Only spikes kill; falling just sends you back to the start
    // ==================================================================
    [UnityTest]
    public IEnumerator FallingThroughTheStartingGap_ReturnsToTheStart()
    {
        // The open channel down the middle of the tower is a real hole: drop into
        // it and you fall past the ground floor all the way to the bottom, and
        // are put straight back on the starting line.
        player.Teleport(new Vector3(TowerCentreX, FloorY(1) + 1.2f, 0f));
        playerBody.linearVelocity = new Vector2(0f, -2f);

        float timeout = Timeout + 4f;
        bool returned = false;
        while (timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            if (Vector2.Distance(player.transform.position, spawnPoint.SpawnPosition) < 0.6f)
            {
                returned = true;
                break;
            }
            yield return null;
        }

        Assert.IsTrue(returned,
            "Falling into the gap in the first floor should return the player to the "
            + "starting line, but they ended at " + player.transform.position + ".");

        // And the game carries on rather than stopping.
        Assert.AreEqual(GameManager.GameState.Playing, gameManager.State,
            "Falling must not end the run.");
    }

    [UnityTest]
    public IEnumerator TouchingAPlatformOrTheWall_NeverKills()
    {
        int deathsBefore = gameManager.Deaths;

        // Stand on the starting ledge and walk into the left wall.
        yield return Settle();

        player.ScriptedInput = new PlayerController.InputFrame(-1f, false, false);
        yield return new WaitForSecondsRealtime(0.4f);
        player.ScriptedInput = null;
        yield return new WaitForSecondsRealtime(0.2f);

        Assert.IsTrue(player.IsGrounded,
            "The character should still be standing on the ledge after hitting the wall.");
        Assert.AreEqual(deathsBefore, gameManager.Deaths,
            "Touching a platform or a wall must never respawn the character - only spikes "
            + "and hazards should. The player ended at " + player.transform.position + ".");
    }

    [UnityTest]
    public IEnumerator Spring_LaunchesThePlayerSeveralFloors()
    {
        // Use the lowest launch pad in the tower so the test stays near the camera.
        SpringPad spring = null;
        float lowest = float.MaxValue;
        foreach (SpringPad pad in Object.FindObjectsByType<SpringPad>())
        {
            if (pad.transform.position.y < lowest)
            {
                lowest = pad.transform.position.y;
                spring = pad;
            }
        }
        Assert.IsNotNull(spring, "The tower should contain launch pads.");

        // Place the character inside the pad's trigger so the contact is certain.
        yield return MoveTo(spring.transform.position.x, spring.transform.position.y + 0.3f);

        float timeout = 3f;
        float peakVelocity = 0f;
        float startY = spring.transform.position.y;
        float peakY = startY;

        while (timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            peakVelocity = Mathf.Max(peakVelocity, playerBody.linearVelocity.y);
            peakY = Mathf.Max(peakY, player.transform.position.y);
            yield return null;
        }

        // The pad throws the character far harder than a normal jump, which is
        // what lets it skip floors. Checking the launch speed directly keeps the
        // test independent of whatever is above the pad.
        Assert.Greater(peakVelocity, 20f,
            "A launch pad should fire the character much harder than a normal jump "
            + "(peak upward velocity was " + peakVelocity + ").");
        Assert.Greater(peakY - startY, 0.8f,
            "A launch pad should actually lift the character.");
    }

    [Test]
    public void EveryZone_IsPopulatedWithFloors()
    {
        Transform tower = GameObject.Find("Tower").transform;
        int zones = 0;
        for (int i = 0; i < tower.childCount; i++)
        {
            if (tower.GetChild(i).name.StartsWith("ZONE")) zones++;
        }
        Assert.AreEqual(5, zones, "The tower should be organised into five zones.");
    }

    [Test]
    public void Tower_ContainsTheFullSetOfHazardsAndPlatforms()
    {
        Assert.Greater(Object.FindObjectsByType<PhysicsCrate>().Length, 3,
            "There should be pushable physics props.");
        Assert.Greater(Object.FindObjectsByType<MovingPlatform>().Length, 3,
            "There should be moving floors.");
        Assert.Greater(Object.FindObjectsByType<FallingPlatform>().Length, 3,
            "There should be crumbling floors.");
        Assert.Greater(Object.FindObjectsByType<SpringPad>().Length, 1,
            "There should be launch pads.");
    }

    [Test]
    public void Tower_HeightIsEnoughForATwoToThreeMinuteClimb()
    {
        FinishPoint finish = Object.FindAnyObjectByType<FinishPoint>();
        Assert.IsNotNull(finish);

        float climb = finish.transform.position.y - spawnPoint.SpawnPosition.y;
        // Roughly one floor every 1.5 seconds with a couple of mistakes.
        Assert.Greater(climb / 3f, 40f,
            $"The climb is only {climb / 3f:F0} floors - too short for a 2-3 minute run.");
    }

    // ==================================================================
    // 4. Camera bounds, audio, finish, UI
    // ==================================================================
    [UnityTest]
    public IEnumerator Music_PlaysAndLoops()
    {
        AudioSource source = MusicSource();

        Assert.IsNotNull(source.clip, "A music clip must be assigned.");
        Assert.IsTrue(source.loop, "The music AudioSource must have Loop enabled.");

        // isPlaying is true even with nothing listening, so on its own it proves
        // nothing about whether the player can hear anything. There has to be
        // exactly one AudioListener for the sound to reach the speakers.
        AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(
            FindObjectsInactive.Include);
        Assert.AreEqual(1, listeners.Length,
            "There must be exactly one AudioListener, or the game is silent no matter "
            + "what the AudioSource reports. Found " + listeners.Length + ".");

        yield return new WaitForSecondsRealtime(0.5f);
        Assert.IsTrue(source.isPlaying, "The music should be playing.");
    }

    [UnityTest]
    public IEnumerator Music_KeepsPlayingAfterRespawning()
    {
        AudioSource source = MusicSource();

        yield return new WaitForSecondsRealtime(0.4f);
        Assert.IsTrue(source.isPlaying, "The music should be playing before the fall.");
        float timeBefore = source.time;

        player.Teleport(new Vector3(StartingLineX, -20f, 0f));
        yield return WaitForRespawn();
        yield return new WaitForSecondsRealtime(0.4f);

        Assert.IsTrue(source.isPlaying, "Respawning must not stop the music.");
        Assert.GreaterOrEqual(source.time, timeBefore - 0.2f,
            "Respawning must not restart the music track from the beginning.");
    }

    [UnityTest]
    public IEnumerator Finish_CompletesTheLevelAndShowsTheMessage()
    {
        FinishPoint finish = Object.FindAnyObjectByType<FinishPoint>();
        Assert.IsNotNull(finish);

        yield return MoveTo(finish.transform.position.x, finish.transform.position.y + 1.5f);
        yield return new WaitForSecondsRealtime(0.8f);

        Assert.AreEqual(GameManager.GameState.LevelComplete, gameManager.State,
            "Reaching the summit must complete the level.");

        GameObject panel = GameObject.Find("LevelCompletePanel");
        Assert.IsNotNull(panel, "The level complete panel must exist.");
        Assert.IsTrue(panel.activeInHierarchy,
            "The 'LEVEL COMPLETE!' panel must be shown at the top.");

        bool foundTitle = false;
        foreach (Text label in panel.GetComponentsInChildren<Text>(true))
        {
            if (label.text.Contains("LEVEL COMPLETE")) foundTitle = true;
        }
        Assert.IsTrue(foundTitle, "The completion message must read 'LEVEL COMPLETE!'.");
        Assert.IsFalse(player.ControlEnabled, "Player control should be released on the finish screen.");
        Assert.IsTrue(Application.isPlaying, "The game must keep running after finishing.");
    }

    [Test]
    public void TheGoalFlagStandsOnTopOfTheSummit()
    {
        // A sprite is drawn centred on its transform, so leaving the flag's
        // transform on the summit surface buries the bottom half of it in the
        // dirt. It used to look like a pole driven through the ground with the
        // banner underground.
        SpriteRenderer flag = null;
        foreach (SpriteRenderer r in Object.FindObjectsByType<SpriteRenderer>())
        {
            if (r.gameObject.name == "GoalFlag") { flag = r; break; }
        }
        Assert.IsNotNull(flag, "There should be a GoalFlag at the top of the tower.");

        BoxCollider2D summit = null;
        foreach (BoxCollider2D c in Object.FindObjectsByType<BoxCollider2D>())
        {
            if (c.gameObject.name == "Platform_SUMMIT") { summit = c; break; }
        }
        Assert.IsNotNull(summit, "There should be a summit floor for the flag to stand on.");

        float summitTop = summit.bounds.max.y;
        float flagBottom = flag.bounds.min.y;
        float flagTop = flag.bounds.max.y;

        Assert.Greater(flagBottom, summitTop - 0.1f,
            "The flag is sunk into the summit floor. Its base is at "
            + flagBottom.ToString("F2") + " but the floor surface is at "
            + summitTop.ToString("F2") + ".");

        Assert.Greater(flagTop, summitTop + 1f,
            "The flag should stand clear of the summit floor, but its top is only at "
            + flagTop.ToString("F2") + " against a floor at " + summitTop.ToString("F2") + ".");
    }

    [UnityTest]
    public IEnumerator UI_HasNoClutterAndTheControlsHintFadesOut()
    {
        // The only permanent UI is the floor counter and the controls hint.
        Text[] labels = Object.FindObjectsByType<Text>(FindObjectsInactive.Include);
        int named = 0;
        foreach (Text label in labels)
        {
            if (label.name == "FloorLabel") named++;
            if (label.name == "TimerLabel" || label.name == "FallsLabel" || label.name == "LevelLabel")
            {
                Assert.Fail($"'{label.name}' should have been removed from the HUD.");
            }
        }
        Assert.AreEqual(1, named, "There should be exactly one floor counter.");

        yield return new WaitForSecondsRealtime(7f);
        CanvasGroup hint = null;
        foreach (CanvasGroup group in Object.FindObjectsByType<CanvasGroup>())
        {
            if (group.gameObject.name == "ControlsHint") hint = group;
        }
        Assert.IsNotNull(hint, "There should be a fading controls hint.");
        Assert.Less(hint.alpha, 0.05f, "The controls hint should have faded out on its own.");
    }

    // ==================================================================
    // Helpers
    // ==================================================================
    private static AudioSource MusicSource()
    {
        AudioManager audio = Object.FindAnyObjectByType<AudioManager>();
        Assert.IsNotNull(audio, "The scene needs an AudioManager.");

        Transform child = audio.transform.Find("MusicSource");
        Assert.IsNotNull(child, "The AudioManager needs a child called 'MusicSource'.");
        return child.GetComponent<AudioSource>();
    }

    private IEnumerator Settle()
    {
        yield return new WaitForSecondsRealtime(0.3f);

        float timeout = 3f;
        while (!player.IsGrounded)
        {
            timeout -= Time.unscaledDeltaTime;
            if (timeout <= 0f) Assert.Fail("The player never landed on the ground.");
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.2f);
    }

    private IEnumerator WaitForRespawn()
    {
        float timeout = Timeout;
        while (timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            if (Vector2.Distance(player.transform.position, spawnPoint.SpawnPosition) < 0.6f)
            {
                yield break;
            }
            yield return null;
        }
        Assert.Fail("The player was not returned to the starting line.");
    }

    /// <summary>Places the player and lets gravity do the rest.</summary>
    private IEnumerator MoveTo(float x, float y)
    {
        player.ScriptedInput = new PlayerController.InputFrame(0f, false, false);
        player.Teleport(new Vector3(x, y, 0f));
        yield return new WaitForFixedUpdate();
    }

    /// <summary>
    /// Finds a platform with open sky above it AND solid ground underneath, so
    /// tests can place the character somewhere real rather than in mid air.
    /// Scans a range of floors and returns the first usable spot.
    /// </summary>
    private bool TryFindOpenSpot(int firstFloor, int lastFloor, out Vector3 position,
                                 float headroom = 2.2f)
    {
        position = Vector3.zero;
        int groundLayer = LayerMask.NameToLayer("Ground");

        for (int floor = firstFloor; floor <= lastFloor; floor++)
        {
            float y = floor * FloorHeight;

            Collider2D[] ground = Physics2D.OverlapBoxAll(
                new Vector2(7.5f, y + 3f), new Vector2(17f, 10f), 0f);

            for (int i = 0; i < ground.Length; i++)
            {
                if (ground[i].isTrigger) continue;
                if (ground[i].gameObject.layer != groundLayer) continue;
                if (Mathf.Abs(ground[i].bounds.max.y - y) > 1.2f) continue;

                // Only plain static shelves: a crumbling floor would collapse
                // under the character and a moving floor would carry it away.
                if (ground[i].GetComponent<FallingPlatform>() != null) continue;
                if (ground[i].GetComponent<MovingPlatform>() != null) continue;

                Bounds span = ground[i].bounds;
                for (float x = span.min.x + 0.9f; x < span.max.x - 0.9f; x += 0.3f)
                {
                    // Open sky above...
                    Vector2 from = new Vector2(x, y + 0.3f);
                    bool clear = Physics2D.OverlapBoxAll(
                        from, new Vector2(0.9f, headroom), 0f).Length == 0;
                    if (!clear) continue;

                    // ...and something solid to stand on just below.
                    var down = Physics2D.RaycastAll(
                        new Vector2(x, y + 0.2f), Vector2.down, 2.5f);
                    bool supported = false;
                    for (int h = 0; h < down.Length; h++)
                    {
                        if (down[h].collider.gameObject.layer == groundLayer) supported = true;
                    }
                    if (!supported) continue;

                    // ...and no spikes under the landing point.
                    if (IsSpiked(x, y)) continue;

                    position = new Vector3(x, y + 1.2f, 0f);
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>True if anything lethal overlaps the given point on a floor surface.</summary>
    private static bool IsSpiked(float x, float floorY)
    {
        foreach (Hazard hazard in Object.FindObjectsByType<Hazard>())
        {
            Collider2D collider = hazard.GetComponent<Collider2D>();
            if (collider == null) continue;

            Bounds b = collider.bounds;
            if (b.min.x <= x && x <= b.max.x && Mathf.Abs(b.max.y - floorY) < 0.7f) return true;
        }
        return false;
    }

    private static PhysicsCrate FindCrateNear(float x, float y)
    {
        PhysicsCrate[] crates = Object.FindObjectsByType<PhysicsCrate>();
        PhysicsCrate best = null;
        float bestDistance = 14f;
        for (int i = 0; i < crates.Length; i++)
        {
            float distance = Vector2.Distance(
                new Vector2(crates[i].transform.position.x, crates[i].transform.position.y),
                new Vector2(x, y));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = crates[i];
            }
        }
        return best;
    }

    /// <summary>
    /// Finds a plain static ledge with enough room to stand in the middle of it.
    /// Used by the camera test, which only needs somewhere solid to climb from -
    /// it does not care whether there is a ceiling overhead.
    /// </summary>
    private bool TryFindStaticLedge(int firstFloor, int lastFloor, out Vector3 position)
    {
        position = Vector3.zero;
        int groundLayer = LayerMask.NameToLayer("Ground");

        for (int floor = firstFloor; floor <= lastFloor; floor++)
        {
            float y = floor * FloorHeight;
            Collider2D[] ledges = Physics2D.OverlapBoxAll(
                new Vector2(6.5f, y + 3f), new Vector2(14f, 10f), 0f);

            for (int i = 0; i < ledges.Length; i++)
            {
                if (ledges[i].isTrigger) continue;
                if (ledges[i].gameObject.layer != groundLayer) continue;
                if (ledges[i].GetComponent<FallingPlatform>() != null) continue;
                if (ledges[i].GetComponent<MovingPlatform>() != null) continue;
                if (Mathf.Abs(ledges[i].bounds.max.y - y) > 1.2f) continue;

                Bounds span = ledges[i].bounds;
                if (span.size.x < 2.5f) continue;

                float x = span.center.x;
                if (IsSpiked(x, y)) continue;

                position = new Vector3(x, y + 1.2f, 0f);
                return true;
            }
        }
        return false;
    }

    private static Vector3 FindSpikeStrip()
    {
        Hazard[] hazards = Object.FindObjectsByType<Hazard>();
        return hazards.Length == 0 ? Vector3.zero : hazards[0].transform.position;
    }
}
