using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Fait vibrer un objet autour de sa pose de repos (téléphone qui sonne, clés à prendre…),
    /// par salves : <c>burstOn</c> secondes de vibration, puis <c>burstOff</c> secondes de pause.
    /// Utilisé par IntroDirector : <see cref="StartVibrating"/> puis <see cref="Stop"/>.
    /// </summary>
    public class Vibrator : MonoBehaviour
    {
        [SerializeField] private float positionAmplitude = 0.003f; // en mètres (3 mm à pleine force)
        [SerializeField] private float rotationAmplitude = 3f;     // en degrés, à pleine force

        private float strength;   // 0 = immobile, 1 = pleine force
        private float burstOn;    // durée d'une salve (s)
        private float burstOff;   // durée d'une pause (s) ; 0 = vibration continue
        private bool vibrating;

        // Pose de repos : où est l'objet, et comment il est tourné, avant toute vibration.
        private Vector3 restPosition;
        private Quaternion restRotation;

        public bool IsVibrating => vibrating;

        private void Awake()
        {
            // 1. On mémorise la pose de repos une fois pour toutes.
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
        }

        /// <param name="strength">0 à 1 (1 : téléphone qui sonne ; plus faible pour un objet facultatif).</param>
        public void StartVibrating(float strength, float burstOn, float burstOff)
        {
            this.strength = strength;
            this.burstOn = burstOn;
            this.burstOff = burstOff;
            vibrating = true;
        }

        public void Stop()
        {
            vibrating = false;
            // 4. Retour exact à la pose de repos.
            RestorePose();
        }

        private void Update()
        {
            if (!vibrating) return;

            // 2. Salve ou pause ?
            // Un cycle = une salve + une pause (ex. 0,4 s + 0,6 s = 1 s).
            // « tempsDansLeCycle » repart de 0 au début de chaque cycle, comme l'aiguille des secondes
            // qui repart de 0 à chaque minute : de 0 à 0,4 s on vibre, de 0,4 à 1 s on se repose.
            float cycle = burstOn + burstOff;
            float tempsDansLeCycle = Time.time % cycle;
            if (tempsDansLeCycle > burstOn)
            {
                RestorePose();
                return;
            }

            // 3. Vibration : on repart TOUJOURS de la pose de repos (sinon les décalages s'accumulent).
            // Position : un petit saut au hasard ; le Y en valeur absolue pour ne jamais s'enfoncer dans le bureau.
            Vector3 saut = Random.insideUnitSphere * positionAmplitude * strength;
            saut.y = Mathf.Abs(saut.y);
            transform.localPosition = restPosition + saut;

            // Rotation : surtout autour de l'axe vertical (Y), comme un vrai téléphone qui pivote en vibrant,
            // et un peu en X et Z pour qu'il « sautille ».
            float angle = rotationAmplitude * strength;
            Quaternion pivot = Quaternion.Euler(
                Random.Range(-1f, 1f) * angle * 0.3f,
                Random.Range(-1f, 1f) * angle,
                Random.Range(-1f, 1f) * angle * 0.3f);
            // Les rotations se combinent par multiplication : « pose de repos, puis petit pivot ».
            transform.localRotation = restRotation * pivot;
        }

        private void RestorePose()
        {
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
        }

        private void OnDisable() => Stop();
    }
}
