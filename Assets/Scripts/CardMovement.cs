using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using LifeAfter;
using WildCardStudio;

/// Handles card hover, selection, drag, play, discard, and return-to-hand interactions.
public class CardMovement : MonoBehaviour, IDragHandler, IDropHandler, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private static readonly List<CardMovement> cardsInPlay = new List<CardMovement>();
    private static readonly HashSet<CardMovement> cardsWithActiveInvalidComboIndicators = new HashSet<CardMovement>();
    private static readonly HashSet<CardMovement> cardsBeingDragged = new HashSet<CardMovement>();

    private RectTransform rectTransform;
    private Canvas canvas;
    private RectTransform dragPlane;
    private HandManager handManager;
    private ScoreManager scoreManager;
    private GameController gameController;
    private Vector2 originalLocalPointerPosition;
    private Vector3 originalPanelLocalPosition;
    private Vector3 originalScale;
    private int currentState = 0; // 0: Normal, 1: Hovered, 2: Dragged
    private Quaternion originalRotation;
    private Vector3 originalPosition;
    private bool isPlayed;
    private bool isLockedInPlay;
    private bool isSelected;
    private bool isComboSelectionHighlighted;
    private bool wasDragged;
    private bool isDraggingPlayedCardToHand;

    public bool IsSelected => isSelected;
    /// True while any card is currently being dragged.
    public static bool IsAnyCardBeingDragged => cardsBeingDragged.Count > 0;

    [SerializeField] private float selectScale = 1.2f; // Scale when selected
    [SerializeField] private GameObject glowEffect;
    [SerializeField] private GameObject playArrow;
    [SerializeField] private GameObject invalidComboIndicator;
    [SerializeField, Tooltip("Game object to hide while this card is placed face down.")]
    private GameObject objectToHideWhenPlaced;
    [SerializeField, Tooltip("Card back image to move down while this card is placed face down.")]
    private Transform cardBackImage;
    [SerializeField, Tooltip("Local-space offset applied to the card back image while placed.")]
    private Vector3 cardBackImagePlacedLocalOffset = new Vector3(0f, -0.05f, 0f);
    [SerializeField] private float lerpFactor = 0.1f; // Lerp factor for smooth movement
    [SerializeField, Range(0f, 1f), Tooltip("Scales vertical mouse movement for cards dragged from the score hand onto the table.")]
    private float tableVerticalDragMultiplier = 0.5f;
    private bool objectWasActiveBeforePlacement;
    private Vector3 cardBackImageOriginalLocalPosition;

    /// Caches scene components and the card's initial transform.
    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();
        dragPlane = rectTransform.parent as RectTransform;
        if (dragPlane == null && canvas != null)
        {
            dragPlane = canvas.GetComponent<RectTransform>();
        }
        scoreManager = FindFirstObjectByType<ScoreManager>();
        gameController = FindFirstObjectByType<GameController>();
        originalScale = rectTransform.localScale;
        originalRotation = rectTransform.localRotation;
        originalPosition = rectTransform.localPosition;
        if (objectToHideWhenPlaced != null)
        {
            objectWasActiveBeforePlacement = objectToHideWhenPlaced.activeSelf;
        }

        if (cardBackImage != null)
        {
            cardBackImageOriginalLocalPosition = cardBackImage.localPosition;
        }

        if (invalidComboIndicator != null)
        {
            invalidComboIndicator.SetActive(false);
        }
    }

    /// Shows or hides the highlight used for zoomed-in combo selection.
    public void SetComboSelectionHighlight(bool highlighted)
    {
        isComboSelectionHighlighted = highlighted;
        if (glowEffect != null)
        {
            glowEffect.SetActive(highlighted || isSelected || currentState == 1);
        }
    }

    /// Displays invalid-combo feedback for this card.
    public bool ShowInvalidComboIndicator()
    {
        if (invalidComboIndicator == null)
        {
            Debug.LogError("Cannot show invalid combo feedback: assign an Invalid Combo Indicator in the CardMovement.", this);
            return false;
        }

        if (cardsWithActiveInvalidComboIndicators.Add(this))
        {
            invalidComboIndicator.SetActive(true);
        }

        return true;
    }

    /// Hides invalid-combo feedback owned by this card.
    public void HideOwnInvalidComboIndicator()
    {
        cardsWithActiveInvalidComboIndicators.Remove(this);
        if (invalidComboIndicator != null)
        {
            invalidComboIndicator.SetActive(false);
        }
    }

    /// Clears invalid-combo feedback from every tracked card.
    public static void HideInvalidComboIndicator()
    {
        foreach (CardMovement card in cardsWithActiveInvalidComboIndicators)
        {
            if (card != null && card.invalidComboIndicator != null)
            {
                card.invalidComboIndicator.SetActive(false);
            }
        }

        cardsWithActiveInvalidComboIndicators.Clear();
    }

    /// Handles hover, drag, play, and return state transitions.
    void Update()
    {
        switch(currentState)
        {
            case 1: // Normal
                HandleHoverState();
                break;
            case 2: // Hovered
                HandleDragState();
                if (!Input.GetMouseButton(0)) // If mouse button is released
                {
                    TransitionToState0();
                }
                break;
            case 3:
                HandlePlayState();
                if (!Input.GetMouseButton(0)) // If mouse button is released
                {
                    CommitPlayState();
                }
                break;
            case 4:
                if (!Input.GetMouseButton(0))
                {
                    CommitReturnToHand();
                }
                break;
        }
    }

    /// Resets the card to its normal or selected transform state.
    private void TransitionToState0()
    {
        cardsBeingDragged.Remove(this);
        currentState = isSelected ? 1 : 0;
        rectTransform.localScale = originalScale; //Reset Scale
        rectTransform.localRotation = originalRotation; //Reset Rotation
        rectTransform.localPosition = originalPosition; //Reset Position
        if (glowEffect != null)
        {
            glowEffect.SetActive(isSelected || isComboSelectionHighlighted);
        }

        if (playArrow != null)
        {
            playArrow.SetActive(false);
        }
    }

    /// Stores the card's transform and enters hover state.
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (handManager == null)
        {
            handManager = FindFirstObjectByType<HandManager>();
        }

        bool canSelectLockedComboCard = isLockedInPlay && handManager != null && handManager.IsZoomedIn;
        if (currentState == 0 && (!isLockedInPlay || canSelectLockedComboCard))
        {
            originalPosition = rectTransform.localPosition; // Store the original position
            originalRotation = rectTransform.localRotation; // Store the original rotation
            originalScale = rectTransform.localScale; // Store the original scale
            
            currentState = 1;
        }
    }

    /// Leaves hover state unless the card remains selected.
    public void OnPointerExit(PointerEventData eventData)
    {
        if (currentState == 1 && !isSelected) // Keep selected cards highlighted after the pointer leaves
        {
            currentState = 0;
            TransitionToState0();
        }
    }

    /// Starts selection or drag behavior when the pointer presses this card.
    public void OnPointerDown(PointerEventData eventData)
    {
        if (handManager == null)
        {
            handManager = FindFirstObjectByType<HandManager>();
        }

        bool canSelectLockedComboCard = isLockedInPlay && handManager != null && handManager.IsZoomedIn;
        if (currentState == 1 && (!isLockedInPlay || canSelectLockedComboCard))
        {
            wasDragged = false;
            if (gameController == null)
            {
                gameController = FindFirstObjectByType<GameController>();
            }

            if (gameController != null && gameController.CurrentPhase == TurnPhase.Draw)
            {
                return;
            }

            if (canSelectLockedComboCard)
            {
                return;
            }

            dragPlane = rectTransform.parent as RectTransform;
            if (dragPlane == null && canvas != null)
            {
                dragPlane = canvas.GetComponent<RectTransform>();
            }

            if (dragPlane == null)
            {
                return;
            }

            isDraggingPlayedCardToHand = false;
            if (!CanvasPointerDragUtility.TryGetLocalPointerPosition(
                dragPlane,
                eventData.position,
                eventData.pressEventCamera,
                out originalLocalPointerPosition))
            {
                return;
            }

            currentState = (isPlayed || IsInScoringList())
                && (handManager == null || !handManager.IsZoomedIn)
                ? 4
                : 2;
            cardsBeingDragged.Add(this);
            originalPanelLocalPosition = rectTransform.localPosition;
        }
    }

    /// Toggles selection when the pointer click completes without dragging.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (handManager == null)
        {
            handManager = FindFirstObjectByType<HandManager>();
        }

        bool isZoomedIn = handManager != null && handManager.IsZoomedIn;
        if (wasDragged || (isLockedInPlay && !isZoomedIn))
        {
            return;
        }

        AudioManager.RequestCue(AudioManager.Cue.Click);

        if (isZoomedIn)
        {
            PlayManager playManager = handManager.PlayManager;
            if (playManager == null)
            {
                Debug.LogError("Cannot select a zoomed-in combo: no PlayManager is assigned to the HandManager.", this);
                return;
            }

            playManager.HandleZoomedInCardClick(gameObject);
            return;
        }

        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (isPlayed || IsInScoringList())
        {
            if (gameController == null || gameController.CurrentPhase != TurnPhase.Discard)
            {
                return;
            }

            Debug.Log($"Keeping {name} in the scoring list for discard; drag it back to hand to keep it.", this);
            return;
        }

        if (gameController != null && gameController.CurrentPhase == TurnPhase.Play)
        {
            if (scoreManager == null)
            {
                scoreManager = FindFirstObjectByType<ScoreManager>();
            }

            if (scoreManager == null)
            {
                Debug.LogError("Cannot add card to the scoring area: no ScoreManager exists in the scene.", this);
                return;
            }

            if (scoreManager.AddPlayedCard(gameObject))
            {
                MarkAsPlayed();
            }

            return;
        }

        if (gameController != null && gameController.CurrentPhase == TurnPhase.Discard)
        {
            SelectForDiscard();
            return;
        }

        isSelected = !isSelected;
        currentState = isSelected ? 1 : 0;
        if (!isSelected)
        {
            TransitionToState0();
        }
    }

    /// Moves the card while it is being dragged.
    public void OnDrag(PointerEventData eventData)
    {
        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (gameController != null && gameController.CurrentPhase == TurnPhase.Draw
            && (currentState == 2 || currentState == 3 || currentState == 4))
        {
            RemoveFromPlayArea();
            TransitionToState0();
            return;
        }

        if (!isLockedInPlay && (currentState == 2 || currentState == 3 || currentState == 4) && dragPlane != null)
        {
            HideInvalidComboIndicator();

            wasDragged = true;
            Vector2 localPointerPosition;
            if (!CanvasPointerDragUtility.TryGetLocalPointerPosition(
                dragPlane,
                eventData.position,
                eventData.pressEventCamera,
                out localPointerPosition))
            {
                return;
            }

            Vector2 localPointerDelta = localPointerPosition - originalLocalPointerPosition;
            if (handManager != null && handManager.IsZoomedIn)
            {
                localPointerDelta.y *= Mathf.Clamp01(tableVerticalDragMultiplier);
            }

            Vector3 targetPosition = originalPanelLocalPosition + (Vector3)localPointerDelta;
            rectTransform.localPosition = Vector3.Lerp(rectTransform.localPosition, targetPosition, lerpFactor);
            if (handManager != null && handManager.IsZoomedIn)
            {
                return;
            }

            if (currentState == 4)
            {
                isDraggingPlayedCardToHand = scoreManager != null
                    && !scoreManager.IsPointerInPlayArea(localPointerPosition, dragPlane);
            }
            else if (currentState == 2 && scoreManager != null
                && scoreManager.IsPointerInPlayArea(localPointerPosition, dragPlane))
            {
                AddToPlayArea();
                currentState = 3;
                if (playArrow != null)
                {
                    playArrow.SetActive(true);
                }
            }
            else if (currentState == 3 && scoreManager != null
                && !scoreManager.IsPointerInPlayArea(localPointerPosition, dragPlane))
            {
                RemoveFromPlayArea();
                currentState = 2;
                if (playArrow != null)
                {
                    playArrow.SetActive(false);
                }
            }
        }
    }

    /// Processes the card's drop target and commits or rejects the move.
    public void OnDrop(PointerEventData eventData)
    {
        if (handManager == null || !handManager.IsZoomedIn || eventData.pointerDrag == null)
        {
            return;
        }

        CardMovement draggedCard = eventData.pointerDrag.GetComponent<CardMovement>();
        if (draggedCard == null || draggedCard == this)
        {
            return;
        }

        if (handManager.TryStageCardForCombo(draggedCard.gameObject, gameObject))
        {
            draggedCard.originalPosition = draggedCard.rectTransform.localPosition;
            draggedCard.originalRotation = draggedCard.rectTransform.localRotation;
            draggedCard.originalScale = draggedCard.rectTransform.localScale;
        }
        else
        {
            draggedCard.ShowInvalidComboIndicator();
        }
    }

    /// Saves an alternative return position for this card.
    public void SetDragReturnPosition(Vector3 localPosition)
    {
        originalPosition = localPosition;
        rectTransform.localPosition = localPosition;
    }

    private void HandleHoverState()
    {
        rectTransform.localScale = originalScale * selectScale; //Scale up the card
        if (glowEffect != null)
        {
            glowEffect.SetActive(true);
        }
    }

    private void HandleDragState()
    {
        // Dragging logic is handled in OnDrag
        //Set card rotation
        rectTransform.localRotation = Quaternion.identity;
    }

    private void HandlePlayState()
    {
        rectTransform.localRotation = Quaternion.identity;
        UpdatePlayPositions();
    }

    private void AddToPlayArea()
    {
        if (!cardsInPlay.Contains(this))
        {
            cardsInPlay.Add(this);
            UpdatePlayPositions();
        }
    }

    private void RemoveFromPlayArea()
    {
        if (cardsInPlay.Remove(this))
        {
            UpdatePlayPositions();
        }
    }

    private static void UpdatePlayPositions()
    {
        cardsInPlay.RemoveAll(card => card == null);
        if (cardsInPlay.Count == 0)
        {
            return;
        }

        float spacing = cardsInPlay[0].scoreManager.CardSpacing;
        for (int i = 0; i < cardsInPlay.Count; i++)
        {
            CardMovement card = cardsInPlay[i];
            Vector3 firstPlayPosition = card.scoreManager.GetPlayPosition(card.rectTransform.parent);
            card.rectTransform.localPosition = firstPlayPosition + Vector3.right * (spacing * i);
        }
    }

    private void CommitPlayState()
    {
        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (gameController != null && gameController.CurrentPhase == TurnPhase.Discard
            && (scoreManager == null || scoreManager.cardsInPlay == null
                || !scoreManager.cardsInPlay.Contains(gameObject)))
        {
            if (scoreManager == null || scoreManager.cardsInPlay == null)
            {
                Debug.LogError("Cannot add a discard candidate: no ScoreManager scoring list is available.", this);
                ReturnRejectedDiscardCandidateToHand();
                return;
            }

            DiscardManager discardManager = FindFirstObjectByType<DiscardManager>();
            if (discardManager == null)
            {
                Debug.LogError("Cannot add a discard candidate: no DiscardManager exists in the scene.", this);
                ReturnRejectedDiscardCandidateToHand();
                return;
            }

            int scoringCardCount = scoreManager.cardsInPlay.FindAll(card => card != null).Count;
            if (scoringCardCount >= discardManager.CardsToDiscard)
            {
                Debug.Log($"Discard selection is full ({discardManager.CardsToDiscard} card(s)); returning {name} to the hand.", this);
                ReturnRejectedDiscardCandidateToHand();
                return;
            }
        }

        if (scoreManager != null && scoreManager.AddPlayedCard(gameObject))
        {
            MarkAsPlayed();
            return;
        }

        if (scoreManager == null)
        {
            Debug.LogError("Cannot record played card: no ScoreManager exists in the scene.", this);
        }

        RemoveFromPlayArea();
        TransitionToState0();
    }

    private void ReturnRejectedDiscardCandidateToHand()
    {
        RemoveFromPlayArea();
        if (handManager == null)
        {
            Debug.LogError("Cannot return the rejected discard candidate: no HandManager is assigned.", this);
            TransitionToState0();
            return;
        }

        if (!handManager.ReturnCardToHand(gameObject))
        {
            Debug.LogError("Failed to return the rejected discard candidate to the hand.", this);
            TransitionToState0();
        }
    }

    private bool IsInScoringList()
    {
        if (scoreManager == null)
        {
            scoreManager = FindFirstObjectByType<ScoreManager>();
        }

        return scoreManager != null && scoreManager.cardsInPlay != null
            && scoreManager.cardsInPlay.Contains(gameObject);
    }

    private void SelectForDiscard()
    {
        if (handManager == null)
        {
            handManager = FindFirstObjectByType<HandManager>();
        }

        if (scoreManager == null)
        {
            scoreManager = FindFirstObjectByType<ScoreManager>();
        }

        DiscardManager discardManager = FindFirstObjectByType<DiscardManager>();
        if (handManager == null || scoreManager == null || scoreManager.cardsInPlay == null
            || discardManager == null)
        {
            Debug.LogError("Cannot select a card for discard: a required game manager is missing.", this);
            return;
        }

        int selectedCardCount = 0;
        GameObject mostRecentlySelectedCard = null;
        foreach (GameObject selectedCard in scoreManager.cardsInPlay)
        {
            if (selectedCard != null)
            {
                selectedCardCount++;
                mostRecentlySelectedCard = selectedCard;
            }
        }

        if (selectedCardCount >= discardManager.CardsToDiscard)
        {
            if (mostRecentlySelectedCard == null)
            {
                Debug.LogError("Cannot replace the discard selection: no card is available on the score field.", this);
                return;
            }

            if (!scoreManager.RemovePlayedCard(mostRecentlySelectedCard))
            {
                Debug.LogError("Cannot replace the discard selection: the current card could not be removed.", this);
                return;
            }

            if (!handManager.ReturnCardToHand(mostRecentlySelectedCard))
            {
                if (!scoreManager.AddPlayedCard(mostRecentlySelectedCard))
                {
                    Debug.LogError("Failed to restore the previous discard selection to the score field.", this);
                }

                return;
            }
        }

        if (scoreManager.AddPlayedCard(gameObject))
        {
            MarkAsPlayed();
        }
    }

    private void CommitReturnToHand()
    {
        if (isDraggingPlayedCardToHand && scoreManager != null && handManager != null
            && handManager.ReturnCardToHand(gameObject))
        {
            scoreManager.RemovePlayedCard(gameObject);
            isPlayed = false;
            isSelected = false;
            currentState = 0;
            if (glowEffect != null)
            {
                glowEffect.SetActive(false);
            }

            if (playArrow != null)
            {
                playArrow.SetActive(false);
            }

            return;
        }

        currentState = 0;
        if (scoreManager != null)
        {
            scoreManager.RefreshPlayedCardPositions();
        }

        TransitionToState0();
    }

    /// Marks this card as played and optionally locks it in place.
    public void MarkAsPlayed(bool lockInPlay = false)
    {
        cardsBeingDragged.Remove(this);
        RemoveFromPlayArea();
        isPlayed = true;
        isLockedInPlay = lockInPlay;
        isSelected = false;
        isComboSelectionHighlighted = false;
        currentState = 0;
        SetPlacedDownVisuals(true);
        rectTransform.localScale = originalScale;
        if (glowEffect != null)
        {
            glowEffect.SetActive(false);
        }

        if (playArrow != null)
        {
            playArrow.SetActive(false);
        }

        if (handManager != null)
        {
            handManager.RemoveCardFromHand(gameObject);
        }
    }

    /// Marks this card as returned to the hand and restores interaction state.
    public void MarkAsReturnedToHand()
    {
        cardsBeingDragged.Remove(this);
        isPlayed = false;
        isLockedInPlay = false;
        isSelected = false;
        isComboSelectionHighlighted = false;
        currentState = 0;
        SetPlacedDownVisuals(false);
        rectTransform.localScale = originalScale;
        if (glowEffect != null)
        {
            glowEffect.SetActive(false);
        }

        if (playArrow != null)
        {
            playArrow.SetActive(false);
        }
    }

    private void SetPlacedDownVisuals(bool placedDown)
    {
        if (objectToHideWhenPlaced != null)
        {
            objectToHideWhenPlaced.SetActive(placedDown ? false : objectWasActiveBeforePlacement);
        }

        if (cardBackImage != null)
        {
            cardBackImage.localPosition = cardBackImageOriginalLocalPosition
                + (placedDown ? cardBackImagePlacedLocalOffset : Vector3.zero);
        }
    }

    /// Assigns the hand manager that owns this card.
    public void SetHandManager(HandManager manager)
    {
        handManager = manager;
    }

    void OnDestroy()
    {
        cardsBeingDragged.Remove(this);
        HideOwnInvalidComboIndicator();
        RemoveFromPlayArea();
    }

    private void OnDisable()
    {
        cardsBeingDragged.Remove(this);
    }
}

internal static class CanvasPointerDragUtility
{
    public static bool TryGetLocalPointerPosition(
        RectTransform dragPlane,
        Vector2 screenPosition,
        Camera eventCamera,
        out Vector2 localPosition)
    {
        localPosition = Vector2.zero;
        if (dragPlane == null)
        {
            return false;
        }

        Camera camera = ResolveEventCamera(dragPlane, eventCamera);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                dragPlane,
                screenPosition,
                camera,
                out localPosition);
    }

    private static Camera ResolveEventCamera(RectTransform dragPlane, Camera eventCamera)
    {
        Canvas canvas = dragPlane.GetComponentInParent<Canvas>();
        if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            return canvas == null ? eventCamera : null;
        }

        if (canvas.renderMode == RenderMode.WorldSpace)
        {
            return canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        }

        return eventCamera != null
            ? eventCamera
            : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
    }
}
