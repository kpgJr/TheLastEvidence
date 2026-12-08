#!/usr/bin/env python3
"""
Génère les voix de l'introduction cinématique avec Piper (synthèse vocale libre, hors ligne).

Les répliques sont lues dans Assets/_Project/Scripts/Intro/IntroScript.cs : après avoir modifié le texte,
relancez ce script puis, dans Unity, « The Last Evidence ▸ Générer la scène d'introduction ».

Prérequis (une seule fois) :
    python3 -m venv .venv-voices
    .venv-voices/bin/pip install piper-tts
    mkdir -p Tools/voices && cd Tools/voices
    for v in fr_FR-tom-medium fr_FR-siwis-medium fr_FR-upmc-medium; do
        ../../.venv-voices/bin/python -m piper.download_voices $v; done
    ffmpeg doit être installé (filtres téléphone et radio).

Utilisation :
    .venv-voices/bin/python Tools/generate_voices.py [--voices-dir Tools/voices] [--only call_01,radio_02]
"""
import argparse
import os
import re
import subprocess
import sys
import tempfile
import wave

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPT = os.path.join(ROOT, "Assets/_Project/Scripts/Intro/IntroScript.cs")
OUT_DIR = os.path.join(ROOT, "Assets/_Project/Audio/Voice")

# Personnage -> (modèle Piper, locuteur, vitesse (length_scale : > 1 = plus lent), effet)
CAST = {
    "VoiceOver":    ("fr_FR-tom-medium",   None, 1.12, "voiceover"),
    "Inspector":    ("fr_FR-tom-medium",   None, 1.0,  "room"),
    "Commissioner": ("fr_FR-siwis-medium", None, 1.0,  "phone"),
    "Dispatcher":   ("fr_FR-upmc-medium",  0,    0.95, "radio"),   # jessica
    "Patrol":       ("fr_FR-upmc-medium",  1,    0.95, "radio"),   # pierre : l'agent Côté, à la radio
    "Officer":      ("fr_FR-upmc-medium",  1,    1.0,  "room"),    # pierre
    "TvHost":       ("fr_FR-tom-medium",   None, 1.05, "tv"),      # détective JR à la télévision (salon)
}

# Répliques hors de l'introduction : (identifiant, personnage, texte, silence final en secondes).
EXTRA_LINES = [
    ("tv_detective_jr", "TvHost",
     "Bonsoir. Je suis le détective J R, le meilleur détective de la ville. "
     "En ce moment, je résous une très grosse affaire, la plus importante de ma carrière. "
     "Je ne peux pas vous en dire plus... mais croyez-moi : le coupable ne m'échappera pas.", 4.0),
]

# Filtres ffmpeg : téléphone (bande 300-3400 Hz), radio de police (bande étroite, saturation, souffle).
EFFECTS = {
    "voiceover": "highpass=f=70,acompressor=threshold=0.2:ratio=3:attack=10:release=200,volume=1.4",
    "room":      "highpass=f=80,aecho=0.8:0.5:25:0.12,volume=1.3",
    "phone":     "highpass=f=300,lowpass=f=3400,acompressor=threshold=0.15:ratio=4,volume=1.6",
    "radio":     "highpass=f=450,lowpass=f=2700,acrusher=bits=10:mix=0.35,"
                 "acompressor=threshold=0.1:ratio=6,volume=1.5",
    # Haut-parleur de télévision : bande moyenne, petite caisse de résonance.
    "tv":        "highpass=f=160,lowpass=f=6500,acompressor=threshold=0.2:ratio=3,aecho=0.8:0.4:12:0.15,volume=1.4",
}

LINE = re.compile(r'L\("(?P<id>[a-z0-9_]+)",\s*IntroSpeaker\.(?P<speaker>\w+),\s*"(?P<text>(?:[^"\\]|\\.)*)"\)')


def read_lines():
    with open(SCRIPT, encoding="utf-8") as f:
        source = f.read()
    lines = [(m["id"], m["speaker"], m["text"].replace('\\"', '"'), 0.15) for m in LINE.finditer(source)]
    return lines + EXTRA_LINES


def for_speech(text):
    # Piper lit mieux « ... » que « … », et « vingt-deux » que « 22 » (déjà écrit en toutes lettres).
    return text.replace("…", "...")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--voices-dir", default=os.path.join(ROOT, "Tools/voices"))
    parser.add_argument("--only", default="", help="identifiants séparés par des virgules")
    args = parser.parse_args()

    try:
        from piper import PiperVoice, SynthesisConfig
    except ImportError:
        sys.exit("Piper n'est pas installé : voir l'en-tête de ce script.")

    os.makedirs(OUT_DIR, exist_ok=True)
    only = {x.strip() for x in args.only.split(",") if x.strip()}
    models = {}
    lines = read_lines()
    if not lines:
        sys.exit(f"Aucune réplique trouvée dans {SCRIPT}")

    for line_id, speaker, text, pad in lines:
        if only and line_id not in only:
            continue
        model, speaker_id, speed, effect = CAST[speaker]
        if model not in models:
            path = os.path.join(args.voices_dir, model + ".onnx")
            if not os.path.exists(path):
                sys.exit(f"Voix manquante : {path} (voir l'en-tête de ce script)")
            models[model] = PiperVoice.load(path)
        config = SynthesisConfig(speaker_id=speaker_id, length_scale=speed, noise_scale=0.6, noise_w_scale=0.8)
        with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tmp:
            raw = tmp.name
        with wave.open(raw, "wb") as wav:
            models[model].synthesize_wav(for_speech(text), wav, syn_config=config)
        out = os.path.join(OUT_DIR, line_id + ".wav")
        filters = EFFECTS[effect] + f",apad=pad_dur={pad}"
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", raw, "-af", filters,
                        "-ac", "1", "-ar", "22050", out], check=True)
        os.remove(raw)
        print(f"{line_id:9s} {speaker:13s} -> {os.path.relpath(out, ROOT)}")


if __name__ == "__main__":
    main()
