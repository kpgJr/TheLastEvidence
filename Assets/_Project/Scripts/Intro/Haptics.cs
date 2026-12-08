using UnityEngine;
using UnityEngine.XR;

namespace LastEvidence
{
    /// <summary>
    /// Vibration des manettes VR (Meta Quest, via OpenXR). Sans effet sur PC.
    /// </summary>
    public static class Haptics
    {
        /// <param name="amplitude">0 à 1.</param>
        /// <param name="duration">en secondes.</param>
        public static void Pulse(float amplitude, float duration, bool bothHands = false)
        {
            if (!PlatformMode.IsVR) return;
            Send(XRNode.RightHand, amplitude, duration);
            if (bothHands) Send(XRNode.LeftHand, amplitude, duration);
        }

        /// <summary>Impulsion sur une seule main (prise d'objet).</summary>
        public static void PulseHand(bool rightHand, float amplitude, float duration)
        {
            if (!PlatformMode.IsVR) return;
            Send(rightHand ? XRNode.RightHand : XRNode.LeftHand, amplitude, duration);
        }

        private static void Send(XRNode node, float amplitude, float duration)
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid && device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }
    }
}
