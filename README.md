# SayaLangue

**English** · [Français](README.fr.md)

Dalamud plugin (API 15) that translates FFXIV chat both ways, built for [ChatTwo](https://github.com/Infiziert90/ChatTwo).

## Requirements

| What | Required? | Why |
|---|---|---|
| [XIVLauncher](https://goatcorp.github.io/) with [Dalamud](https://github.com/goatcorp/Dalamud) (API 15) | **Required** | SayaLangue is a Dalamud plugin. |
| [ChatTwo](https://github.com/Infiziert90/ChatTwo) (official Dalamud repository) | **Required** | The J / E / D / F buttons live inside the ChatTwo window, and reading translations are shown in it. |
| Internet access | **Required** | Translations come from Google Translate's public endpoint. |

## Install

1. Install **ChatTwo** from `/xlplugins`.
2. In game, open `/xlsettings` → **Experimental** → **Custom Plugin Repositories** and add:
   ```
   https://raw.githubusercontent.com/alphaziod/ffxiv-sayalangue-chat-translator/main/repo.json
   ```
3. Save, then install **SayaLangue** from `/xlplugins`. Type `/sayalangue` for help.

## What you send
Four **J / E / D / F** buttons, in the top-right corner of the ChatTwo window, pick the language your messages go out in.

- **F** = no translation (default). **J** Japanese, **E** English, **D** German.
- A message without "/", or with a simple channel prefix (`/s /p /a /fc /sh /y /l1-8 /cwl1-8` and their long forms), is translated before it is sent; the channel is kept.
- Other commands (`/t /tell /r`, emotes, macros…) go through untouched.
- **If the translation fails (or takes over 4 s), the message is not sent.** A toast tells you, and the text is printed locally in the chat so you can copy it.

## What you read
When another player writes in another language (say, shout, yell, incoming tell, party, alliance), the message is shown **once, already translated** into your client language, with its original language:

```
(Player) [FR] Thanks for the dungeon!
```

The J / E / D / F buttons only choose the language of what **you** send; what you read is detected automatically. Messages already in your language, your own, short words (gg, ty, o/…) and messages with item links or auto-translate phrases are shown as they are. If a translation fails, the original message is shown. The translation is local: only you see it.

## Commands
- `/sayalangue j|e|d|f`: output language (`off` = `f`).
- `/sayalangue lecture on|off`: translation of received messages.
- `/sayalangue`: help.

Interface in English, French, German and Japanese. The log holds one line per message (channel, language, length, success), never the text.

## Known limits
- Translation uses Google Translate's public endpoint: the text of translated messages is sent to it, and it may slow down or refuse.
- Messages with the game's auto-translate phrases or item links are not translated.
- Text is cut at 500 bytes if the translation is too long.
- Without ChatTwo the buttons float: hold Ctrl and drag to move them.

## Build / test

Maintainers: read [AGENTS.md](AGENTS.md) first (architecture, rules, release).

    dotnet build SayaLangue.csproj -c Release -p:DalamudPath="$HOME/dalamud"
    dotnet run --project Tests
