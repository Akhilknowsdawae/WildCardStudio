using UnityEngine;

namespace WildCardStudio
{
    /// Applies an AI personality's sprite reactions and bobbing to an enemy visual.
    public sealed class EnemyPresentation : MonoBehaviour
    {
        [SerializeField] private AIController aiController;
        [SerializeField] private DialogueSystem dialogueSystem;
        [SerializeField] private Transform bobTarget;
        [SerializeField] private Renderer visualRenderer;

        private Vector3 initialLocalPosition;
        private EnemyDialogueReaction activeReaction;
        private bool isTalking;

        private EnemyPresentationSettings Settings =>
            aiController != null && aiController.Personality != null
                ? aiController.Personality.presentation
                : null;

        private void OnEnable()
        {
            if (aiController == null)
            {
                aiController = GetComponentInParent<AIController>();
            }

            if (bobTarget == null)
            {
                bobTarget = transform;
            }

            if (visualRenderer == null)
            {
                visualRenderer = bobTarget.GetComponent<Renderer>();
            }

            initialLocalPosition = bobTarget.localPosition;
            if (Settings == null)
            {
                Debug.LogError("Enemy presentation requires an AI personality with presentation settings.", this);
                enabled = false;
                return;
            }

            isTalking = false;
            activeReaction = null;
            SetSpriteState(Settings.baseSpriteState);

            if (dialogueSystem != null)
            {
                dialogueSystem.DialogueStarted += HandleDialogueStarted;
                dialogueSystem.DialogueEnded += HandleDialogueEnded;
            }
        }

        private void OnDisable()
        {
            if (dialogueSystem != null)
            {
                dialogueSystem.DialogueStarted -= HandleDialogueStarted;
                dialogueSystem.DialogueEnded -= HandleDialogueEnded;
            }

            if (bobTarget != null)
            {
                bobTarget.localPosition = initialLocalPosition;
            }
        }

        private void Update()
        {
            EnemyPresentationSettings settings = Settings;
            if (settings == null || bobTarget == null)
            {
                return;
            }

            float speed = isTalking ? settings.talkingBobSpeed : settings.idleBobSpeed;
            float height = isTalking ? settings.talkingBobHeight : settings.idleBobHeight;
            float offset = Mathf.Sin(Time.time * speed * Mathf.PI * 2f) * height;
            bobTarget.localPosition = initialLocalPosition + Vector3.up * offset;
        }

        private void HandleDialogueStarted(EnemyDialogueTrigger trigger)
        {
            EnemyPresentationSettings settings = Settings;
            if (settings == null)
            {
                return;
            }

            activeReaction = settings.GetReaction(trigger);
            isTalking = true;
            SetSpriteState(settings.talkingSpriteState);
        }

        private void HandleDialogueEnded()
        {
            EnemyPresentationSettings settings = Settings;
            if (settings == null)
            {
                return;
            }

            isTalking = false;
            SetSpriteState(activeReaction != null
                ? activeReaction.spriteState
                : settings.baseSpriteState);
            activeReaction = null;
        }

        private void SetSpriteState(string stateName)
        {
            EnemySpriteState state = Settings != null
                ? Settings.GetSpriteState(stateName)
                : null;
            if (state == null)
            {
                Debug.LogWarning($"Enemy sprite state '{stateName}' is not configured.", this);
                return;
            }

            if (state.material != null)
            {
                if (visualRenderer == null)
                {
                    Debug.LogWarning($"Enemy visual state '{stateName}' has a material, but no Renderer is assigned.", this);
                    return;
                }

                visualRenderer.sharedMaterial = state.material;
                return;
            }

            SpriteRenderer spriteRenderer = visualRenderer as SpriteRenderer;
            if (spriteRenderer == null)
            {
                Debug.LogWarning($"Enemy visual state '{stateName}' has a Sprite, but the target has no SpriteRenderer.", this);
                return;
            }

            spriteRenderer.sprite = state.sprite;
        }
    }
}
