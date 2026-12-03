using System.Collections;
using UnityEngine;
using WildCardStudio;

public sealed class DialogueManager : MonoBehaviour
{
    [SerializeField] private DialogueSystem dialogueSystem;
    [SerializeField] private GameController gameController;
    [SerializeField] private string enemyName = "fishhead";
    [SerializeField] private bool playIntroOnMatchStart = true;
    [SerializeField] private bool playWinDialogue = true;
    [SerializeField] private bool playLoseDialogue = true;
    [Header("Testing")]
    [Tooltip("Play the intro at startup without waiting for the match-start event.")]
    [SerializeField] private bool playIntroImmediatelyForTesting;

    private EventDispatcher subscribedEvents;
    private bool introQueued;
    private bool matchHasEnded;

    private void Start()
    {
        if (dialogueSystem == null)
        {
            dialogueSystem = GetComponent<DialogueSystem>();
        }

        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (dialogueSystem == null)
        {
            Debug.LogError("Cannot manage enemy dialogue: no DialogueSystem is assigned or attached.", this);
            return;
        }

        Debug.Log(
            $"[DialogueManager] Ready for '{enemyName}' dialogue. Immediate test: {playIntroImmediatelyForTesting}.",
            this);

        if (playIntroImmediatelyForTesting)
        {
            QueueIntroDialogue(force: true);
        }

        if (gameController == null || gameController.Events == null)
        {
            if (playIntroImmediatelyForTesting)
            {
                Debug.LogWarning("Match events are unavailable; only the immediate intro test will run.", this);
                return;
            }

            Debug.LogError("Cannot manage enemy dialogue: no initialized GameController exists.", this);
            return;
        }

        subscribedEvents = gameController.Events;
        subscribedEvents.Subscribe<MatchStartedEvent>(OnMatchStarted);
        subscribedEvents.Subscribe<MatchEndedEvent>(OnMatchEnded);

        if (!playIntroImmediatelyForTesting && !gameController.MatchEnded && gameController.Players.Count > 0)
        {
            QueueIntroDialogue();
        }
    }

    private void OnDestroy()
    {
        if (subscribedEvents == null)
        {
            return;
        }

        subscribedEvents.Unsubscribe<MatchStartedEvent>(OnMatchStarted);
        subscribedEvents.Unsubscribe<MatchEndedEvent>(OnMatchEnded);
    }

    private void OnMatchStarted(MatchStartedEvent matchEvent)
    {
        if (matchEvent == null)
        {
            Debug.LogWarning("[DialogueManager] Received an empty match-start event.", this);
            return;
        }

        Debug.Log($"[DialogueManager] Match started with {matchEvent.Players.Count} player(s).", this);
        QueueIntroDialogue();
    }

    private void OnMatchEnded(MatchEndedEvent matchEvent)
    {
        matchHasEnded = true;
        if (matchEvent == null)
        {
            Debug.LogWarning("[DialogueManager] Received an empty match-end event.", this);
            return;
        }

        if (matchEvent.Winner == null)
        {
            Debug.LogWarning("[DialogueManager] Match ended without a winner; no outcome dialogue will play.", this);
            return;
        }

        bool enemyWon = !matchEvent.Winner.IsHuman;
        if (enemyWon ? !playWinDialogue : !playLoseDialogue)
        {
            Debug.Log(
                $"[DialogueManager] {(enemyWon ? "Win" : "Lose")} dialogue is disabled; skipping outcome dialogue.",
                this);
            return;
        }

        Debug.Log(
            $"[DialogueManager] Playing {(enemyWon ? "win" : "lose")} dialogue for '{enemyName}'.",
            this);
        dialogueSystem.SetCurrentEnemy(enemyName);
        dialogueSystem.ShowDialoguePanel();
        if (enemyWon)
        {
            dialogueSystem.ShowWinDialogue();
        }
        else
        {
            dialogueSystem.ShowLoseDialogue();
        }
    }

    private void QueueIntroDialogue(bool force = false)
    {
        if (!playIntroOnMatchStart && !force)
        {
            Debug.Log("[DialogueManager] Intro dialogue is disabled; skipping.", this);
            return;
        }

        if (introQueued)
        {
            Debug.Log("[DialogueManager] Intro dialogue is already queued; skipping duplicate trigger.", this);
            return;
        }

        if (matchHasEnded)
        {
            Debug.Log("[DialogueManager] Match has ended; intro dialogue will not be queued.", this);
            return;
        }

        introQueued = true;
        Debug.Log("[DialogueManager] Intro dialogue queued.", this);
        StartCoroutine(ShowIntroAfterInitialization());
    }

    private IEnumerator ShowIntroAfterInitialization()
    {
        yield return null;
        if (matchHasEnded)
        {
            Debug.Log("[DialogueManager] Intro dialogue canceled because the match ended.", this);
            yield break;
        }

        Debug.Log($"[DialogueManager] Playing intro dialogue for '{enemyName}'.", this);
        dialogueSystem.SetCurrentEnemy(enemyName);
        dialogueSystem.ShowDialoguePanel();
        dialogueSystem.ShowIntroDialogue();
    }
}
