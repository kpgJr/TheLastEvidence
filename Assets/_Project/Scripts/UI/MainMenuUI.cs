using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastEvidence
{
    /// <summary>Menu principal : nouvelle partie, continuer, paramètres, crédits, quitter.</summary>
    public class MainMenuUI : MonoBehaviour
    {
        private UIPanel menu;
        private UIPanel credits;

        private void Start()
        {
            GameInput.EnsureCreated();
            GameSettings.ApplyAll();
            AudioManager.EnsureExists().PlayMusic();
            if (!PlatformMode.IsVR) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

            credits = UIPanel.Create("Crédits", new Vector2(1000, 760));
            if (credits != null)
            {
                var text = UIFactory.CreateText(credits.Body,
                    "<b>The Last Evidence</b>\nPrototype d'escape room d'enquête - Unity 6, URP\n\n" +
                    "Conception, programmation et narration : l'équipe du projet\n" +
                    "Sons : musique libre de droit\n" +
                    "Polices : Caveat, Playfair Display (SIL Open Font License)\n" +
                    "Modèles : primitives Unity",
                    26, TextAlignmentOptions.Center);
                text.rectTransform.Stretch();
            }

            // Menu en post-its sur le tableau d'enquête (scène inspirée de l'affiche).
            var tableau = FindAnyObjectByType<PostItMenu>();
            if (tableau != null)
            {
                tableau.Construire(new[]
                {
                    new PostItMenu.Option("Jouer", NewGame),
                    new PostItMenu.Option("Mode histoire", null, false, "Bientôt"), // Emplacement prévu, non cliquable.
                    new PostItMenu.Option("Continuer", SceneLoader.ContinueGame, SaveManager.HasSave(),
                        SaveManager.HasSave() ? null : "aucune sauvegarde"),
                    new PostItMenu.Option("Options", () => SettingsUI.Instance?.Open()),
                    new PostItMenu.Option("Crédits", () => credits?.Open()),
                    new PostItMenu.Option("Quitter", Quit),
                });
                // Lancement du jeu : Menu_and_pause en boucle, en 3D, venant du tableau.
                AudioManager3D.EnsureExists().JouerMenu(tableau.transform, true);
                return;
            }

            // Ancien menu (panneau), utilisé seulement si la scène n'a pas de tableau.
            menu = UIPanel.Create("THE LAST EVIDENCE", new Vector2(820, 900), false);
            if (menu == null) return;
            menu.CloseOnCancel = false;
            var subtitle = UIFactory.CreateText(menu.Body, "<i>Une enquête de l'inspecteur indépendant</i>", 24, TextAlignmentOptions.Center, UIStyle.TextMuted);
            subtitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 50;
            UIFactory.AddVerticalLayout(menu.Body.gameObject, 16, 24);
            UIFactory.CreateButton(menu.Body, "Nouvelle partie", NewGame, 32);
            var cont = UIFactory.CreateButton(menu.Body, "Continuer", SceneLoader.ContinueGame, 32);
            cont.interactable = SaveManager.HasSave();
            UIFactory.CreateButton(menu.Body, "Revoir l'introduction", SceneLoader.ReplayIntro, 32);
            UIFactory.CreateButton(menu.Body, "Paramètres", () => SettingsUI.Instance?.Open(), 32);
            UIFactory.CreateButton(menu.Body, "Crédits", () => credits.Open(), 32);
            UIFactory.CreateButton(menu.Body, "Quitter", Quit, 32);
            var mode = UIFactory.CreateText(menu.Body, PlatformMode.IsVR ? "Mode VR (Meta Quest)" : "Mode clavier / souris",
                20, TextAlignmentOptions.Center, UIStyle.TextMuted);
            mode.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;

            menu.Open();
            // Lancement du jeu et arrivée au menu principal : Menu_and_pause en boucle.
            AudioManager3D.EnsureExists().JouerMenu(menu.transform);
        }

        private void NewGame()
        {
            if (SaveManager.HasSave())
                ConfirmDialog.Instance?.Show("Commencer une nouvelle partie ?\nLa sauvegarde existante sera effacée.",
                    "Nouvelle partie", "Annuler", AskIntro, null);
            else AskIntro();
        }

        /// <summary>Propose de voir ou de passer l'introduction cinématique avant l'enquête.</summary>
        private static void AskIntro()
        {
            ConfirmDialog.Instance?.Show("Voir l'introduction de l'affaire ?\n<size=80%><color=#9C9384>Elle peut aussi être passée à tout moment " +
                                         "ou revue depuis le menu principal.</color></size>",
                "Voir l'introduction", "Passer l'introduction", SceneLoader.NewGame, SceneLoader.NewGameSkipIntro);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
