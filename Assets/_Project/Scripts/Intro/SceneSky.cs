using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Affiche le ciel de la scène (RenderSettings.skybox, ici l'HDRI de rue de nuit) derrière le décor :
    /// la caméra du joueur efface l'écran en noir uni par défaut (RigFactory). Rétablit le noir à la sortie de la scène.
    /// </summary>
    public class SceneSky : MonoBehaviour
    {
        private Camera managed;

        private void LateUpdate()
        {
            var cam = PlayerRig.Current != null ? PlayerRig.Current.ViewCamera : Camera.main;
            if (cam == null || RenderSettings.skybox == null) return;
            if (cam != managed) Restore();
            managed = cam;
            if (cam.clearFlags != CameraClearFlags.Skybox) cam.clearFlags = CameraClearFlags.Skybox;
        }

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (managed != null) managed.clearFlags = CameraClearFlags.SolidColor;
            managed = null;
        }
    }
}
