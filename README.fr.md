# SayaLangue

[English](README.md) · **Français**

Plugin Dalamud (API 15) qui traduit le chat de FFXIV dans les deux sens, pensé pour [ChatTwo](https://github.com/Infiziert90/ChatTwo).

## Ce que tu envoies
Quatre boutons **J / E / D / F**, dans le coin haut-droit de la fenêtre de ChatTwo, choisissent la langue de sortie.

- **F** = aucune traduction (défaut). **J** japonais, **E** anglais, **D** allemand.
- Un message sans « / », ou avec un préfixe de canal simple (`/s /p /a /fc /sh /y /l1-8 /cwl1-8` et leurs formes longues), est traduit avant l'envoi ; le canal est conservé.
- Les autres commandes (`/t /tell /r`, emotes, macros…) passent intactes.
- **Si la traduction échoue (ou dépasse 4 s), le message ne part pas.** Une alerte prévient et le texte est réaffiché en local dans le chat pour le recopier.

## Ce que tu lis
Quand un autre joueur écrit dans une autre langue (dire, crier, hurler, chuchotement reçu, groupe, alliance), une ligne **locale** s'ajoute sous son message :

```
(Joueur) Thanks for the run!
↳ [EN] Merci pour la course !
```

Les messages déjà dans ta langue, les tiens et les mots courts (gg, ty, o/…) sont ignorés. Cette ligne n'est visible que par toi.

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
    dotnet build SayaLangue.csproj -c Release -p:DalamudPath="$HOME/dalamud"
    dotnet run --project Tests
