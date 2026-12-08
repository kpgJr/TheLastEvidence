using System;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Aiguilles de l'horloge murale à l'heure réelle (heures, minutes, secondes), en rotation autour de l'axe du cadran.
    /// Les angles de repos (position des aiguilles dans le modèle) sont mesurés à la construction de la scène.
    /// </summary>
    public class ClockHands : MonoBehaviour
    {
        [SerializeField] private Transform hours, minutes, seconds;
        [Tooltip("Axe du cadran (local au parent des aiguilles), dirigé vers l'arrière du cadran : rotation positive = sens horaire vu de face.")]
        [SerializeField] private Vector3 axis = Vector3.forward;
        [Tooltip("Angles (degrés, sens horaire depuis midi) des aiguilles dans le modèle.")]
        [SerializeField] private Vector3 restAngles;

        private Quaternion h0, m0, s0;

        public void Configure(Transform h, Transform m, Transform s, Vector3 dialAxis, Vector3 rest)
        {
            hours = h; minutes = m; seconds = s; axis = dialAxis; restAngles = rest;
        }

        private void Awake()
        {
            if (hours != null) h0 = hours.localRotation;
            if (minutes != null) m0 = minutes.localRotation;
            if (seconds != null) s0 = seconds.localRotation;
        }

        private void Update() => Apply(DateTime.Now);

        public void Apply(DateTime time)
        {
            float s = time.Second + time.Millisecond / 1000f;
            float m = time.Minute + s / 60f;
            float h = time.Hour % 12 + m / 60f;
            Set(hours, h0, h * 30f - restAngles.x);
            Set(minutes, m0, m * 6f - restAngles.y);
            Set(seconds, s0, Mathf.Floor(s) * 6f - restAngles.z); // trotteuse : saute d'une seconde
        }

        private void Set(Transform hand, Quaternion rest, float angle)
        {
            if (hand != null) hand.localRotation = Quaternion.AngleAxis(angle, axis) * rest;
        }
    }
}
