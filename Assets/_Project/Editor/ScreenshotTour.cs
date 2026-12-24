using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Photographs every room of the open House_Blockout scene the same way each time, so two runs can be compared
/// before and after a change. Works in Edit mode and in Play mode.
/// For each room a temporary URP camera (post-processing on, volume mask, FOV and AA copied from the main camera)
/// stands at eye height (1.6 m above that room's floor) and renders 1280x720 shots in two opposite directions
/// (_a and _b) through RenderPipeline.SubmitRenderRequest into a RenderTexture.
/// Output: Logs/Tour/yyyyMMdd_HHmmss/{room}_{a|b}.png plus contact_sheet.png (every shot at 480x270, labelled).
/// Room centres come from objects the scene really has (reverb zones, anchors, the attic volume), mapped through
/// the real HouseRoot transform, so the 1.25x HouseScaler factor is never hard-coded.
/// The scene is never touched: the camera is a HideAndDontSave object, player view-model renderers are only
/// switched off through the non-serialized forceRenderingOff flag and restored, and nothing is saved.
/// Menu: Zemheri / Debug / Screenshot Tour. From code: <see cref="Run"/> returns the output folder.
/// </summary>
public static class ScreenshotTour
{
    private const int ShotWidth = 1280;
    private const int ShotHeight = 720;
    private const int TileWidth = 480;
    private const int TileHeight = 270;
    private const int SheetColumns = 4;
    private const int Gutter = 4;

    private const float EyeHeight = 1.6f;
    private const float PitchDegrees = 5f;         // slightly downward, like a relaxed first-person look
    private const float ProbeRadius = 0.25f;
    private const float NudgeStep = 0.35f;
    private const int NudgeDirections = 16;
    private const float RoomMargin = 0.85f;        // nudged viewpoints stay this fraction of the way to the walls
    private const float ShaderWaitSeconds = 12f;   // total budget for waiting on asynchronous shader compilation

    private const string HouseFloor = "Blockout/Floor";

    [MenuItem("Zemheri/Debug/Screenshot Tour")]
    private static void RunFromMenu() => Run();

    /// <summary>Runs the tour and returns the output folder (null when the editor was not ready to render).</summary>
    public static string Run()
    {
        if (EditorApplication.isCompiling || (EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying))
        {
            Debug.LogWarning("[Zemheri] Screenshot tour: wait until the editor has finished compiling or entering Play mode.");
            return null;
        }
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Debug.LogWarning("[Zemheri] Screenshot tour needs a graphics device (do not run it with -nographics).");
            return null;
        }

        Scene scene = SceneManager.GetActiveScene();
        bool wasDirty = scene.isDirty;

        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "Tour", stamp));
        Directory.CreateDirectory(folder);

        SceneIndex index = new SceneIndex(scene);
        Transform houseRoot = index.Find("HouseRoot");
        Transform player = index.Find("Player");
        Camera main = Camera.main;
        if (main == null)
        {
            Transform mainTransform = index.Find("Main Camera");
            if (mainTransform != null) main = mainTransform.GetComponent<Camera>();
        }

        Physics.SyncTransforms();

        // Work out every viewpoint first (physics queries only), so the missing rooms are known before rendering.
        Room[] rooms = BuildRooms();
        Viewpoint[] views = new Viewpoint[rooms.Length];
        int found = 0;
        List<string> nudged = new List<string>();
        for (int i = 0; i < rooms.Length; i++)
        {
            views[i] = Resolve(rooms[i], index, houseRoot, player);
            if (!views[i].Found)
            {
                Debug.LogWarning("[Zemheri] Screenshot tour: room '" + rooms[i].Id + "' not found in the scene (looked for "
                    + string.Join(", ", rooms[i].Markers) + ").");
                continue;
            }
            found++;
            if (views[i].Nudged) nudged.Add(rooms[i].Id);
            if (views[i].Stuck)
                Debug.LogWarning("[Zemheri] Screenshot tour: room '" + rooms[i].Id + "' has no free standing spot; shooting from its centre.");
        }

        // Contact sheet: every room as an a|b pair, SheetColumns tiles per row, row 0 at the top.
        int tileCount = rooms.Length * 2;
        int rows = (tileCount + SheetColumns - 1) / SheetColumns;
        int sheetW = SheetColumns * TileWidth + (SheetColumns + 1) * Gutter;
        int sheetH = rows * TileHeight + (rows + 1) * Gutter;
        Color32[] sheet = new Color32[sheetW * sheetH];
        Color32 background = new Color32(18, 18, 22, 255);
        for (int i = 0; i < sheet.Length; i++) sheet[i] = background;

        string[] glyphs = GlyphTable();
        for (int r = 0; r < rooms.Length; r++)
        {
            for (int s = 0; s < 2; s++)
            {
                TileOrigin(r * 2 + s, out int tx, out int ty);
                string label = rooms[r].Id.ToUpperInvariant() + (views[r].Found ? (s == 0 ? " A" : " B") : " MISSING");
                DrawLabel(sheet, sheetW, sheetH, tx, ty, label, glyphs);
            }
        }

        int shots = found > 0 ? RenderRooms(rooms, views, folder, main, index, player, sheet, sheetW, sheetH, glyphs) : 0;

        Texture2D sheetTexture = new Texture2D(sheetW, sheetH, TextureFormat.RGB24, false);
        try
        {
            sheetTexture.SetPixels32(sheet);
            File.WriteAllBytes(Path.Combine(folder, "contact_sheet.png"), sheetTexture.EncodeToPNG());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(sheetTexture);
        }

        string nudgeNote = nudged.Count > 0 ? "; moved off a collider: " + string.Join(", ", nudged) : string.Empty;
        Debug.Log("[Zemheri] Screenshot tour saved to " + folder + " (" + shots + " shots, " + found + "/" + rooms.Length + " rooms" + nudgeNote + ").");
        if (!wasDirty && scene.isDirty)
            Debug.LogWarning("[Zemheri] Screenshot tour: the scene reports unsaved changes after the run. Do not save it; reopen it if unsure.");
        return folder;
    }

    // ---------- Rooms ----------

    private sealed class Room
    {
        public readonly string Id;
        public readonly string[] Markers;      // scene objects (name or trailing path) whose XZ is the room centre, first found wins
        public readonly Vector3 MarkerOffset;  // house-local offset from the marker (the yard stands in front of its door)
        public readonly Vector2 HalfSize;      // unscaled half extents (x, z) from Docs/Design/Ev_Plani.md
        public readonly string FloorObject;    // scene object whose top surface is the floor
        public readonly float FloorLocalY;     // fallback floor height in unscaled house metres
        public readonly Vector3 Look;          // view direction of shot a in house space; shot b is the opposite

        public Room(string id, string[] markers, Vector3 markerOffset, Vector2 halfSize, string floorObject, float floorLocalY, Vector3 look)
        {
            Id = id;
            Markers = markers;
            MarkerOffset = markerOffset;
            HalfSize = halfSize;
            FloorObject = floorObject;
            FloorLocalY = floorLocalY;
            Look = look;
        }
    }

    private struct Viewpoint
    {
        public bool Found;
        public bool Nudged;    // the room centre was inside a collider, so a free spot nearby was used
        public bool Stuck;     // no free spot was found, the centre is used as is
        public Vector3 Eye;
        public Vector3 Look;   // flattened world direction of shot a
    }

    // Marker objects exist in the saved scene: Reverb_* (RoomReverbBuilder, at the room centres), the Horror/Anchors
    // objects (Phase2Builder) and Attic_IndoorVolume (AtticBuilder). Half sizes are the Ev_Plani.md room bounds.
    private static Room[] BuildRooms()
    {
        return new[]
        {
            new Room("living", new[] { "Reverb_Living", "Anchors/Ceiling_Living" }, Vector3.zero, new Vector2(3f, 2.5f), HouseFloor, 0f, Vector3.right),
            new Room("kitchen", new[] { "Reverb_Kitchen", "Anchors/Kitchen" }, Vector3.zero, new Vector2(3f, 2.5f), HouseFloor, 0f, Vector3.right),
            new Room("corridor", new[] { "Reverb_Corridor", "Anchors/Corridor" }, Vector3.zero, new Vector2(6f, 1f), HouseFloor, 0f, Vector3.right),
            new Room("bedroom", new[] { "Reverb_Bedroom", "Anchors/Bedroom" }, Vector3.zero, new Vector2(2.5f, 2f), HouseFloor, 0f, Vector3.right),
            new Room("grandfather", new[] { "Reverb_Grandfather", "Anchors/Grandfather" }, Vector3.zero, new Vector2(1.75f, 2f), HouseFloor, 0f, Vector3.forward),
            new Room("pantry", new[] { "Reverb_Pantry", "Anchors/Pantry" }, Vector3.zero, new Vector2(1.75f, 2f), HouseFloor, 0f, Vector3.forward),
            new Room("barn", new[] { "Reverb_Barn" }, Vector3.zero, new Vector2(3f, 2.5f), "Barn_Floor_A", 0f, Vector3.right),
            new Room("cellar", new[] { "Reverb_Cellar" }, Vector3.zero, new Vector2(3f, 2.5f), "Cellar_Floor", -2.7f, Vector3.right),
            new Room("attic", new[] { "Attic_IndoorVolume", "Reverb_Attic" }, Vector3.zero, new Vector2(3.2f, 1.55f), "Attic_Floor", 2.84f, Vector3.right),
            // The yard has no room object: stand 4 unscaled metres west of the yard door and look at the house, then away from it.
            new Room("yard", new[] { "Door_Yard" }, new Vector3(-4f, 0f, 0.5f), new Vector2(3f, 3f), "Snow_W", 0f, Vector3.right),
        };
    }

    private static Viewpoint Resolve(Room room, SceneIndex index, Transform houseRoot, Transform player)
    {
        Viewpoint v = default;
        Transform marker = null;
        foreach (string markerName in room.Markers)
        {
            marker = index.Find(markerName);
            if (marker != null) break;
        }
        if (marker == null) return v;

        Vector3 centre = marker.position;
        if (room.MarkerOffset != Vector3.zero)
            centre += houseRoot != null ? houseRoot.TransformVector(room.MarkerOffset) : room.MarkerOffset;
        float scale = houseRoot != null ? Mathf.Abs(houseRoot.lossyScale.x) : 1f;
        float floorY = ResolveFloorY(room, index, houseRoot);
        Vector3 floorPoint = new Vector3(centre.x, floorY, centre.z);

        Vector3 look = houseRoot != null ? houseRoot.TransformDirection(room.Look) : room.Look;
        look.y = 0f;
        look = look.sqrMagnitude > 0.0001f ? look.normalized : Vector3.forward;

        Vector3 spot = floorPoint;
        if (IsBlocked(spot, player))
        {
            if (TryFindFreeSpot(floorPoint, room.HalfSize * scale, player, out Vector3 free))
            {
                spot = free;
                v.Nudged = true;
            }
            else
            {
                v.Stuck = true;
            }
        }

        v.Found = true;
        v.Eye = spot + Vector3.up * EyeHeight;
        v.Look = look;
        return v;
    }

    private static float ResolveFloorY(Room room, SceneIndex index, Transform houseRoot)
    {
        Transform floor = index.Find(room.FloorObject);
        if (floor != null)
        {
            Renderer r = floor.GetComponent<Renderer>();
            if (r != null) return r.bounds.max.y;
            Collider c = floor.GetComponent<Collider>();
            if (c != null) return c.bounds.max.y;
        }
        Vector3 fallback = new Vector3(0f, room.FloorLocalY, 0f);
        return houseRoot != null ? houseRoot.TransformPoint(fallback).y : fallback.y;
    }

    // ---------- Standing spot ----------

    // A standing person is blocked when a solid collider touches a sphere at the knees, the chest or the eyes.
    // Triggers are ignored. The player's own capsule is ignored too, so the spot does not depend on where the player is.
    private static bool IsBlocked(Vector3 floorPoint, Transform player)
    {
        float[] heights = { 0.45f, 1.05f, EyeHeight };
        foreach (float h in heights)
        {
            Vector3 p = floorPoint + Vector3.up * h;
            if (!Physics.CheckSphere(p, ProbeRadius, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (player == null) return true;
            foreach (Collider c in Physics.OverlapSphere(p, ProbeRadius, ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(player)) return true;
        }
        return false;
    }

    // Walks outward from the room centre in rings and takes the free spot closest to it.
    private static bool TryFindFreeSpot(Vector3 centre, Vector2 half, Transform player, out Vector3 spot)
    {
        float limitX = half.x * RoomMargin;
        float limitZ = half.y * RoomMargin;
        float maxRadius = Mathf.Max(limitX, limitZ);
        for (float radius = NudgeStep; radius <= maxRadius; radius += NudgeStep)
        {
            for (int i = 0; i < NudgeDirections; i++)
            {
                float angle = i * Mathf.PI * 2f / NudgeDirections;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (Mathf.Abs(offset.x) > limitX || Mathf.Abs(offset.z) > limitZ) continue;
                Vector3 candidate = centre + offset;
                if (IsBlocked(candidate, player)) continue;
                spot = candidate;
                return true;
            }
        }
        spot = centre;
        return false;
    }

    // ---------- Rendering ----------

    private static int RenderRooms(Room[] rooms, Viewpoint[] views, string folder, Camera main, SceneIndex index, Transform player,
        Color32[] sheet, int sheetW, int sheetH, string[] glyphs)
    {
        RenderTexture previousActive = RenderTexture.active;
        RenderTexture rt = null;
        Texture2D shot = null;
        GameObject cameraObject = null;
        UniversalAdditionalCameraData data = null;
        List<KeyValuePair<Renderer, bool>> hidden = new List<KeyValuePair<Renderer, bool>>();
        int shots = 0;
        try
        {
            // The first-person hands, tools and body sit at the player's position and would float into the shots.
            HideViewModels(player, main, hidden);

            rt = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default);
            rt.name = "ScreenshotTour_RT";
            rt.Create();
            shot = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
            Camera cam = CreateCamera(main, rt, out cameraObject, out data);

            float shaderBudget = ShaderWaitSeconds;
            for (int r = 0; r < rooms.Length; r++)
            {
                if (!views[r].Found) continue;
                for (int s = 0; s < 2; s++)
                {
                    Vector3 look = s == 0 ? views[r].Look : -views[r].Look;
                    float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                    cam.transform.SetPositionAndRotation(views[r].Eye, Quaternion.Euler(PitchDegrees, yaw, 0f));

                    // Warm-up render (shadow atlases, probes, shader variants), then the one that is kept.
                    RenderShot(cam, data, rt);
                    while (IsShaderCompiling() && shaderBudget > 0f)
                    {
                        System.Threading.Thread.Sleep(50);
                        shaderBudget -= 0.05f;
                        RenderShot(cam, data, rt);
                    }
                    RenderShot(cam, data, rt);

                    RenderTexture.active = rt;
                    shot.ReadPixels(new Rect(0f, 0f, ShotWidth, ShotHeight), 0, 0, false);
                    RenderTexture.active = previousActive;

                    string file = rooms[r].Id + "_" + (s == 0 ? "a" : "b") + ".png";
                    File.WriteAllBytes(Path.Combine(folder, file), shot.EncodeToPNG());

                    TileOrigin(r * 2 + s, out int tx, out int ty);
                    BlitScaled(shot.GetPixels32(), sheet, sheetW, sheetH, tx, ty);
                    DrawLabel(sheet, sheetW, sheetH, tx, ty, rooms[r].Id.ToUpperInvariant() + (s == 0 ? " A" : " B"), glyphs);
                    shots++;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        finally
        {
            RenderTexture.active = previousActive;
            foreach (KeyValuePair<Renderer, bool> pair in hidden)
                if (pair.Key != null) pair.Key.forceRenderingOff = pair.Value;
            if (cameraObject != null)
            {
                Camera cam = cameraObject.GetComponent<Camera>();
                if (cam != null) cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
            if (rt != null)
            {
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            if (shot != null) UnityEngine.Object.DestroyImmediate(shot);
        }
        return shots;
    }

    /// <summary>
    /// Photographs chosen views of the open scene into Logs/Shots. Seven numbers a view: eye x y z, target x y z in
    /// metres of the house plan (see <see cref="HouseMap.ToWorld"/>), then the torch's intensity (0: off).
    /// </summary>
    public static string Shots(string prefix, params float[] v)
    {
        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "Shots");
        Directory.CreateDirectory(folder);
        Camera main = Camera.main;
        var hidden = new List<KeyValuePair<Renderer, bool>>();
        RenderTexture before = RenderTexture.active;
        var rt = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default);
        var shot = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
        GameObject cameraObject = null;
        try
        {
            FirstPersonController player = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
            HideViewModels(player != null ? player.transform : null, main, hidden);
            Camera cam = CreateCamera(main, rt, out cameraObject, out UniversalAdditionalCameraData data);
            GameObject lamp = EditorUtility.CreateGameObjectWithHideFlags("Shots_Torch", HideFlags.HideAndDontSave, typeof(Light));
            lamp.transform.SetParent(cam.transform, false);
            lamp.transform.localPosition = new Vector3(0.18f, -0.16f, 0.1f);
            Light torch = lamp.GetComponent<Light>();
            torch.type = LightType.Spot;
            torch.spotAngle = 56f;
            torch.innerSpotAngle = 20f;
            torch.range = 18f;
            torch.color = new Color(1f, 0.90f, 0.72f);
            torch.shadows = LightShadows.Soft;
            for (int i = 0; i + 6 < v.Length; i += 7)
            {
                Vector3 eye = HouseMap.ToWorld(new Vector3(v[i], v[i + 1], v[i + 2]));
                Vector3 at = HouseMap.ToWorld(new Vector3(v[i + 3], v[i + 4], v[i + 5]));
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                torch.enabled = v[i + 6] > 0f;
                torch.intensity = v[i + 6];
                RenderShot(cam, data, rt);
                for (int wait = 0; wait < 120 && IsShaderCompiling(); wait++)
                {
                    System.Threading.Thread.Sleep(50);
                    RenderShot(cam, data, rt);
                }
                RenderShot(cam, data, rt);
                RenderTexture.active = rt;
                shot.ReadPixels(new Rect(0f, 0f, ShotWidth, ShotHeight), 0, 0, false);
                RenderTexture.active = before;
                File.WriteAllBytes(Path.Combine(folder, prefix + "_" + (i / 7).ToString("00") + ".png"), shot.EncodeToPNG());
            }
        }
        finally
        {
            RenderTexture.active = before;
            foreach (KeyValuePair<Renderer, bool> pair in hidden)
                if (pair.Key != null) pair.Key.forceRenderingOff = pair.Value;
            if (cameraObject != null)
            {
                cameraObject.GetComponent<Camera>().targetTexture = null;
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(shot);
        }
        return folder;
    }

    // A hidden camera that never enters the saved scene, set up like the main camera.
    private static Camera CreateCamera(Camera main, RenderTexture rt, out GameObject cameraObject, out UniversalAdditionalCameraData data)
    {
        cameraObject = EditorUtility.CreateGameObjectWithHideFlags("ScreenshotTour_Camera", HideFlags.HideAndDontSave, typeof(Camera));
        Camera cam = cameraObject.GetComponent<Camera>();
        if (main != null)
        {
            cam.CopyFrom(main);
        }
        else
        {
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.Skybox;
        }
        // Stays enabled so render requests never refuse it; it is destroyed before Run returns, so it cannot render on its own.
        cam.allowDynamicResolution = false;
        cam.targetTexture = rt;
        cam.aspect = (float)ShotWidth / ShotHeight;

        data = null;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
        {
            data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            if (main != null && main.TryGetComponent(out UniversalAdditionalCameraData mainData))
            {
                data.volumeLayerMask = mainData.volumeLayerMask;
                data.antialiasing = mainData.antialiasing;
                data.antialiasingQuality = mainData.antialiasingQuality;
                data.dithering = mainData.dithering;
                data.stopNaN = mainData.stopNaN;
                data.renderShadows = mainData.renderShadows;
                data.requiresDepthTexture = mainData.requiresDepthTexture;
                data.requiresColorTexture = mainData.requiresColorTexture;
            }
            else
            {
                data.volumeLayerMask = 1;   // Default layer
            }
        }
        return cam;
    }

    private static void RenderShot(Camera cam, UniversalAdditionalCameraData data, RenderTexture rt)
    {
        // A camera set to update volumes via scripting keeps its stack until told otherwise; every shot is somewhere new.
        if (data != null && !data.requiresVolumeFrameworkUpdate) cam.UpdateVolumeStack(data);

        RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request))
            RenderPipeline.SubmitRenderRequest(cam, request);
        else
            cam.Render();   // the active pipeline cannot take render requests
    }

    private static void HideViewModels(Transform player, Camera main, List<KeyValuePair<Renderer, bool>> hidden)
    {
        Transform[] roots = { player, main != null ? main.transform : null };
        foreach (Transform root in roots)
        {
            if (root == null) continue;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                hidden.Add(new KeyValuePair<Renderer, bool>(r, r.forceRenderingOff));
                r.forceRenderingOff = true;
            }
        }
    }

    // ShaderUtil.anythingCompiling is read by reflection so a rename in a later Unity version cannot break the build.
    private static bool IsShaderCompiling()
    {
        PropertyInfo p = typeof(ShaderUtil).GetProperty("anythingCompiling", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        return p != null && p.PropertyType == typeof(bool) && (bool)p.GetValue(null);
    }

    // ---------- Contact sheet ----------

    // Top-left corner of a tile, in pixels from the top-left of the sheet.
    private static void TileOrigin(int tileIndex, out int tx, out int ty)
    {
        int col = tileIndex % SheetColumns;
        int row = tileIndex / SheetColumns;
        tx = Gutter + col * (TileWidth + Gutter);
        ty = Gutter + row * (TileHeight + Gutter);
    }

    // Texture pixel index for a point given in pixels from the top-left (textures store the bottom row first).
    private static int SheetIndex(int sheetW, int sheetH, int x, int yFromTop) => (sheetH - 1 - yFromTop) * sheetW + x;

    // Box-filter downscale of a full shot (bottom row first) into the tile at (tx, ty).
    private static void BlitScaled(Color32[] src, Color32[] sheet, int sheetW, int sheetH, int tx, int ty)
    {
        int bottomRow = sheetH - ty - TileHeight;
        for (int y = 0; y < TileHeight; y++)
        {
            int sy0 = y * ShotHeight / TileHeight;
            int sy1 = Mathf.Max(sy0 + 1, (y + 1) * ShotHeight / TileHeight);
            for (int x = 0; x < TileWidth; x++)
            {
                int sx0 = x * ShotWidth / TileWidth;
                int sx1 = Mathf.Max(sx0 + 1, (x + 1) * ShotWidth / TileWidth);
                int r = 0, g = 0, b = 0, n = 0;
                for (int sy = sy0; sy < sy1; sy++)
                {
                    int row = sy * ShotWidth;
                    for (int sx = sx0; sx < sx1; sx++)
                    {
                        Color32 c = src[row + sx];
                        r += c.r;
                        g += c.g;
                        b += c.b;
                        n++;
                    }
                }
                sheet[(bottomRow + y) * sheetW + tx + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
            }
        }
    }

    // Draws a 5x7 pixel label (letters and spaces) with a darkened backing in the tile's top-left corner.
    private static void DrawLabel(Color32[] sheet, int sheetW, int sheetH, int tx, int ty, string text, string[] glyphs)
    {
        const int scale = 2;
        const int pad = 5;
        const int advance = 6 * scale;
        Color32 ink = new Color32(255, 232, 140, 255);

        int width = text.Length * advance + pad * 2 - scale;
        int height = 7 * scale + pad * 2;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = SheetIndex(sheetW, sheetH, tx + x, ty + y);
                Color32 c = sheet[i];
                sheet[i] = new Color32((byte)(c.r / 4), (byte)(c.g / 4), (byte)(c.b / 4), 255);
            }
        }

        for (int k = 0; k < text.Length; k++)
        {
            char ch = text[k];
            if (ch < 'A' || ch > 'Z') continue;
            string glyph = glyphs[ch - 'A'];
            for (int row = 0; row < 7; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    if (glyph[row * 6 + col] != '1') continue;
                    for (int dy = 0; dy < scale; dy++)
                        for (int dx = 0; dx < scale; dx++)
                            sheet[SheetIndex(sheetW, sheetH, tx + pad + k * advance + col * scale + dx, ty + pad + row * scale + dy)] = ink;
                }
            }
        }
    }

    // 5x7 capital letters A-Z, seven rows of five pixels separated by spaces.
    private static string[] GlyphTable()
    {
        return new[]
        {
            "01110 10001 10001 11111 10001 10001 10001", // A
            "11110 10001 10001 11110 10001 10001 11110", // B
            "01110 10001 10000 10000 10000 10001 01110", // C
            "11110 10001 10001 10001 10001 10001 11110", // D
            "11111 10000 10000 11110 10000 10000 11111", // E
            "11111 10000 10000 11110 10000 10000 10000", // F
            "01110 10001 10000 10111 10001 10001 01111", // G
            "10001 10001 10001 11111 10001 10001 10001", // H
            "01110 00100 00100 00100 00100 00100 01110", // I
            "00111 00010 00010 00010 00010 10010 01100", // J
            "10001 10010 10100 11000 10100 10010 10001", // K
            "10000 10000 10000 10000 10000 10000 11111", // L
            "10001 11011 10101 10101 10001 10001 10001", // M
            "10001 11001 10101 10011 10001 10001 10001", // N
            "01110 10001 10001 10001 10001 10001 01110", // O
            "11110 10001 10001 11110 10000 10000 10000", // P
            "01110 10001 10001 10001 10101 10010 01101", // Q
            "11110 10001 10001 11110 10100 10010 10001", // R
            "01111 10000 10000 01110 00001 00001 11110", // S
            "11111 00100 00100 00100 00100 00100 00100", // T
            "10001 10001 10001 10001 10001 10001 01110", // U
            "10001 10001 10001 10001 10001 01010 00100", // V
            "10001 10001 10001 10101 10101 11011 10001", // W
            "10001 10001 01010 00100 01010 10001 10001", // X
            "10001 10001 01010 00100 00100 00100 00100", // Y
            "11111 00001 00010 00100 01000 10000 11111", // Z
        };
    }

    // ---------- Scene lookup ----------

    /// <summary>Every transform of the active scene (inactive ones too), indexed by name. Built once per run.</summary>
    private sealed class SceneIndex
    {
        private readonly Dictionary<string, List<Transform>> _byName = new Dictionary<string, List<Transform>>();

        public SceneIndex(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    if (!_byName.TryGetValue(n, out List<Transform> list))
                    {
                        list = new List<Transform>(1);
                        _byName[n] = list;
                    }
                    list.Add(t);
                }
            }
        }

        /// <summary>First object with this name, or whose path ends with it ("Blockout/Floor"). Null when absent.</summary>
        public Transform Find(string nameOrPath)
        {
            string[] parts = nameOrPath.Split('/');
            if (!_byName.TryGetValue(parts[parts.Length - 1], out List<Transform> list)) return null;
            foreach (Transform t in list)
                if (EndsWithPath(t, parts)) return t;
            return null;
        }

        private static bool EndsWithPath(Transform t, string[] parts)
        {
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                if (t == null || t.name != parts[i]) return false;
                t = t.parent;
            }
            return true;
        }
    }
}
