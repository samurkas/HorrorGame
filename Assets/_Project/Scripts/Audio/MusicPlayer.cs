using System.Collections;
using System.Threading.Tasks;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// Plays the pieces of <see cref="MusicScore"/>: the theme of the main menu and a short cue under the ending cards.
/// The night has no music on purpose; silence is what the player listens to there. Creates itself when asked and
/// outlives scene loads, so that an ending rings out over the menu before the theme returns.
/// </summary>
[NoAutoStaticsCleanup]
public class MusicPlayer : MonoBehaviour
{
    private const float MenuLevel = 0.55f;
    private const float EndingLevel = 0.75f;
    private const float MenuDelay = 1.5f;
    private const float MenuFadeIn = 4f;

    private static MusicPlayer _instance;

    private AudioSource _source;
    private AudioClip _clip;
    private float _level;
    private float _gain;          // 0..1, the fade
    private float _target;
    private float _fadeSeconds = 1f;
    private bool _endingPlays;
    private int _request;         // only the newest request may start playing

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => _instance = null;

    private static MusicPlayer Instance
    {
        get
        {
            if (_instance != null) return _instance;
            GameObject go = new GameObject("MusicPlayer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MusicPlayer>();
            return _instance;
        }
    }

    /// <summary>The menu theme, after whatever is left of an ending's cue.</summary>
    public static void PlayMenu() => Instance.Request(MusicScore.Piece.Menu);

    /// <summary>The cue under an ending card. A final ending is answered or left open; anything else is a fall.</summary>
    public static void PlayEnding(string titleKey, bool final) => Instance.Request(PieceFor(titleKey, final));

    /// <summary>Lets the music sink, for example when a game is started from the menu.</summary>
    public static void FadeOut(float seconds)
    {
        if (_instance == null) return;
        _instance._request++;
        _instance.FadeTo(0f, seconds);
    }

    public static MusicScore.Piece PieceFor(string titleKey, bool final)
    {
        if (!final) return MusicScore.Piece.Fall;
        bool released = titleKey != null
            && (titleKey.Contains(".kara.") || titleKey.Contains(".brother.") || titleKey.Contains(".good"));
        return released ? MusicScore.Piece.Release : MusicScore.Piece.Unresolved;
    }

    private void Awake()
    {
        _source = gameObject.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;
        _source.priority = 0;
        _source.volume = 0f;
    }

    private void OnDestroy()
    {
        if (_clip != null) Destroy(_clip);
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        _gain = Mathf.MoveTowards(_gain, _target, Time.unscaledDeltaTime / Mathf.Max(0.05f, _fadeSeconds));
        _source.volume = _gain * _level * AudioRouting.GetBusVolume(AudioRouting.Bus.Music);
        if (_gain <= 0f && _target <= 0f && _source.isPlaying) _source.Stop();
        if (_endingPlays && !_source.isPlaying && !AudioListener.pause) _endingPlays = false;
    }

    private void FadeTo(float gain, float seconds)
    {
        _target = gain;
        _fadeSeconds = seconds;
    }

    private void Request(MusicScore.Piece piece)
    {
        _request++;
        StartCoroutine(Run(piece, _request));
    }

    private IEnumerator Run(MusicScore.Piece piece, int request)
    {
        bool menu = piece == MusicScore.Piece.Menu;
        // Composed while the picture fades in; on the main thread this would be a hitch of about a second.
        Task<float[]> work = Task.Run(() => MusicScore.Render(piece));
        if (menu)
        {
            for (float t = 0f; t < MenuDelay; t += Time.unscaledDeltaTime) yield return null;
            while (_endingPlays && request == _request) yield return null;
        }
        else if (_source.isPlaying) FadeTo(0f, 0.3f);

        while (!work.IsCompleted) yield return null;
        if (work.IsFaulted) { Debug.LogWarning("[Music] " + work.Exception); yield break; }
        if (request != _request) yield break;

        float[] samples = work.Result;
        _source.Stop();
        if (_clip != null) Destroy(_clip);
        _clip = AudioClip.Create("Music_" + piece, samples.Length / 2, 2, MusicScore.Rate, false);
        _clip.SetData(samples, 0);
        _source.clip = _clip;
        _source.loop = MusicScore.Loops(piece);
        _level = menu ? MenuLevel : EndingLevel;
        _endingPlays = !menu;
        _gain = 0f;
        FadeTo(1f, menu ? MenuFadeIn : 0.1f);   // the short pieces carry their own fades
        _source.Play();
    }
}
