using UnityEngine;

namespace WildCardStudio
{
    [CreateAssetMenu(fileName = "New Normal Charm", menuName = "Wild Card Studio/Normal Charm")]
    public class NormalCharmDefinition : CharmDefinition
    {
        [Header("Equipping")]
        [Tooltip("Maximum number of copies or equipment slots this normal Charm may occupy.")]
        [Min(1)] public int EquipLimit = 1;
    }
}
