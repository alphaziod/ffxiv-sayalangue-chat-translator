# AGENTS.md — maintaining SayaLangue

**English** · [Français](AGENTS.fr.md)

Guide for anyone (human or coding agent) changing this repository. Read it before touching the code.

## What SayaLangue is

A Dalamud plugin (FFXIV, Dalamud API 15, .NET 10, C#) that translates chat both ways, built to work with ChatTwo:

- **Sending.** Four buttons **J / E / D / F** inside the ChatTwo window pick the language of what *you* send
  (Japanese, English, German; F = French = no translation, the default). `/sayalangue j|e|d|f`.
- **Reading.** Messages other players write in another language are held back and shown **once**, already translated,
  tagged with the source language (`[EN] …`), in the same channel with the same clickable sender name.
  `/sayalangue lecture on|off`. The target language is the Dalamud UI language (fr/en/de/ja).

Translation uses the public Google endpoint `translate.googleapis.com/translate_a/single?client=gtx`
(no API key), 4-second timeout.

## Repository map

| File | Role |
|---|---|
| `Core.cs` | **Pure logic, no Dalamud**: channel-prefix parsing (`Split`), what is worth translating (`ShouldTranslate`, `WorthReading`), URL building, Google JSON parsing, UTF-8 truncation (`MaxBytes = 500`), recomposing `prefix + text`. Tested offline. |
| `Plugin.cs` | Entry point, `Config` (version 1), the send hook, re-sending, the J/E/D/F buttons, the `/sayalangue` command. |
| `Reader.cs` | Reading side: `IChatGui.ChatMessage` handler, hold-back + translated re-print, small cache, request gate. |
| `Loc.cs` | Translations of the plugin's own UI. |
| `Tests/Program.cs` | Offline test runner for `Core` (prints PASS/FAIL, non-zero exit on failure). |
| `SayaLangue.json` / `repo.json` | Plugin manifest and custom Dalamud repository entry. |
| `scripts/check_privacy.py` | Privacy gate (CI and before every push). |

## How it works

### Sending (`Plugin.cs`)
- Hooks `UIModule.ProcessChatBoxEntry`, the same function ChatTwo calls to send (`ChatBox.SendMessageUnsafe`), so it
  works whether the text comes from ChatTwo or the native chat box.
- `Core.Split` classifies the text: plain text (current channel), a **simple channel prefix** (`/s /p /a /fc /sh /y
  /l1-8 /cwl1-8` and long forms), or passthrough. Everything else — `/t`, `/tell`, `/r`, `/tl`, emotes, macros, other
  commands, auto-translate payloads (0x02), item links, text without letters — is sent untouched.
- An intercepted message is cancelled, translated on a background task (messages chained in order), then re-sent on
  the framework thread through `hook.Original`. A `resending` flag prevents translating our own re-send.
- **If translation fails, nothing is sent.** The player gets an error toast and a local-only line ("Non envoyé : …")
  to copy the text back. Never change this to "send the original anyway".

### Reading (`Reader.cs`)
- Only say / shout / yell / received tell / party / cross-party / alliance. Not FC or linkshells.
- Skipped: your own messages, messages containing any non-text payload (item links, auto-translate, icons), messages
  under 4 letters or common game shorthand (`gg`, `ty`, `o/`…), messages already in the target language.
- The original is stopped with `PreventOriginal()` and re-printed once (translated, or as-is if translation failed or
  was unnecessary). Order is preserved. A held message must **never disappear**, even if the plugin unloads meanwhile.

## Build and test

```sh
dotnet build SayaLangue.csproj -c Release   # DalamudPath defaults to the local XIVLauncher dev hooks
dotnet run --project Tests                  # offline tests of Core, also run by CI
python3 scripts/check_privacy.py
```

`bin/Release/net10.0-windows/` is loaded as a dev plugin with hot reload in a running game: never deploy while the
player is inside a duty/instance. A town or the open world is fine. Chat behaviour must be checked in game; check the
Dalamud log lines `SayaLangue : canal=… succes=…` and make sure no message goes out twice.

## Release

1. Bump `AssemblyVersion` (`x.y.z.0`) in **both** `SayaLangue.json` and `repo.json` (CI checks they agree).
2. Commit, push `main`, then push the tag `vX.Y.Z`. `.github/workflows/release.yml` checks the versions against the
   tag, builds and attaches the plugin zip that `repo.json` downloads.
3. Release notes and READMEs stay neutral and factual.

## Hard rules

- **Nothing unwanted ever leaves.** Failure, timeout, unknown channel: the message is not sent. Only the player's own
  text, translated, in the channel they chose.
- **Discretion.** What is sent must look like a normal message: no tag, marker or hint that a plugin translated it.
- **Privacy.** Logs record channel, language, length and success only — **never message content or names**. The
  repository is public: `scripts/check_privacy.py` must pass before every push. It rejects home paths, e-mail addresses
  and every word listed in the local, untracked `.prive` file. It only scans files tracked by git, so `git add` new files
  before running it. Stage files explicitly; never `git add -A`.
- **Do not widen the scope silently.** Tells, `/tl`, emotes and commands stay untouched; FC and linkshells stay out of
  the reading side unless the user asks.
- **Keep `Core` free of Dalamud** so it stays testable offline. Every parsing or filtering change gets a test in
  `Tests/Program.cs`.
- **Translations.** `Loc.T("texte français")`: the French text is the key, with English, Japanese and German next to
  it. Any new visible string needs all four. Code comments are in French; keep that style.
- **Buttons** sit inside the ChatTwo window (top-right, found by its ImGui window name `ChatTwo###chat2`, 19 px buttons
  that fit the tab strip). If ChatTwo is not found they fall back to a saved position that can be moved with Ctrl+drag.
  If ChatTwo renames its window, update `ChatTwoWindow` in `Plugin.cs`.
