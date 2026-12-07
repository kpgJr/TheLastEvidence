using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Un personnage humanoïde tourne la tête (et un peu le buste) vers le joueur quand il s'approche,
    /// par l'IK de l'Animator. À placer sur le même objet que l'Animator, dont le calque a « IK Pass » coché.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class LookAtPlayer : MonoBehaviour
    {
        [SerializeField] private float range = 7f;          // au-delà, il regarde droit devant
        [SerializeField] private float maxAngle = 110f;     // il ne se tord pas le cou pour regarder derrière lui
        [SerializeField] private float turnSpeed = 2.5f;    // vitesse à laquelle le regard s'installe / se retire

        private Animator animator;
        private float weight;

        private void Awake() => animator = GetComponent<Animator>();

        private void OnAnimatorIK(int layerIndex)
        {
            var rig = PlayerRig.Current;
            Vector3 target = rig != null && rig.ViewCamera != null ? rig.ViewCamera.transform.position : Vector3.zero;

            bool wanted = false;
            if (rig != null)
            {
                Vector3 toPlayer = target - transform.position;
                toPlayer.y = 0f;
                wanted = toPlayer.magnitude < range && Vector3.Angle(transform.forward, toPlayer) < maxAngle;
            }

            // Transition douce : la tête ne « claque » pas vers le joueur.
            weight = Mathf.MoveTowards(weight, wanted ? 1f : 0f, turnSpeed * Time.deltaTime);
            animator.SetLookAtWeight(weight, 0.2f, 0.8f, 1f, 0.5f);
            if (weight > 0f) animator.SetLookAtPosition(target);
        }
    }
}
