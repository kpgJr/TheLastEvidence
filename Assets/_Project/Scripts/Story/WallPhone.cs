using System;
using System.Collections;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Téléphone mural à combiné détachable :
    ///  - il sonne (son 3D) et affiche un message quand le joueur s'approche ;
    ///  - le combiné est un vrai objet : il quitte son support, reste relié par le cordon (limite de longueur,
    ///    il pend s'il est lâché) et la conversation commence quand il est porté à l'oreille ;
    ///  - VR : prendre le combiné avec la poignée (ou la gâchette en visant le téléphone), le porter à l'oreille,
    ///    puis le reposer sur son support (il s'y accroche à moins de 25 cm) ;
    ///  - bureau : viser le téléphone et appuyer sur la touche d'interaction : le combiné vient à l'oreille ;
    ///    même touche pour raccrocher (le joueur reste près du téléphone pendant l'appel).
    /// </summary>
    public class WallPhone : InteractableBase, ISaveable
    {
        public enum State { OnHook, InHand, AtEar }

        [SerializeField] private GrabbableObject handset;
        [Tooltip("Pose du combiné raccroché (locale au téléphone).")]
        [SerializeField] private Vector3 cradlePosition;
        [SerializeField] private Quaternion cradleRotation = Quaternion.identity;
        [Tooltip("Départ du cordon sur le boîtier (local au téléphone) et arrivée sur le combiné (local au combiné).")]
        [SerializeField] private Vector3 cordAnchor;
        [SerializeField] private Vector3 cordOnHandset;
        [SerializeField] private float cordLength = 0.8f;
        [SerializeField] private LineRenderer cord;
        [SerializeField] private AudioSource ringSource;
        [SerializeField] private float messageDistance = 2.2f;
        [SerializeField] private float earDistance = 0.25f;
        [SerializeField] private float hookDistance = 0.25f;

        public State Current { get; private set; } = State.OnHook;
        public bool IsRinging { get; private set; }
        public GrabbableObject Handset => handset;
        public bool IsOffHook => Current != State.OnHook;

        /// <summary>Combiné porté à l'oreille (début de la conversation).</summary>
        public event Action AnsweredAtEar;
        /// <summary>Combiné reposé sur son support.</summary>
        public event Action HungUp;

        private Rigidbody body;
        private ConfigurableJoint joint;
        private bool messageShown, desktopHold, earNotified;
        private Coroutine snap;
        private readonly Vector3[] cordPoints = new Vector3[24];

        public void Configure(GrabbableObject handsetObject, Vector3 cradlePos, Quaternion cradleRot, Vector3 anchor, Vector3 onHandset,
            LineRenderer cordLine, AudioSource ring)
        {
            handset = handsetObject; cradlePosition = cradlePos; cradleRotation = cradleRot; cordAnchor = anchor; cordOnHandset = onHandset;
            cord = cordLine; ringSource = ring;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (body == null) { body = gameObject.AddComponent<Rigidbody>(); body.isKinematic = true; }
            if (handset != null)
            {
                // Le combiné ne heurte pas son propre boîtier (il y est accroché).
                foreach (var own in GetComponents<Collider>())
                    foreach (var c in handset.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(own, c);
                handset.Grabbed += OnHandsetGrabbed;
                handset.Released += OnHandsetReleased;
            }
            if (cord != null) cord.positionCount = cordPoints.Length;
        }

        private void Start() => PutOnHook(false);

        private void OnDestroy()
        {
            if (handset == null) return;
            handset.Grabbed -= OnHandsetGrabbed;
            handset.Released -= OnHandsetReleased;
        }

        // ------------------------------------------------------------------ Sonnerie

        public void Ring(bool on)
        {
            IsRinging = on;
            messageShown = false;
            if (ringSource == null) return;
            if (on && !ringSource.isPlaying)
            {
                if (ringSource.clip == null && AudioManager.Instance != null) ringSource.clip = AudioManager.Instance.GetClip(SfxType.PhoneRing);
                ringSource.volume = AudioManager.Instance != null ? AudioManager.Instance.SfxVolumeFactor * 0.9f : 0.9f;
                ringSource.Play();
            }
            else if (!on) ringSource.Stop();
        }

        // ------------------------------------------------------------------ Interaction (rayon)

        public override bool CanInteract() => Current == State.OnHook ? handset != null && handset.GrabEnabled : true;

        protected override string GetAvailablePrompt()
        {
            if (Current != State.OnHook) return "Raccrocher le téléphone";
            if (handset == null || !handset.GrabEnabled) return string.Empty;
            return IsRinging ? "Décrocher le téléphone" : "Décrocher";
        }

        protected override void OnInteract(PlayerRig player)
        {
            var grab = GrabController.Ensure(player);
            if (Current == State.OnHook)
            {
                if (grab != null) grab.GrabWithPointer(handset);
            }
            else HangUp();
        }

        /// <summary>Raccroche : le combiné retourne sur son support (depuis la main, l'oreille ou en pendant au cordon).</summary>
        public void HangUp()
        {
            if (Current == State.OnHook) return;
            if (handset.IsHeld) handset.Drop(); // → OnHandsetReleased → retour au support
            else ReturnToCradle();
        }

        private void OnHandsetGrabbed(GrabbableObject g)
        {
            if (snap != null) { StopCoroutine(snap); snap = null; }
            bool wasOnHook = Current == State.OnHook;
            Current = State.InHand;
            earNotified = false;
            if (wasOnHook) AudioManager.Instance?.PlaySfxAt(SfxType.PhonePickup, transform.position, 0.8f);
            Ring(false);
            handset.transform.SetParent(null, true);
            desktopHold = !PlatformMode.IsVR;
            if (desktopHold)
            {
                // Bureau : le combiné va à l'oreille ; le joueur reste au téléphone pendant l'appel.
                var cam = PlayerRig.Current != null ? PlayerRig.Current.ViewCamera.transform : Camera.main.transform;
                handset.HoldTargetOverride = () => new Pose(
                    cam.position + cam.right * 0.1f - cam.up * 0.03f + cam.forward * 0.02f,
                    cam.rotation * Quaternion.Euler(10f, -80f, 0f));
                SetHandsetColliders(false);
                if (PlayerRig.Current != null) PlayerRig.Current.LocomotionLocked = true;
            }
            else CreateJoint();
            StorySaveManager.RequestSave();
        }

        private void OnHandsetReleased(GrabbableObject g)
        {
            handset.HoldTargetOverride = null;
            if (desktopHold || Vector3.Distance(handset.transform.position, transform.TransformPoint(cradlePosition)) < hookDistance)
                ReturnToCradle();
            else Current = State.InHand; // pend au bout du cordon
        }

        private void ReturnToCradle()
        {
            if (snap != null) StopCoroutine(snap);
            snap = StartCoroutine(SnapToCradle());
        }

        private IEnumerator SnapToCradle()
        {
            DestroyJoint();
            var rb = handset.Body;
            rb.isKinematic = true;
            handset.transform.SetParent(transform, true);
            Vector3 p0 = handset.transform.localPosition;
            Quaternion r0 = handset.transform.localRotation;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.35f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                handset.transform.localPosition = Vector3.Lerp(p0, cradlePosition, k);
                handset.transform.localRotation = Quaternion.Slerp(r0, cradleRotation, k);
                yield return null;
            }
            snap = null;
            PutOnHook(true);
        }

        private void PutOnHook(bool notify)
        {
            DestroyJoint();
            if (handset == null) return;
            handset.HoldTargetOverride = null;
            handset.transform.SetParent(transform, false);
            handset.transform.localPosition = cradlePosition;
            handset.transform.localRotation = cradleRotation;
            handset.Body.isKinematic = true;
            SetHandsetColliders(true);
            bool wasOff = Current != State.OnHook;
            Current = State.OnHook;
            if (desktopHold && PlayerRig.Current != null) PlayerRig.Current.LocomotionLocked = false;
            desktopHold = false;
            if (notify && wasOff)
            {
                AudioManager.Instance?.PlaySfxAt(SfxType.PhonePickup, transform.position, 0.6f);
                HungUp?.Invoke();
                StorySaveManager.RequestSave();
            }
        }

        private void SetHandsetColliders(bool on)
        {
            foreach (var c in handset.GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }

        private void CreateJoint()
        {
            if (joint != null) return;
            joint = handset.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = body;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = cordOnHandset;
            joint.connectedAnchor = cordAnchor;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            joint.linearLimit = new SoftJointLimit { limit = cordLength };
            joint.linearLimitSpring = new SoftJointLimitSpring { spring = 0f };
        }

        private void DestroyJoint()
        {
            if (joint == null) return;
            Destroy(joint);
            joint = null;
        }

        // ------------------------------------------------------------------ Mise à jour

        private void Update()
        {
            var rig = PlayerRig.Current;
            if (rig == null || handset == null) return;
            Vector3 head = rig.ViewCamera.transform.position;

            if (IsRinging && !messageShown && Current == State.OnHook &&
                Vector3.Distance(new Vector3(head.x, transform.position.y, head.z), transform.position) < messageDistance)
            {
                messageShown = true;
                GameEvents.RaiseNotification(PlatformMode.IsVR
                    ? "Le téléphone sonne : prenez le combiné (poignée) et portez-le à l'oreille."
                    : "Le téléphone sonne : décrochez le combiné.");
            }

            if (Current != State.OnHook && handset.IsHeld)
            {
                bool atEar = Vector3.Distance(handset.transform.position, head) < earDistance;
                Current = atEar ? State.AtEar : State.InHand;
                if (atEar && !earNotified)
                {
                    earNotified = true;
                    AnsweredAtEar?.Invoke();
                }
            }
            UpdateCord();
        }

        private void UpdateCord()
        {
            if (cord == null) return;
            Vector3 a = transform.TransformPoint(cordAnchor);
            Vector3 b = handset.transform.TransformPoint(cordOnHandset);
            float slack = Mathf.Max(0.05f, cordLength - Vector3.Distance(a, b));
            Vector3 mid = (a + b) * 0.5f + Vector3.down * slack * 0.6f;
            for (int i = 0; i < cordPoints.Length; i++)
            {
                float t = i / (cordPoints.Length - 1f);
                cordPoints[i] = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * mid + t * t * b;
            }
            cord.SetPositions(cordPoints);
        }

        // ------------------------------------------------------------------ Sauvegarde : le combiné est toujours raccroché à la reprise

        public string CaptureState() => string.Empty;

        public void RestoreState(string state) { }
    }
}
