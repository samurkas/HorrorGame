using System.Collections;
using UnityEngine;

/// <summary>
/// Interactive snowy exterior well (Yard_Well):
/// Leaning over the dark frozen shaft triggers an eerie cavern echo of the player's own breath.
/// The first time (per act snapshot) two pale sunken eyes flash up from the bottom, matching the case
/// file entry it unlocks; later looks only bring back the echo, so the scare is not cheapened by repeats.
/// </summary>
public class WellInteractable : MonoBehaviour, IInteractable
{
    private const string EyesSeenFlag = "well_eyes_seen";

    [SerializeField] private AudioClip _echoClip;
    [SerializeField] private AudioClip _stingClip;

    private bool _busy;
    private GameObject _wellEyes;
    private Material _eyeMat;
    private HandsRig _activeHands;

    private void Start()
    {
        // Create two faint pale eyes staring straight up from the dark water surface of the frozen well shaft
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh == null) return;

        _wellEyes = new GameObject("WellEyes");
        _wellEyes.transform.SetParent(transform, false);
        _wellEyes.transform.localPosition = new Vector3(0f, 0.535f, 0f);
        _eyeMat = new Material(sh);
        _eyeMat.SetColor("_BaseColor", new Color(0.80f, 0.92f, 1.0f, 1f) * 1.5f);
        foreach (float x in new[] { -0.065f, 0.065f })
        {
            GameObject e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(e.GetComponent<Collider>());
            e.transform.SetParent(_wellEyes.transform, false);
            e.transform.localPosition = new Vector3(x, 0f, 0f);
            e.transform.localScale = new Vector3(0.036f, 0.036f, 0.036f);
            e.GetComponent<MeshRenderer>().sharedMaterial = _eyeMat;
        }
        _wellEyes.SetActive(false);
    }

    private void OnDisable()
    {
        if (_wellEyes != null) _wellEyes.SetActive(false);
        if (_activeHands != null) { _activeHands.SetFearSource("well_eyes", 0f); _activeHands = null; }
        _busy = false;
    }

    private void OnDestroy()
    {
        if (_eyeMat != null) Destroy(_eyeMat);
    }

    public string GetPrompt() => _busy ? string.Empty : "#ui.well_inspect";

    public void Interact(PlayerInteractor interactor)
    {
        if (_busy) return;
        StartCoroutine(InspectRoutine());
    }

    private IEnumerator InspectRoutine()
    {
        _busy = true;
        GameFlags.Set("inspected_well_shaft");
        HudMessages hud = FindAnyObjectByType<HudMessages>();
        TensionDirector td = FindAnyObjectByType<TensionDirector>();
        HandsRig hands = FindAnyObjectByType<HandsRig>();
        _activeHands = hands;
        ColdSystem cold = FindAnyObjectByType<ColdSystem>();

        bool firstLook = !GameFlags.Has(EyesSeenFlag);
        if (_echoClip != null) AudioRouting.PlayOneShotAt(_echoClip, transform.position + Vector3.up * 0.8f, AudioRouting.Bus.Sfx, 0.92f);
        if (hud != null) hud.ShowSystemMessage("#sys.well_echo", 4.6f, true);
        if (td != null) td.AddFright(firstLook ? 0.32f : 0.12f);

        if (!firstLook)
        {
            yield return new WaitForSeconds(2.5f);
            _activeHands = null;
            _busy = false;
            yield break;
        }

        yield return new WaitForSeconds(1.25f);

        // Chilling flash of two pale eyes staring up from the bottom of the frozen well!
        GameFlags.Set(EyesSeenFlag);
        if (_wellEyes != null) _wellEyes.SetActive(true);
        if (_stingClip != null) AudioRouting.PlayOneShotAt(_stingClip, transform.position + Vector3.up * 0.6f, AudioRouting.Bus.Sfx, 0.72f);
        if (hands != null) hands.SetFearSource("well_eyes", 0.75f);
        if (cold != null) cold.ApplyColdShock(0.05f, 0f);
        if (hud != null) hud.ShowSystemMessage("#sys.well_eyes", 3.8f, true);

        yield return new WaitForSeconds(0.75f);
        if (_wellEyes != null) _wellEyes.SetActive(false);
        if (hands != null) hands.SetFearSource("well_eyes", 0f);
        _activeHands = null;

        yield return new WaitForSeconds(1.8f);
        _busy = false;
    }
}
