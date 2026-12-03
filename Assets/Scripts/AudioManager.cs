using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WildCardStudio;

/// Plays configured sound effects in response to gameplay and UI events.
[DisallowMultipleComponent]
public sealed class AudioManager : MonoBehaviour
{
    public enum Cue
    {
        CardDrawn,
        CardDiscarded,
        CardPlaced,
        PlayerScoreIncreased,
        PlayerScoreDecreased,
        EnemyScoreIncreased,
        EnemyScoreDecreased,
        Click,
        ButtonClick
    }

    [Serializable]
    private sealed class CueSettings
    {
        [SerializeField] private AudioClip clip;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [SerializeField, Range(0.1f, 3f)] private float pitch = 1f;
        [SerializeField, Range(0f, 1f)] private float pitchVariation;
        [SerializeField, Range(-1f, 1f)] private float panStereo;

        public AudioClip Clip => clip;
        public float Volume => volume;
        public float Pitch => pitch;
        public float PitchVariation => pitchVariation;
        public float PanStereo => panStereo;
    }

    public static event Action<Cue> CueRequested;

    [Header("Global Audio")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
    [SerializeField, Min(1)] private int playbackSourceCount = 8;
    [SerializeField] private AudioMixerGroup outputMixerGroup;

    [Header("Card Actions")]
    [SerializeField] private CueSettings cardDrawn = new CueSettings();
    [SerializeField] private CueSettings cardDiscarded = new CueSettings();
    [SerializeField] private CueSettings cardPlaced = new CueSettings();

    [Header("Score Changes")]
    [SerializeField] private CueSettings playerScoreIncreased = new CueSettings();
    [SerializeField] private CueSettings playerScoreDecreased = new CueSettings();
    [SerializeField] private CueSettings enemyScoreIncreased = new CueSettings();
    [SerializeField] private CueSettings enemyScoreDecreased = new CueSettings();

    [Header("UI")]
    [SerializeField] private CueSettings click = new CueSettings();
    [SerializeField] private CueSettings buttonClick = new CueSettings();

    private readonly List<AudioSource> playbackSources = new List<AudioSource>();
    private readonly HashSet<Button> hookedButtons = new HashSet<Button>();
    private GameController gameController;
    private EventDispatcher eventDispatcher;
    private int nextPlaybackSourceIndex;
    private bool hasStarted;

    /// Requests a sound effect through the audio event channel.
    public static void RequestCue(Cue cue)
    {
        CueRequested?.Invoke(cue);
    }

    private void Awake()
    {
        for (int i = 0; i < Mathf.Max(1, playbackSourceCount); i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = outputMixerGroup;
            playbackSources.Add(source);
        }
    }

    private void OnEnable()
    {
        CueRequested += PlayCue;
        if (hasStarted)
        {
            RegisterListeners();
        }
    }

    private void Start()
    {
        hasStarted = true;
        RegisterListeners();
    }

    private void OnDisable()
    {
        CueRequested -= PlayCue;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        foreach (Button button in hookedButtons)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(OnButtonClicked);
            }
        }

        hookedButtons.Clear();

        if (eventDispatcher != null)
        {
            eventDispatcher.Unsubscribe<CardDrawnEvent>(OnCardDrawn);
            eventDispatcher.Unsubscribe<CardDiscardedEvent>(OnCardDiscarded);
            eventDispatcher.Unsubscribe<ComboCreatedEvent>(OnComboCreated);
            eventDispatcher.Unsubscribe<ComboModifiedEvent>(OnComboModified);
            eventDispatcher = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SubscribeToGameEvents();
        HookButtons();
    }

    private void RegisterListeners()
    {
        SubscribeToGameEvents();
        SceneManager.sceneLoaded += OnSceneLoaded;
        HookButtons();
    }

    private void SubscribeToGameEvents()
    {
        if (eventDispatcher != null)
        {
            return;
        }

        gameController = FindFirstObjectByType<GameController>();
        if (gameController == null || gameController.Events == null)
        {
            return;
        }

        eventDispatcher = gameController.Events;
        eventDispatcher.Subscribe<CardDrawnEvent>(OnCardDrawn);
        eventDispatcher.Subscribe<CardDiscardedEvent>(OnCardDiscarded);
        eventDispatcher.Subscribe<ComboCreatedEvent>(OnComboCreated);
        eventDispatcher.Subscribe<ComboModifiedEvent>(OnComboModified);
    }

    private void HookButtons()
    {
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Button button in buttons)
        {
            if (button != null && hookedButtons.Add(button))
            {
                button.onClick.AddListener(OnButtonClicked);
            }
        }
    }

    private void OnButtonClicked()
    {
        RequestCue(Cue.ButtonClick);
    }

    private void OnCardDrawn(CardDrawnEvent cardEvent)
    {
        if (cardEvent != null && cardEvent.Player != null && !cardEvent.Player.IsHuman)
        {
            RequestCue(Cue.CardDrawn);
        }
    }

    private void OnCardDiscarded(CardDiscardedEvent cardEvent)
    {
        if (cardEvent != null && cardEvent.Player != null && !cardEvent.Player.IsHuman)
        {
            RequestCue(Cue.CardDiscarded);
        }
    }

    private void OnComboCreated(ComboCreatedEvent comboEvent)
    {
        if (comboEvent != null && comboEvent.Player != null && !comboEvent.Player.IsHuman)
        {
            RequestCue(Cue.CardPlaced);
        }
    }

    private void OnComboModified(ComboModifiedEvent comboEvent)
    {
        if (comboEvent != null && comboEvent.Player != null && !comboEvent.Player.IsHuman)
        {
            RequestCue(Cue.CardPlaced);
        }
    }

    private void PlayCue(Cue cue)
    {
        CueSettings settings = GetCueSettings(cue);
        if (settings == null || settings.Clip == null || playbackSources.Count == 0)
        {
            return;
        }

        AudioSource source = playbackSources[nextPlaybackSourceIndex];
        nextPlaybackSourceIndex = (nextPlaybackSourceIndex + 1) % playbackSources.Count;
        source.Stop();
        source.clip = settings.Clip;
        source.volume = masterVolume * settings.Volume;
        source.pitch = Mathf.Clamp(
            settings.Pitch + UnityEngine.Random.Range(-settings.PitchVariation, settings.PitchVariation),
            0.1f,
            3f);
        source.panStereo = settings.PanStereo;
        source.outputAudioMixerGroup = outputMixerGroup;
        source.Play();
    }

    private CueSettings GetCueSettings(Cue cue)
    {
        switch (cue)
        {
            case Cue.CardDrawn:
                return cardDrawn;
            case Cue.CardDiscarded:
                return cardDiscarded;
            case Cue.CardPlaced:
                return cardPlaced;
            case Cue.PlayerScoreIncreased:
                return playerScoreIncreased;
            case Cue.PlayerScoreDecreased:
                return playerScoreDecreased;
            case Cue.EnemyScoreIncreased:
                return enemyScoreIncreased;
            case Cue.EnemyScoreDecreased:
                return enemyScoreDecreased;
            case Cue.Click:
                return click;
            case Cue.ButtonClick:
                return buttonClick;
            default:
                return null;
        }
    }
}
