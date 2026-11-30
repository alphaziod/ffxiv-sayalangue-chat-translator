# SayaLangue

Plugin Dalamud (API 15) : traduit automatiquement les messages que tu **envoies**, dans la langue choisie par quatre boutons **J / E / D / F** collés au-dessus de la fenêtre de ChatTwo.

- **F** = français = aucune traduction (défaut). **J** japonais, **E** anglais, **D** allemand.
- Message sans « / » ou avec un préfixe de canal simple (`/s /p /a /fc /sh /y /l1-8 /cwl1-8` et leurs formes longues) : seul le texte est traduit, le canal est conservé.
- Toute autre commande (`/t /tell /r /tl`, emotes, macros...) passe intacte.
- Échec ou délai (4 s) : le message NE PART PAS. Un toast prévient et le texte est réaffiché en local dans le chat (visible par toi seul) pour le recopier.
- Lecture : quand un autre joueur écrit dans une autre langue (dire, crier, hurler, chuchotement reçu, groupe, alliance), une ligne locale « ↳ [EN] traduction » s ajoute sous son message. Mots courts (gg, ty, o/…) ignorés. `/sayalangue lecture off` pour couper.
- Commande : `/sayalangue [j|e|d|f|off]` ; sans argument, affiche l'aide.
- Le journal contient une ligne par message (canal, langue, longueur, succès), jamais le texte.

Placement : les boutons se calent sur la fenêtre `ChatTwo###chat2`. Si elle est introuvable, ils sont libres : Ctrl + glisser pour les déplacer (position sauvegardée).

## Limites connues

- Utilise l'endpoint Google gratuit non officiel : peut être limité ou cesser de répondre ; texte envoyé à Google.
- Les messages contenant auto-traduction, objets liés ou autres payloads spéciaux ne sont pas traduits (envoyés tels quels).
- Messages traduits envoyés dans l'ordre, mais une commande intacte tapée juste après peut partir avant.
- Seuls les messages passant par `UIModule.ProcessChatBoxEntry` sont interceptés (chat du jeu et ChatTwo). Les `/t` via les fonctions de tell de ChatTwo ne sont jamais traduits.
- Texte tronqué à 500 octets UTF-8 si la traduction est trop longue.

## Compiler / tester

    dotnet build SayaLangue.csproj -c Release -p:DalamudPath=$HOME/.xlcore/dalamud/Hooks/15.0.4.1
    dotnet run --project Tests
