# AGENTS.md — maintenance de SayaLangue

[English](AGENTS.md) · **Français**

Guide destiné à toute personne (humaine ou agent de code) qui modifie ce dépôt. À lire avant de toucher au code.

## Ce qu'est SayaLangue

Un plugin Dalamud (FFXIV, API Dalamud 15, .NET 10, C#) qui traduit le chat dans les deux sens, conçu pour fonctionner avec ChatTwo :

- **Envoi.** Quatre boutons **J / E / D / F** dans la fenêtre ChatTwo choisissent la langue de ce que *vous* envoyez
  (japonais, anglais, allemand ; F = français = pas de traduction, valeur par défaut). `/sayalangue j|e|d|f`.
- **Lecture.** Les messages que d'autres joueurs écrivent dans une autre langue sont retenus puis affichés **une seule fois**, déjà traduits,
  avec l'étiquette de la langue source (`[EN] …`), dans le même canal et avec le même nom d'expéditeur cliquable.
  `/sayalangue lecture on|off`. La langue cible est la langue de l'interface Dalamud (fr/en/de/ja).

La traduction utilise le point d'accès public de Google `translate.googleapis.com/translate_a/single?client=gtx`
(sans clé d'API), délai d'attente de 4 secondes.

## Plan du dépôt

| Fichier | Rôle |
|---|---|
| `Core.cs` | **Logique pure, sans Dalamud** : analyse des préfixes de canal (`Split`), ce qui mérite d'être traduit (`ShouldTranslate`, `WorthReading`), construction d'URL, analyse du JSON de Google, troncature UTF-8 (`MaxBytes = 500`), recomposition de `prefix + text`. Testé hors ligne. |
| `Plugin.cs` | Point d'entrée, `Config` (version 1), le hook d'envoi, le renvoi, les boutons J/E/D/F, la commande `/sayalangue`. |
| `Reader.cs` | Côté lecture : gestionnaire `IChatGui.ChatMessage`, retenue + réaffichage traduit, petit cache, régulation des requêtes. |
| `Loc.cs` | Traductions de l'interface propre au plugin. |
| `Tests/Program.cs` | Lanceur de tests hors ligne pour `Core` (affiche PASS/FAIL, code de sortie non nul en cas d'échec). |
| `SayaLangue.json` / `repo.json` | Manifeste du plugin et entrée du dépôt Dalamud personnalisé. |
| `scripts/check_privacy.py` | Contrôle de confidentialité (CI et avant chaque push). |

## Fonctionnement

### Envoi (`Plugin.cs`)
- Accroche `UIModule.ProcessChatBoxEntry`, la même fonction que ChatTwo appelle pour envoyer (`ChatBox.SendMessageUnsafe`), de sorte que
  cela fonctionne que le texte vienne de ChatTwo ou de la zone de chat native.
- `Core.Split` classe le texte : texte simple (canal courant), **préfixe de canal simple** (`/s /p /a /fc /sh /y
  /l1-8 /cwl1-8` et formes longues), ou passage direct. Tout le reste — `/t`, `/tell`, `/r`, `/tl`, emotes, macros, autres
  commandes, charges utiles de traduction automatique (0x02), liens d'objets, texte sans lettres — est envoyé tel quel.
- Un message intercepté est annulé, traduit dans une tâche d'arrière-plan (messages chaînés dans l'ordre), puis renvoyé sur
  le thread du framework via `hook.Original`. Un indicateur `resending` empêche de traduire notre propre renvoi.
- **Si la traduction échoue, rien n'est envoyé.** Le joueur reçoit un toast d'erreur et une ligne locale uniquement (« Non envoyé : … »)
  pour recopier le texte. Ne jamais changer cela en « envoyer quand même l'original ».

### Lecture (`Reader.cs`)
- Uniquement dire / crier / hurler / murmure reçu / groupe / groupe croisé / alliance. Pas la compagnie libre ni les linkshells.
- Ignorés : vos propres messages, les messages contenant une charge utile non textuelle (liens d'objets, traduction automatique, icônes), les messages
  de moins de 4 lettres ou les abréviations courantes du jeu (`gg`, `ty`, `o/`…), les messages déjà dans la langue cible.
- L'original est arrêté avec `PreventOriginal()` et réaffiché une fois (traduit, ou tel quel si la traduction a échoué ou
  était inutile). L'ordre est préservé. Un message retenu ne doit **jamais disparaître**, même si le plugin est déchargé entre-temps.

## Compilation et tests

```sh
dotnet build SayaLangue.csproj -c Release   # DalamudPath defaults to the local XIVLauncher dev hooks
dotnet run --project Tests                  # offline tests of Core, also run by CI
python3 scripts/check_privacy.py
```

`bin/Release/net10.0-windows/` est chargé comme plugin de développement avec rechargement à chaud dans un jeu en cours : ne jamais déployer pendant que le
joueur est dans un donjon/une instance. Une ville ou le monde ouvert convient. Le comportement du chat doit être vérifié en jeu ; contrôler les
lignes du journal Dalamud `SayaLangue : canal=… succes=…` et s'assurer qu'aucun message ne part deux fois.

## Publication

1. Incrémenter `AssemblyVersion` (`x.y.z.0`) dans **les deux** `SayaLangue.json` et `repo.json` (la CI vérifie qu'ils concordent).
2. Commit, push de `main`, puis push du tag `vX.Y.Z`. `.github/workflows/release.yml` vérifie les versions par rapport au
   tag, compile et joint le zip du plugin que `repo.json` télécharge.
3. Les notes de version et les README restent neutres et factuels.

## Règles strictes

- **Rien d'indésirable ne part jamais.** Échec, délai dépassé, canal inconnu : le message n'est pas envoyé. Uniquement le texte du
  joueur, traduit, dans le canal qu'il a choisi.
- **Discrétion.** Ce qui est envoyé doit ressembler à un message normal : aucune étiquette, marque ou indice montrant qu'un plugin l'a traduit.
- **Confidentialité.** Les journaux n'enregistrent que le canal, la langue, la longueur et la réussite — **jamais le contenu des messages ni les noms**. Le
  dépôt est public : `scripts/check_privacy.py` doit passer avant chaque push. Il rejette les chemins personnels (home), les adresses e-mail
  et tous les mots listés dans le fichier local non suivi `.prive`. Il n'analyse que les fichiers suivis par git, donc faire `git add` des nouveaux fichiers
  avant de le lancer. Indexer les fichiers explicitement ; jamais `git add -A`.
- **Ne pas élargir le périmètre en silence.** Les murmures, `/tl`, emotes et commandes restent intacts ; la compagnie libre et les linkshells restent hors
  du côté lecture, sauf demande de l'utilisateur.
- **Garder `Core` sans Dalamud** pour qu'il reste testable hors ligne. Toute modification d'analyse ou de filtrage s'accompagne d'un test dans
  `Tests/Program.cs`.
- **Traductions.** `Loc.T("texte français")` : le texte français est la clé, avec l'anglais, le japonais et l'allemand à côté.
  Toute nouvelle chaîne visible exige les quatre. Les commentaires du code sont en français ; conserver ce style.
- **Boutons** placés dans la fenêtre ChatTwo (en haut à droite, trouvée par son nom de fenêtre ImGui `ChatTwo###chat2`, boutons de 19 px
  qui tiennent dans la barre d'onglets). Si ChatTwo est introuvable, ils se replient sur une position enregistrée déplaçable par Ctrl+glisser.
  Si ChatTwo renomme sa fenêtre, mettre à jour `ChatTwoWindow` dans `Plugin.cs`.
