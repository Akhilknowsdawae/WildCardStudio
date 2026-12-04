using UnityEngine;

namespace WildCardStudio
{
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
}
