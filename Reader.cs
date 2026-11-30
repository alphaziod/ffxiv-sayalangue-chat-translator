using System.Net.Http;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;

namespace SayaLangue;

/// <summary>
/// Lecture : quand un autre joueur écrit dans une autre langue, ajoute juste en dessous, dans le chat (donc dans ChatTwo),
/// une ligne LOCALE « ↳ [EN] traduction ». Rien n'est envoyé au serveur ; personne d'autre ne la voit.
/// </summary>
internal sealed class Reader : IDisposable
{
    // Canaux lus : dire, crier, hurler, chuchotement reçu, groupe, groupe inter-mondes, alliance.
    private static readonly HashSet<XivChatType> Channels =
    [
        XivChatType.Say, XivChatType.Shout, XivChatType.Yell, XivChatType.TellIncoming,
        XivChatType.Party, XivChatType.CrossParty, XivChatType.Alliance,
    ];

    private readonly IChatGui chat;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly HttpClient http;
    private readonly Func<bool> enabled;
    private readonly Func<string?> selfName;
    private readonly Dictionary<string, (string Text, string? Src)> cache = new();
    private readonly SemaphoreSlim gate = new(2);   // 2 requêtes à la fois au plus

    public Reader(IChatGui chat, IFramework framework, IPluginLog log, HttpClient http, Func<bool> enabled, Func<string?> selfName)
    {
        this.chat = chat; this.framework = framework; this.log = log; this.http = http; this.enabled = enabled; this.selfName = selfName;
        chat.ChatMessageUnhandled += OnMessage;
    }

    public void Dispose() => chat.ChatMessageUnhandled -= OnMessage;

    private void OnMessage(IChatMessage message)
    {
        try
        {
            if (!enabled()) return;
            var type = (XivChatType)message.LogKind;
            if (!Channels.Contains(type)) return;
            var sender = message.Sender.TextValue;
            var me = selfName();
            if (me != null && sender.Contains(me, StringComparison.Ordinal)) return;   // tes propres messages
            var text = message.Message.TextValue.Trim();
            if (!Core.WorthReading(text)) return;
            _ = Translate(type, text);
        }
        catch (Exception e) { log.Error(e, "SayaLangue : erreur lecture"); }
    }

    private async Task Translate(XivChatType type, string text)
    {
        var target = Loc.Lang is "en" or "de" or "ja" ? Loc.Lang : "fr";   // la langue de ton client
        (string Text, string? Src)? result = null;
        lock (cache)
            if (cache.TryGetValue(text, out var hit)) result = hit;
        if (result == null)
        {
            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                using var resp = await http.GetAsync(Core.BuildUrlTo(target, text)).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) return;
                var json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                var tr = Core.ParseGoogle(json);
                if (tr == null) return;
                result = (tr, Core.ParseGoogleSource(json));
                lock (cache)
                {
                    if (cache.Count > 500) cache.Clear();
                    cache[text] = result.Value;
                }
            }
            catch { return; }   // lecture : un échec ne gêne rien, on n'affiche simplement pas de traduction
            finally { gate.Release(); }
        }

        var (translated, src) = result.Value;
        if (src == null || src.StartsWith(target, StringComparison.OrdinalIgnoreCase)) return;   // déjà dans ta langue
        if (string.Equals(translated, text, StringComparison.OrdinalIgnoreCase)) return;          // rien de traduit (noms, emotes…)
        log.Information("SayaLangue : lecture canal={0} source={1} longueur={2}", type, src, text.Length);
        await framework.RunOnFrameworkThread(() => chat.Print(new XivChatEntry
        {
            Type = type,
            Name = SeString.Empty,
            Message = new SeStringBuilder()
                .AddUiForeground(3)                                        // gris discret
                .AddText($"↳ [{Core.Tag(src)}] ")
                .AddUiForegroundOff()
                .AddText(translated)
                .Build(),
        })).ConfigureAwait(false);
    }
}
