using System.Collections.Generic;
using UnityEngine;
using LifeAfter;
using WildCardStudio;
using System;

/// Builds the shared draw pile, deals starting hands, and draws from the finite card supply.
public class DeckManager : MonoBehaviour
{
    /// Cards in the player's original deck.
    public List<Card> allCards = new List<Card>();

    [SerializeField, Min(1), Tooltip("Maximum number of cards in the player's deck.")]
    private int maximumCardCount = 20;

    private readonly List<Card> drawPile = new List<Card>();
    private GameController gameController;

    /// Cards currently available in the shared draw pile.
    public IReadOnlyList<Card> DrawPile => drawPile;

    /// Loads both decks, shuffles their combined supply, and deals starting hands.
    private void Start()
    {
        Card[] cards = Resources.LoadAll<Card>("Cards");
        if (allCards == null)
        {
            allCards = new List<Card>();
        }

        allCards.AddRange(cards);
        if (!DeckSizeUtility.TryConfigureDeck(allCards, maximumCardCount, "Player deck", this))
        {
            return;
        }

        HandManager hand = FindFirstObjectByType<HandManager>();
        gameController = FindFirstObjectByType<GameController>();
        AIController aiController = FindFirstObjectByType<AIController>();
        if (hand == null)
        {
            Debug.LogError("Cannot deal starting cards: no HandManager exists in the scene.", this);
            return;
        }

        if (gameController == null)
        {
            Debug.LogError("Cannot deal starting cards: no GameController exists in the scene.", this);
            return;
        }

        if (aiController == null)
        {
            Debug.LogError("Cannot deal starting cards: no AIController exists in the scene.", this);
            return;
        }

        List<Card> combinedDeck = new List<Card>(allCards);
        combinedDeck.AddRange(aiController.AIDeck);
        combinedDeck.RemoveAll(card => card == null);
        if (combinedDeck.Count < gameController.StartingHandSize * 2)
        {
            Debug.LogError(
                $"Cannot deal starting hands: the combined decks contain {combinedDeck.Count} card(s), "
                + $"but {gameController.StartingHandSize * 2} are required.",
                this);
            return;
        }

        Shuffle(combinedDeck);
        List<Card> aiStartingHand = new List<Card>(gameController.StartingHandSize);
        for (int i = 0; i < gameController.StartingHandSize; i++)
        {
            hand.AddCardToHand(combinedDeck[i]);
            aiStartingHand.Add(combinedDeck[gameController.StartingHandSize + i]);
        }

        drawPile.Clear();
        drawPile.AddRange(combinedDeck.GetRange(gameController.StartingHandSize * 2,
            combinedDeck.Count - gameController.StartingHandSize * 2));
        gameController.InitializeMatchFromScene(hand, aiController, aiStartingHand);
    }

    /// Draws the next card if the game is in the draw phase.
    public bool DrawCard(HandManager handManager)
    {
        if (gameController == null)
        {
            gameController = FindFirstObjectByType<GameController>();
        }

        if (gameController == null)
        {
            Debug.LogError("Cannot draw a card: no GameController exists in the scene.", this);
            return false;
        }

        if (gameController.CurrentPhase != TurnPhase.Draw)
        {
            Debug.LogWarning($"Cannot draw a card during the {gameController.CurrentPhase} phase.", this);
            return false;
        }

        if (handManager == null)
        {
            Debug.LogError("Cannot draw a card: no HandManager is available.", this);
            return false;
        }

        Card nextCard = DrawNextCard();
        if (nextCard == null)
        {
            Debug.LogWarning("Cannot draw a card: the draw pile has no available cards.", this);
            return false;
        }

        handManager.AddCardToHand(nextCard);
        return true;
    }

    /// Draws a card for non-visual consumers such as the AI.
    public Card DrawNextCard()
    {
        if (drawPile.Count == 0)
        {
            RecycleDiscards();
        }

        if (drawPile.Count == 0)
        {
            return null;
        }

        Card nextCard = drawPile[0];
        drawPile.RemoveAt(0);
        return nextCard;
    }

    /// Recycles eligible discards when the draw pile is empty.
    public bool EnsureDrawPileAvailable()
    {
        if (drawPile.Count == 0)
        {
            RecycleDiscards();
        }

        return drawPile.Count > 0;
    }

    /// Provides card instances for AI draw-probability evaluation.
    public IReadOnlyList<CardInstance> GetDrawPileCardInstances()
    {
        List<CardInstance> cards = new List<CardInstance>(drawPile.Count);
        foreach (Card card in drawPile)
        {
            if (card == null)
            {
                continue;
            }

            cards.Add(new CardInstance
            {
                InstanceId = Guid.NewGuid().ToString(),
                Definition = card,
                Rank = card.cardRank,
                Suit = card.suit != null && card.suit.Count > 0 ? card.suit[0] : default(Suit),
                Type = card.cardType != null && card.cardType.Count > 0 ? card.cardType[0] : CardType.Number
            });
        }

        return cards;
    }

    private void RecycleDiscards()
    {
        DiscardManager discardManager = FindFirstObjectByType<DiscardManager>();
        if (discardManager == null)
        {
            Debug.LogError("Cannot recycle the discard pile: no DiscardManager exists in the scene.", this);
            return;
        }

        List<Card> recycledCards = discardManager.TakeCardsForReshuffle();
        recycledCards.RemoveAll(card => card == null);
        if (recycledCards.Count == 0)
        {
            return;
        }

        Shuffle(recycledCards);
        drawPile.AddRange(recycledCards);
        Debug.Log($"Recycled {recycledCards.Count} card(s) from the discard pile into the draw pile.", this);
    }

    private static void Shuffle<T>(IList<T> cards)
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            T card = cards[i];
            cards[i] = cards[swapIndex];
            cards[swapIndex] = card;
        }
    }
}

namespace WildCardStudio
{
    internal static class DeckSizeUtility
    {
        internal static bool TryConfigureDeck(
            List<Card> deck,
            int maximumCardCount,
            string deckLabel,
            UnityEngine.Object logContext)
        {
            int targetCount = Mathf.Max(1, maximumCardCount);
            int missingCards = deck.RemoveAll(card => card == null);
            if (missingCards > 0)
            {
                Debug.LogWarning($"Skipped {missingCards} unassigned card(s) from the {deckLabel}.", logContext);
            }

            if (deck.Count == 0)
            {
                Debug.LogError($"Cannot build the {deckLabel}: assign at least one valid card.", logContext);
                return false;
            }

            if (deck.Count > targetCount)
            {
                int removedCount = deck.Count - targetCount;
                deck.RemoveRange(targetCount, removedCount);
                Debug.LogWarning(
                    $"The {deckLabel} had {removedCount} card(s) beyond its configured maximum of {targetCount}; they were removed.",
                    logContext);
            }

            int assignedCount = deck.Count;
            for (int i = assignedCount; i < targetCount; i++)
            {
                deck.Add(deck[(i - assignedCount) % assignedCount]);
            }

            if (assignedCount < targetCount)
            {
                Debug.Log(
                    $"Filled the {deckLabel} from {assignedCount} assigned card(s) to {targetCount} by repeating from the top.",
                    logContext);
            }

            return true;
        }
    }
}
