using UnityEngine;

namespace LastEvidence
{
    /// <summary>Balayage d'essuie-glace autour de l'axe Z local, synchronisé si possible avec le son.</summary>
    public class WiperSwing : MonoBehaviour
    {
        [SerializeField] private float restAngle = -75f;
        [SerializeField] private float sweepAngle = 95f;
        [SerializeField] private float period = 1.6f;
        [SerializeField] private AmbientSoundSource syncWith;

        public void Configure(float rest, float sweep, float cycle, AmbientSoundSource sound)
        {
            restAngle = rest; sweepAngle = sweep; period = cycle; syncWith = sound;
        }

        private void Update()
        {
            float phase;
            var src = syncWith != null ? syncWith.Source : null;
            if (src != null && src.isPlaying && src.clip != null) phase = src.time / src.clip.length;
            else phase = Mathf.Repeat(Time.time / period, 1f);
            float angle = restAngle + sweepAngle * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * phase));
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
