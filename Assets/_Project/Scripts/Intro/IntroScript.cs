namespace LastEvidence
{
    /// <summary>Personnage qui parle (choix de la source sonore et du libellé des sous-titres).</summary>
    public enum IntroSpeaker
    {
        /// <summary>Narration intérieure de l'inspecteur (italique, sans libellé).</summary>
        VoiceOver,
        /// <summary>Le joueur, l'inspecteur, quand il parle à voix haute.</summary>
        Inspector,
        /// <summary>La commissaire, au téléphone.</summary>
        Commissioner,
        /// <summary>Le central, sur la fréquence de police.</summary>
        Dispatcher,
        /// <summary>La patrouille 22, sur la fréquence de police.</summary>
        Patrol,
        /// <summary>L'agent de la patrouille 22, en personne devant le bâtiment.</summary>
        Officer
    }

    /// <summary>Une réplique : identifiant (nom du fichier de voix), personnage et texte des sous-titres.</summary>
    public readonly struct IntroLine
    {
        public readonly string Id;
        public readonly IntroSpeaker Speaker;
        public readonly string Text;

        public IntroLine(string id, IntroSpeaker speaker, string text)
        {
            Id = id; Speaker = speaker; Text = text;
        }

        public bool IsRadio => Speaker == IntroSpeaker.Dispatcher || Speaker == IntroSpeaker.Patrol;
    }

    /// <summary>
    /// Texte complet de l'introduction cinématique (voix off, dialogues, communications radio, documents).
    /// Les voix enregistrées se placent dans Assets/_Project/Audio/Voice/&lt;Id&gt;.wav : le générateur de scène
    /// les associe automatiquement. Sans fichier, la réplique est affichée en sous-titre pendant une durée estimée.
    /// L'introduction présente le contexte, la victime et la mission sans révéler les solutions de l'enquête.
    /// </summary>
    public static class IntroScript
    {
        public const string VoiceFolder = "Assets/_Project/Audio/Voice";

        private static IntroLine L(string id, IntroSpeaker s, string text) => new IntroLine(id, s, text);

        public static string SpeakerLabel(IntroSpeaker speaker) => speaker switch
        {
            IntroSpeaker.Inspector => "Vous",
            IntroSpeaker.Commissioner => "Commissaire Bélanger (téléphone)",
            IntroSpeaker.Dispatcher => "Radio - Central",
            IntroSpeaker.Patrol => "Radio - Patrouille 22",
            IntroSpeaker.Officer => "Agent Côté",
            _ => string.Empty
        };

        // ------------------------------------------------------------------ Titres

        public const string OpeningTitle = "Brigade des homicides";
        public const string OpeningSubtitle = "15 octobre - 0 h 47";
        public const string CarSubtitle = "Avenue des Ormes - 1 h 12";
        public const string FinalTitle = "THE LAST EVIDENCE";
        public const string FinalSubtitle = "L'affaire Lemaire";

        // ------------------------------------------------------------------ Séquences

        /// <summary>Écran noir, pluie et tonnerre : la voix off installe l'ambiance.</summary>
        public static readonly IntroLine[] Opening =
        {
            L("vo_01", IntroSpeaker.VoiceOver, "Vingt-deux ans aux homicides. Je reconnais les nuits qui tournent mal."),
            L("vo_02", IntroSpeaker.VoiceOver, "Celle-là a commencé par un coup de téléphone."),
        };

        /// <summary>Le téléphone sonne : la commissaire confie l'affaire au joueur.</summary>
        public static readonly IntroLine[] PhoneCall =
        {
            L("call_01", IntroSpeaker.Commissioner, "Inspecteur, ici Bélanger. Victor Lemaire est mort dans son bureau ce soir."),
            L("call_02", IntroSpeaker.Commissioner, "Officiellement, une crise cardiaque. Mais un appel anonyme parle de poison."),
            L("call_03", IntroSpeaker.Inspector, "Et vous voulez que j'aille voir."),
            L("call_04", IntroSpeaker.Commissioner, "Vous avez jusqu'à l'aube. Le dossier est sur votre bureau."),
        };

        /// <summary>Communications de police écoutées sur le scanner du bureau (séquence interactive).</summary>
        public static readonly IntroLine[] PoliceRadio =
        {
            L("radio_01", IntroSpeaker.Dispatcher, "Central à patrouille vingt-deux. Situation chez Lemaire Capital ?"),
            L("radio_02", IntroSpeaker.Patrol, "Corps transporté, bâtiment sous scellés. Le gardien n'a rien vu, et les caméras n'ont rien enregistré."),
            L("radio_03", IntroSpeaker.Dispatcher, "Restez en position. Un inspecteur arrive : vous verrouillerez derrière lui."),
        };

        /// <summary>Après le dossier et la radio : la décision de partir.</summary>
        public static readonly IntroLine[] AfterBriefing =
        {
            L("vo_03", IntroSpeaker.VoiceOver, "Une crise cardiaque. Un appel anonyme. Quelqu'un espère que personne ne regardera de trop près."),
        };

        /// <summary>Trajet de nuit sous la pluie.</summary>
        public static readonly IntroLine[] Drive =
        {
            L("car_01", IntroSpeaker.VoiceOver, "Lemaire Capital. Le genre d'homme qui a beaucoup d'amis… et encore plus de gens qui lui doivent quelque chose."),
            L("car_02", IntroSpeaker.VoiceOver, "Un associé, une nièce, une assistante. Et une seule nuit pour faire parler un mort."),
        };

        /// <summary>Devant le siège de Lemaire Capital : l'agent de garde.</summary>
        public static readonly IntroLine[] Facade =
        {
            L("fac_01", IntroSpeaker.Officer, "Inspecteur. Je verrouille derrière vous : on ne rouvre que quand vous aurez des conclusions."),
            L("fac_02", IntroSpeaker.Officer, "Sinon, à huit heures, Lemaire sera officiellement mort d'une crise cardiaque. Bonne chance."),
        };

        /// <summary>Écran noir après l'entrée : la porte se verrouille, l'enquête commence.</summary>
        public static readonly IntroLine[] Ending =
        {
            L("end_01", IntroSpeaker.VoiceOver, "Le verrou a claqué. Il n'y avait plus que moi… et la dernière preuve que quelqu'un avait oublié d'effacer."),
        };

        public static System.Collections.Generic.IEnumerable<IntroLine> AllLines()
        {
            foreach (var group in new[] { Opening, PhoneCall, PoliceRadio, AfterBriefing, Drive, Facade, Ending })
                foreach (var line in group) yield return line;
        }

        // ------------------------------------------------------------------ Documents

        public const string CaseFileTitle = "Dossier n° 1014-LC - CONFIDENTIEL";

        public const string CaseFileBody =
            "<b>SERVICE DE POLICE - BRIGADE DES HOMICIDES</b>\n" +
            "<b>Dossier n° 1014-LC</b>  ·  Classification : <color=#792D35><b>CONFIDENTIEL</b></color>\n\n" +
            "<b>Victime</b> : Victor LEMAIRE, 61 ans. Fondateur et président de Lemaire Capital, " +
            "société d'investissement fondée en 1998.\n\n" +
            "<b>Lieu</b> : siège de Lemaire Capital, avenue des Ormes. Bureau personnel de la victime.\n\n" +
            "<b>Découverte</b> : 14 octobre, 23 h 00, par le gardien de nuit lors de sa ronde.\n\n" +
            "<b>Constatations</b> : aucune trace d'effraction ni de lutte. Victime retrouvée assise à son bureau. " +
            "Aucune blessure apparente.\n\n" +
            "<b>Conclusion préliminaire du légiste</b> : arrêt cardiaque. Aucune autopsie demandée.\n\n" +
            "<b>Entourage</b> :\n" +
            "  - Marc DUBOIS, associé. Déclare avoir passé la soirée au gala de la Chambre de commerce.\n" +
            "  - Claire LEMAIRE, nièce de la victime.\n" +
            "  - Sophie TREMBLAY, assistante de direction.\n\n" +
            "<b>Élément nouveau</b> : 15 octobre, 0 h 07, appel anonyme au standard (numéro masqué, voix déformée). " +
            "L'appelant affirme que la victime a été empoisonnée et que « les preuves sont restées dans le bâtiment ».\n\n" +
            "<b>Décision</b> : classement sans suite prévu le 15 octobre à 8 h 00, sauf conclusions contraires.\n\n" +
            "———————————————\n\n" +
            "<b>ORDRE DE MISSION</b>\n\n" +
            "L'inspecteur chargé du dossier procédera cette nuit à une vérification sur place :\n" +
            "  1. Entrer dans le siège de Lemaire Capital (bâtiment sous scellés).\n" +
            "  2. Rechercher les preuves évoquées par l'appel anonyme.\n" +
            "  3. Établir s'il s'agit d'un homicide et, le cas échéant, en désigner l'auteur et le mobile.\n" +
            "  4. Rendre ses conclusions avant 8 h 00.\n\n" +
            "La patrouille 22 verrouillera l'entrée principale derrière l'inspecteur. " +
            "Elle ne sera rouverte qu'une fois l'affaire résolue.\n\n" +
            "<i>- Commissaire H. Bélanger</i>";

        public const string VictimPhotoName = "Photo de la victime";
        public const string VictimPhotoDescription =
            "Photo agrafée au dossier : Victor Lemaire, costume sombre, sourire de façade, devant le logo de sa société.";
    }
}
