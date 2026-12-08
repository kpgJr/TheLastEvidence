using System;
using System.Globalization;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Objet physique que l'on peut prendre, tourner, poser ou lâcher (bibelots, papiers, verres, clés, combiné, chaises).
    ///  - Bureau : viser + touche d'interaction pour le prendre (il flotte devant la caméra), molette pour le tourner,
    ///    touche d'examen pour le retourner (ou le lire si c'est un papier), interaction à nouveau pour le poser.
    ///  - VR : bouton de poignée près de l'objet (main gauche ou droite), ou gâchette à distance (l'objet vient dans la main).
    ///    Relâcher la poignée le lâche avec la vitesse de la main : il peut tomber, rouler, se briser.
    /// L'objet tenu est déplacé par sa vitesse (pas par téléportation) : il bute contre les murs et les meubles.
    /// Les meubles (chaises) sont « traînés » : ils restent au sol et debout.
    /// La position est sauvegardée (StorySaveManager) quand l'objet est posé ou s'est immobilisé.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class GrabbableObject : InteractableBase, IExaminable, ISaveable
    {
        [SerializeField] private string displayName = "Objet";
        [Tooltip("Meuble : traîné au sol (reste debout), pas porté à la main.")]
        [SerializeField] private bool furniture;
        [Tooltip("Reste immobile (cinématique) tant qu'il n'a pas été pris : objet posé dans un tiroir.")]
        [SerializeField] private bool kinematicUntilGrabbed;
        [Tooltip("Distance de présentation devant la caméra (bureau).")]
        [SerializeField] private float holdDistance = 0.55f;
        [SerializeField] private SfxType grabSound = SfxType.Pickup;

        public event Action<GrabbableObject> Grabbed;
        public event Action<GrabbableObject> Released;

        public string DisplayName => displayName;
        public bool IsFurniture => furniture;
        public bool IsHeld => holder != null;
        public bool WasGrabbed { get; private set; }
        public Rigidbody Body { get; private set; }
        public float HoldDistance => holdDistance;
        /// <summary>Main ou caméra qui tient l'objet (null s'il est libre).</summary>
        public Transform Holder => holder;
        /// <summary>Désactive la prise (combiné raccroché pendant une cinématique, par exemple).</summary>
        public bool GrabEnabled { get; set; } = true;
        /// <summary>Position et orientation visées pendant la prise (calculées par GrabController).</summary>
        public Func<Pose> HoldTargetOverride { get; set; }

        private Transform holder;
        private bool wasMoving, released;
        private Vector3 spawnPos;
        private Quaternion spawnRot;
        private float settleCheck;

        public void Configure(string name, bool isFurniture, bool kinematicUntilTaken = false, float distance = 0.55f)
        {
            displayName = name; furniture = isFurniture; kinematicUntilGrabbed = kinematicUntilTaken; holdDistance = distance;
        }

        protected virtual void Awake()
        {
            Body = GetComponent<Rigidbody>();
            spawnPos = transform.position; spawnRot = transform.rotation;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            if (kinematicUntilGrabbed) Body.isKinematic = true;
            if (furniture) Body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        private void Start()
        {
            // Posé au repos : pas de vibration au chargement.
            if (!Body.isKinematic) Body.Sleep();
        }

        // ------------------------------------------------------------------ Interaction (rayon)

        public override bool CanInteract() => GrabEnabled || IsHeld;

        protected override string GetAvailablePrompt()
        {
            if (IsHeld)
            {
                string action = GetComponent<IHeldAction>() is IHeldAction h && !string.IsNullOrEmpty(h.HeldActionPrompt)
                    ? $"   {GameInput.GetKeyboardDisplay(GameInput.Examine)} : {h.HeldActionPrompt}" : "";
                return (furniture ? $"Lâcher : {displayName}" : $"Poser : {displayName}") + action;
            }
            if (!GrabEnabled) return string.Empty;
            return furniture ? $"Déplacer : {displayName}" : $"Prendre : {displayName}";
        }

        protected override void OnInteract(PlayerRig player)
        {
            var grab = GrabController.Ensure(player);
            if (grab == null) return;
            if (IsHeld) grab.Release(this, Vector3.zero, Vector3.zero);
            else if (GrabEnabled) grab.GrabWithPointer(this);
        }

        /// <summary>Touche d'examen (R / X) : lire un papier, sinon retourner l'objet tenu.</summary>
        public void Examine(PlayerRig player)
        {
            var paper = GetComponent<ReadablePaper>();
            if (paper != null) { paper.Read(); return; }
            if (GetComponent<IHeldAction>() != null) return; // l'objet gère lui-même la touche d'examen quand il est tenu
            if (IsHeld) GrabController.Ensure(player)?.Flip(this);
        }

        // ------------------------------------------------------------------ Prise et lâcher (appelés par GrabController)

        internal void OnGrabbed(Transform by)
        {
            holder = by;
            WasGrabbed = true;
            if (transform.parent != null && kinematicUntilGrabbed) transform.SetParent(null, true);
            Body.isKinematic = false;
            Body.useGravity = false;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            AudioManager.Instance?.PlaySfxAt(grabSound, transform.position, 0.6f);
            Grabbed?.Invoke(this);
        }

        internal void OnReleased(Vector3 velocity, Vector3 angularVelocity)
        {
            holder = null;
            Body.useGravity = true;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Body.linearVelocity = furniture ? Vector3.zero : velocity;
            Body.angularVelocity = furniture ? Vector3.zero : angularVelocity;
            released = true;
            settleCheck = 0f;
            Released?.Invoke(this);
            StorySaveManager.RequestSave();
        }

        /// <summary>Relâche l'objet s'il est tenu (sans élan).</summary>
        public void Drop()
        {
            if (IsHeld) GrabController.Current?.Release(this, Vector3.zero, Vector3.zero);
        }

        private void FixedUpdate()
        {
            if (IsHeld || Body.isKinematic) return;
            // Sauvegarde quand l'objet s'immobilise après une chute ou un lancer.
            bool moving = !Body.IsSleeping() && Body.linearVelocity.sqrMagnitude > 0.0004f;
            if (moving) { wasMoving = true; settleCheck = 0f; return; }
            if (!wasMoving && !released) return;
            settleCheck += Time.fixedDeltaTime;
            if (settleCheck > 0.5f)
            {
                wasMoving = released = false;
                StorySaveManager.RequestSave();
            }
        }

        private void OnDisable()
        {
            if (IsHeld) GrabController.Current?.ForgetHeld(this);
        }

        // ------------------------------------------------------------------ Sauvegarde

        public string CaptureState()
        {
            // Jamais déplacé (ni pris, ni bousculé, ni poussé) : position d'origine.
            bool moved = (transform.position - spawnPos).sqrMagnitude > 0.0001f || Quaternion.Angle(transform.rotation, spawnRot) > 1f;
            if (!WasGrabbed && !wasMoving && !moved) return string.Empty;
            Vector3 p = transform.position; Quaternion q = transform.rotation;
            return string.Join(";", Array.ConvertAll(new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w }, f => f.ToString("R", CultureInfo.InvariantCulture)));
        }

        public void RestoreState(string state)
        {
            if (string.IsNullOrEmpty(state)) return;
            var parts = state.Split(';');
            if (parts.Length != 7) return;
            var f = Array.ConvertAll(parts, s => float.Parse(s, CultureInfo.InvariantCulture));
            if (transform.parent != null) transform.SetParent(null, true);
            WasGrabbed = true;
            Body.isKinematic = false;
            transform.SetPositionAndRotation(new Vector3(f[0], f[1], f[2]), new Quaternion(f[3], f[4], f[5], f[6]));
            Body.position = transform.position;
            Body.rotation = transform.rotation;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.Sleep();
        }
    }

    /// <summary>Objet tenu qui a sa propre action (touche d'examen R / X) : par exemple le bouton de la télécommande.</summary>
    public interface IHeldAction
    {
        string HeldActionPrompt { get; }
    }
}
