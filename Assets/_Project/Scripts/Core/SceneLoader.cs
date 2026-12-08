using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastEvidence
{
    /// <summary>Chargement des scènes et transmission des intentions (nouvelle partie / continuer).</summary>
    public static class SceneLoader
    {
        public const string MainMenuScene = "MainMenu";
        public const string IntroScene = "Intro";
        public const string InvestigationScene = "Investigation";
        public const string EndingScene = "Ending";

        /// <summary>Vrai lorsque la scène d'enquête doit charger la dernière sauvegarde.</summary>
        public static bool ContinueRequested { get; set; }

        /// <summary>Vrai si l'introduction a été relancée depuis le menu principal (retour au menu à la fin).</summary>
        public static bool IntroReplay { get; private set; }

        /// <summary>
        /// Vrai quand la scène Intro est chargée par le mode histoire : le bureau a déjà été joué dans la pièce
        /// du menu, l'introduction commence donc directement au trajet en voiture.
        /// </summary>
        public static bool IntroStartAtDrive { get; set; }

        /// <summary>Efface la sauvegarde de l'enquête et celle du mode histoire (nouvelle partie).</summary>
        public static void DeleteAllSaves()
        {
            SaveManager.DeleteSave();
            StorySave.Delete();
        }

        /// <summary>Mode histoire : le bureau est terminé, on passe au trajet en voiture (scène Intro).</summary>
        public static void ContinueStoryToCar()
        {
            StorySave.SetPhase(StoryPhase.Voiture);
            ContinueRequested = false;
            IntroReplay = false;
            IntroStartAtDrive = true;
            Load(IntroScene);
        }

        /// <summary>Mode histoire passé (Échap / B) : l'histoire est marquée terminée et l'enquête commence.</summary>
        public static void SkipStory()
        {
            StorySave.SetPhase(StoryPhase.Terminee);
            ContinueRequested = false;
            IntroReplay = false;
            IntroStartAtDrive = false;
            Load(InvestigationScene);
        }

        /// <summary>Nouvelle partie : introduction cinématique, puis la scène de crime.</summary>
        public static void NewGame()
        {
            IntroStartAtDrive = false;
            SaveManager.DeleteSave();
            ContinueRequested = false;
            IntroReplay = false;
            Load(IntroScene);
        }

        /// <summary>Nouvelle partie sans l'introduction : directement sur la scène de crime.</summary>
        public static void NewGameSkipIntro()
        {
            IntroStartAtDrive = false;
            SaveManager.DeleteSave();
            ContinueRequested = false;
            IntroReplay = false;
            Load(InvestigationScene);
        }

        /// <summary>Revoir l'introduction depuis le menu principal, sans toucher à la sauvegarde.</summary>
        public static void ReplayIntro()
        {
            IntroReplay = true;
            IntroStartAtDrive = false;
            Load(IntroScene);
        }

        /// <summary>Fin (ou saut) de l'introduction : scène de crime, ou retour au menu si c'était une rediffusion.</summary>
        public static void CompleteIntro()
        {
            if (IntroReplay)
            {
                IntroReplay = false;
                Load(MainMenuScene);
                return;
            }
            ContinueRequested = false;
            // Fin du mode histoire : l'histoire est terminée, l'enquête commence.
            if (IntroStartAtDrive) StorySave.SetPhase(StoryPhase.Terminee);
            IntroStartAtDrive = false;
            Load(InvestigationScene);
        }

        public static void ContinueGame()
        {
            ContinueRequested = true;
            Load(InvestigationScene);
        }

        public static void LoadMainMenu() => Load(MainMenuScene);

        public static void LoadEnding() => Load(EndingScene);

        private static void Load(string sceneName)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }
    }
}
