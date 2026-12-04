using UnityEngine;

namespace WildCardStudio
{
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
        [Tooltip("Reusable effect implementation selected by the registry, such as AddScoreMultiplier, AddStraightCardScoreBonus, or ApplyStatusEffect.")]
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

            if (Parameters.StraightCardScoreBonus < 0f)
            {
                Parameters.StraightCardScoreBonus = 0f;
            }
        }
    }
}
