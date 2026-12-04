using System;
using System.Collections.Generic;
using UnityEngine;

namespace WildCardStudio
{
    [Serializable]
    public sealed class EnemyCharmSlot
    {
        [Tooltip("Toggle this slot on or off while configuring the match.")]
        public bool Enabled = true;
        [Tooltip("Charm assigned to this enemy equipment slot.")]
        public CharmDefinition Charm;
    }

    [DisallowMultipleComponent]
    public sealed class EnemyCharmManager : MonoBehaviour
    {
        [SerializeField, Tooltip("Enabled charms apply their configured score effects to matching players.")]
        private List<EnemyCharmSlot> enemyCharms = new List<EnemyCharmSlot>();

        [SerializeField, Tooltip("Runtime enemy state assigned when the match starts.")]
        private PlayerState owner;

        private GameController controller;

        public PlayerState Owner => owner;
        public IReadOnlyList<EnemyCharmSlot> EnemyCharmSlots => enemyCharms;

        private void Awake()
        {
            CacheController();
            ResolveOwner();
        }

        private void OnEnable()
        {
            CacheController();
            if (controller?.Events != null)
            {
                controller.Events.Subscribe<MatchStartedEvent>(OnMatchStarted);
            }

            ResolveOwner();
        }

        private void OnDisable()
        {
            if (controller?.Events != null)
            {
                controller.Events.Unsubscribe<MatchStartedEvent>(OnMatchStarted);
            }
        }

        private void OnValidate()
        {
            if (enemyCharms == null)
            {
                enemyCharms = new List<EnemyCharmSlot>();
            }
        }

        private void CacheController()
        {
            if (controller == null)
            {
                controller = GetComponent<GameController>();
                if (controller == null)
                {
                    controller = FindFirstObjectByType<GameController>();
                }
            }
        }

        private void OnMatchStarted(MatchStartedEvent matchEvent)
        {
            owner = matchEvent?.Players != null
                ? matchEvent.Players.Find(player => player != null && !player.IsHuman)
                : null;
        }

        private void ResolveOwner()
        {
            if (controller?.Players == null)
            {
                return;
            }

            foreach (PlayerState player in controller.Players)
            {
                if (player != null && !player.IsHuman)
                {
                    owner = player;
                    return;
                }
            }

            owner = null;
        }

        public float GetCardScoreMultiplier(CardInstance card, PlayerState targetOwner)
        {
            if (card == null)
            {
                return 1f;
            }

            ResolveOwner();
            float multiplier = 1f;
            foreach (EnemyCharmSlot slot in enemyCharms)
            {
                CharmDefinition charm = slot?.Charm;
                if (slot?.Enabled != true
                    || charm == null
                    || charm.EffectType != "AddScoreMultiplier"
                    || charm.Parameters == null
                    || !ShouldCharmAffectScore(targetOwner))
                {
                    continue;
                }

                if (charm.Parameters.TargetRank > 0 && charm.Parameters.TargetRank != card.Rank)
                {
                    continue;
                }

                multiplier *= Mathf.Max(0f, charm.Parameters.ScoreMultiplier);
            }

            return Mathf.Max(0f, multiplier);
        }

        public float GetEnemyCardScoreMultiplier(CardInstance card)
        {
            ResolveOwner();
            return GetCardScoreMultiplier(card, owner);
        }

        public float GetStraightCardScoreBonus(
            PlayerState targetOwner,
            CharmScoreTiming timing = CharmScoreTiming.BeforeScoreMultiplier)
        {
            ResolveOwner();
            float bonus = 0f;
            foreach (EnemyCharmSlot slot in enemyCharms)
            {
                CharmDefinition charm = slot?.Charm;
                if (slot?.Enabled == true
                    && charm?.EffectType == "AddStraightCardScoreBonus"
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

        public float GetEnemyStraightCardScoreBonus(
            CharmScoreTiming timing = CharmScoreTiming.BeforeScoreMultiplier)
        {
            ResolveOwner();
            return GetStraightCardScoreBonus(owner, timing);
        }

        private bool ShouldCharmTarget(CharmDefinition charm, PlayerState targetOwner)
        {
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
    }
}
