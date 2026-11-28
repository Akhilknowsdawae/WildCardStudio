using System;
using System.Collections.Generic;
using UnityEngine;

namespace WildCardStudio
{
    public enum CharmScope
    {
        PlayerOnly,
        OpponentOnly,
        Global
    }

    [Serializable]
    public sealed class CharmEffectParameters
    {
        [Tooltip("Rank affected by this effect. A value of 0 does not filter by rank.")]
        [Min(0)] public int TargetRank;
        [Tooltip("Minimum number of cards required for a straight. Values below 3 are raised to 3.")]
        [Min(0)] public int TargetMinimumStraightLength;
        [Tooltip("Number of additional cards drawn when this effect triggers.")]
        [Min(0)] public int ExtraCardCount;
        [Tooltip("Multiplier applied to the contribution of matching cards to score. 1 leaves the score unchanged.")]
        [Min(0f)] public float ScoreMultiplier = 1f;
        [Tooltip("How many turns the applied status lasts. Permanent status effects ignore this value.")]
        [Min(0)] public int StatusDuration;
        [Tooltip("Applies the status immediately to cards that already exist.")]
        public bool AffectExistingCards;
        [Tooltip("Applies the status to cards drawn after the effect becomes active.")]
        public bool AffectNewCards;
        [Tooltip("Keeps the status on its targets until removed or the match ends.")]
        public bool StatusIsPermanent;
        [Tooltip("Suit affected when Custom Key is set to Suit.")]
        public Suit TargetSuit;
        [Tooltip("Identifier used by the status system for the applied status effect.")]
        public string TargetStatusId;
        [Tooltip("Optional effect-specific selector. Set to Suit to filter status targets by Target Suit.")]
        public string CustomKey;
        [Tooltip("Additional string values reserved for custom effect implementations.")]
        public List<string> Values = new List<string>();
    }

    public sealed class GameEvent
    {
        public string EventType;
        public object Payload;

        public GameEvent(string eventType, object payload = null)
        {
            EventType = eventType;
            Payload = payload;
        }
    }

    public sealed class EffectContext
    {
        public CharmDefinition Definition;
        public PlayerState Holder;
        public PlayerState Opponent;
        public IReadOnlyList<PlayerState> Players;
        public GameController Controller;
        public object Payload;

        public EffectContext(
            CharmDefinition definition,
            PlayerState holder,
            PlayerState opponent,
            IReadOnlyList<PlayerState> players,
            GameController controller,
            object payload)
        {
            Definition = definition;
            Holder = holder;
            Opponent = opponent;
            Players = players;
            Controller = controller;
            Payload = payload;
        }
    }

    public interface ICharmEffect
    {
        void OnEvent(GameEvent gameEvent, EffectContext context);
    }

    public interface IEffectRegistry
    {
        ICharmEffect CreateCharmEffect(CharmDefinition definition);
    }

    [CreateAssetMenu(fileName = "New Charm", menuName = "Wild Card Studio/Charm")]
    public class CharmDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Unique stable identifier used by effect registries and status systems.")]
        public string Id;
        [Tooltip("Name shown to players in UI.")]
        public string DisplayName;
        [Tooltip("Player-facing description of what this Charm does.")]
        [TextArea] public string Description;
        [Tooltip("Optional icon displayed with this Charm.")]
        public Sprite Icon;

        [Header("Charm Behavior")]
        [Tooltip("Player Only targets the holder, Opponent Only targets the opposing player, and Global targets the match.")]
        public CharmScope Scope = CharmScope.PlayerOnly;
        [Tooltip("Name of the match event that invokes this Charm, such as MatchStarted, TurnStarted, CardDrawn, or CardPlaced.")]
        public string TriggerEvent;
        [Tooltip("Reusable effect implementation selected by the registry, such as AddScoreMultiplier or ApplyStatusEffect.")]
        public string EffectType;
        [Tooltip("Parameters supplied to the selected Charm effect.")]
        public CharmEffectParameters Parameters = new CharmEffectParameters();

        private void OnValidate()
        {
            if (Parameters == null)
            {
                Parameters = new CharmEffectParameters();
            }

            if (Parameters.ScoreMultiplier < 0f)
            {
                Parameters.ScoreMultiplier = 0f;
            }
        }
    }

    [CreateAssetMenu(fileName = "New Normal Charm", menuName = "Wild Card Studio/Normal Charm")]
    public class NormalCharmDefinition : CharmDefinition
    {
        [Header("Equipping")]
        [Tooltip("Maximum number of copies or equipment slots this normal Charm may occupy.")]
        [Min(1)] public int EquipLimit = 1;
    }

    [CreateAssetMenu(fileName = "New Boss Charm", menuName = "Wild Card Studio/Boss Charm")]
    public class BossCharmDefinition : CharmDefinition
    {
        [Header("Boss Configuration")]
        [Tooltip("Relative strength or tier of this boss Charm. Effect implementation determines how it is used.")]
        [Min(1)] public int PowerLevel = 1;
        [Tooltip("When enabled, this boss Charm affects both players instead of only the holder.")]
        public bool AffectBothSides = true;
        [Tooltip("When enabled, cards that already exist receive the configured status immediately.")]
        public bool ApplyToExistingCards = true;
        [Tooltip("When enabled, newly drawn cards receive the configured status.")]
        public bool ApplyToNewCards = true;
    }

    public sealed class CharmEffectRegistry : IEffectRegistry
    {
        public ICharmEffect CreateCharmEffect(CharmDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            switch ((definition.EffectType ?? string.Empty).Trim())
            {
                case "AddScoreMultiplier":
                    return new ScoreMultiplierCharmEffect();
                case "ModifyMinimumStraightLength":
                    return new MinimumStraightCharmEffect();
                case "DrawExtraCard":
                    return new DrawExtraCardCharmEffect();
                case "ApplyStatusEffect":
                    return new ApplyStatusCharmEffect();
                default:
                    return new EmptyCharmEffect();
            }
        }
    }

    public sealed class EmptyCharmEffect : ICharmEffect
    {
        public void OnEvent(GameEvent gameEvent, EffectContext context) {}
    }

    public sealed class ScoreMultiplierCharmEffect : ICharmEffect
    {
        public void OnEvent(GameEvent gameEvent, EffectContext context) {}
    }

    public sealed class MinimumStraightCharmEffect : ICharmEffect
    {
        public void OnEvent(GameEvent gameEvent, EffectContext context) {}
    }

    public sealed class DrawExtraCardCharmEffect : ICharmEffect
    {
        public void OnEvent(GameEvent gameEvent, EffectContext context)
        {
            if (context?.Controller == null || context.Holder == null)
            {
                return;
            }

            for (int i = 0; i < Mathf.Max(0, context.Definition.Parameters.ExtraCardCount); i++)
            {
                context.Controller.DrawCardFromDeck(context.Holder, false);
            }
        }
    }

    public sealed class ApplyStatusCharmEffect : ICharmEffect
    {
        public void OnEvent(GameEvent gameEvent, EffectContext context)
        {
            if (context?.Definition == null)
            {
                return;
            }

            var targets = new List<CardInstance>();
            if (context.Definition.Scope == CharmScope.OpponentOnly)
            {
                AddMatchingCards(context.Opponent, context.Definition.Parameters, targets);
            }
            else
            {
                if (context.Players != null)
                {
                    foreach (PlayerState player in context.Players)
                    {
                        AddMatchingCards(player, context.Definition.Parameters, targets);
                    }
                }
                else
                {
                    AddMatchingCards(context.Holder, context.Definition.Parameters, targets);
                }
            }

            foreach (CardInstance card in targets)
            {
                if (card == null)
                {
                    continue;
                }

                string statusId = string.IsNullOrWhiteSpace(context.Definition.Parameters.TargetStatusId)
                    ? $"charm-status-{context.Definition.Id}"
                    : context.Definition.Parameters.TargetStatusId;
                card.StatusEffects.Add(new StatusEffectInstance(
                    statusId,
                    new CharmStatusEffect(statusId)));
            }
        }

        private static void AddMatchingCards(
            PlayerState player,
            CharmEffectParameters parameters,
            List<CardInstance> targets)
        {
            if (player?.Hand == null)
            {
                return;
            }

            foreach (CardInstance card in player.Hand)
            {
                if (card == null)
                {
                    continue;
                }

                bool rankMatches = parameters.TargetRank <= 0 || parameters.TargetRank == card.Rank;
                bool suitMatches = parameters.TargetSuit == card.Suit;
                bool hasSuitFilter = parameters.CustomKey == "Suit";
                if (rankMatches && (!hasSuitFilter || suitMatches))
                {
                    targets.Add(card);
                }
            }
        }
    }

    public sealed class CharmStatusEffect : IStatusEffect
    {
        private readonly string effectId;
        public string EffectId => effectId;

        public CharmStatusEffect(string effectId)
        {
            this.effectId = string.IsNullOrWhiteSpace(effectId) ? "charm-status" : effectId;
        }

        public void OnTurnStart(PlayerState owner, GameController controller) {}
        public void OnTurnEnd(PlayerState owner, GameController controller) {}
        public void OnComboValidated(Combo combo, PlayerState owner, GameController controller) {}
    }
}
