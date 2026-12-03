using System.Collections.Generic;
using UnityEngine;
using LifeAfter;

namespace WildCardStudio
{
    /// Holds the opponent's original deck list without consuming or reordering its entries.
    public sealed class EnemyDeckManager : MonoBehaviour
    {
        [SerializeField, Tooltip("The original cards available to the enemy AI, in draw order.")]
        private List<Card> initialDeck = new List<Card>();
        [SerializeField, Min(1), Tooltip("Maximum number of cards in the enemy's deck.")]
        private int maximumCardCount = 20;

        /// Cards in their original deck order.
        public IReadOnlyList<Card> InitialDeck => initialDeck;

        private void Awake()
        {
            if (initialDeck == null)
            {
                initialDeck = new List<Card>();
            }

            DeckSizeUtility.TryConfigureDeck(initialDeck, maximumCardCount, "Enemy deck", this);
        }
    }
}