using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using LifeAfter;
using WildCardStudio;

/// Handles pointer hover and mouse input for drawing from the draw pile.
public class DrawManager : MonoBehaviour
{
    [SerializeField] private GameObject drawObject;
    [SerializeField, Min(0)] private int cardsToDraw = 1;
    [SerializeField] private DeckManager deckManager;
    [SerializeField, Tooltip("Live view of the cards currently in the shared draw pile.")]
    private List<Card> drawPileCards = new List<Card>();
    [SerializeField] private HandManager handManager;
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private GameController gameController;
    [SerializeField, Min(0f)] private float hoverHeight = 0.2f;
    [SerializeField, Min(0f)] private float hoverMoveSpeed = 10f;

    [Header("Pile Height")]
    [SerializeField, Tooltip("When enabled, use the configured local Y endpoints instead of the pile's starting position.")]
    private bool useCustomPileHeightPositions;
    [SerializeField, Tooltip("Local Y position of the pile when its height is at the bottom.")]
    private float pileBottomLocalY;
    [SerializeField, Tooltip("Highest local Y position the pile can reach.")]
    private float pileHighestLocalY = 0.5f;
    [SerializeField, Min(0f), Tooltip("Local Y distance added for each card in the draw pile.")]
    private float pileHeightPerCard = 0.01f;

    private Vector3 drawObjectOriginalLocalPosition;
    private Camera mainCamera;

    /// Saves the draw object's resting position.
    private void Awake()
    {
        if (drawObject != null)
        {
            drawObjectOriginalLocalPosition = drawObject.transform.localPosition;
        }
    }

    /// Resolves scene references used for input and turn validation.
    private void Start()
    {
        mainCamera = Camera.main;
        if (deckManager == null)
        {
            deckManager = FindFirstObjectByType<DeckManager>();
        }

        if (handManager == null)
        {
            handManager = FindFirstObjectByType<HandManager>();
        }

        if (scoreManager == null)
        {
            scoreManager = FindFirstObjectByType<ScoreManager>();
        }

        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }
    }

    /// Keeps the Inspector list synchronized with the shared draw pile.
    private void RefreshDrawPileInspector()
    {
        if (deckManager == null)
        {
            deckManager = FindFirstObjectByType<DeckManager>();
        }

        if (deckManager == null)
        {
            return;
        }

        IReadOnlyList<Card> currentDrawPile = deckManager.DrawPile;
        if (drawPileCards.Count == currentDrawPile.Count)
        {
            bool isUpToDate = true;
            for (int i = 0; i < drawPileCards.Count; i++)
            {
                if (drawPileCards[i] != currentDrawPile[i])
                {
                    isUpToDate = false;
                    break;
                }
            }

            if (isUpToDate)
            {
                return;
            }
        }

        drawPileCards.Clear();
        drawPileCards.AddRange(currentDrawPile);
    }

    /// Updates hover feedback and executes a draw click when the turn permits it.
    private void Update()
    {
        RefreshDrawPileInspector();

        bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool interactionBlocked = IsCardInteractionActive();
        bool pointerOverDrawObject = !interactionBlocked && !pointerOverUI && IsPointerOverDrawObject();
        bool canDrawFromDrawPile = gameController != null && gameController.CanPlayerDrawFromDrawPile;
        bool isHoveringDrawObject = pointerOverDrawObject && canDrawFromDrawPile;
        int drawPileCount = deckManager != null ? deckManager.DrawPile.Count : drawPileCards.Count;
        UpdatePilePosition(
            drawObject != null ? drawObject.transform : null,
            drawObjectOriginalLocalPosition,
            drawPileCount,
            useCustomPileHeightPositions,
            pileBottomLocalY,
            pileHighestLocalY,
            pileHeightPerCard,
            isHoveringDrawObject,
            hoverHeight,
            hoverMoveSpeed);

        if (!Input.GetMouseButtonDown(0) || interactionBlocked || pointerOverUI)
        {
            return;
        }

        if (pointerOverDrawObject && !canDrawFromDrawPile)
        {
            Debug.LogWarning("The configured draw rule does not allow drawing from the draw pile.", this);
            return;
        }

        if (drawObject == null)
        {
            Debug.LogError("Cannot draw cards: assign a Draw Object in the DrawManager.", this);
            return;
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera == null)
        {
            Debug.LogError("Cannot draw cards: no Main Camera exists in the scene.", this);
            return;
        }

        if (!isHoveringDrawObject)
        {
            return;
        }

        DrawCards();
    }

    /// Checks whether card interaction is blocked by phase or active UI state.
    private bool IsCardInteractionActive()
    {
        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (gameController == null || gameController.CurrentPhase != TurnPhase.Draw)
        {
            return true;
        }

        if (handManager == null)
        {
            handManager = FindFirstObjectByType<HandManager>();
        }

        if (handManager != null && handManager.IsHandDown)
        {
            return true;
        }

        if (CardMovement.IsAnyCardBeingDragged)
        {
            return true;
        }

        if (scoreManager == null)
        {
            scoreManager = FindFirstObjectByType<ScoreManager>();
        }

        if (scoreManager == null || scoreManager.cardsInPlay == null)
        {
            return false;
        }

        foreach (GameObject card in scoreManager.cardsInPlay)
        {
            if (card != null)
            {
                return true;
            }
        }

        return false;
    }

    /// Returns whether the pointer ray intersects the assigned draw object.
    private bool IsPointerOverDrawObject()
    {
        if (drawObject == null)
        {
            return false;
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera == null)
        {
            return false;
        }

        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        return Physics.Raycast(ray, out RaycastHit hit)
            && (hit.transform == drawObject.transform || hit.transform.IsChildOf(drawObject.transform));
    }

    /// Sets pile height from its card count and applies hover feedback.
    private static void UpdatePilePosition(
        Transform pile,
        Vector3 originalLocalPosition,
        int cardCount,
        bool useCustomHeightPositions,
        float bottomLocalY,
        float highestLocalY,
        float heightPerCard,
        bool isHovering,
        float hoverHeight,
        float moveSpeed)
    {
        if (pile == null)
        {
            return;
        }

        float bottom = useCustomHeightPositions ? bottomLocalY : originalLocalPosition.y;
        float highest = useCustomHeightPositions
            ? highestLocalY
            : bottom + DefaultPileHeightLimit;
        float maximumRise = Mathf.Max(0f, highest - bottom);
        float rise = Mathf.Min(Mathf.Max(0, cardCount) * Mathf.Max(0f, heightPerCard), maximumRise);
        Vector3 targetPosition = new Vector3(originalLocalPosition.x, bottom + rise, originalLocalPosition.z);
        if (isHovering)
        {
            targetPosition += Vector3.up * hoverHeight;
        }

        pile.localPosition = moveSpeed <= 0f
            ? targetPosition
            : Vector3.Lerp(
                pile.localPosition,
                targetPosition,
                1f - Mathf.Exp(-moveSpeed * Time.deltaTime));
    }

    private const float DefaultPileHeightLimit = 0.5f;

    /// Validates the turn state and requests the configured number of deck draws.
    private void DrawCards()
    {
        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (gameController == null)
        {
            Debug.LogError("Cannot draw cards: no GameController exists in the scene.", this);
            return;
        }

        if (gameController.CurrentPhase != TurnPhase.Draw)
        {
            Debug.LogWarning($"Cannot draw cards during the {gameController.CurrentPhase} phase.", this);
            return;
        }

        if (!gameController.CanPlayerDrawFromDrawPile)
        {
            Debug.LogWarning("The configured draw rule does not allow drawing from the draw pile.", this);
            return;
        }

        if (deckManager == null)
        {
            Debug.LogError("Cannot draw cards: no DeckManager is assigned or exists in the scene.", this);
            return;
        }

        if (handManager == null)
        {
            Debug.LogError("Cannot draw cards: no HandManager is assigned or exists in the scene.", this);
            return;
        }

        int cardsDrawn = 0;
        for (int i = 0; i < Mathf.Max(0, cardsToDraw); i++)
        {
            if (!deckManager.DrawCard(handManager))
            {
                break;
            }

            cardsDrawn++;
            AudioManager.RequestCue(AudioManager.Cue.CardDrawn);
        }

        if (cardsDrawn > 0 && gameController != null && gameController.CurrentPhase == TurnPhase.Draw)
        {
            gameController.AdvancePhase();
        }
    }

}