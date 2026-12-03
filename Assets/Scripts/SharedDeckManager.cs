using System.Collections.Generic;
using UnityEngine;
using LifeAfter;
using WildCardStudio;

/// Combines player and AI decks, deals opening hands, and seeds the draw pile.
public sealed class SharedDeckManager : MonoBehaviour
{
    [SerializeField] private DeckManager deckManager;
    [SerializeField] private HandManager humanHand;
    [SerializeField] private AIController aiController;
    [SerializeField] private GameController gameController;
    [Header("Runtime Card Display")]
    [SerializeField, Tooltip("Shuffled cards from both decks before opening hands are dealt.")]
    private List<Card> sharedDeckCards = new List<Card>();
    [SerializeField, Tooltip("Cards dealt to the human player's opening hand.")]
    private List<Card> humanStartingHandCards = new List<Card>();
    [SerializeField, Tooltip("Cards dealt to the AI's opening hand.")]
    private List<Card> aiStartingHandCards = new List<Card>();
    [SerializeField, Tooltip("Cards currently remaining in the shared draw pile.")]
    private List<Card> drawPileCards = new List<Card>();

    private bool initialized;

    private void Start()
    {
        InitializeMatchDeck();
    }

    private void Update()
    {
        RefreshDrawPileDisplay();
    }

    private void InitializeMatchDeck()
    {
        if (initialized)
        {
            return;
        }

        if (deckManager == null)
        {
            deckManager = FindFirstObjectByType<DeckManager>();
        }

        if (humanHand == null)
        {
            humanHand = FindFirstObjectByType<HandManager>();
        }

        if (aiController == null)
        {
            aiController = FindFirstObjectByType<AIController>();
        }

        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (deckManager == null)
        {
            Debug.LogError("Cannot build the shared deck: no DeckManager exists in the scene.", this);
            return;
        }

        if (humanHand == null)
        {
            Debug.LogError("Cannot deal starting cards: no HandManager exists in the scene.", this);
            return;
        }

        if (aiController == null)
        {
            Debug.LogError("Cannot deal starting cards: no AIController exists in the scene.", this);
            return;
        }

        if (gameController == null)
        {
            Debug.LogError("Cannot initialize the match: no GameController exists in the scene.", this);
            return;
        }

        if (gameController.MatchEnded || gameController.Players.Count > 0)
        {
            Debug.LogWarning("Skipping shared-deck dealing because the match is already initialized.", this);
            return;
        }

        if (humanHand.cardsInHand == null || humanHand.cardsInHand.Count > 0)
        {
            int existingCardCount = humanHand.cardsInHand != null ? humanHand.cardsInHand.Count : 0;
            Debug.LogError(
                $"Cannot deal starting cards: the human hand already contains {existingCardCount} card(s). "
                + "SharedDeckManager must be the only source of opening hands.",
                this);
            return;
        }

        if (!deckManager.PreparePlayerDeck())
        {
            return;
        }

        IReadOnlyList<Card> playerDeck = deckManager.PlayerDeck;
        IReadOnlyList<Card> enemyDeck = aiController.AIDeck;
        if (enemyDeck == null)
        {
            Debug.LogError("Cannot build the shared deck: the AI has no deck.", this);
            return;
        }

        List<Card> sharedDeck = new List<Card>(playerDeck.Count + enemyDeck.Count);
        sharedDeck.AddRange(playerDeck);
        sharedDeck.AddRange(enemyDeck);
        int skippedCards = sharedDeck.RemoveAll(card => card == null);
        if (skippedCards > 0)
        {
            Debug.LogWarning($"Skipped {skippedCards} unassigned card(s) from the shared deck.", this);
        }

        int startingHandSize = gameController.StartingHandSize;
        long cardsRequiredForHands = (long)startingHandSize * 2;
        if (sharedDeck.Count < cardsRequiredForHands)
        {
            Debug.LogError(
                $"Cannot deal starting hands: the shared deck contains {sharedDeck.Count} card(s), "
                + $"but {cardsRequiredForHands} are required.",
                this);
            return;
        }

        DeckManager.Shuffle(sharedDeck);
        sharedDeckCards.Clear();
        sharedDeckCards.AddRange(sharedDeck);
        if (!deckManager.InitializeDrawPile(sharedDeck))
        {
            return;
        }

        humanStartingHandCards.Clear();
        aiStartingHandCards.Clear();
        List<Card> aiStartingHand = new List<Card>(startingHandSize);
        for (int i = 0; i < startingHandSize; i++)
        {
            Card humanCard = deckManager.DrawNextCard();
            Card aiCard = deckManager.DrawNextCard();
            if (humanCard == null || aiCard == null)
            {
                Debug.LogError("The shared draw pile ran out while dealing starting hands.", this);
                return;
            }

            humanHand.AddCardToHand(humanCard);
            humanStartingHandCards.Add(humanCard);
            aiStartingHand.Add(aiCard);
            aiStartingHandCards.Add(aiCard);
        }

        if (!gameController.InitializeMatchFromScene(humanHand, aiController, aiStartingHand))
        {
            Debug.LogError("The shared deck was dealt, but the match could not be initialized.", this);
            return;
        }

        initialized = true;
        RefreshDrawPileDisplay();
        Debug.Log(
            $"Initialized shared deck: dealt {startingHandSize} card(s) to each player and left "
            + $"{deckManager.DrawPile.Count} card(s) in the draw pile.",
            this);
    }

    private void RefreshDrawPileDisplay()
    {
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
}
