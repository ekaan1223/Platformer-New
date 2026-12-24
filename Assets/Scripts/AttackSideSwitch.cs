using UnityEngine;

// ATTACK SIDE SWITCH
// Sits on the two sword states in the player's Animator Controller (Attack and Attack Inward), not on an object.
// When a swing starts, it writes which swing comes next, so the swings take turns: outward, inward, outward...
public class AttackSideSwitch : StateMachineBehaviour // StateMachineBehaviour = a script Unity can put on an Animator state
{
    [Tooltip("The Bool parameter in the Animator that says which swing is next.")]
    [SerializeField] private string parameterName = "NextSlashInward";

    [Tooltip("ON = the next swing is the inward one. OFF = the next swing is the outward one.")]
    [SerializeField] private bool nextSlashInward = true;

    // Unity calls this when the state starts.
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        animator.SetBool(parameterName, nextSlashInward);
    }
}
