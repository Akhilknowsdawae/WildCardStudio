using System;
using UnityEngine;

namespace WildCardStudio
{
    /// Identifies a dialogue moment that can have its own enemy reaction.
    public enum EnemyDialogueTrigger
    {
        Intro,
        Win,
        Lose
    }

    /// Maps an extensible state name to an enemy sprite or material.
    [Serializable]
    public sealed class EnemySpriteState
    {
        public string stateName = "Base";
        public Sprite sprite;
        public Material material;
    }

    /// Configures whether a dialogue moment plays and how the enemy reacts to it.
    [Serializable]
    public sealed class EnemyDialogueReaction
    {
        public EnemyDialogueTrigger trigger;
        public bool playDialogue = true;
        [Min(0f)] public float delaySeconds;
        public string spriteState = "Base";
    }

    /// Configures enemy sprites and movement while idle or speaking.
    [Serializable]
    public sealed class EnemyPresentationSettings
    {
        public string baseSpriteState = "Base";
        public string talkingSpriteState = "Talk";
        [Min(0f)] public float idleBobSpeed = 0.5f;
        [Min(0f)] public float idleBobHeight = 0.05f;
        [Min(0f)] public float talkingBobSpeed = 2f;
        [Min(0f)] public float talkingBobHeight = 0.05f;
        public EnemySpriteState[] spriteStates =
        {
            new EnemySpriteState { stateName = "Base" },
            new EnemySpriteState { stateName = "Happy" },
            new EnemySpriteState { stateName = "Mad" },
            new EnemySpriteState { stateName = "Talk" }
        };
        public EnemyDialogueReaction[] dialogueReactions =
        {
            new EnemyDialogueReaction { trigger = EnemyDialogueTrigger.Intro },
            new EnemyDialogueReaction { trigger = EnemyDialogueTrigger.Win, spriteState = "Happy" },
            new EnemyDialogueReaction { trigger = EnemyDialogueTrigger.Lose, spriteState = "Mad" }
        };

        public EnemyDialogueReaction GetReaction(EnemyDialogueTrigger trigger)
        {
            if (dialogueReactions == null)
            {
                return null;
            }

            foreach (EnemyDialogueReaction reaction in dialogueReactions)
            {
                if (reaction != null && reaction.trigger == trigger)
                {
                    return reaction;
                }
            }

            return null;
        }

        public EnemySpriteState GetSpriteState(string stateName)
        {
            if (spriteStates == null || string.IsNullOrWhiteSpace(stateName))
            {
                return null;
            }

            foreach (EnemySpriteState state in spriteStates)
            {
                if (state != null && (state.sprite != null || state.material != null)
                    && string.Equals(state.stateName, stateName, StringComparison.OrdinalIgnoreCase))
                {
                    return state;
                }
            }

            return null;
        }
    }

    /// Defines the strategic tendencies that modify base enemy AI settings.
    public enum EnemyAIBehavior
    {
        Balanced,
        Aggressive,
        Conservative,
        Opportunistic
    }

    /// Selects an enemy behavior and controls how strongly it changes the base settings.
    [Serializable]
    public sealed class AIPersonality
    {
        /// The strategic behavior to apply to the enemy AI.
        public EnemyAIBehavior behavior = EnemyAIBehavior.Balanced;
        /// Controls how strongly the selected behavior modifies its weights.
        [Range(0f, 1f)] public float behaviorStrength = 1f;
        /// Optional dialogue playback and visual reaction settings for this enemy.
        public EnemyPresentationSettings presentation = new EnemyPresentationSettings();

        /// Returns whether dialogue for the specified moment is enabled.
        public bool ShouldPlayDialogue(EnemyDialogueTrigger trigger)
        {
            EnemyDialogueReaction reaction = presentation != null
                ? presentation.GetReaction(trigger)
                : null;
            return reaction == null || reaction.playDialogue;
        }

        /// Produces a copy of the base settings modified for this personality.
        public EnemyAISettings ApplyTo(EnemyAISettings baseSettings)
        {
            if (baseSettings == null)
            {
                throw new ArgumentNullException(nameof(baseSettings));
            }

            EnemyAISettings adjusted = new EnemyAISettings
            {
                futureDrawHorizon = baseSettings.futureDrawHorizon,
                immediatePointsWeight = baseSettings.immediatePointsWeight,
                futurePointsWeight = baseSettings.futurePointsWeight,
                opportunityCostWeight = baseSettings.opportunityCostWeight,
                cardRetentionWeight = baseSettings.cardRetentionWeight,
                drawActionCost = baseSettings.drawActionCost,
                discardPickupPriority = baseSettings.discardPickupPriority,
                comboScoreMultiplier = baseSettings.comboScoreMultiplier,
                maxCombosPerTurn = baseSettings.maxCombosPerTurn
            };

            float immediateMultiplier = 1f;
            float futureMultiplier = 1f;
            float opportunityMultiplier = 1f;
            float retentionMultiplier = 1f;
            float discardMultiplier = 1f;
            // Each behavior changes a small set of weights in the opposite direction of its tendency.
            switch (behavior)
            {
                case EnemyAIBehavior.Aggressive:
                    immediateMultiplier = 1.3f;
                    futureMultiplier = 0.85f;
                    opportunityMultiplier = 0.8f;
                    retentionMultiplier = 0.75f;
                    break;
                case EnemyAIBehavior.Conservative:
                    immediateMultiplier = 0.9f;
                    futureMultiplier = 1.2f;
                    opportunityMultiplier = 1.25f;
                    retentionMultiplier = 1.35f;
                    discardMultiplier = 0.8f;
                    break;
                case EnemyAIBehavior.Opportunistic:
                    futureMultiplier = 1.15f;
                    retentionMultiplier = 0.9f;
                    discardMultiplier = 1.5f;
                    break;
            }

            adjusted.immediatePointsWeight *= Mathf.Lerp(1f, immediateMultiplier, behaviorStrength);
            adjusted.futurePointsWeight *= Mathf.Lerp(1f, futureMultiplier, behaviorStrength);
            adjusted.opportunityCostWeight *= Mathf.Lerp(1f, opportunityMultiplier, behaviorStrength);
            adjusted.cardRetentionWeight *= Mathf.Lerp(1f, retentionMultiplier, behaviorStrength);
            adjusted.discardPickupPriority *= Mathf.Lerp(1f, discardMultiplier, behaviorStrength);
            return adjusted;
        }
    }
}
