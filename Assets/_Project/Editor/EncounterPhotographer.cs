using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Shows what the player would see of every encounter. In Play mode it puts the player where an encounter may start,
/// starts it, turns the head towards the figure like a startled player would and photographs the moment.
/// Pictures and a report go to Logs/Encounters. Start Play mode first, then Zemheri/Debug/Photograph Encounters.
/// </summary>
public static class EncounterPhotographer
{
    private const string OutDir = "Logs/Encounters";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly Stack<IEnumerator> Flow = new Stack<IEnumerator>();
    private static readonly StringBuilder Report = new StringBuilder();
    private static float _wait;
    private static string _only;

    [MenuItem("Zemheri/Debug/Photograph Encounters (Play mode)")]
    public static void Run() => Run(string.Empty);

    /// <summary>only: comma-separated type names, or empty for all.</summary>
    public static void Run(string only)
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Start Play mode in the house scene first."); return; }
        _only = only;
        Directory.CreateDirectory(OutDir);
        Report.Clear();
        Flow.Clear();
        Flow.Push(All());
        _wait = 0f;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    /// <summary>Both hunts from the first sound to the end, once in the open and once from a hiding place.</summary>
    [MenuItem("Zemheri/Debug/Photograph Hunts (Play mode)")]
    public static void RunHunts()
    {
        Run("-");
        Flow.Clear();
        Flow.Push(Hunts());
    }

    /// <summary>Walks the first memory's corridor like a curious player and photographs every winter.</summary>
    [MenuItem("Zemheri/Debug/Photograph Fifteen Winters (Play mode)")]
    public static void RunWinters()
    {
        Run("-");
        Flow.Clear();
        _walkOn = null;
        Flow.Push(Winters());
    }

    private static IEnumerator Winters()
    {
        if (GameFlags.Has("first_memory_seen"))
        {
            // Past the memory the front door is open and the three questions end the night before any picture is taken.
            Debug.LogWarning("[Zemheri] The save is already past the first memory: start a new game, then photograph the winters.");
            yield break;
        }
        PlayerInputReader input = Object.FindAnyObjectByType<PlayerInputReader>();
        IntroCinematicPlayer intro = Object.FindAnyObjectByType<IntroCinematicPlayer>();
        if (intro != null && intro.IsPlaying) intro.RequestSkip();
        float limit = Time.realtimeSinceStartup + 25f;
        while (!input.GameplayEnabled && Time.realtimeSinceStartup < limit) yield return 0.2f;
        EncounterDirector director = Object.FindAnyObjectByType<EncounterDirector>();
        EncounterContext ctx = Get<EncounterContext>(director, "_ctx");
        Put(director, "_nextAt", Time.time + 9999f);
        PlayerLook look = Object.FindAnyObjectByType<PlayerLook>();
        CharacterController body = ctx.Player.GetComponent<CharacterController>();
        Flashback1985Director memory = Object.FindAnyObjectByType<Flashback1985Director>();
        WintersCorridor winters = Object.FindAnyObjectByType<WintersCorridor>();

        Forget("picked_Pickup_Mitten");
        GameFlags.Set("read_rule_five");
        GameFlags.Set("picked_Pickup_Mitten");
        while (!Get<bool>(memory, "_inMemory")) yield return 0.1f;
        yield return 0.5f;
        Transform snow = Get<Transform>(memory, "_set");
        float door = Get<float>(memory, "_doorZ");
        float[] stops = { 1f, door - 15f, door - 8f, door - 4f, door - 2f };
        for (int i = 0; i < stops.Length; i++)
        {
            body.enabled = false;
            ctx.Player.position = snow.TransformPoint(0f, 0.08f, stops[i]);
            body.enabled = true;
            for (float until = Time.time + (i == 0 ? 2.2f : 1.1f); Time.time < until;)
            {
                Turn(ctx, look, snow.TransformPoint(i == 1 ? -1.6f : 0f, 1.25f, door));
                yield return 0f;
            }
            Shoot(ctx.Cam, "Memory_" + i);
        }
        for (int i = 5; !winters.IsPlaying; i++)
        {
            for (float until = Time.time + 1.1f; Time.time < until && !winters.IsPlaying;)
            {
                if (i == 7) Turn(ctx, look, snow.TransformPoint(-5f, 1.1f, 6f));
                yield return 0f;
            }
            if (i < 14) Shoot(ctx.Cam, "Memory_" + i);
        }
        Report.AppendLine("corridor starts at " + Time.time.ToString("0.0"));
        yield return 1.4f;

        Transform set = Get<Transform>(winters, "_set");
        _walkOn = () => winters.IsPlaying;
        for (int bay = 0; bay < 4 && winters.IsPlaying; bay++)
        {
            float z = bay * 9f;
            string name = "Winters_" + (2010 + bay * 5) + "_";
            yield return WalkTo(set, ctx, look, body, new Vector3(0.05f, 0f, z + 1.5f), new Vector3(0f, 1.3f, z + 8f));
            Report.AppendLine(name + " at z " + set.InverseTransformPoint(ctx.Player.position).z.ToString("0.0") + ", bay " + winters.Bay);
            Shoot(ctx.Cam, name + "a");
            yield return WalkTo(set, ctx, look, body, new Vector3(0.45f, 0f, z + 3.5f), new Vector3(-1.4f, 1.35f, z + 4.6f));
            yield return Gaze(set, ctx, look, new Vector3(-1.4f, 1.35f, z + 4.55f), 1.2f);
            Shoot(ctx.Cam, name + "b");
            yield return WalkTo(set, ctx, look, body, new Vector3(0.1f, 0f, z + 4.5f), new Vector3(-1.4f, 1.35f, z + 4.5f));
            yield return Gaze(set, ctx, look, new Vector3(-1.4f, 1.35f, z + 4.5f), 0.8f);
            Shoot(ctx.Cam, name + "c");
            if (bay == 3)
            {
                for (int turn = 0; turn < 3; turn++)
                {
                    yield return Gaze(set, ctx, look, new Vector3(0f, 1.6f, z - 1f), 1.6f);
                    Shoot(ctx.Cam, name + "back" + turn);
                    yield return Gaze(set, ctx, look, new Vector3(0f, 1.3f, z + 12f), 1.8f);
                }
            }
            yield return WalkTo(set, ctx, look, body, new Vector3(-0.3f, 0f, z + 6.2f), new Vector3(0.6f, 1.4f, z + 8.6f));
            yield return Gaze(set, ctx, look, new Vector3(0.6f, 1.4f, z + 8.6f), bay == 2 ? 2.6f : 0.3f);
            Shoot(ctx.Cam, name + "d");
        }
        yield return WalkTo(set, ctx, look, body, new Vector3(0f, 0f, 35f), new Vector3(0f, 1.1f, 39f));
        Shoot(ctx.Cam, "Winters_mirror_0");
        limit = Time.time + 6f;
        while (winters.Bay < 4 && winters.IsPlaying && Time.time < limit)
        {
            Step(set, ctx, look, body, new Vector3(0f, 0f, 38f), new Vector3(0f, 1.1f, 39f));
            yield return 0f;
        }
        for (int i = 1; i < 14 && winters.IsPlaying; i++)
        {
            Shoot(ctx.Cam, "Winters_mirror_" + i);
            Report.AppendLine("mirror picture " + i + ", bay " + winters.Bay);
            yield return 0.45f;
        }
        _walkOn = null;
        while (Flashback1985Director.IsRunning) yield return 0.2f;
        yield return 2f;
        Report.AppendLine("back in " + HouseMap.RoomAt(ctx.Player.position) + " at " + Time.time.ToString("0.0") + ", seen flag " + GameFlags.Has("first_memory_seen")
            + ", ambient mode " + RenderSettings.ambientMode + ", moon " + (RenderSettings.sun != null && RenderSettings.sun.enabled));
        Shoot(ctx.Cam, "Winters_z_after");
    }

    // Set while a scripted scene owns the walk: once it is false the tool leaves the player alone.
    private static System.Func<bool> _walkOn;

    private static bool MayWalk => _walkOn == null || _walkOn();

    private static IEnumerator WalkTo(Transform set, EncounterContext ctx, PlayerLook look, CharacterController body, Vector3 goal, Vector3 gaze)
    {
        float limit = Time.time + 9f;
        while (Time.time < limit && MayWalk && Step(set, ctx, look, body, goal, gaze)) yield return 0f;
    }

    // One frame of walking; false once there.
    private static bool Step(Transform set, EncounterContext ctx, PlayerLook look, CharacterController body, Vector3 goal, Vector3 gaze)
    {
        Vector3 to = set.TransformPoint(goal) - ctx.Player.position;
        to.y = 0f;
        if (to.magnitude < 0.12f) return false;
        body.Move(to.normalized * (1.6f * Time.deltaTime));
        Turn(ctx, look, set.TransformPoint(gaze));
        return true;
    }

    private static IEnumerator Gaze(Transform set, EncounterContext ctx, PlayerLook look, Vector3 at, float seconds)
    {
        for (float until = Time.time + seconds; Time.time < until && MayWalk;)
        {
            Turn(ctx, look, set.TransformPoint(at));
            yield return 0f;
        }
    }

    // An older run may have left a flag in the save: forget it for this session only.
    private static void Forget(string flag)
    {
        GameFlags.Has(flag);   // loads the save
        ((HashSet<string>)typeof(SaveSystem).GetField("_flagSet", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)).Remove(flag);
    }

    private static IEnumerator Hunts()
    {
        PlayerInputReader input = Object.FindAnyObjectByType<PlayerInputReader>();
        IntroCinematicPlayer intro = Object.FindAnyObjectByType<IntroCinematicPlayer>();
        if (intro != null && intro.IsPlaying) intro.RequestSkip();
        float limit = Time.realtimeSinceStartup + 25f;
        while (!input.GameplayEnabled && Time.realtimeSinceStartup < limit) yield return 0.2f;
        EncounterDirector director = Object.FindAnyObjectByType<EncounterDirector>();
        EncounterContext ctx = Get<EncounterContext>(director, "_ctx");
        Put(director, "_signalChanceMin", 0f);
        Put(director, "_signalChanceMax", 0f);
        // The second time the player is caught the night ends, so the list stops there.
        Forget("hunt_caught_once");
        yield return HuntOnce(director, ctx, "TestFrozen", HouseRoom.Kitchen, false);
        yield return HuntOnce(director, ctx, "TestKarakoncolos", HouseRoom.Bedroom, true);
    }

    private static IEnumerator HuntOnce(EncounterDirector director, EncounterContext ctx, string test, HouseRoom room, bool hide)
    {
        string name = test.Substring(4) + (hide ? "_hidden" : "_open");
        HuntDirector hunt = Object.FindAnyObjectByType<HuntDirector>();
        PlayerLook look = Object.FindAnyObjectByType<PlayerLook>();
        PlayerInteractor hands = Object.FindAnyObjectByType<PlayerInteractor>();
        CharacterController body = ctx.Player.GetComponent<CharacterController>();
        Put(director, "_nextAt", Time.time + 9999f);
        ctx.Flashlight.SetOn(true);
        Vector3 spot = HouseMap.Centre(room);
        HideSpot place = null;
        if (hide)
            foreach (HideSpot h in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude))
                if (HouseMap.RoomAt(h.FrontPoint) == room) { place = h; spot = h.FrontPoint; }
        body.enabled = false;
        ctx.Player.position = new Vector3(spot.x, HouseMap.FloorY(room) + 0.06f, spot.z);
        body.enabled = true;
        yield return 0.5f;
        if (place != null) place.Interact(hands);
        typeof(HuntDirector).GetMethod(test, Hidden).Invoke(hunt, null);

        float began = Time.time, nextLine = 0f, nextShot = 0f;
        int shot = 0;
        while (!HuntDirector.IsHunting && Time.time - began < 30f)
        {
            yield return 3f;   // the hunt before this one may still be coming to its end: ask again
            if (!HuntDirector.IsHunting) typeof(HuntDirector).GetMethod(test, Hidden).Invoke(hunt, null);
        }
        Report.AppendLine(name + ": started after " + (Time.time - began).ToString("0.0") + " s, hidden " + HideSpot.IsPlayerHidden);
        bool wasGrabbed = false;
        began = Time.time;
        while ((HuntDirector.IsHunting || Get<bool>(hunt, "_lockHeld")) && Time.time - began < 100f)
        {
            Transform figure = null;
            foreach (EncounterActorId id in Enum.GetValues(typeof(EncounterActorId)))
            {
                GameObject g = ctx.Actors.Get(id);
                if (g != null && g.activeInHierarchy) figure = g.transform;
            }
            bool grabbed = Get<bool>(hunt, "_catching");
            if (grabbed && !wasGrabbed) nextShot = 0f;   // the first face is the one that matters
            wasGrabbed = grabbed;
            if (figure != null)
            {
                Vector3 head = Head(figure);
                float away = Vector3.Distance(ctx.Eye, head);
                bool visible = ctx.CanSee(head, 0f, figure) || ctx.InSight(figure);
                if (!grabbed && !HideSpot.IsPlayerHidden && ctx.Clear(ctx.Eye, head, figure)) Turn(ctx, look, head);
                // He may well stop listening and leave; the picture of the grab must not depend on that.
                if (!hide && !grabbed && Time.time - began > 14f && away > 1.2f && HouseMap.RoomAt(figure.position) != HouseRoom.None)
                {
                    Vector3 step = figure.position + figure.forward * 0.95f;
                    body.enabled = false;
                    ctx.Player.position = new Vector3(step.x, figure.position.y + 0.06f, step.z);
                    body.enabled = true;
                }
                if (Time.time >= nextLine)
                {
                    Report.AppendLine("  " + (Time.time - began).ToString("0.0") + " s  " + HouseMap.RoomAt(figure.position) + "  " + away.ToString("0.0")
                        + " m" + (visible ? "  SEEN" : "") + (HideSpot.IsPlayerHidden ? "  hidden" : "") + (grabbed ? "  GRAB" : ""));
                    nextLine = Time.time + 2f;
                }
                if ((visible || grabbed || (HideSpot.IsPlayerHidden && away < 4f)) && Time.time >= nextShot && shot < 14)
                {
                    Shoot(ctx.Cam, "Hunt_" + name + "_" + (shot < 10 ? "0" : "") + shot++ + (grabbed ? "_grab" : ""));
                    nextShot = Time.time + (grabbed ? 0.16f : 2.2f);
                }
            }
            yield return 0f;
        }
        Report.AppendLine(name + ": over after " + (Time.time - began).ToString("0.0") + " s, caught flag " + GameFlags.Has("hunt_caught_once") + ", player in " + HouseMap.RoomAt(ctx.Player.position));
        if (HideSpot.IsPlayerHidden) HideSpot.ForceExit();
        yield return 2f;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || Flow.Count == 0)
        {
            EditorApplication.update -= Tick;
            Time.timeScale = 1f;
            File.WriteAllText(OutDir + "/report.txt", Report + "END\n");
            Debug.Log("[Photographer] done");
            return;
        }
        if (Time.time < _wait) return;
        try
        {
            IEnumerator top = Flow.Peek();
            if (!top.MoveNext()) Flow.Pop();
            else if (top.Current is IEnumerator nested) Flow.Push(nested);
            else if (top.Current is float seconds) _wait = Time.time + seconds;
        }
        catch (Exception e)
        {
            Report.AppendLine("EXCEPTION " + e);
            Flow.Pop();
        }
    }

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);
    private static void Put(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);

    private static IEnumerator All()
    {
        PlayerInputReader input = Object.FindAnyObjectByType<PlayerInputReader>();
        IntroCinematicPlayer intro = Object.FindAnyObjectByType<IntroCinematicPlayer>();
        if (intro != null && intro.IsPlaying) intro.RequestSkip();
        float until = Time.realtimeSinceStartup + 25f;
        while (!input.GameplayEnabled && Time.realtimeSinceStartup < until) yield return 0.2f;

        EncounterDirector director = Object.FindAnyObjectByType<EncounterDirector>();
        HuntDirector hunt = Object.FindAnyObjectByType<HuntDirector>();
        if (hunt != null) hunt.enabled = false;
        GameFlags.Set("beat_frozen_enters");   // or he would be left out of every picture
        EncounterContext ctx = Get<EncounterContext>(director, "_ctx");
        Put(director, "_signalChanceMin", 0f);
        Put(director, "_signalChanceMax", 0f);
        ctx.Flashlight.SetOn(true);

        foreach (Encounter e in director.Library)
        {
            if (e == null) continue;
            string name = e.GetType().Name;
            if (!string.IsNullOrEmpty(_only) && Array.IndexOf(_only.Split(','), name) < 0) continue;
            yield return One(director, ctx, e, name);
        }
    }

    private static IEnumerator One(EncounterDirector director, EncounterContext ctx, Encounter e, string name)
    {
        PlayerLook look = Object.FindAnyObjectByType<PlayerLook>();
        CharacterController body = ctx.Player.GetComponent<CharacterController>();
        Put(director, "_nextAt", Time.time + 9999f);

        // A place and a view that satisfy the encounter's own conditions.
        bool fits = false;
        string where = "-";
        HouseRoom[] rooms = { HouseRoom.Living, HouseRoom.Corridor, HouseRoom.Kitchen, HouseRoom.Bedroom, HouseRoom.Grandfather };
        Prepare(name, ctx, true);
        yield return 0.6f;
        foreach (HouseRoom room in rooms)
        {
            foreach (float along in new[] { 0f, 0.7f, 2f })
            {
                Vector3 spot = Vector3.Lerp(HouseMap.Centre(room), HouseMap.DoorPoint(room), along);
                if (along > 1f)   // in front of the room's hiding place
                {
                    bool any = false;
                    foreach (HideSpot h in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude))
                        if (HouseMap.RoomAt(h.FrontPoint) == room) { spot = new Vector3(h.FrontPoint.x, HouseMap.FloorY(room), h.FrontPoint.z); any = true; }
                    if (!any) continue;
                }
                body.enabled = false;
                ctx.Player.position = spot + Vector3.up * 0.06f;
                body.enabled = true;
                for (int yaw = 0; yaw < 360 && !fits; yaw += 45)
                {
                    ctx.Player.rotation = Quaternion.Euler(0f, yaw, 0f);
                    look.SetPitch(0f);
                    yield return 0f;
                    yield return 0f;
                    ctx.TriggerPoint = ctx.Player.position;
                    ctx.Trigger = e.Triggers;
                    fits = ctx.Room == room && e.CanRun(ctx);
                    if (fits) where = room + " yaw " + yaw + (along > 0f ? " by the door" : " in the middle");
                }
                if (fits) break;
            }
            if (fits) break;
        }
        if (!fits) { Report.AppendLine(name + ": no fitting place found"); Prepare(name, ctx, false); yield break; }

        Time.timeScale = 1.6f;
        float started = Time.time, shownAt = -1f, seen = 0f, nearest = 99f;
        int shot = 0;
        float nextShot = 0f;
        if (!director.Force(name)) { Report.AppendLine(name + ": could not start"); Time.timeScale = 1f; yield break; }
        string who = "-";
        float patience = IsPlayed(name) ? 45f : 26f;
        while (director.Running == e && Time.time - started < patience)
        {
            if (IsPlayed(name))
            {
                Play(name, e, ctx, look, Time.time - started, ref shot, ref nextShot);
                yield return 0f;
                continue;
            }
            Transform figure = null;
            foreach (EncounterActorId id in Enum.GetValues(typeof(EncounterActorId)))
            {
                GameObject g = ctx.Actors != null ? ctx.Actors.Get(id) : null;
                if (g != null && g.activeInHierarchy) { figure = g.transform; who = id.ToString(); }
            }
            if (figure != null)
            {
                if (shownAt < 0f)
                {
                    shownAt = Time.time;
                    if (name == "FalseCall")   // the caller stands in a doorway: go and look, as a player would
                    {
                        Vector3 look4 = figure.position + figure.forward * 2.4f;
                        body.enabled = false;
                        ctx.Player.position = new Vector3(look4.x, ctx.Player.position.y, look4.z);
                        body.enabled = true;
                    }
                }
                Vector3 head = Head(figure);
                nearest = Mathf.Min(nearest, Vector3.Distance(ctx.Eye, head));
                if (Time.time - shownAt > 0.9f && name != "MirrorCompanion") Turn(ctx, look, head);
                bool visible = ctx.CanSee(head, 0f, figure) || ctx.InSight(figure);
                if (visible) seen += Time.deltaTime;
                if ((visible && ctx.AngleTo(head) < 24f || name == "MirrorCompanion") && Time.time >= nextShot && shot < 3)
                {
                    Shoot(ctx.Cam, name + "_" + shot++);
                    nextShot = Time.time + 0.75f;
                }
            }
            yield return 0f;
        }
        bool finished = director.Running != e;
        if (shot == 0) Shoot(ctx.Cam, name + "_none");
        Report.AppendLine(name + ": " + where + ", figure " + who + ", after " + (shownAt < 0f ? "never" : (shownAt - started).ToString("0.0") + " s")
            + ", seen " + seen.ToString("0.0") + " s, nearest " + nearest.ToString("0.0") + " m, lasted " + (Time.time - started).ToString("0.0") + " s"
            + (finished ? string.Empty : " (cut)"));
        ctx.Input.SetTouchMove(Vector2.zero);
        until = Time.time + 6f;
        while (director.Running != null && Time.time < until) yield return 0.1f;
        if (director.Running != null) typeof(EncounterDirector).GetMethod("Stop", Hidden).Invoke(director, null);   // or the next one cannot start
        Time.timeScale = 1f;
        Prepare(name, ctx, false);
        ctx.Flashlight.SetOn(true);
        yield return 0.4f;
    }

    private static float until;

    // These show nobody by themselves: the player has to look away, follow or walk before anything happens.
    private static bool IsPlayed(string name) => name == "YardWatchers" || name == "DoorCrackEye" || name == "RedThread" || name == "EchoSteps";

    private static void Play(string name, Encounter e, EncounterContext ctx, PlayerLook look, float t, ref int shot, ref float nextShot)
    {
        Vector3 at = ctx.Eye + ctx.Player.forward;
        bool good = false;
        if (name == "YardWatchers")
        {
            GameObject pool = GameObject.Find("YardWatchersPool");
            Transform one = null;
            if (pool != null) foreach (Transform c in pool.transform) if (c.gameObject.activeSelf) one = c;
            if (one == null) return;
            if (t < 0.5f || shot == 0 && t < 1.5f)   // up to the glass, where the player would stand
            {
                Vector3[] spots = Get<Vector3[]>(e, "_stagePos");
                Vector3 near = spots[10], away = (spots[1] - spots[10]).normalized;
                CharacterController body = ctx.Player.GetComponent<CharacterController>();
                body.enabled = false;
                ctx.Player.position = new Vector3(near.x, HouseMap.FloorY(ctx.Room) + 0.06f, near.z) - away * 2.1f;
                body.enabled = true;
            }
            ctx.Flashlight.SetOn(shot != 1);   // once without the torch
            bool lookOut = t % 6f < 3f;   // three seconds at the glass, three into the room
            at = lookOut ? one.position + Vector3.up * 1.3f : 2f * ctx.Eye - one.position;
            at.y = lookOut ? at.y : ctx.Eye.y;
            good = lookOut && t % 6f > 2.3f;
        }
        else if (name == "DoorCrackEye")
        {
            Door door = Get<Door>(e, "_door");
            if (door == null) return;
            at = door.transform.position + door.transform.right * 0.9f + Vector3.up * 1.45f;
            ctx.Flashlight.SetOn(t > 5f);   // first as it is met in the dark, then with the torch that ends it
            good = ctx.AngleTo(at) < 12f;
        }
        else if (name == "RedThread")
        {
            LineRenderer line = Get<LineRenderer>(e, "_line");
            if (line == null || line.positionCount < 2) return;
            at = line.GetPosition(Mathf.Min(line.positionCount - 1, line.positionCount / 3));
            good = ctx.AngleTo(at) < 15f;
        }
        else
        {
            bool walk = t % 7f < 4f;
            ctx.Input.SetTouchMove(walk ? new Vector2(0f, 0.8f) : Vector2.zero);
            if (t % 7f < 0.4f) ctx.Player.Rotate(0f, 400f * Time.deltaTime, 0f);   // turn round at the end of the corridor
            AudioSource steps = Get<AudioSource>(e, "_stepSource");
            if (steps != null && steps.isPlaying && Time.time >= nextShot)
            {
                Report.AppendLine("  " + t.ToString("0.0") + " s  " + (walk ? "walking" : "standing") + "  heard " + (steps.clip != null ? steps.clip.name : "one shot")
                    + " " + Vector3.Distance(ctx.Eye, steps.transform.position).ToString("0.0") + " m away, " + ctx.AngleTo(steps.transform.position).ToString("0") + " degrees off");
                nextShot = Time.time + 0.5f;
            }
            return;
        }
        Turn(ctx, look, at);
        if (!good || Time.time < nextShot || shot >= 5) return;
        Shoot(ctx.Cam, name + "_" + shot++);
        nextShot = Time.time + (name == "YardWatchers" ? 3f : 1.6f);
    }

    private static void Prepare(string name, EncounterContext ctx, bool on)
    {
        if (name == "MirrorCompanion")
        {
            if (on) GameFlags.Set(HandMirror.OwnedFlag);
            Put(ctx.Input, "_touchMirror", on);
        }
        if (name == "EchoSteps") ctx.Input.SetTouchMove(on ? new Vector2(0f, 0.8f) : Vector2.zero);   // it only follows somebody who walks
        if (name == "DoorShutBehind" && on)
            foreach (Door d in ctx.Doors) if (d != null && !d.IsLocked) d.SetOpen(true);
    }

    private static Vector3 Head(Transform figure)
    {
        MonsterPresence presence = figure.GetComponentInChildren<MonsterPresence>(true);
        if (presence != null && presence.Skull != null) return presence.Skull.position;
        Animator animator = figure.GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman) return animator.GetBoneTransform(HumanBodyBones.Head).position;
        foreach (Transform t in figure.GetComponentsInChildren<Transform>(true))
            if (t.name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0) return t.position;
        return figure.position + Vector3.up * 1.1f;
    }

    private static void Turn(EncounterContext ctx, PlayerLook look, Vector3 target)
    {
        Vector3 to = target - ctx.Eye;
        Quaternion want = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
        ctx.Player.rotation = Quaternion.RotateTowards(ctx.Player.rotation, want, 200f * Time.deltaTime);
        float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        look.SetPitch(Mathf.MoveTowards(Get<float>(look, "_pitch"), pitch, 120f * Time.deltaTime));
    }

    private static void Shoot(Camera cam, string file)
    {
        RenderTexture rt = RenderTexture.GetTemporary(960, 540, 24), old = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = old;
        RenderTexture active = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D t = new Texture2D(960, 540, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
        RenderTexture.active = active;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(OutDir + "/" + file + ".png", t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }
}
