using System.Collections.Generic;
using UnityEngine;

namespace WildCardStudio
{
    /// Moves assigned background ghosts up and back down on repeating cycles.
    public sealed class BackgroundGhostBob : MonoBehaviour
    {
        [SerializeField] private List<GameObject> ghosts = new List<GameObject>();
        [SerializeField, Min(0f)] private float bobHeight = 0.25f;
        [SerializeField, Min(0.01f)] private float bobInterval = 2f;
        [SerializeField, Range(0f, 1f)] private float randomness = 0.5f;

        private readonly List<GhostMotion> ghostMotions = new List<GhostMotion>();

        private void Awake()
        {
            foreach (GameObject ghost in ghosts)
            {
                if (ghost == null)
                {
                    continue;
                }

                ghostMotions.Add(new GhostMotion(ghost.transform, randomness));
            }
        }

        private void OnDisable()
        {
            foreach (GhostMotion motion in ghostMotions)
            {
                if (motion.Target != null)
                {
                    motion.Target.localPosition = motion.InitialLocalPosition;
                }
            }
        }

        private void Update()
        {
            foreach (GhostMotion motion in ghostMotions)
            {
                if (motion.Target == null)
                {
                    continue;
                }

                float interval = Mathf.Max(0.01f, bobInterval * motion.IntervalScale);
                float cyclePosition = Time.time / interval * Mathf.PI * 2f + motion.PhaseOffset;
                float verticalOffset = (1f - Mathf.Cos(cyclePosition)) * 0.5f * bobHeight * motion.HeightScale;
                motion.Target.localPosition = motion.InitialLocalPosition + Vector3.up * verticalOffset;
            }
        }

        private sealed class GhostMotion
        {
            public readonly Transform Target;
            public readonly Vector3 InitialLocalPosition;
            public readonly float PhaseOffset;
            public readonly float HeightScale;
            public readonly float IntervalScale;

            public GhostMotion(Transform target, float randomness)
            {
                Target = target;
                InitialLocalPosition = target.localPosition;
                PhaseOffset = Random.Range(0f, Mathf.PI * 2f) * randomness;
                HeightScale = Random.Range(1f - randomness * 0.5f, 1f + randomness * 0.5f);
                IntervalScale = Random.Range(1f - randomness * 0.25f, 1f + randomness * 0.25f);
            }
        }
    }
}
