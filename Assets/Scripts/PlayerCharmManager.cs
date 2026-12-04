using System;
using System.Collections.Generic;
using UnityEngine;
using LifeAfter;

namespace WildCardStudio
{
    [Serializable]
    public sealed class NormalCharmSlot
    {
        [Tooltip("Toggle this slot on or off while configuring the match.")]
        public bool Enabled = true;
        [Tooltip("Normal Charm assigned to this player equipment slot.")]
        public NormalCharmDefinition Charm;
    }

    [Serializable]
    public sealed class BossCharmSlot
    {
        [Tooltip("Toggle this boss Charm on or off while configuring the match.")]
        public bool Enabled = true;
        [Tooltip("Boss Charm assigned to this boss configuration slot.")]
        public BossCharmDefinition Charm;
    }

    // Manages the human player's equipped normal Charms and configured boss Charms.
    [DisallowMultipleComponent]
    public sealed class PlayerCharmManager : MonoBehaviour
    {
        [Header("Normal Charms")]
        [SerializeField, Tooltip("The first three enabled slots are available to the player.")]
        private List<NormalCharmSlot> normalCharms = new List<NormalCharmSlot>();

        [Header("Boss Charms")]
        [SerializeField, Tooltip("Boss Charms can affect one side or both sides of the match.")]
        private List<BossCharmSlot> bossCharms = new List<BossCharmSlot>();

        [SerializeField, Tooltip("Runtime player state assigned when the match starts.")]
        private PlayerState owner;

        private readonly CharmEffectRegistry registry = new CharmEffectRegistry();
        private readonly List<CharmRuntimeAdapter> activeAdapters = new List<CharmRuntimeAdapter>();
        private GameController controller;

        public PlayerState Owner => owner;
        public IReadOnlyList<NormalCharmSlot> NormalCharmSlots => normalCharms;
        public IReadOnlyList<BossCharmSlot> BossCharmSlots => bossCharms;

        private void Awake()
        {
            controller = GetComponent<GameController>();
            if (controller == null)
            {
                controller = FindFirstObjectByType<GameController>();
            }
        }

        private void OnEnable()
        {
            if (controller == null)
            {
                controller = FindFirstObjectByType<GameController>();
            }

            if (controller?.Events == null)
            {
                return;
            }

            controller.Events.Subscribe<MatchStartedEvent>(OnMatchStarted);
            controller.Events.Subscribe<TurnStartedEvent>(OnTurnStarted);
            controller.Events.Subscribe<CardDrawnEvent>(OnCardDrawn);
            controller.Events.Subscribe<ComboCreatedEvent>(OnComboCreated);
            controller.Events.Subscribe<ComboModifiedEvent>(OnComboModified);
            controller.Events.Subscribe<MatchEndedEvent>(OnMatchEnded);
        }

        private void OnDisable()
        {
            if (controller?.Events == null)
            {
                return;
            }

            controller.Events.Unsubscribe<MatchStartedEvent>(OnMatchStarted);
            controller.Events.Unsubscribe<TurnStartedEvent>(OnTurnStarted);
            controller.Events.Unsubscribe<CardDrawnEvent>(OnCardDrawn);
            controller.Events.Unsubscribe<ComboCreatedEvent>(OnComboCreated);
            controller.Events.Unsubscribe<ComboModifiedEvent>(OnComboModified);
            controller.Events.Unsubscribe<MatchEndedEvent>(OnMatchEnded);
        }

        private void OnValidate()
        {
            if (normalCharms == null)
            {
                normalCharms = new List<NormalCharmSlot>();
            }

            if (bossCharms == null)
            {
                bossCharms = new List<BossCharmSlot>();
            }
        }

        private void OnMatchStarted(MatchStartedEvent matchEvent)
        {
            owner = matchEvent?.Players != null
                ? matchEvent.Players.Find(player => player != null && player.IsHuman)
                : null;
            RefreshPlayerCharms();

            foreach (BossCharmSlot slot in bossCharms)
            {
                if (slot == null || !slot.Enabled || slot.Charm == null)
                {
                    continue;
                }

                if (slot.Charm.ApplyToExistingCards)
                {
                    Dispatch(slot.Charm, "MatchStarted", matchEvent);
                }
            }

            ApplyMinimumStraightModifiers();
        }

        private void OnTurnStarted(TurnStartedEvent turnEvent)
        {
            DispatchActiveCharms("TurnStarted", turnEvent);
        }

        private void OnCardDrawn(CardDrawnEvent cardEvent)
        {
            if (cardEvent == null)
            {
                return;
            }

            DispatchActiveCharms("CardDrawn", cardEvent);

            foreach (BossCharmSlot slot in bossCharms)
            {
                if (slot?.Enabled == true
                    && slot.Charm != null
                    && slot.Charm.ApplyToNewCards
                    && slot.Charm.EffectType == "ApplyStatusEffect")
                {
                    Dispatch(slot.Charm, "CardDrawn", cardEvent);
                }
            }
        }

        private void OnComboCreated(ComboCreatedEvent comboEvent)
        {
            DispatchActiveCharms("ComboCreated", comboEvent);
        }

        private void OnComboModified(ComboModifiedEvent comboEvent)
        {
            // This event is published only after the card addition passes validation.
            DispatchActiveCharms("CardPlaced", comboEvent);
        }

        private void OnMatchEnded(MatchEndedEvent matchEvent)
        {
            DispatchActiveCharms("MatchEnded", matchEvent);
        }

        private void RefreshPlayerCharms()
        {
            activeAdapters.Clear();
            if (owner?.Charms == null)
            {
                return;
            }

            owner.Charms.Clear();
            int equippedCount = 0;
            foreach (NormalCharmSlot slot in normalCharms)
            {
                if (equippedCount >= 3)
                {
                    break;
                }

                if (slot == null || !slot.Enabled || slot.Charm == null)
                {
                    continue;
                }

                var adapter = new CharmRuntimeAdapter(slot.Charm);
                activeAdapters.Add(adapter);
                owner.Charms.Add(new CharmInstance(
                    slot.Charm.DisplayName,
                    adapter));
                equippedCount++;
            }
        }

        private void DispatchActiveCharms(string eventName, object payload)
        {
            foreach (NormalCharmSlot slot in normalCharms)
            {
                if (slot?.Enabled == true && slot.Charm != null)
                {
                    Dispatch(slot.Charm, eventName, payload);
                }
            }

            foreach (BossCharmSlot slot in bossCharms)
            {
                if (slot?.Enabled == true && slot.Charm != null)
                {
                    Dispatch(slot.Charm, eventName, payload);
                }
            }
        }

        private void Dispatch(CharmDefinition definition, string eventName, object payload)
        {
            if (definition == null
                || !string.Equals(definition.TriggerEvent, eventName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            PlayerState opponent = null;
            if (controller?.Players != null)
            {
                foreach (PlayerState player in controller.Players)
                {
                    if (player != null && player != owner)
                    {
                        opponent = player;
                        break;
                    }
                }
            }

            var context = new EffectContext(
                definition,
                owner,
                opponent,
                controller?.Players,
                controller,
                payload);
            ICharmEffect effect = registry.CreateCharmEffect(definition);
            effect?.OnEvent(new GameEvent(eventName, payload), context);
        }

        public float GetCardScoreMultiplier(CardInstance card, PlayerState targetOwner)
        {
            if (card == null)
            {
                return 1f;
            }

            float multiplier = 1f;
            foreach (CharmDefinition charm in GetActiveCharmDefinitions())
            {
                if (charm?.EffectType != "AddScoreMultiplier")
                {
                    continue;
                }

                if (!ShouldCharmAffectScore(targetOwner))
                {
                    continue;
                }

                var parameters = charm.Parameters;
                if (parameters.TargetRank > 0 && parameters.TargetRank != card.Rank)
                {
                    continue;
                }

                multiplier *= Mathf.Max(0f, parameters.ScoreMultiplier);
            }

            return Mathf.Max(0f, multiplier);
        }

        public float GetStraightCardScoreBonus(
            PlayerState targetOwner,
            CharmScoreTiming timing = CharmScoreTiming.BeforeScoreMultiplier)
        {
            float bonus = 0f;
            foreach (CharmDefinition charm in GetActiveCharmDefinitions())
            {
                if (charm?.EffectType == "AddStraightCardScoreBonus"
                    && charm.Parameters != null
                    && charm.Parameters.StraightCardScoreBonusTiming == timing
                    && ShouldCharmAffectScore(targetOwner))
                {
                    bonus += Mathf.Max(0f, charm.Parameters.StraightCardScoreBonus);
                }
            }

            return bonus;
        }

        private bool ShouldCharmAffectScore(PlayerState targetOwner)
        {
            return owner != null && targetOwner == owner;
        }

        public int GetMinimumStraightLength(PlayerState targetOwner)
        {
            int minimum = 4;
            foreach (CharmDefinition charm in GetActiveCharmDefinitions())
            {
                if (charm?.EffectType != "ModifyMinimumStraightLength")
                {
                    continue;
                }

                if (!ShouldCharmTarget(charm, targetOwner))
                {
                    continue;
                }

                minimum = Mathf.Min(minimum, Mathf.Max(3, charm.Parameters.TargetMinimumStraightLength));
            }

            return minimum;
        }

        private IEnumerable<CharmDefinition> GetActiveCharmDefinitions()
        {
            foreach (NormalCharmSlot slot in normalCharms)
            {
                if (slot?.Enabled == true && slot.Charm != null)
                {
                    yield return slot.Charm;
                }
            }

            foreach (BossCharmSlot slot in bossCharms)
            {
                if (slot?.Enabled == true && slot.Charm != null)
                {
                    yield return slot.Charm;
                }
            }
        }

        private bool ShouldCharmTarget(CharmDefinition charm, PlayerState targetOwner)
        {
            if (charm == null)
            {
                return false;
            }

            switch (charm.Scope)
            {
                case CharmScope.PlayerOnly:
                    return targetOwner == owner;
                case CharmScope.OpponentOnly:
                    return targetOwner != null && targetOwner != owner;
                case CharmScope.Global:
                    return true;
                default:
                    return false;
            }
        }

        private void ApplyMinimumStraightModifiers()
        {
            // The Generic combo validator reads the active modifiers through GameController.
        }
    }

    public sealed class CharmRuntimeAdapter : ICharm
    {
        private readonly CharmDefinition definition;

        public string CharmId => definition != null ? definition.Id : string.Empty;

        public CharmRuntimeAdapter(CharmDefinition definition)
        {
            this.definition = definition;
        }

        public void ApplyToPlayer(PlayerState owner, GameController controller)
        {
        }

        public ComboValidationResult ModifyValidation(
            ComboValidationResult baseResult,
            Combo combo,
            CardInstance card,
            PlayerState player,
            GameController controller)
        {
            return baseResult;
        }
    }
}
