# SayaLangue

[English](README.md) · **Français**

Plugin Dalamud (API 15) qui traduit le chat de FFXIV dans les deux sens, pensé pour [ChatTwo](https://github.com/Infiziert90/ChatTwo).

## Prérequis

| Quoi | Obligatoire ? | Pourquoi |
|---|---|---|
| [XIVLauncher](https://goatcorp.github.io/) avec [Dalamud](https://github.com/goatcorp/Dalamud) (API 15) | **Oui** | SayaLangue est un plugin Dalamud. |
| [ChatTwo](https://github.com/Infiziert90/ChatTwo) (dépôt officiel Dalamud) | **Oui** | Les boutons J / E / D / F sont dans la fenêtre de ChatTwo, et les traductions reçues s'y affichent. |
| Accès internet | **Oui** | Les traductions viennent du service public de Google Traduction. |

## Installation

1. Installe **ChatTwo** depuis `/xlplugins`.
2. En jeu, ouvre `/xlsettings` → **Experimental** → **Custom Plugin Repositories** et ajoute :
   ```
   https://raw.githubusercontent.com/alphaziod/ffxiv-sayalangue-chat-translator/main/repo.json
   ```
3. Enregistre, puis installe **SayaLangue** depuis `/xlplugins`. Tape `/sayalangue` pour l'aide.

## Ce que tu envoies
Quatre boutons **J / E / D / F**, dans le coin haut-droit de la fenêtre de ChatTwo, choisissent la langue de sortie.

- **F** = aucune traduction (défaut). **J** japonais, **E** anglais, **D** allemand.
- Un message sans « / », ou avec un préfixe de canal simple (`/s /p /a /fc /sh /y /l1-8 /cwl1-8` et leurs formes longues), est traduit avant l'envoi ; le canal est conservé.
- Les autres commandes (`/t /tell /r`, emotes, macros…) passent intactes.
- **Si la traduction échoue (ou dépasse 4 s), le message ne part pas.** Une alerte prévient et le texte est réaffiché en local dans le chat pour le recopier.

## Ce que tu lis
Quand un autre joueur écrit dans une autre langue (dire, crier, hurler, chuchotement reçu, groupe, alliance), son message s'affiche **une seule fois, déjà traduit** dans la langue de ton client, avec sa langue d'origine :

```
(Joueur) [EN] Merci pour la course !
```

Les boutons J / E / D / F ne choisissent que la langue de ce que **tu** envoies ; la langue de ce que tu lis est détectée automatiquement. Les messages déjà dans ta langue, les tiens, les mots courts (gg, ty, o/…) et ceux avec des liens d'objets ou de l'auto-traduction s'affichent tels quels. Si la traduction échoue, le message d'origine s'affiche. La traduction est locale : toi seul la vois.

## Commandes
- `/sayalangue j|e|d|f` : langue de sortie (`off` = `f`).
- `/sayalangue lecture on|off` : traduction des messages reçus.
- `/sayalangue` : aide.

Interface en français, anglais, allemand et japonais. Le journal contient une ligne par message (canal, langue, longueur, succès), jamais le texte.

## Limites connues
- La traduction passe par le service public de Google Translate : le texte des messages traduits lui est envoyé, et le service peut ralentir ou refuser.
- Les messages contenant de l'auto-traduction du jeu ou des objets liés ne sont pas traduits.
- Texte tronqué à 500 octets si la traduction est trop longue.
- Sans ChatTwo, les boutons sont libres : Ctrl + glisser pour les déplacer.

## Compiler / tester

Maintenance : lire d'abord [AGENTS.md](AGENTS.md) (en anglais : architecture, règles, release).

    dotnet build SayaLangue.csproj -c Release -p:DalamudPath="$HOME/dalamud"
    dotnet run --project Tests
