using System.Net.Http;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;

namespace SayaLangue;

/// <summary>
/// Lecture : un message d'un autre joueur, susceptible d'être dans une autre langue, est retenu (le jeu ne l'affiche pas),
/// traduit, puis réaffiché UNE seule fois, en local : « [EN] traduction », avec le même canal et le même nom cliquable.
/// S'il est déjà dans ta langue, ou si la traduction échoue, il est réaffiché tel quel. L'ordre d'arrivée est conservé.
/// Rien n'est envoyé au serveur ; personne d'autre ne voit la traduction.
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
    private readonly SemaphoreSlim gate = new(3);       // 3 requêtes à la fois au plus
    private Task last = Task.CompletedTask;              // réaffichage dans l'ordre d'arrivée
    private readonly object order = new();
    private volatile bool disposed;
    // Nos propres réaffichages repassent par ChatMessage (Dalamud lève l'événement pour chat.Print).
    // Sans ce filtre, un message réaffiché tel quel (déjà en français, ou traduction ratée) était retenu de nouveau,
    // re-réaffiché dans la même image, etc. : boucle sans fin dans ChatGui.UpdateQueue, jeu figé (gel du 2026-12-02).
    private readonly Dictionary<string, int> echoes = new();

    public Reader(IChatGui chat, IFramework framework, IPluginLog log, HttpClient http, Func<bool> enabled, Func<string?> selfName)
    {
        this.chat = chat; this.framework = framework; this.log = log; this.http = http; this.enabled = enabled; this.selfName = selfName;
        chat.ChatMessage += OnMessage;
    }

    public void Dispose()
    {
        disposed = true;
        chat.ChatMessage -= OnMessage;
    }

    private void OnMessage(IHandleableChatMessage message)
    {
        try
        {
            if (TakeEcho(message.Message.TextValue)) return;   // c'est notre propre réaffichage : on le laisse passer
            if (!enabled() || message.IsHandled) return;
            var type = (XivChatType)message.LogKind;
            if (!Channels.Contains(type)) return;
            var sender = message.Sender;
            var me = selfName();
            if (me != null && sender.TextValue.Contains(me, StringComparison.Ordinal)) return;   // tes propres messages
            var body = message.Message;
            // Liens d'objets, auto-traduction du jeu, icônes… : on n'y touche pas (on les perdrait en traduisant).
            if (body.Payloads.Any(p => p is not TextPayload)) return;
            var text = body.TextValue.Trim();
            if (!Core.WorthReading(text)) return;

            // Copies indépendantes : l'objet du message n'est plus valable après l'événement.
            var senderCopy = SeString.Parse(sender.Encode());
            var bodyCopy = SeString.Parse(body.Encode());
            message.PreventOriginal();

            var translation = Translate(text);
            lock (order)
                last = Show(last, translation, type, senderCopy, bodyCopy, text);
        }
        catch (Exception e) { log.Error(e, "SayaLangue : erreur lecture"); }
    }

    private async Task Show(Task previous, Task<(string Text, string? Src)?> translation, XivChatType type, SeString sender, SeString original, string text)
    {
        try { await previous.ConfigureAwait(false); } catch { /* déjà géré */ }
        (string Text, string? Src)? result = null;
        try { result = await translation.ConfigureAwait(false); } catch { result = null; }

        var target = Target();
        SeString shown = original;   // par défaut : le message tel quel (déjà dans ta langue, ou traduction ratée)
        if (result is { } r && r.Src != null && !r.Src.StartsWith(target, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(r.Text, text, StringComparison.OrdinalIgnoreCase))
        {
            shown = new SeStringBuilder()
                .AddUiForeground(3).AddText($"[{Core.Tag(r.Src)}] ").AddUiForegroundOff()
                .AddText(r.Text)
                .Build();
            log.Information("SayaLangue : lecture canal={0} source={1} longueur={2}", type, r.Src, text.Length);
        }
        // Même si le plugin vient d'être déchargé, on tente de réafficher : un message retenu ne doit pas disparaître.
        try
        {
            await framework.RunOnFrameworkThread(() =>
            {
                AddEcho(shown.TextValue);
                chat.Print(new XivChatEntry { Type = type, Name = sender, Message = shown });
            }).ConfigureAwait(false);
        }
        catch (Exception e) { if (!disposed) log.Error(e, "SayaLangue : réaffichage impossible"); }
    }

    private void AddEcho(string text)
    {
        lock (echoes)
            echoes[text] = echoes.GetValueOrDefault(text) + 1;
    }

    private bool TakeEcho(string text)
    {
        lock (echoes)
        {
            if (!echoes.TryGetValue(text, out var n)) return false;
            if (n <= 1) echoes.Remove(text); else echoes[text] = n - 1;
            return true;
        }
    }

    private static string Target() => Loc.Lang is "en" or "de" or "ja" ? Loc.Lang : "fr";   // la langue de ton client

    private async Task<(string Text, string? Src)?> Translate(string text)
    {
        lock (cache)
            if (cache.TryGetValue(text, out var hit)) return hit;
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            using var resp = await http.GetAsync(Core.BuildUrlTo(Target(), text)).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return null;
            var json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            var tr = Core.ParseGoogle(json);
            if (tr == null) return null;
            var result = (tr, Core.ParseGoogleSource(json));
            lock (cache)
            {
                if (cache.Count > 500) cache.Clear();
                cache[text] = result;
            }
            return result;
        }
        catch { return null; }   // échec : le message sera réaffiché tel quel
        finally { gate.Release(); }
    }
}
