using System.Collections;
using UnityEngine;

/// <summary>
/// Karakoncolos hangs inverted on the corridor ceiling and scrabbles rapidly above or ahead of the player
/// with claws raking the wood overhead before vanishing into the dark end of the hall.
/// </summary>
public class CeilingCrawler : Encounter
{
    private const string FlickerKey = "enc_ceiling_crawler";
    private const string FearKey = "enc_ceiling_crawler";
    private const float BodyLength = 2.35f;    // world metres from the feet (root) to the head, lying along the run
    private const float WestWallX = 0.25f;    // plan metres, just inside the corridor's end walls
    private const float EastWallX = 11.75f;

    [Header("Audio")]
    [SerializeField] private AudioClip _atticCombDrag;
    [SerializeField] private AudioClip _heavyThudAbove;
    [SerializeField] private AudioClip _monsterPassWhoosh;
    [SerializeField] private AudioClip _houseCreak;

    private Transform _figure;
    private GameObject _audioMover;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.Timer;

    public override EncounterWeight Weight => EncounterWeight.Strike;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(2, 4, 2, 165f, 0.9f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx.Room != HouseRoom.Corridor) return false;
        if (ctx.Actors == null || !ctx.Actors.MayAppear(EncounterActorId.Karakoncolos)) return false;
        return TryBuildPath(ctx, out _, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx.Actors == null || !ctx.Actors.MayAppear(EncounterActorId.Karakoncolos)) yield break;
        if (!TryBuildPath(ctx, out Vector3 startPos, out Vector3 endPos)) yield break;

        Vector3 travelDir = endPos - startPos;
        travelDir.y = 0f;
        float distance = travelDir.magnitude;
        if (distance < 1.5f) yield break;
        travelDir /= distance;

        // Re-verify the whole body's place is unseen right before showing the figure.
        if (IsBodyVisible(ctx, startPos, travelDir)) yield break;

        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(4.0f);

        // Short ominous delay and wood thump on the ceiling before the dash begins.
        float preDelay = Random.Range(0.18f, 0.45f);
        Sound(_heavyThudAbove != null ? _heavyThudAbove : ProceduralAudio.Thump(), startPos, 0.72f, 1.2f, 20f);
        for (float t = 0f; t < preDelay; t += Time.deltaTime) yield return null;

        if (IsBodyVisible(ctx, startPos, travelDir)) yield break;

        _figure = ctx.Actors.Show(EncounterActorId.Karakoncolos, startPos, travelDir);
        if (_figure == null) yield break;

        // Hang upside down against the ceiling: local +Z (belly/limbs/face) pressed upward, +Y (body) leading along travelDir.
        Quaternion ceilingRot = Quaternion.LookRotation(Vector3.up, travelDir);
        _figure.SetPositionAndRotation(startPos, ceilingRot);
        ctx.Actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 2.6f);

        // Moving 3D source riding with the creature for claws scraping across the corridor ceiling.
        _audioMover = new GameObject("CeilingCrawlerAudio");
        _audioMover.transform.position = startPos;
        AudioSource src = _audioMover.AddComponent<AudioSource>();
        src.spatialBlend = 1f;
        src.minDistance = 1.0f;
        src.maxDistance = 18f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        AudioRouting.Route(src, AudioRouting.Bus.Sfx);

        AudioClip clawClip = _atticCombDrag != null ? _atticCombDrag : ProceduralAudio.Scratch();
        if (clawClip != null)
        {
            src.pitch = Random.Range(1.08f, 1.22f);
            src.PlayOneShot(clawClip, 0.92f);
        }
        if (_monsterPassWhoosh != null) src.PlayOneShot(_monsterPassWhoosh, 0.85f);

        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0.72f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.7f);
        if (ctx.Tension != null) ctx.Tension.AddFright(0.58f);

        float speed = Random.Range(6.2f, 8.2f);
        float duration = Mathf.Clamp(distance / speed, 0.85f, 2.4f);
        float elapsed = 0f;
        float nextClawAt = 0.22f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            Vector3 p = Vector3.Lerp(startPos, endPos, u);
            // Subtle rapid scuttling sway across the planks.
            float scuttle = Mathf.Sin(elapsed * 32f) * 0.05f;
            Vector3 side = Vector3.Cross(Vector3.up, travelDir);
            p += side * scuttle;

            _figure.SetPositionAndRotation(p, ceilingRot);
            if (_audioMover != null) _audioMover.transform.position = p;

            if (elapsed >= nextClawAt)
            {
                nextClawAt += Random.Range(0.20f, 0.34f);
                AudioClip stepClip = _houseCreak != null ? _houseCreak : ProceduralAudio.Creak();
                Sound(stepClip, p, 0.65f, 1.0f, 16f);
            }
            yield return null;
        }

        // At the far end it holds still; it only goes unwatched, or inside a light dip.
        ctx.Actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 0f);
        yield return ctx.VanishUnseen(
            () => _figure != null && IsBodyVisible(ctx, _figure.position, travelDir, _figure),
            () => HideFigure(ctx), 0.6f);

        // Let the tail of the scrape fade before clearing flicker and destroying the mover.
        for (float t = 0f; t < 0.35f; t += Time.deltaTime) yield return null;
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        if (_audioMover != null)
        {
            Destroy(_audioMover);
            _audioMover = null;
        }

        if (ctx != null)
        {
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
            HideFigure(ctx);
        }
        _figure = null;
    }

    private void HideFigure(EncounterContext ctx)
    {
        if (ctx.Actors != null && _figure != null)
        {
            ctx.Actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 1f);
            ctx.Actors.Hide(EncounterActorId.Karakoncolos);
        }
        _figure = null;
    }

    // Feet, middle and head of the body that stretches from the root along the run.
    private static bool IsBodyVisible(EncounterContext ctx, Vector3 root, Vector3 dir, Transform ignore = null) =>
        ctx.CanSee(root, 0f, ignore) || ctx.CanSee(root + dir * (BodyLength * 0.5f), 0f, ignore)
        || ctx.CanSee(root + dir * BodyLength, 0f, ignore);

    private static bool TryBuildPath(EncounterContext ctx, out Vector3 startWorld, out Vector3 endWorld)
    {
        startWorld = Vector3.zero;
        endWorld = Vector3.zero;

        float ceilingY = HouseMap.CeilingY(HouseRoom.Corridor) - 0.38f;
        float zA = Random.Range(5.55f, 6.45f);
        float zB = Random.Range(5.55f, 6.45f);
        float body = BodyLength / (HouseMap.ToWorld(Vector3.right) - HouseMap.ToWorld(Vector3.zero)).magnitude; // plan metres

        // Randomize which corridor end we test first, choosing one the player cannot currently see.
        // The feet start against one end wall; the run stops where the leading head reaches the other.
        bool eastFirst = Random.value < 0.5f;
        for (int i = 0; i < 2; i++)
        {
            bool eastward = eastFirst == (i == 0);
            Vector3 a = CeilingPoint(eastward ? WestWallX : EastWallX, zA, ceilingY);
            Vector3 b = CeilingPoint(eastward ? EastWallX - body : WestWallX + body, zB, ceilingY);
            if (Vector3.Distance(ctx.Player.position, a) <= 1.8f || IsBodyVisible(ctx, a, (b - a).normalized)) continue;
            startWorld = a;
            endWorld = b;
            return true;
        }

        // Fallback: start behind the player along the corridor axis if within corridor bounds.
        float travel = ctx.LookFlat.x >= 0f ? 1f : -1f;
        float min = travel > 0f ? WestWallX : WestWallX + body;
        float max = travel > 0f ? EastWallX - body : EastWallX;
        float playerX = HouseMap.ToPlan(ctx.Player.position).x;
        float startX = Mathf.Clamp(playerX - travel * 3.2f, min, max);
        float endX = Mathf.Clamp(playerX + travel * 5.2f, min, max);
        if ((endX - startX) * travel < 3.0f) return false;

        Vector3 candStart = CeilingPoint(startX, zA, ceilingY);
        Vector3 candEnd = CeilingPoint(endX, zB, ceilingY);

        if (IsBodyVisible(ctx, candStart, (candEnd - candStart).normalized)) return false;
        startWorld = candStart;
        endWorld = candEnd;
        return true;
    }

    private static Vector3 CeilingPoint(float planX, float planZ, float worldY)
    {
        Vector3 p = HouseMap.ToWorld(new Vector3(planX, 0f, planZ));
        p.y = worldY;
        return p;
    }
}
