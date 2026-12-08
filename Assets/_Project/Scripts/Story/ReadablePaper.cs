using System;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Papier, dossier ou photo lisible : le texte est imprimé sur la feuille (lisible de près en VR) et s'affiche
    /// en grand avec la touche d'examen (R / X), que la feuille soit tenue ou posée.
    /// À placer avec un GrabbableObject (prendre, tourner, poser).
    /// </summary>
    public class ReadablePaper : MonoBehaviour
    {
        [SerializeField] private string title;
        [TextArea(4, 20)] [SerializeField] private string body;

        public string Title => title;
        public bool WasRead { get; private set; }
        public event Action<ReadablePaper> ReadDone;

        public void Configure(string paperTitle, string text)
        {
            title = paperTitle; body = text;
        }

        public void Read()
        {
            if (DocumentUI.Instance == null) { MarkRead(); return; }
            AudioManager.Instance?.PlaySfx(SfxType.Paper);
            DocumentUI.Instance.Show(title, body, MarkRead);
        }

        private void MarkRead()
        {
            WasRead = true;
            ReadDone?.Invoke(this);
        }
    }
}
