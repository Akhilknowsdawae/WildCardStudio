using UnityEngine;

public class EnemyAnimator : MonoBehaviour
{
    private Animator animator;
    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void PlayAnimation(string animationID)
    {
        animator.Play(animationID);
    }

    public void ResetToDefaultSprite(string enemyID)
    {
        string animationID = string.Concat(enemyID, "-base");
        animator.Play(animationID);
    }
}
