using System.Collections.Generic;
using UnityEngine;
using LifeAfter;
using WildCardStudio;

/// Coordinates staged cards, played combo sets, and zoomed-in play-area interactions.
public class PlayManager : MonoBehaviour
{
    private readonly BasicComboValidator comboValidator = new BasicComboValidator();

    private sealed class ValidComboCandidate
    {
        /// Indices of cards that form a valid staged combination.
        public List<int> cardIndices;
    }

    [System.Serializable]
    private class PlayedCardSet
    {
        /// Cards grouped into this played set.
        public List<GameObject> cards = new List<GameObject>();
        /// Whether this set is a set or straight.
        public ComboType type = ComboType.Set;
    }

    private sealed class PendingCardPlacement
    {
        /// Card currently moved into the play view.
        public GameObject card;
        /// Card's original parent before staging.
        public Transform originalParent;
        public Vector3 originalLocalPosition;
        public Quaternion originalLocalRotation;
        public Vector3 originalLocalScale;
        public Vector3 zoomedInLocalPosition;
        public PlayedCardSet targetSet;
    }

    public List<GameObject> cardsInPlay = new List<GameObject>();
    [SerializeField] private List<PlayedCardSet> playedCardSets = new List<PlayedCardSet>();
    [SerializeField] private List<PlayedCardSet> opponentPlayedCardSets = new List<PlayedCardSet>();
    private readonly List<PendingCardPlacement> pendingCardPlacements = new List<PendingCardPlacement>();
    private readonly List<GameObject> opponentCardsInPlay = new List<GameObject>();
    private HandManager zoomedInHandManager;
    private GameObject selectedPendingCard;
    private PlayedCardSet selectedTargetCombo;

    [Header("Card Layout")]
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private Transform playedCardsParent;
    [SerializeField] private GameObject playPositionReference;
    [SerializeField] private Transform zoomedInCardPositionReference;
    [SerializeField] private float fanSpread = 7.55f;
    [SerializeField] private float cardSpacing = 100f;
    [SerializeField] private float spaceBetweenCardSets = 250f;
    [SerializeField] private Vector3 firstRowPositionOffset = Vector3.zero;
    [SerializeField] private Vector3 nextRowPositionOffset = new Vector3(0f, 160f, 0f);
    [SerializeField, Min(1)] private int maxCardSetsPerRow = 6;
    [SerializeField, Min(0f)] private float scaleReductionPerSet = 0.1f;
    [SerializeField] private float verticalSpacing = 100f;
    [SerializeField] private Vector3 cardScale = Vector3.one;
    [SerializeField] private bool updatePlayedCardPositionsContinuously;

    [Header("Opponent Card Layout")]
    [SerializeField] private GameObject opponentPlayPositionReference;
    [SerializeField] private float opponentFanSpread = 7.55f;
    [SerializeField] private float opponentCardSpacing = 100f;
    [SerializeField] private float opponentSpaceBetweenCardSets = 250f;
    [SerializeField] private Vector3 opponentFirstRowPositionOffset = Vector3.zero;
    [SerializeField] private Vector3 opponentNextRowPositionOffset = new Vector3(0f, 160f, 0f);
    [SerializeField, Min(1)] private int opponentMaxCardSetsPerRow = 6;
    [SerializeField, Min(0f)] private float opponentScaleReductionPerSet = 0.1f;
    [SerializeField] private float opponentVerticalSpacing = 100f;
    [SerializeField] private Vector3 opponentCardScale = Vector3.one;

    /// Scale applied to cards in the play area.
    public Vector3 CardScale => cardScale;

    /// Registers and lays out an opponent combo without applying the human scoring flow.
    public bool AddOpponentCombo(IReadOnlyList<GameObject> comboCards, ComboType comboType)
    {
        if (comboCards == null || comboCards.Count == 0)
        {
            Debug.LogError("Cannot add an opponent combo to the table: no cards were supplied.", this);
            return false;
        }

        if (playedCardsParent == null)
        {
            Debug.LogError("Cannot add an opponent combo to the table: Played Cards Parent is not assigned.", this);
            return false;
        }

        if (opponentPlayPositionReference == null)
        {
            Debug.LogWarning(
                "No Opponent Play Position Reference is assigned; opponent cards will use the player layout settings.",
                this);
        }

        HashSet<GameObject> uniqueCards = new HashSet<GameObject>();
        foreach (GameObject card in comboCards)
        {
            if (card == null || !uniqueCards.Add(card) || cardsInPlay.Contains(card))
            {
                Debug.LogError("Cannot add an opponent combo to the table: a card is missing or already registered.", this);
                return false;
            }
        }

        PlayedCardSet opponentSet = new PlayedCardSet
        {
            cards = new List<GameObject>(comboCards),
            type = comboType
        };
        foreach (GameObject card in opponentSet.cards)
        {
            card.transform.SetParent(playedCardsParent, false);
            card.transform.SetAsLastSibling();
            cardsInPlay.Add(card);
            opponentCardsInPlay.Add(card);

            CardMovement movement = card.GetComponent<CardMovement>();
            if (movement != null)
            {
                movement.MarkAsPlayed(true);
            }
        }

        opponentPlayedCardSets.Add(opponentSet);
        UpdatePlayedCardPositions();
        Debug.Log($"[AI Play] Added {opponentSet.cards.Count} opponent card(s) to the shared table.", this);
        return true;
    }

    /// Refreshes played-card layouts when continuous layout updates are enabled.
    private void Update()
    {
        if (updatePlayedCardPositionsContinuously)
        {
            UpdatePlayedCardPositions();
        }
    }

        /// Moves scoring-hand cards onto the table and begins zoomed-in play view.
        public bool BeginZoomedInView(HandManager handManager)
        {
            if (handManager == null)
            {
                Debug.LogError("Cannot enter the zoomed-in view: assign a HandManager.", this);
                return false;
            }

            if (scoreManager == null)
            {
                Debug.LogError("Cannot move scoring-hand cards to the table: assign a ScoreManager in the PlayManager.", this);
                return false;
            }

            if (playedCardsParent == null)
            {
                Debug.LogError("Cannot move scoring-hand cards to the table: assign a Played Cards Parent in the PlayManager.", this);
                return false;
            }

            if (zoomedInCardPositionReference == null)
            {
                Debug.LogError("Cannot move scoring-hand cards to the table: assign a Zoomed In Card Position Reference.", this);
                return false;
            }

            ClearZoomedInComboSelection();
            zoomedInHandManager = handManager;
            List<GameObject> scoringCards = new List<GameObject>(scoreManager.cardsInPlay);
            foreach (GameObject card in scoringCards)
            {
                if (card == null)
                {
                    continue;
                }

                PendingCardPlacement placement = new PendingCardPlacement
                {
                    card = card,
                    originalParent = card.transform.parent,
                    originalLocalPosition = card.transform.localPosition,
                    originalLocalRotation = card.transform.localRotation,
                    originalLocalScale = card.transform.localScale
                };
                pendingCardPlacements.Add(placement);
                scoreManager.RemovePlayedCard(card);
                card.transform.SetParent(playedCardsParent, false);
                card.transform.SetAsLastSibling();
            }

            UpdateZoomedInCardPositions();
            return true;
        }

        /// Restores every staged card to the scoring hand and ends zoomed-in view.
        public void EndZoomedInView()
        {
            ClearZoomedInComboSelection();
            if (pendingCardPlacements.Count == 0)
            {
                zoomedInHandManager = null;
                return;
            }

            CardMovement.HideInvalidComboIndicator();
            foreach (PendingCardPlacement placement in pendingCardPlacements)
            {
                if (placement.card == null)
                {
                    continue;
                }

                if (placement.targetSet != null)
                {
                    placement.targetSet.cards.Remove(placement.card);
                    cardsInPlay.Remove(placement.card);
                }

                if (scoreManager != null && !scoreManager.cardsInPlay.Contains(placement.card))
                {
                    scoreManager.AddPlayedCard(placement.card);
                }

                if (placement.originalParent == null)
                {
                    Debug.LogError($"Cannot restore {placement.card.name}: its original parent no longer exists.", placement.card);
                    continue;
                }

                placement.card.transform.SetParent(placement.originalParent, false);
                placement.card.transform.localPosition = placement.originalLocalPosition;
                placement.card.transform.localRotation = placement.originalLocalRotation;
                placement.card.transform.localScale = placement.originalLocalScale;
            }

            pendingCardPlacements.Clear();
            zoomedInHandManager = null;
            UpdatePlayedCardPositions();
        }

        /// Selects a pending card and a table combo using clicks in the zoomed-in view.
        public void HandleZoomedInCardClick(GameObject clickedCard)
        {
            if (zoomedInHandManager == null
                || !zoomedInHandManager.IsZoomedIn
                || clickedCard == null)
            {
                return;
            }

            PendingCardPlacement pendingCard = pendingCardPlacements.Find(item => item.card == clickedCard);
            if (pendingCard != null)
            {
                if (selectedPendingCard == clickedCard)
                {
                    SetCardComboSelectionHighlight(selectedPendingCard, false);
                    selectedPendingCard = null;
                    Debug.Log("[Combo Selection] Cleared the selected card.", this);
                    return;
                }

                SetCardComboSelectionHighlight(selectedPendingCard, false);
                selectedPendingCard = clickedCard;
                SetCardComboSelectionHighlight(selectedPendingCard, true);
                if (selectedTargetCombo == null)
                {
                    Debug.Log(
                        $"[Combo Selection] Selected {clickedCard.name}. Click a table combo to add it there.",
                        clickedCard);
                    return;
                }

                TryStageSelectedCardInCombo();
                return;
            }

            PlayedCardSet clickedCombo = FindPlayedCardSet(clickedCard);
            if (clickedCombo == null)
            {
                Debug.LogWarning(
                    $"[Combo Selection] {clickedCard.name} is not a pending card or a table combo card.",
                    clickedCard);
                return;
            }

            if (selectedTargetCombo == clickedCombo)
            {
                SetComboSelectionHighlight(selectedTargetCombo, false);
                selectedTargetCombo = null;
                Debug.Log("[Combo Selection] Cleared the selected target combo.", this);
                return;
            }

            SetComboSelectionHighlight(selectedTargetCombo, false);
            selectedTargetCombo = clickedCombo;
            SetComboSelectionHighlight(selectedTargetCombo, true);
            if (selectedPendingCard == null)
            {
                Debug.Log(
                    $"[Combo Selection] Selected a table combo. Click a pending card to add it.",
                    this);
                return;
            }

            TryStageSelectedCardInCombo();
        }

        /// Stages a hand card beside an existing combo or pending target card.
        public bool TryStageCardForCombo(GameObject card, GameObject targetCard)
        {
            if (zoomedInHandManager == null || !zoomedInHandManager.IsZoomedIn)
            {
                return false;
            }

            PendingCardPlacement placement = pendingCardPlacements.Find(item => item.card == card);
            if (placement == null || targetCard == null || card == targetCard)
            {
                return false;
            }

            PlayedCardSet targetSet = FindPlayedCardSet(targetCard);
            if (targetSet == null)
            {
                PendingCardPlacement pendingTarget = pendingCardPlacements.Find(item => item.card == targetCard);
                targetSet = pendingTarget != null ? pendingTarget.targetSet : null;
            }

            if (targetSet == null)
            {
                return false;
            }

            if (targetSet.cards == null)
            {
                Debug.LogError("Cannot add a card to a table combo: the target combo has no card list.", this);
                return false;
            }

            if (placement.targetSet != null && placement.targetSet != targetSet)
            {
                Debug.LogWarning("A staged card cannot be moved between existing combos.", this);
                return false;
            }

            if (targetSet.cards.Contains(card))
            {
                return true;
            }

            List<GameObject> proposedCards = new List<GameObject>(targetSet.cards);
            foreach (PendingCardPlacement stagedPlacement in pendingCardPlacements)
            {
                if (stagedPlacement != placement
                    && stagedPlacement.targetSet == targetSet
                    && stagedPlacement.card != null)
                {
                    if (!proposedCards.Contains(stagedPlacement.card))
                    {
                        proposedCards.Add(stagedPlacement.card);
                    }
                }
            }

            proposedCards.Add(card);
            if (!IsValidCombo(proposedCards, targetSet.type, out ComboType validatedType))
            {
                return false;
            }

            targetSet.type = validatedType;
            placement.targetSet = targetSet;
            targetSet.cards.Add(card);
            if (!cardsInPlay.Contains(card))
            {
                cardsInPlay.Add(card);
            }

            UpdatePlayedCardPositions();
            return true;
        }

        private void TryStageSelectedCardInCombo()
        {
            if (selectedPendingCard == null || selectedTargetCombo == null)
            {
                return;
            }

            GameObject targetCard = GetComboAnchor(selectedTargetCombo);
            if (targetCard == null)
            {
                Debug.LogError("Cannot add a card to the selected combo: it has no valid cards.", this);
                return;
            }

            if (!TryStageCardForCombo(selectedPendingCard, targetCard))
            {
                CardMovement selectedMovement = selectedPendingCard.GetComponent<CardMovement>();
                selectedMovement?.ShowInvalidComboIndicator();
                Debug.LogWarning(
                    $"[Combo Selection] {selectedPendingCard.name} cannot be added to the selected combo.",
                    selectedPendingCard);
                return;
            }

            GameObject stagedCard = selectedPendingCard;
            selectedPendingCard = null;
            SetCardComboSelectionHighlight(stagedCard, false);
            SetComboSelectionHighlight(selectedTargetCombo, true);
            Debug.Log(
                $"[Combo Selection] Added {stagedCard.name} to the selected combo.",
                stagedCard);
        }

        private static GameObject GetComboAnchor(PlayedCardSet combo)
        {
            if (combo == null || combo.cards == null)
            {
                return null;
            }

            foreach (GameObject card in combo.cards)
            {
                if (card != null)
                {
                    return card;
                }
            }

            return null;
        }

        private void ClearZoomedInComboSelection()
        {
            SetCardComboSelectionHighlight(selectedPendingCard, false);
            SetComboSelectionHighlight(selectedTargetCombo, false);
            selectedPendingCard = null;
            selectedTargetCombo = null;
        }

        private void SetComboSelectionHighlight(PlayedCardSet combo, bool highlighted)
        {
            if (combo == null)
            {
                return;
            }

            if (combo.cards != null)
            {
                foreach (GameObject card in combo.cards)
                {
                    SetCardComboSelectionHighlight(card, highlighted);
                }
            }

            foreach (PendingCardPlacement placement in pendingCardPlacements)
            {
                if (placement.targetSet == combo)
                {
                    SetCardComboSelectionHighlight(placement.card, highlighted);
                }
            }
        }

        private static void SetCardComboSelectionHighlight(GameObject card, bool highlighted)
        {
            if (card == null)
            {
                return;
            }

            CardMovement movement = card.GetComponent<CardMovement>();
            if (movement != null)
            {
                movement.SetComboSelectionHighlight(highlighted);
            }
        }

        /// Validates staged cards and updates visual feedback for invalid combinations.
        public void ValidateZoomedInCards(HandManager handManager)
        {
            if (handManager == null || handManager != zoomedInHandManager || !handManager.IsZoomedIn)
            {
                return;
            }

            ClearZoomedInComboSelection();
            CardMovement.HideInvalidComboIndicator();
            if (pendingCardPlacements.Count == 0)
            {
                return;
            }

            List<GameObject> invalidCards = new List<GameObject>();
            HashSet<PlayedCardSet> checkedSets = new HashSet<PlayedCardSet>();
            foreach (PendingCardPlacement placement in pendingCardPlacements)
            {
                PlayedCardSet targetSet = placement.targetSet;
                if (targetSet == null || !checkedSets.Add(targetSet))
                {
                    continue;
                }

                List<GameObject> cardsInCombo = new List<GameObject>(targetSet.cards);
                foreach (PendingCardPlacement addition in pendingCardPlacements)
                {
                    if (addition.targetSet == targetSet
                        && addition.card != null
                        && !cardsInCombo.Contains(addition.card))
                    {
                        cardsInCombo.Add(addition.card);
                    }
                }

                if (!IsValidCombo(cardsInCombo, targetSet.type, out ComboType validatedType))
                {
                    foreach (PendingCardPlacement addition in pendingCardPlacements)
                    {
                        if (addition.targetSet == targetSet && addition.card != null)
                        {
                            invalidCards.Add(addition.card);
                        }
                    }
                }
                else
                {
                    targetSet.type = validatedType;
                }
            }

            List<GameObject> unassignedCards = new List<GameObject>();
            foreach (PendingCardPlacement placement in pendingCardPlacements)
            {
                if (placement.targetSet == null && placement.card != null)
                {
                    unassignedCards.Add(placement.card);
                }
            }

            if (unassignedCards.Count > 0)
            {
                invalidCards.AddRange(GetCardsNotInValidCombos(unassignedCards));
            }

            if (invalidCards.Count > 0)
            {
                ShowInvalidComboIndicators(invalidCards);
                foreach (PendingCardPlacement placement in pendingCardPlacements)
                {
                    if (invalidCards.Contains(placement.card))
                    {
                        if (placement.targetSet != null)
                        {
                            placement.targetSet.cards.Remove(placement.card);
                            cardsInPlay.Remove(placement.card);
                        }

                        CardMovement movement = placement.card.GetComponent<CardMovement>();
                        if (movement != null)
                        {
                            movement.SetDragReturnPosition(placement.zoomedInLocalPosition);
                        }
                        else
                        {
                            placement.card.transform.localPosition = placement.zoomedInLocalPosition;
                        }

                        placement.targetSet = null;
                    }
                }

                UpdatePlayedCardPositions();
                return;
            }

            List<GameObject> unassignedValidCards = new List<GameObject>();
            foreach (PendingCardPlacement placement in pendingCardPlacements)
            {
                if (placement.targetSet == null && placement.card != null)
                {
                    unassignedValidCards.Add(placement.card);
                }
            }

            foreach (PendingCardPlacement placement in pendingCardPlacements)
            {
                if (placement.card == null)
                {
                    continue;
                }

                if (placement.targetSet != null)
                {
                    if (!placement.targetSet.cards.Contains(placement.card))
                    {
                        placement.targetSet.cards.Add(placement.card);
                    }
                }

                if (!cardsInPlay.Contains(placement.card))
                {
                    cardsInPlay.Add(placement.card);
                }

                CardMovement movement = placement.card.GetComponent<CardMovement>();
                if (movement != null)
                {
                    movement.MarkAsPlayed(true);
                }
            }

            if (unassignedValidCards.Count > 0)
            {
                PlayedCardSet newSet = new PlayedCardSet
                {
                    cards = unassignedValidCards,
                    type = DetermineComboType(unassignedValidCards)
                };
                playedCardSets.Add(newSet);
            }

            int scoreToAdd = CalculateScoringHandScore(unassignedValidCards);
            HashSet<PlayedCardSet> scoredSets = new HashSet<PlayedCardSet>();
            foreach (PendingCardPlacement placement in pendingCardPlacements)
            {
                if (placement.targetSet != null && scoredSets.Add(placement.targetSet))
                {
                    scoreToAdd += CalculateAddedComboCardScore(placement.targetSet);
                }
            }

            if (scoreManager != null)
            {
                scoreManager.AddToTotalScore(scoreToAdd);
            }

            AudioManager.RequestCue(AudioManager.Cue.CardPlaced);
            pendingCardPlacements.Clear();
            UpdatePlayedCardPositions();
        }

        private void UpdateZoomedInCardPositions()
        {
            Vector3 referencePosition = playedCardsParent.InverseTransformPoint(zoomedInCardPositionReference.position);
            float centeredStart = (pendingCardPlacements.Count - 1) / 2f;
            for (int i = 0; i < pendingCardPlacements.Count; i++)
            {
                PendingCardPlacement placement = pendingCardPlacements[i];
                placement.zoomedInLocalPosition = referencePosition
                    + Vector3.right * (cardSpacing * (i - centeredStart));
                placement.card.transform.localPosition = placement.zoomedInLocalPosition;
                placement.card.transform.localRotation = Quaternion.identity;
                placement.card.transform.localScale = cardScale;
            }
        }

        private PlayedCardSet FindPlayedCardSet(GameObject card)
        {
            foreach (PlayedCardSet set in playedCardSets)
            {
                if (set != null && set.cards != null && set.cards.Contains(card))
                {
                    return set;
                }
            }

            return null;
        }

        private bool IsValidCombo(List<GameObject> cards, ComboType preferredType, out ComboType validatedType)
        {
            validatedType = preferredType;
            List<CardInstance> instances = new List<CardInstance>(cards.Count);
            foreach (GameObject card in cards)
            {
                if (!TryCreateCardInstance(card, out CardInstance instance))
                {
                    return false;
                }

                instances.Add(instance);
            }

            ComboValidationResult validation = comboValidator.CanCreateCombo(instances, preferredType, null);
            if (validation.IsValid)
            {
                return true;
            }

            ComboType alternateType = preferredType == ComboType.Set ? ComboType.Straight : ComboType.Set;
            validation = comboValidator.CanCreateCombo(instances, alternateType, null);
            if (validation.IsValid)
            {
                validatedType = alternateType;
                return true;
            }

            return false;
        }

        private int CalculateScoringHandScore(List<GameObject> cards)
        {
            if (cards.Count == 0)
            {
                return 0;
            }

            List<CardInstance> instances = new List<CardInstance>(cards.Count);
            foreach (GameObject card in cards)
            {
                if (!TryCreateCardInstance(card, out CardInstance instance))
                {
                    return 0;
                }

                instances.Add(instance);
            }

            ComboType comboType = ComboType.Set;
            ComboValidationResult validation = comboValidator.CanCreateCombo(instances, comboType, null);
            if (!validation.IsValid)
            {
                comboType = ComboType.Straight;
                validation = comboValidator.CanCreateCombo(instances, comboType, null);
            }

            float score = 0f;
            foreach (CardInstance card in instances)
            {
                int cardScore = validation.IsValid
                    ? validation.ScoringContext.GetCardScore(card, instances)
                    : card.EffectiveValue;
                score += validation.IsValid && scoreManager != null
                    ? scoreManager.GetCharmAdjustedCardScore(card, comboType, cardScore)
                    : cardScore;
            }

            return validation.IsValid && scoreManager != null
                ? scoreManager.ApplyComboScoreMultiplier(
                    score,
                    comboType,
                    CardsShareSuit(instances),
                    comboType == ComboType.Straight ? instances.Count : 0)
                : Mathf.RoundToInt(score);
        }

        private int CalculateAddedComboCardScore(PlayedCardSet targetSet)
        {
            List<CardInstance> instances = new List<CardInstance>(targetSet.cards.Count);
            foreach (GameObject card in targetSet.cards)
            {
                if (!TryCreateCardInstance(card, out CardInstance instance))
                {
                    return 0;
                }

                instances.Add(instance);
            }

            ComboType comboType = targetSet.type;
            ComboValidationResult validation = comboValidator.CanCreateCombo(instances, comboType, null);
            if (!validation.IsValid)
            {
                comboType = targetSet.type == ComboType.Set ? ComboType.Straight : ComboType.Set;
                validation = comboValidator.CanCreateCombo(instances, comboType, null);
            }

            if (!validation.IsValid)
            {
                Debug.LogError("Cannot calculate a played card's score: the updated table combo is invalid.", this);
                return 0;
            }

            float score = 0f;
            int scoredCardCount = 0;
            foreach (PendingCardPlacement placement in pendingCardPlacements)
            {
                if (placement.targetSet != targetSet || placement.card == null)
                {
                    continue;
                }

                int cardIndex = targetSet.cards.IndexOf(placement.card);
                if (cardIndex >= 0)
                {
                    CardInstance card = instances[cardIndex];
                    int cardScore = validation.ScoringContext.GetCardScore(card, instances);
                    score += scoreManager != null
                        ? scoreManager.GetCharmAdjustedCardScore(card, comboType, cardScore)
                        : cardScore;
                    scoredCardCount++;
                }
            }

            return scoreManager != null
                ? scoreManager.ApplyComboScoreMultiplier(
                    score,
                    comboType,
                    CardsShareSuit(instances),
                    comboType == ComboType.Straight ? scoredCardCount : 0)
                : Mathf.RoundToInt(score);
        }

        private static bool CardsShareSuit(List<CardInstance> cards)
        {
            if (cards.Count < 2)
            {
                return false;
            }

            Suit firstSuit = default(Suit);
            for (int i = 0; i < cards.Count; i++)
            {
                Card definition = cards[i].Definition;
                if (definition.suit == null || definition.suit.Count == 0)
                {
                    return false;
                }

                if (i == 0)
                {
                    firstSuit = cards[i].Suit;
                }
                else if (cards[i].Suit != firstSuit)
                {
                    return false;
                }
            }

            return true;
        }

        private bool TryCreateCardInstance(GameObject card, out CardInstance instance)
        {
            CardDisplay display = card != null ? card.GetComponent<CardDisplay>() : null;
            if (display == null || display.cardData == null)
            {
                Debug.LogError("Cannot process a table card: it is missing its CardDisplay or card data.", card);
                instance = null;
                return false;
            }

            Card definition = display.cardData;
            instance = new CardInstance
            {
                InstanceId = card.GetInstanceID().ToString(),
                Definition = definition,
                Rank = definition.cardRank,
                Suit = definition.suit != null && definition.suit.Count > 0 ? definition.suit[0] : default(Suit),
                Type = definition.cardType != null && definition.cardType.Count > 0
                    ? definition.cardType[0]
                    : CardType.Number
            };
            return true;
        }

        private ComboType DetermineComboType(List<GameObject> cards)
        {
            return IsValidCombo(cards, ComboType.Set, out ComboType type) ? type : ComboType.Straight;
        }

    /// Commits all valid staged cards as played combos.
    public void PlaySelectedCards(HandManager handManager)
    {
        CardMovement.HideInvalidComboIndicator();

        if (handManager == null)
        {
            Debug.LogError("Cannot play selected cards: assign a HandManager.", this);
            return;
        }

        if (playPositionReference == null)
        {
            Debug.LogError("Cannot play selected cards: assign a Play Position Reference.", this);
            return;
        }

        List<GameObject> cardsToPlay = new List<GameObject>();
        if (scoreManager != null)
        {
            cardsToPlay.AddRange(scoreManager.cardsInPlay);
        }
        else
        {
            Debug.LogError("Cannot move scored cards: assign a ScoreManager in the PlayManager.", this);
        }

        foreach (GameObject card in handManager.cardsInHand)
        {
            CardMovement movement = card != null ? card.GetComponent<CardMovement>() : null;
            if (movement != null && movement.IsSelected && !cardsToPlay.Contains(card))
            {
                cardsToPlay.Add(card);
            }
        }

        if (cardsToPlay.Count == 0)
        {
            return;
        }

        List<GameObject> invalidCards = GetCardsNotInValidCombos(cardsToPlay);
        if (invalidCards.Count > 0)
        {
            Debug.LogError(
                $"Cannot play cards: {invalidCards.Count} card(s) do not belong to a valid set or straight.",
                this);
            ShowInvalidComboIndicators(invalidCards);
            return;
        }

        AddPlayedCardSet(cardsToPlay);
    }

    private List<GameObject> GetCardsNotInValidCombos(List<GameObject> cards)
    {
        List<GameObject> cardsWithData = new List<GameObject>(cards.Count);
        List<CardInstance> cardInstances = new List<CardInstance>(cards.Count);
        List<GameObject> invalidCards = new List<GameObject>();
        foreach (GameObject card in cards)
        {
            CardDisplay cardDisplay = card != null ? card.GetComponent<CardDisplay>() : null;
            if (cardDisplay == null || cardDisplay.cardData == null)
            {
                Debug.LogError("Cannot validate played cards: a card is missing its CardDisplay or card data.", this);
                if (card != null)
                {
                    invalidCards.Add(card);
                }

                continue;
            }

            Card definition = cardDisplay.cardData;
            CardType cardType = definition.cardType != null && definition.cardType.Count > 0
                ? definition.cardType[0]
                : CardType.Number;
            Suit suit = definition.suit != null && definition.suit.Count > 0
                ? definition.suit[0]
                : default(Suit);

            cardInstances.Add(new CardInstance
            {
                InstanceId = card.GetInstanceID().ToString(),
                Definition = definition,
                Rank = definition.cardRank,
                Suit = suit,
                Type = cardType
            });
            cardsWithData.Add(card);
        }

        List<ValidComboCandidate> candidates = new List<ValidComboCandidate>();
        CollectValidComboCandidates(cardInstances, 0, new List<int>(), candidates);
        candidates.Sort((left, right) => right.cardIndices.Count.CompareTo(left.cardIndices.Count));

        bool[] available = new bool[cardInstances.Count];
        bool[] bestCoverage = new bool[cardInstances.Count];
        int bestCoverageCount = -1;
        FindBestComboCoverage(candidates, available, new bool[cardInstances.Count], 0, 0, bestCoverage, ref bestCoverageCount);

        for (int i = 0; i < bestCoverage.Length; i++)
        {
            if (!bestCoverage[i])
            {
                invalidCards.Add(cardsWithData[i]);
            }
        }

        return invalidCards;
    }

    private void CollectValidComboCandidates(
        List<CardInstance> cards,
        int startIndex,
        List<int> currentIndices,
        List<ValidComboCandidate> candidates)
    {
        if (currentIndices.Count >= Mathf.Min(comboValidator.MinimumSetCount, comboValidator.MinimumStraightCount))
        {
            List<CardInstance> candidateCards = new List<CardInstance>(currentIndices.Count);
            foreach (int index in currentIndices)
            {
                candidateCards.Add(cards[index]);
            }

            if (comboValidator.CanCreateCombo(candidateCards, ComboType.Set, null).IsValid
                || comboValidator.CanCreateCombo(candidateCards, ComboType.Straight, null).IsValid)
            {
                candidates.Add(new ValidComboCandidate
                {
                    cardIndices = new List<int>(currentIndices)
                });
            }
        }

        for (int i = startIndex; i < cards.Count; i++)
        {
            currentIndices.Add(i);
            CollectValidComboCandidates(cards, i + 1, currentIndices, candidates);
            currentIndices.RemoveAt(currentIndices.Count - 1);
        }
    }

    private void FindBestComboCoverage(
        List<ValidComboCandidate> candidates,
        bool[] unavailable,
        bool[] covered,
        int decidedCount,
        int coveredCount,
        bool[] bestCoverage,
        ref int bestCoverageCount)
    {
        if (coveredCount + unavailable.Length - decidedCount <= bestCoverageCount)
        {
            return;
        }

        int firstAvailableIndex = System.Array.FindIndex(unavailable, unavailableCard => !unavailableCard);
        if (firstAvailableIndex < 0)
        {
            bestCoverageCount = coveredCount;
            System.Array.Copy(covered, bestCoverage, covered.Length);
            return;
        }

        foreach (ValidComboCandidate candidate in candidates)
        {
            if (!candidate.cardIndices.Contains(firstAvailableIndex))
            {
                continue;
            }

            bool canUseCandidate = true;
            foreach (int index in candidate.cardIndices)
            {
                if (unavailable[index])
                {
                    canUseCandidate = false;
                    break;
                }
            }

            if (!canUseCandidate)
            {
                continue;
            }

            foreach (int index in candidate.cardIndices)
            {
                unavailable[index] = true;
                covered[index] = true;
            }

            FindBestComboCoverage(
                candidates,
                unavailable,
                covered,
                decidedCount + candidate.cardIndices.Count,
                coveredCount + candidate.cardIndices.Count,
                bestCoverage,
                ref bestCoverageCount);

            foreach (int index in candidate.cardIndices)
            {
                unavailable[index] = false;
                covered[index] = false;
            }
        }

        unavailable[firstAvailableIndex] = true;
        FindBestComboCoverage(
            candidates,
            unavailable,
            covered,
            decidedCount + 1,
            coveredCount,
            bestCoverage,
            ref bestCoverageCount);
        unavailable[firstAvailableIndex] = false;
    }

    private void ShowInvalidComboIndicators(List<GameObject> cards)
    {
        foreach (GameObject card in cards)
        {
            CardMovement movement = card != null ? card.GetComponent<CardMovement>() : null;
            if (movement == null)
            {
                Debug.LogError("Cannot show invalid combo feedback: a card is missing its CardMovement.", this);
                continue;
            }

            movement.ShowInvalidComboIndicator();
        }
    }

    /// Adds a card to the play area and creates or updates its played-card set.
    public bool AddPlayedCard(GameObject card)
    {
        if (card == null)
        {
            Debug.LogError("Cannot add a null card to the play area.", this);
            return false;
        }

        if (cardsInPlay.Contains(card))
        {
            return true;
        }

        return AddPlayedCardSet(new List<GameObject> { card });
    }

    private bool AddPlayedCardSet(List<GameObject> cards)
    {
        if (playedCardsParent == null)
        {
            Debug.LogError("Cannot add played cards: assign a Played Cards Parent in the PlayManager.", this);
            return false;
        }

        int scoreForTurn = scoreManager != null ? scoreManager.CurrentScoringHandScore : 0;
        PlayedCardSet newSet = new PlayedCardSet();
        foreach (GameObject card in cards)
        {
            if (card == null || cardsInPlay.Contains(card))
            {
                continue;
            }

            card.transform.SetParent(playedCardsParent, false);
            card.transform.SetAsLastSibling();
            cardsInPlay.Add(card);
            newSet.cards.Add(card);

            if (scoreManager != null)
            {
                scoreManager.RemovePlayedCard(card);
            }

            CardMovement movement = card.GetComponent<CardMovement>();
            if (movement != null)
            {
                movement.MarkAsPlayed(true);
            }
        }

        if (newSet.cards.Count > 0)
        {
            newSet.type = DetermineComboType(newSet.cards);
            playedCardSets.Add(newSet);
            if (scoreManager != null)
            {
                scoreManager.AddToTotalScore(scoreForTurn);
            }

            AudioManager.RequestCue(AudioManager.Cue.CardPlaced);
            UpdatePlayedCardPositions();
        }

        return true;
    }

    private void UpdatePlayedCardPositions()
    {
        cardsInPlay.RemoveAll(card => card == null);
        opponentCardsInPlay.RemoveAll(card => card == null || !cardsInPlay.Contains(card));

        List<GameObject> playerCards = cardsInPlay.FindAll(card => !opponentCardsInPlay.Contains(card));
        UpdateCardSetPositions(
            playedCardSets,
            playerCards,
            playPositionReference,
            fanSpread,
            cardSpacing,
            spaceBetweenCardSets,
            firstRowPositionOffset,
            nextRowPositionOffset,
            maxCardSetsPerRow,
            scaleReductionPerSet,
            verticalSpacing,
            cardScale);

        bool hasOpponentPosition = opponentPlayPositionReference != null;
        UpdateCardSetPositions(
            opponentPlayedCardSets,
            new List<GameObject>(opponentCardsInPlay),
            hasOpponentPosition ? opponentPlayPositionReference : playPositionReference,
            hasOpponentPosition ? opponentFanSpread : fanSpread,
            hasOpponentPosition ? opponentCardSpacing : cardSpacing,
            hasOpponentPosition ? opponentSpaceBetweenCardSets : spaceBetweenCardSets,
            hasOpponentPosition ? opponentFirstRowPositionOffset : firstRowPositionOffset,
            hasOpponentPosition ? opponentNextRowPositionOffset : nextRowPositionOffset,
            hasOpponentPosition ? opponentMaxCardSetsPerRow : maxCardSetsPerRow,
            hasOpponentPosition ? opponentScaleReductionPerSet : scaleReductionPerSet,
            hasOpponentPosition ? opponentVerticalSpacing : verticalSpacing,
            hasOpponentPosition ? opponentCardScale : cardScale);
    }

    private void UpdateCardSetPositions(
        List<PlayedCardSet> cardSets,
        List<GameObject> cards,
        GameObject positionReference,
        float layoutFanSpread,
        float layoutCardSpacing,
        float layoutSpaceBetweenSets,
        Vector3 layoutFirstRowOffset,
        Vector3 layoutNextRowOffset,
        int layoutMaxSetsPerRow,
        float layoutScaleReductionPerSet,
        float layoutVerticalSpacing,
        Vector3 layoutCardScale)
    {
        cardSets.RemoveAll(set => set == null);
        foreach (PlayedCardSet set in cardSets)
        {
            if (set.cards == null)
            {
                set.cards = new List<GameObject>();
            }

            set.cards.RemoveAll(card => card == null || !cards.Contains(card));
        }

        PlayedCardSet ungroupedCards = new PlayedCardSet();
        foreach (GameObject card in cards)
        {
            bool isGrouped = false;
            foreach (PlayedCardSet set in cardSets)
            {
                if (set.cards.Contains(card))
                {
                    isGrouped = true;
                    break;
                }
            }

            if (!isGrouped)
            {
                ungroupedCards.cards.Add(card);
            }
        }

        if (ungroupedCards.cards.Count > 0)
        {
            cardSets.Add(ungroupedCards);
        }

        cardSets.RemoveAll(set => set.cards.Count == 0);
        if (cards.Count == 0)
        {
            return;
        }

        float scaleMultiplier = 1f
            / (1f + Mathf.Max(0f, layoutScaleReductionPerSet) * (cardSets.Count - 1));
        Vector3 currentCardScale = layoutCardScale * scaleMultiplier;
        int setsPerRow = Mathf.Max(1, layoutMaxSetsPerRow);
        foreach (GameObject card in cards)
        {
            card.transform.localScale = currentCardScale;
        }

        if (playedCardsParent == null || positionReference == null)
        {
            return;
        }

        Vector3 referencePosition = playedCardsParent.InverseTransformPoint(positionReference.transform.position);
        float scaledCardSpacing = layoutCardSpacing * scaleMultiplier;
        float scaledSetSpacing = layoutSpaceBetweenSets * scaleMultiplier;
        for (int rowStart = 0; rowStart < cardSets.Count; rowStart += setsPerRow)
        {
            int rowEnd = Mathf.Min(rowStart + setsPerRow, cardSets.Count);
            float totalWidth = 0f;
            for (int setIndex = rowStart; setIndex < rowEnd; setIndex++)
            {
                totalWidth += scaledCardSpacing * (cardSets[setIndex].cards.Count - 1);
            }

            totalWidth += scaledSetSpacing * Mathf.Max(0, rowEnd - rowStart - 1);
            float nextSetStart = -totalWidth / 2f;
            int rowIndex = rowStart / setsPerRow;
            Vector3 rowPositionOffset = (layoutFirstRowOffset + layoutNextRowOffset * rowIndex) * scaleMultiplier;
            for (int setIndex = rowStart; setIndex < rowEnd; setIndex++)
            {
                PlayedCardSet set = cardSets[setIndex];
                int cardCount = set.cards.Count;
                float setWidth = scaledCardSpacing * (cardCount - 1);
                float setCenter = nextSetStart + setWidth / 2f;
                for (int i = 0; i < cardCount; i++)
                {
                    float centeredIndex = i - (cardCount - 1) / 2f;
                    float normalizedPosition = cardCount > 1 ? 2f * i / (cardCount - 1) - 1f : 0f;
                    float verticalOffset = layoutVerticalSpacing * scaleMultiplier
                        * (1f - normalizedPosition * normalizedPosition);
                    GameObject card = set.cards[i];
                    card.transform.localRotation = Quaternion.Euler(0f, 0f, layoutFanSpread * centeredIndex);
                    card.transform.localPosition = referencePosition
                        + rowPositionOffset
                        + new Vector3(setCenter + scaledCardSpacing * centeredIndex, verticalOffset, 0f);
                }

                nextSetStart += setWidth;
                if (setIndex + 1 < rowEnd)
                {
                    nextSetStart += scaledSetSpacing;
                }
            }
        }
    }
}