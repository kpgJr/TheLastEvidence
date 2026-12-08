using System.Collections.Generic;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Prise d'objets physiques (GrabbableObject), sur le rig du joueur :
    ///  - bureau : un objet à la fois, présenté devant la caméra ; molette = rotation, R = retourner ;
    ///  - VR : chaque main prend avec le bouton de poignée (objet à moins de 12 cm), la gâchette prend à distance
    ///    (main droite) ; au relâchement l'objet garde la vitesse de la main (lancer, chute).
    /// Les objets tenus suivent leur cible par la vitesse du Rigidbody : ils ne traversent pas les murs ni les meubles.
    /// Le joueur pousse aussi les meubles mobiles en marchant dedans.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class GrabController : MonoBehaviour
    {
        public static GrabController Current { get; private set; }

        private const float GripPress = 0.6f, GripRelease = 0.35f, HandRadius = 0.12f;
        private const float MaxSpeed = 10f, MaxFurnitureSpeed = 2.5f, BreakDistance = 1.2f;

        private class Hand
        {
            public Transform transform;
            public UnityEngine.InputSystem.InputAction grip;
            public GrabbableObject held;
            public Vector3 localPos;
            public Quaternion localRot;
            public bool gripDown;
            public readonly Queue<(Vector3 p, Quaternion r, float t)> history = new Queue<(Vector3, Quaternion, float)>();
        }

        private PlayerRig rig;
        private CharacterController controller;
        private Hand desktop, left, right;
        private readonly List<Hand> hands = new List<Hand>();
        private readonly Collider[] overlap = new Collider[24];

        public GrabbableObject DesktopHeld => desktop?.held;
        public IEnumerable<GrabbableObject> HeldObjects { get { foreach (var h in hands) if (h.held != null) yield return h.held; } }

        public static GrabController Ensure(PlayerRig rig)
        {
            if (rig == null) return null;
            var g = rig.GetComponent<GrabController>();
            return g != null ? g : rig.gameObject.AddComponent<GrabController>();
        }

        private void Awake()
        {
            Current = this;
            rig = GetComponent<PlayerRig>();
            controller = GetComponent<CharacterController>();
            GameInput.EnsureCreated();
            if (rig is VRPlayerController vr)
            {
                left = new Hand { transform = vr.LeftController, grip = GameInput.LeftGripValue };
                right = new Hand { transform = vr.InteractionOrigin, grip = GameInput.RightGripValue };
                hands.Add(left); hands.Add(right);
            }
            else
            {
                desktop = new Hand { transform = rig != null ? rig.ViewCamera.transform : null };
                hands.Add(desktop);
            }
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        // ------------------------------------------------------------------ Prise

        /// <summary>Prise par le rayon d'interaction : devant la caméra (bureau) ou dans la main droite (VR, à distance).</summary>
        public void GrabWithPointer(GrabbableObject obj)
        {
            if (obj == null || obj.IsHeld) return;
            if (desktop != null)
            {
                if (desktop.held != null) Release(desktop.held, Vector3.zero, Vector3.zero);
                var cam = desktop.transform;
                desktop.localPos = Vector3.forward * obj.HoldDistance;
                // Orientation conservée par rapport au regard (seulement le cap pour un meuble).
                desktop.localRot = Quaternion.Inverse(YawOnly(cam.rotation)) * obj.transform.rotation;
                Attach(desktop, obj);
            }
            else if (right != null && right.transform != null)
            {
                if (right.held != null) Release(right.held, Vector3.zero, Vector3.zero);
                right.localPos = obj.IsFurniture ? right.transform.InverseTransformPoint(obj.transform.position) : new Vector3(0f, -0.02f, 0.09f);
                right.localRot = Quaternion.Inverse(right.transform.rotation) * obj.transform.rotation;
                Attach(right, obj);
            }
        }

        private void Attach(Hand hand, GrabbableObject obj)
        {
            foreach (var h in hands) if (h.held == obj) h.held = null; // passage d'une main à l'autre
            hand.held = obj;
            hand.history.Clear();
            SetPlayerCollision(obj, false);
            obj.OnGrabbed(hand.transform);
        }

        public void Release(GrabbableObject obj, Vector3 velocity, Vector3 angularVelocity)
        {
            foreach (var h in hands)
                if (h.held == obj)
                {
                    h.held = null;
                    SetPlayerCollision(obj, true);
                    obj.OnReleased(velocity, angularVelocity);
                }
        }

        /// <summary>Oublie un objet désactivé ou détruit pendant la prise (verre brisé dans la main, clés rangées).</summary>
        internal void ForgetHeld(GrabbableObject obj)
        {
            foreach (var h in hands) if (h.held == obj) h.held = null;
        }

        /// <summary>Retourne l'objet tenu d'un quart de tour (touche d'examen).</summary>
        public void Flip(GrabbableObject obj)
        {
            foreach (var h in hands)
                if (h.held == obj && !obj.IsFurniture)
                    h.localRot = Quaternion.AngleAxis(90f, Vector3.right) * h.localRot;
        }

        private void SetPlayerCollision(GrabbableObject obj, bool enabled)
        {
            if (controller == null) return;
            foreach (var c in obj.GetComponentsInChildren<Collider>()) if (c != null) Physics.IgnoreCollision(controller, c, !enabled);
        }

        private static Quaternion YawOnly(Quaternion q) => Quaternion.Euler(0f, q.eulerAngles.y, 0f);

        // ------------------------------------------------------------------ Mise à jour

        private void Update()
        {
            bool gameplay = GameManager.Instance == null || GameManager.Instance.IsGameplayActive;
            if (desktop != null && desktop.held != null && gameplay)
            {
                // Molette : rotation autour de la verticale.
                float scroll = GameInput.Zoom.ReadValue<float>();
                if (Mathf.Abs(scroll) > 0.01f) desktop.localRot = Quaternion.AngleAxis(Mathf.Sign(scroll) * 15f, Vector3.up) * desktop.localRot;
            }
            foreach (var h in hands)
            {
                if (h.grip == null || h.transform == null) continue;
                float v = gameplay ? h.grip.ReadValue<float>() : 0f;
                if (!h.gripDown && v > GripPress) { h.gripDown = true; TryGripGrab(h); }
                else if (h.gripDown && v < GripRelease)
                {
                    h.gripDown = false;
                    if (h.held != null)
                    {
                        HandVelocity(h, out var lin, out var ang);
                        Release(h.held, lin, ang);
                    }
                }
                // Historique de la main pour la vitesse de lancer.
                h.history.Enqueue((h.transform.position, h.transform.rotation, Time.time));
                while (h.history.Count > 8) h.history.Dequeue();
            }
        }

        private void TryGripGrab(Hand h)
        {
            if (h.held != null) return;
            if (h == left && FlashlightController.LeftHandBusy) return; // la main gauche tient la torche
            Vector3 p = h.transform.position + h.transform.forward * 0.03f;
            int n = Physics.OverlapSphereNonAlloc(p, HandRadius, overlap, ~0, QueryTriggerInteraction.Ignore);
            GrabbableObject best = null; float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var g = overlap[i].GetComponentInParent<GrabbableObject>();
                if (g == null || !g.GrabEnabled || !g.isActiveAndEnabled) continue;
                float d = (overlap[i].ClosestPoint(p) - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = g; }
            }
            if (best == null) return;
            if (best.IsHeld) Release(best, Vector3.zero, Vector3.zero);
            h.localPos = h.transform.InverseTransformPoint(best.transform.position);
            h.localRot = Quaternion.Inverse(h.transform.rotation) * best.transform.rotation;
            Attach(h, best);
            Haptics.PulseHand(h != left, 0.3f, 0.05f);
        }

        private void HandVelocity(Hand h, out Vector3 linear, out Vector3 angular)
        {
            linear = angular = Vector3.zero;
            if (h.history.Count < 2) return;
            var a = h.history.Peek();
            var b = (h.transform.position, h.transform.rotation, Time.time);
            float dt = Mathf.Max(b.Item3 - a.t, 1e-3f);
            linear = Vector3.ClampMagnitude((b.Item1 - a.p) / dt, 8f);
            (b.Item2 * Quaternion.Inverse(a.r)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (!float.IsNaN(axis.x)) angular = axis * (angle * Mathf.Deg2Rad / dt);
        }

        private void FixedUpdate()
        {
            foreach (var h in hands)
            {
                var obj = h.held;
                if (obj == null) continue;
                if (obj == null || !obj.isActiveAndEnabled) { h.held = null; continue; }
                Pose target = Target(h, obj);
                var rb = obj.Body;
                Vector3 delta = target.position - rb.position;
                // Objet coincé derrière un obstacle : il échappe à la main.
                if (delta.magnitude > BreakDistance && obj.HoldTargetOverride == null)
                {
                    Release(obj, Vector3.zero, Vector3.zero);
                    continue;
                }
                float max = obj.IsFurniture ? MaxFurnitureSpeed : MaxSpeed;
                Vector3 vel = Vector3.ClampMagnitude(delta / Time.fixedDeltaTime * 0.6f, max);
                if (obj.IsFurniture) vel.y = Mathf.Min(rb.linearVelocity.y, 0f);
                rb.linearVelocity = vel;
                (target.rotation * Quaternion.Inverse(rb.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                rb.angularVelocity = float.IsNaN(axis.x) || Mathf.Abs(angle) < 0.01f
                    ? Vector3.zero
                    : Vector3.ClampMagnitude(axis * (angle * Mathf.Deg2Rad / Time.fixedDeltaTime * 0.5f), 25f);
            }
        }

        private Pose Target(Hand h, GrabbableObject obj)
        {
            if (obj.HoldTargetOverride != null) return obj.HoldTargetOverride();
            var t = h.transform;
            if (obj.IsFurniture)
            {
                // Meuble : reste au sol et debout, suit le cap de la main ou du regard.
                Quaternion yaw = YawOnly(t.rotation);
                Vector3 p;
                if (h == desktop)
                {
                    Vector3 fwd = yaw * Vector3.forward;
                    p = new Vector3(rig.transform.position.x, obj.Body.position.y, rig.transform.position.z) + fwd * 1.0f;
                }
                else
                {
                    p = t.TransformPoint(h.localPos);
                    p.y = obj.Body.position.y;
                }
                return new Pose(p, YawOnly(yaw * h.localRot));
            }
            if (h == desktop)
                return new Pose(t.position + t.forward * obj.HoldDistance, YawOnly(t.rotation) * h.localRot);
            return new Pose(t.TransformPoint(h.localPos), t.rotation * h.localRot);
        }

        // ------------------------------------------------------------------ Pousser les meubles

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var body = hit.rigidbody;
            if (body == null || body.isKinematic || hit.moveDirection.y < -0.3f) return;
            var g = body.GetComponent<GrabbableObject>();
            if (g != null && g.IsHeld) return;
            Vector3 push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            float speed = controller != null ? new Vector3(controller.velocity.x, 0, controller.velocity.z).magnitude : 1f;
            body.WakeUp();
            // Le meuble avance à la vitesse du joueur (sans accumuler d'élan d'une image à l'autre).
            Vector3 v = push.normalized * Mathf.Clamp(speed, 0.4f, 2f);
            body.linearVelocity = new Vector3(v.x, body.linearVelocity.y, v.z);
        }
    }
}
