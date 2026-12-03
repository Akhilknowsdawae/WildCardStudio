using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LifeAfter;
using WildCardStudio;

/// Controls entering the discard phase and removing selected cards from the scoring area.
public class DiscardManager : MonoBehaviour
{
    [SerializeField] private GameController gameController;
    [SerializeField] private List<Card> discardedCards = new List<Card>();
    [SerializeField, Min(1)] private int cardsToDiscard = 1;
    [SerializeField, Tooltip("Optional parent used when creating a discard visual if no preplaced card is assigned.")]
    private GameObject discardPileObject;
    [SerializeField, Tooltip("Existing card prefab on the discard pile, reused to display its top card.")]
    private Transform discardPileCard;
    [SerializeField, Tooltip("Local scale applied to each discarded card visual.")]
    private Vector3 discardCardScale = new Vector3(50f, 50f, 1f);
    [SerializeField] private bool updateDiscardCardScaleContinuously;
    [SerializeField, Min(0f)] private float hoverHeight = 20f;
    [SerializeField, Min(0f)] private float hoverMoveSpeed = 10f;
    [SerializeField] private HandManager handManager;
    [SerializeField] private ScoreManager scoreManager;

    [Header("Pile Height")]
    [SerializeField, Tooltip("When enabled, use the configured local Y endpoints instead of the pile's starting position.")]
    private bool useCustomPileHeightPositions;
    [SerializeField, Tooltip("Local Y position of the pile when its height is at the bottom.")]
    private float pileBottomLocalY;
    [SerializeField, Tooltip("Highest local Y position the pile can reach.")]
    private float pileHighestLocalY = 0.5f;
    [SerializeField, Min(0f), Tooltip("Local Y distance added for each card in the discard pile.")]
    private float pileHeightPerCard = 0.01f;

    private GameObject topDiscardCardVisual;
    private GameObject cardPrefab;
    private Transform discardPileTransform;
    private Vector3 discardPileOriginalLocalPosition;
    private Camera mainCamera;

    /// Read-only access to card assets that have been discarded.
    public IReadOnlyList<Card> DiscardedCards => discardedCards;
    public GameObject TopDiscardCardVisual => discardedCards.Count > 0
        && discardedCards[discardedCards.Count - 1] != null
        && topDiscardCardVisual != null
        && topDiscardCardVisual.activeInHierarchy
            ? topDiscardCardVisual
            : null;
    /// Required number of cards that must be selected to complete the discard.
    public int CardsToDiscard => Mathf.Max(1, cardsToDiscard);

    /// Saves the discard pile's resting position.
    private void Awake()
    {
        if (discardPileCard != null)
        {
            topDiscardCardVisual = discardPileCard.gameObject;
            discardPileTransform = discardPileCard.parent;
        }

        if (discardPileTransform == null && discardPileObject != null)
        {
            discardPileTransform = discardPileObject.transform;
        }

        if (discardPileTransform != null)
        {
            discardPileOriginalLocalPosition = discardPileTransform.localPosition;
        }
    }

    /// Builds visuals for any cards already assigned to the discard pile.
    private void Start()
    {
        mainCamera = Camera.main;
        if (handManager == null)
        {
            handManager = FindFirstObjectByType<HandManager>();
        }

        if (handManager != null)
        {
            cardPrefab = handManager.cardPrefab;
        }

        if (scoreManager == null)
        {
            scoreManager = FindFirstObjectByType<ScoreManager>();
        }

        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (discardPileObject == null && topDiscardCardVisual == null)
        {
            Debug.LogWarning("Discarded cards will not be displayed until a Discard Pile Object is assigned.", this);
            return;
        }

        if (cardPrefab == null && topDiscardCardVisual == null)
        {
            Debug.LogError("Cannot display discarded cards: no card prefab is assigned to the HandManager.", this);
            RefreshDiscardPileVisuals();
            return;
        }

        RefreshDiscardPileVisuals();
    }

    /// Handles discard-pile hover feedback and drawing the top card.
    private void Update()
    {
        if (updateDiscardCardScaleContinuously)
        {
            UpdateDiscardCardScales();
        }

        bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool interactionBlocked = IsCardInteractionActive();
        bool pointerOverDiscardPile = !interactionBlocked && !pointerOverUI && IsPointerOverDiscardPile();
        bool canDrawFromDiscardPile = gameController != null && gameController.CanPlayerDrawFromDiscardPile;
        bool hasTopCard = TopDiscardCardVisual != null
            && discardedCards.Count > 0
            && discardedCards[discardedCards.Count - 1] != null;
        bool isHoveringDiscardPile = pointerOverDiscardPile && canDrawFromDiscardPile && hasTopCard;

        UpdatePilePosition(isHoveringDiscardPile);

        if (!Input.GetMouseButtonDown(0) || interactionBlocked || pointerOverUI || !pointerOverDiscardPile)
        {
            return;
        }

        if (!canDrawFromDiscardPile)
        {
            Debug.LogWarning("The configured draw rule does not allow drawing from the discard pile.", this);
            return;
        }

        DrawFromDiscardPile();
    }

    private void UpdateDiscardCardScales()
    {
        if (topDiscardCardVisual != null)
        {
            topDiscardCardVisual.transform.localScale = discardCardScale;
        }
    }

    /// Returns whether card interaction is blocked by phase or active UI state.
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

    /// Returns whether the pointer is over the discard pile's top visible card.
    private bool IsPointerOverDiscardPile()
    {
        GameObject topCardVisual = TopDiscardCardVisual;
        if (topCardVisual == null)
        {
            return false;
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        RectTransform rectTransform = topCardVisual.GetComponent<RectTransform>();
        if (rectTransform != null)
        {
            Canvas canvas = rectTransform.GetComponentInParent<Canvas>();
            Camera eventCamera = canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas != null && canvas.worldCamera != null
                    ? canvas.worldCamera
                    : mainCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(
                rectTransform,
                Input.mousePosition,
                eventCamera);
        }

        if (mainCamera == null)
        {
            return false;
        }

        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        return Physics.Raycast(ray, out RaycastHit hit)
            && (hit.transform == topCardVisual.transform
                || hit.transform.IsChildOf(topCardVisual.transform));
    }

    /// Sets discard-pile height from its card count and applies hover feedback.
    private void UpdatePilePosition(bool isHovering)
    {
        if (discardPileTransform == null && discardPileObject == null)
        {
            return;
        }

        Transform pile = discardPileTransform != null
            ? discardPileTransform
            : discardPileObject.transform;
        float bottom = useCustomPileHeightPositions
            ? pileBottomLocalY
            : discardPileOriginalLocalPosition.y;
        float highest = useCustomPileHeightPositions
            ? pileHighestLocalY
            : bottom + DefaultPileHeightLimit;
        float maximumRise = Mathf.Max(0f, highest - bottom);
        float rise = Mathf.Min(Mathf.Max(0, discardedCards.Count) * Mathf.Max(0f, pileHeightPerCard), maximumRise);
        Vector3 targetPosition = new Vector3(
            discardPileOriginalLocalPosition.x,
            bottom + rise,
            discardPileOriginalLocalPosition.z);
        if (isHovering)
        {
            targetPosition += Vector3.up * hoverHeight;
        }

        pile.localPosition = hoverMoveSpeed <= 0f
            ? targetPosition
            : Vector3.Lerp(
                pile.localPosition,
                targetPosition,
                1f - Mathf.Exp(-hoverMoveSpeed * Time.deltaTime));
    }

    private const float DefaultPileHeightLimit = 0.5f;

    /// Takes the top discard card, if present, and advances to Play after drawing it.
    private void DrawFromDiscardPile()
    {
        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (handManager == null)
        {
            handManager = FindFirstObjectByType<HandManager>();
        }

        if (gameController == null || handManager == null)
        {
            Debug.LogError("Cannot draw from the discard pile: a required game manager is missing.", this);
            return;
        }

        if (gameController.CurrentPhase != TurnPhase.Draw)
        {
            Debug.LogWarning($"Cannot draw from the discard pile during the {gameController.CurrentPhase} phase.", this);
            return;
        }

        if (!gameController.CanPlayerDrawFromDiscardPile)
        {
            Debug.LogWarning("The configured draw rule does not allow drawing from the discard pile.", this);
            return;
        }

        Card topCard = DrawTopCardFromDiscardPile();
        if (topCard == null)
        {
            Debug.LogWarning("Cannot draw from the discard pile because it is empty.", this);
            return;
        }

        handManager.AddCardToHand(topCard);
        AudioManager.RequestCue(AudioManager.Cue.CardDrawn);
        Debug.Log($"Drew {topCard.cardName} from the top of the discard pile.", this);
        gameController.AdvancePhase();
    }

    /// Adds a card asset to the top of the discard pile.
    public bool AddCardToDiscardPile(Card card)
    {
        if (card == null)
        {
            Debug.LogError("Cannot add a missing card to the discard pile.", this);
            return false;
        }

        discardedCards.Add(card);
        RefreshDiscardPileVisuals();
        Debug.Log($"Added {card.cardName} to the discard pile.", this);
        return true;
    }

    /// Removes and returns the current top card from the discard pile.
    public Card DrawTopCardFromDiscardPile()
    {
        if (discardedCards.Count == 0)
        {
            return null;
        }

        int topIndex = discardedCards.Count - 1;
        Card topCard = discardedCards[topIndex];
        if (topCard == null)
        {
            Debug.LogWarning("The top discard-pile entry is missing its card asset.", this);
            return null;
        }

        discardedCards.RemoveAt(topIndex);
        RefreshDiscardPileVisuals();
        Debug.Log($"Drew {topCard.cardName} from the top of the discard pile.", this);
        return topCard;
    }

    /// Removes all but the top discard so the remaining cards can be shuffled back into the draw pile.
    public List<Card> TakeCardsForReshuffle()
    {
        if (discardedCards.Count <= 1)
        {
            return new List<Card>();
        }

        int cardsToRecycle = discardedCards.Count - 1;
        List<Card> recycledCards = discardedCards.GetRange(0, cardsToRecycle);
        discardedCards.RemoveRange(0, cardsToRecycle);
        RefreshDiscardPileVisuals();
        return recycledCards;
    }

    /// Enters or completes the discard phase as appropriate.
    public bool HandleEnter(HandManager handManager, ScoreManager scoreManager)
    {
        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (gameController == null)
        {
            Debug.LogError("Cannot enter the discard phase: no GameController exists in the scene.", this);
            return false;
        }

        if (gameController.CurrentPhase != TurnPhase.Discard)
        {
            if (!gameController.EnterDiscardPhase())
            {
                Debug.LogWarning($"Cannot enter discard phase from {gameController.CurrentPhase}.", this);
                return false;
            }

            Debug.Log("Entered the discard phase. Select the required cards in the scoring area, then press Enter again.", this);
            return true;
        }

        if (!DiscardSelectedCards(scoreManager))
        {
            return false;
        }

        gameController.AdvancePhase();
        return true;
    }

    /// Validates and removes the configured number of cards from the scoring area.
    public bool DiscardSelectedCards(ScoreManager scoreManager)
    {
        if (scoreManager == null)
        {
            scoreManager = FindFirstObjectByType<ScoreManager>();
        }

        if (scoreManager == null || scoreManager.cardsInPlay == null)
        {
            Debug.LogError("Cannot discard scored cards: no ScoreManager or scoring list is available.", this);
            return false;
        }

        List<GameObject> cardsToDiscard = new List<GameObject>();
        foreach (GameObject card in scoreManager.cardsInPlay)
        {
            if (card != null)
            {
                cardsToDiscard.Add(card);
            }
        }

        Debug.Log(
            $"Discard requested: scoring list has {cardsToDiscard.Count} card(s); exactly {CardsToDiscard} required.",
            this);

        if (cardsToDiscard.Count != CardsToDiscard)
        {
            Debug.LogWarning($"The scoring list must contain exactly {CardsToDiscard} card(s) to discard.", this);
            return false;
        }

        List<Card> cardDataToDiscard = new List<Card>(cardsToDiscard.Count);
        foreach (GameObject selectedCard in cardsToDiscard)
        {
            CardDisplay cardDisplay = selectedCard.GetComponent<CardDisplay>();
            if (cardDisplay == null || cardDisplay.cardData == null)
            {
                Debug.LogError($"Cannot discard {selectedCard.name}: it is missing its CardDisplay or card data.", selectedCard);
                return false;
            }

            cardDataToDiscard.Add(cardDisplay.cardData);
        }

        for (int i = 0; i < cardsToDiscard.Count; i++)
        {
            GameObject selectedCard = cardsToDiscard[i];
            if (!scoreManager.RemovePlayedCard(selectedCard))
            {
                Debug.LogError($"Failed to remove {selectedCard.name} from the scoring list; discard was incomplete.", selectedCard);
                return false;
            }

            discardedCards.Add(cardDataToDiscard[i]);
            AudioManager.RequestCue(AudioManager.Cue.CardDiscarded);
            Debug.Log($"Discarded {cardDataToDiscard[i].name} from the scoring area.", selectedCard);
            Destroy(selectedCard);
        }

        RefreshDiscardPileVisuals();
        Debug.Log($"Discard complete. Discard pile now contains {discardedCards.Count} card(s).", this);
        return true;
    }

    /// Updates the single discard visual to show the newest card or hides the empty pile.
    private void RefreshDiscardPileVisuals()
    {
        Card topCard = discardedCards.Count > 0
            ? discardedCards[discardedCards.Count - 1]
            : null;
        if (topCard == null)
        {
            SetDiscardPileVisible(false);
            return;
        }

        bool usingPreplacedCard = topDiscardCardVisual != null;
        if (!usingPreplacedCard && (discardPileObject == null || cardPrefab == null))
        {
            SetDiscardPileVisible(false);
            return;
        }

        SetDiscardPileVisible(true);
        if (topDiscardCardVisual == null)
        {
            topDiscardCardVisual = Instantiate(cardPrefab, discardPileObject.transform, false);
        }

        topDiscardCardVisual.name = $"{topCard.cardName} Discard Visual";
        if (!usingPreplacedCard)
        {
            topDiscardCardVisual.transform.localPosition = Vector3.zero;
            topDiscardCardVisual.transform.localScale = discardCardScale;
        }

        topDiscardCardVisual.SetActive(true);

        CardDisplay display = topDiscardCardVisual.GetComponent<CardDisplay>();
        if (display == null)
        {
            Debug.LogError("Cannot display a discarded card: the card prefab has no CardDisplay component.", topDiscardCardVisual);
            Destroy(topDiscardCardVisual);
            topDiscardCardVisual = null;
            SetDiscardPileVisible(false);
            return;
        }

        display.cardData = topCard;
        display.UpdateCardDisplay();

        CardMovement movement = topDiscardCardVisual.GetComponent<CardMovement>();
        if (movement != null)
        {
            movement.enabled = false;
        }

        foreach (Graphic graphic in topDiscardCardVisual.GetComponentsInChildren<Graphic>(true))
        {
            graphic.raycastTarget = false;
        }

        topDiscardCardVisual.transform.SetAsLastSibling();
    }

    private void SetDiscardPileVisible(bool visible)
    {
        if (topDiscardCardVisual != null)
        {
            topDiscardCardVisual.SetActive(visible);
        }

        if (discardPileObject != null)
        {
            discardPileObject.SetActive(visible);
        }

        if (discardPileTransform != null && discardPileTransform.gameObject != discardPileObject)
        {
            discardPileTransform.gameObject.SetActive(visible);
        }
    }
}
