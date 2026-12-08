using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Lampe torche à la ceinture.
    /// - Bureau : F la sort (main droite, visible en bas de l'image) ou la range ; clic droit l'allume ou l'éteint.
    /// - VR : main gauche près de la hanche + poignée gauche pour la sortir ou la ranger ; gâchette gauche pour l'allumer.
    /// Rangée, elle est éteinte et invisible : on ne la voit que sortie. Le faisceau part du bout de la torche, avec un léger
    /// halo autour de la lentille qui éclaire la pièce proche.
    /// </summary>
    public class FlashlightController : MonoBehaviour
    {
        public const string ModelResource = "Props/Torche";
        private const float MoveTime = 0.3f;
        private const float BeltReach = 0.3f;

        [SerializeField] private Light spotLight;

        private Transform torch;           // modèle (avec la lumière au bout)
        private Transform hand;            // caméra (bureau) ou manette gauche (VR)
        private Vector3 handPos;
        private Quaternion handRot = Quaternion.identity;
        private Transform head;
        private bool vr;
        private float blend;               // 0 = à la ceinture, 1 = en main
        private bool gripDown;
        private Renderer[] torchRenderers;
        private Light halo;                // lumière diffuse douce au bout (allumée avec le faisceau)
        private const float HiddenBelow = 0.05f;

        public bool IsOut { get; private set; }
        public bool IsOn => spotLight != null && spotLight.enabled;
        /// <summary>Vrai quand le modèle de la torche est affiché (sortie ou en mouvement).</summary>
        public bool IsVisible => torchRenderers != null && torchRenderers.Length > 0 && torchRenderers[0].enabled;
        public Light Halo => halo;
        public Transform Torch => torch;
        public Light Beam => spotLight;
        /// <summary>Vrai quand la torche occupe la main gauche (VR) : la main gauche ne saisit plus d'objets.</summary>
        public static bool LeftHandBusy { get; private set; }

        /// <summary>Compatibilité : lumière seule, sans modèle (sortie d'office).</summary>
        public void Init(Light light)
        {
            spotLight = light;
            IsOut = true; blend = 1f;
        }

        /// <summary>Torche visible : modèle à la ceinture, tenu par <paramref name="holdingHand"/> une fois sorti.</summary>
        public void Setup(Light light, Transform holdingHand, Vector3 localPos, Quaternion localRot, Transform viewHead, bool isVR)
        {
            spotLight = light;
            hand = holdingHand; handPos = localPos; handRot = localRot; head = viewHead; vr = isVR;
            torch = CreateModel(transform).transform;
            // Faisceau au bout de la torche, dans son axe.
            var tip = torch.Find("Bout");
            light.transform.SetParent(tip != null ? tip : torch, false);
            light.transform.localPosition = Vector3.zero;
            light.transform.localRotation = Quaternion.identity;
            light.enabled = false;
            var haloGo = new GameObject("Halo");
            haloGo.transform.SetParent(light.transform, false);
            haloGo.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            halo = haloGo.AddComponent<Light>();
            halo.type = LightType.Point;
            halo.color = light.color;
            halo.range = 4.5f;
            halo.intensity = 0.9f;
            halo.shadows = LightShadows.None;
            halo.enabled = false;
            torchRenderers = torch.GetComponentsInChildren<Renderer>(true);
            foreach (var r in torchRenderers) r.enabled = false; // rangée : invisible
            IsOut = false; blend = 0f;
            PlaceTorch();
        }

        /// <summary>Modèle de la torche (Resources), ou à défaut un cylindre ; « Bout » = lentille, axe +Z.</summary>
        public static GameObject CreateModel(Transform parent)
        {
            var prefab = Resources.Load<GameObject>(ModelResource);
            GameObject go;
            if (prefab != null) go = Instantiate(prefab, parent, false);
            else
            {
                go = new GameObject("Torche");
                go.transform.SetParent(parent, false);
                var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(go.transform, false);
                body.transform.localRotation = Quaternion.Euler(90, 0, 0);
                body.transform.localScale = new Vector3(0.035f, 0.1f, 0.035f);
                var tip = new GameObject("Bout").transform;
                tip.SetParent(go.transform, false);
                tip.localPosition = new Vector3(0, 0, 0.1f);
            }
            go.name = "Torche";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2; // Ignore Raycast
            return go;
        }

        private void Start()
        {
            if (spotLight != null && torch != null) spotLight.enabled = false;
        }

        private void OnDestroy()
        {
            if (vr) LeftHandBusy = false;
        }

        private void Update()
        {
            bool active = GameManager.Instance == null || GameManager.Instance.IsGameplayActive;
            if (!active) return;
            if (torch != null)
            {
                if (GameInput.FlashlightHolster != null && GameInput.FlashlightHolster.WasPressedThisFrame()) SetOut(!IsOut);
                if (vr && GameInput.LeftGripValue != null)
                {
                    float v = GameInput.LeftGripValue.ReadValue<float>();
                    if (!gripDown && v > 0.6f)
                    {
                        gripDown = true;
                        // Main à la ceinture : on prend la torche ; torche en main ramenée à la ceinture : on la range.
                        if (hand != null && Vector3.Distance(hand.position, BeltPose().position) < BeltReach) SetOut(!IsOut);
                    }
                    else if (gripDown && v < 0.35f) gripDown = false;
                }
            }
            if (GameInput.Flashlight.WasPressedThisFrame())
            {
                if (IsOut) Toggle();
                else GameEvents.RaiseNotification(vr ? "Prenez la torche à votre ceinture (main gauche, poignée)." : $"Sortez la torche ({GameInput.GetKeyboardDisplay(GameInput.FlashlightHolster)}).");
            }
        }

        private void LateUpdate()
        {
            if (torch == null) return;
            blend = Mathf.MoveTowards(blend, IsOut ? 1f : 0f, Time.deltaTime / MoveTime);
            PlaceTorch();
            bool show = blend > HiddenBelow;
            if (torchRenderers != null && torchRenderers.Length > 0 && torchRenderers[0].enabled != show)
                foreach (var r in torchRenderers) if (r != null) r.enabled = show;
            if (halo != null) halo.enabled = spotLight != null && spotLight.enabled;
        }

        /// <summary>Sort ou range la torche. Rangée, elle s'éteint.</summary>
        public void SetOut(bool value)
        {
            if (torch == null || IsOut == value) return;
            IsOut = value;
            if (vr) LeftHandBusy = value;
            if (!value && spotLight != null) spotLight.enabled = false;
            AudioManager.Instance?.PlaySfxAt(SfxType.Keys, torch.position, 0.35f, value ? 1.25f : 1.1f);
        }

        public void Toggle()
        {
            if (spotLight == null || !IsOut) return;
            spotLight.enabled = !spotLight.enabled;
            if (torch != null) AudioManager.Instance?.PlaySfxAt(SfxType.Switch, torch.position, 0.7f, 1.35f);
            else AudioManager.Instance?.PlaySfx(SfxType.Switch);
        }

        /// <summary>Accroche à la ceinture : hanche gauche (VR) ou droite (bureau), sous la tête, tournée avec le regard.</summary>
        private Pose BeltPose()
        {
            Transform h = head != null ? head : transform;
            Vector3 fwd = h.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 p = h.position + Vector3.down * 0.72f + right * (vr ? -0.17f : 0.17f) + fwd * 0.06f;
            // Pendue lentille en bas.
            Quaternion r = Quaternion.LookRotation(Vector3.down, fwd);
            return new Pose(p, r);
        }

        private void PlaceTorch()
        {
            var belt = BeltPose();
            Pose held = hand != null ? new Pose(hand.TransformPoint(handPos), hand.rotation * handRot) : belt;
            float t = Mathf.SmoothStep(0f, 1f, blend);
            torch.SetPositionAndRotation(Vector3.Lerp(belt.position, held.position, t), Quaternion.Slerp(belt.rotation, held.rotation, t));
        }
    }
}
