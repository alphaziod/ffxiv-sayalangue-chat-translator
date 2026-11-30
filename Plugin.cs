using System.Net.Http;
using System.Numerics;
using System.Text;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Game.Command;
using Dalamud.Hooking;
using Dalamud.Interface.Utility;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Shell;

namespace SayaLangue;

[Serializable]
public sealed class Config : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public OutLang Lang = OutLang.F;
    public float X = -1, Y = -1;   // position de repli (quand ChatTwo est introuvable)
    public bool Read = true;       // lecture : traduire en local ce que les autres écrivent dans une autre langue
}

public sealed class Plugin : IDalamudPlugin
{
    private const string Cmd = "/sayalangue";
    // Fenêtre principale de ChatTwo : ChatLog : Window, base($"{Plugin.PluginName}###chat2") -> ChatTwo/Ui/ChatLog/ChatLog.Window.cs:50
    private const string ChatTwoWindow = "ChatTwo###chat2";

    private static readonly HttpClient Http = CreateHttp();
    private static HttpClient CreateHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
        return h;
    }

    private unsafe delegate void ProcessChatBoxEntryDelegate(UIModule* self, Utf8String* message, nint a3, byte saveToHistory);

    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly IToastGui toast;
    private readonly IChatGui chat;
    private readonly Config cfg;
    private readonly Hook<ProcessChatBoxEntryDelegate> hook;
    private bool resending;                       // drapeau anti-boucle (thread du jeu uniquement)
    private volatile bool disposed;               // plugin déchargé pendant une traduction : renvoi direct, sans le hook
    private Task last = Task.CompletedTask;        // garde l'ordre d'envoi des messages traduits
    private bool dragging;
    private readonly Reader reader;

    public unsafe Plugin(IDalamudPluginInterface pluginInterface, ICommandManager commandManager, IFramework framework,
        IGameInteropProvider interop, IPluginLog log, IToastGui toastGui, IChatGui chatGui, IObjectTable objects)
    {
        pi = pluginInterface; commands = commandManager; this.framework = framework; this.log = log; toast = toastGui; chat = chatGui;
        Loc.Lang = pi.UiLanguage;
        pi.LanguageChanged += OnLang;
        cfg = pi.GetPluginConfig() as Config ?? new Config();

        // Même fonction que celle appelée par ChatTwo : ChatBox.SendMessageUnsafe -> UIModule.Instance()->ProcessChatBoxEntry
        // (ChatTwo/GameFunctions/ChatBox.cs:11-15). Adresse fournie par FFXIVClientStructs.
        hook = interop.HookFromAddress<ProcessChatBoxEntryDelegate>((nint)UIModule.MemberFunctionPointers.ProcessChatBoxEntry, Detour);
        hook.Enable();

        reader = new Reader(chat, framework, log, Http, () => cfg.Read, () => objects.LocalPlayer?.Name.TextValue);
        commands.AddHandler(Cmd, new CommandInfo(OnCommand) { HelpMessage = "/sayalangue [j|e|d|f|off] · /sayalangue lecture on|off" });
        pi.UiBuilder.Draw += Draw;
    }

    public void Dispose()
    {
        disposed = true;
        reader.Dispose();
        pi.UiBuilder.Draw -= Draw;
        commands.RemoveHandler(Cmd);
        pi.LanguageChanged -= OnLang;
        hook.Dispose();
        pi.SavePluginConfig(cfg);
    }

    private static void OnLang(string lang) => Loc.Lang = lang;

    // ---------- Interception ----------

    private unsafe void Detour(UIModule* self, Utf8String* message, nint a3, byte saveToHistory)
    {
        try
        {
            if (!resending && cfg.Lang != OutLang.F && message != null && TryIntercept(message)) return;
        }
        catch (Exception e)
        {
            log.Error(e, "SayaLangue : erreur dans l'interception, message envoyé tel quel");
        }
        hook.Original(self, message, a3, saveToHistory);
    }

    // true = message pris en charge (envoi original annulé, il sera renvoyé plus tard dans tous les cas).
    private unsafe bool TryIntercept(Utf8String* message)
    {
        var text = message->ToString();
        var s = Core.Split(text);
        if (s.Kind == MsgKind.Passthrough) return false;
        if (!Core.ShouldTranslate(s.Body)) return false;   // payloads (0x02), emotes, ponctuation seule : intact

        var lang = cfg.Lang;
        var channel = RaptureShellModule.Instance()->CurrentChannel.ToString();
        var prefix = s.Kind == MsgKind.Plain ? Core.SimplePrefixOrNull(channel) ?? "" : s.Prefix;
        var body = s.Body;
        var original = text;
        var prev = last;
        last = TranslateAndSend(prev, lang, prefix, body, original, channel);
        return true;
    }

    private Task TranslateAndSend(Task prev, OutLang lang, string prefix, string body, string original, string channel) =>
        Task.Run(async () =>
        {
            try { await prev.ConfigureAwait(false); } catch { /* chaîne précédente : déjà gérée */ }
            string? tr = null;
            try
            {
                using var resp = await Http.GetAsync(Core.BuildUrl(lang, body)).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode)
                    tr = Core.ParseGoogle(await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
            }
            catch { tr = null; }

            var ok = tr != null;
            var outText = ok ? Core.Compose(prefix, tr!) : "";
            log.Information("SayaLangue : canal={0} langue={1} longueur={2} succes={3}",
                prefix.Length > 0 ? prefix : "courant(" + channel + ")", Core.LangCode(lang), body.Length, ok);
            await framework.RunOnFrameworkThread(() =>
            {
                // Traduction ratée : le message NE PART PAS (rien de non voulu ne doit sortir). Il est seulement
                // réaffiché ici, en local (jamais envoyé au serveur), pour pouvoir le recopier.
                if (ok) Resend(outText);
                else
                {
                    toast.ShowError(Loc.T("traduction impossible : message non envoyé"));
                    chat.PrintError(Loc.F("Non envoyé : {0}", original));
                }
            }).ConfigureAwait(false);
        });

    // Renvoie via la fonction d'origine : sans repasser par notre traduction. Texte sans préfixe = canal courant du jeu.
    private unsafe void Resend(string text)
    {
        try
        {
            var ui = UIModule.Instance();
            var str = Utf8String.FromString(text);
            resending = true;
            try
            {
                if (disposed) ui->ProcessChatBoxEntry(str);   // hook déjà retiré : la fonction du jeu, sans détour
                else hook.Original(ui, str, 0, 0);
            }
            finally { resending = false; str->Dtor(true); }
        }
        catch (Exception e) { log.Error(e, "SayaLangue : échec du renvoi"); }
    }

    // ---------- Commande ----------

    private void OnCommand(string command, string args)
    {
        var a = args.Trim().ToLowerInvariant();
        if (a.StartsWith("lecture"))
        {
            cfg.Read = !a.EndsWith("off");
            pi.SavePluginConfig(cfg);
            chat.Print(Loc.T(cfg.Read ? "SayaLangue : lecture activée" : "SayaLangue : lecture coupée"));
            return;
        }
        OutLang? l = a switch
        {
            "j" or "ja" or "jp" => OutLang.J,
            "e" or "en" => OutLang.E,
            "d" or "de" => OutLang.D,
            "f" or "fr" or "off" => OutLang.F,
            _ => null,
        };
        if (l == null)
        {
            chat.Print(Loc.T("SayaLangue : traduit ce que tu envoies."));
            foreach (var k in new[] { "/sayalangue j : japonais", "/sayalangue e : anglais", "/sayalangue d : allemand",
                "/sayalangue f (ou off) : français, aucune traduction", "Les commandes (/t, /tl, emotes, macros...) ne sont jamais traduites." })
                chat.Print(Loc.T(k));
            return;
        }
        SetLang(l.Value);
        chat.Print(Loc.F("SayaLangue : langue de sortie = {0}", Name(l.Value)));
    }

    private void SetLang(OutLang l) { cfg.Lang = l; pi.SavePluginConfig(cfg); }

    private static string Name(OutLang l) => l switch
    {
        OutLang.J => Loc.T("Japonais"), OutLang.E => Loc.T("Anglais"), OutLang.D => Loc.T("Allemand"), _ => Loc.T("Français, pas de traduction"),
    };

    // ---------- Interface ----------

    private static readonly (OutLang lang, string letter)[] Buttons = [(OutLang.J, "J"), (OutLang.E, "E"), (OutLang.D, "D"), (OutLang.F, "F")];

    private bool TryChatTwoRect(out Vector2 pos, out Vector2 size)
    {
        pos = size = default;
        try
        {
            var w = ImGuiP.FindWindowByName(ChatTwoWindow);
            if (w.IsNull || !w.WasActive || w.Hidden) return false;
            pos = w.Pos; size = w.Size;
            return size.X > 1 && size.Y > 1;
        }
        catch { return false; }
    }

    private void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var btn = 19f * scale;   // tient dans la bande des onglets de ChatTwo
        var gap = 2f * scale;
        var total = new Vector2(btn * 4 + gap * 3, btn);
        var io = ImGui.GetIO();

        Vector2 origin;
        var fallback = !TryChatTwoRect(out var cp, out var cs);
        // Dans le cadre de ChatTwo, coin haut-droit, avec une petite marge.
        if (!fallback) origin = new Vector2(cp.X + cs.X - total.X - 6f * scale, cp.Y + 4f * scale);
        else
        {
            if (cfg.X < 0) { cfg.X = 24 * scale; cfg.Y = io.DisplaySize.Y - 360 * scale; }
            origin = new Vector2(cfg.X, cfg.Y);
        }

        ImGui.SetNextWindowPos(origin);
        ImGui.SetNextWindowSize(total);
        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoBringToFrontOnFocus
            | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        var open = ImGui.Begin("##SayaLangue", flags);
        ImGui.PopStyleVar(2);
        // Toujours dessiné par-dessus ChatTwo (sans lui voler le focus clavier).
        if (open && !fallback) ImGuiP.BringWindowToDisplayFront(ImGuiP.GetCurrentWindow());
        if (open)
        {
            var dl = ImGui.GetWindowDrawList();
            var ctrl = io.KeyCtrl;
            for (var i = 0; i < 4; i++)
            {
                var (lang, letter) = Buttons[i];
                var p0 = origin + new Vector2(i * (btn + gap), 0);
                var p1 = p0 + new Vector2(btn);
                ImGui.SetCursorScreenPos(p0);
                ImGui.InvisibleButton("##b" + letter, new Vector2(btn));
                var hov = ImGui.IsItemHovered();
                if (ImGui.IsItemClicked(ImGuiMouseButton.Left) && !ctrl) SetLang(lang);

                var active = cfg.Lang == lang;
                uint bg = active ? 0xFFAFB83F : (hov ? 0xFF3A3A3A : 0xFF262626);  // ABGR : turquoise #3FB8AF
                uint border = active ? 0xFFFFFFFF : 0xFFAFB83F;
                var rounding = 4f * scale;
                dl.AddRectFilled(p0, p1, bg, rounding);
                dl.AddRect(p0, p1, border, rounding, ImDrawFlags.None, active ? 2f * scale : 1.2f * scale);
                // « gras » : le texte est dessiné deux fois, décalé d'un pixel ; police réduite à la taille du bouton
                var font = ImGui.GetFont();
                var fontSize = 13f * scale;
                var ts = ImGui.CalcTextSize(letter) * (fontSize / ImGui.GetFontSize());
                var tp = p0 + (new Vector2(btn) - ts) / 2;
                dl.AddText(font, fontSize, tp, 0xFFFFFFFF, letter);
                dl.AddText(font, fontSize, tp + new Vector2(1, 0), 0xFFFFFFFF, letter);
                if (hov)
                {
                    ImGui.BeginTooltip();
                    ImGui.TextUnformatted(Name(lang));
                    if (fallback) ImGui.TextDisabled(Loc.T("Maintiens Ctrl et glisse pour déplacer"));
                    ImGui.EndTooltip();
                }
            }

            // Repli : Ctrl + glisser pour déplacer le bloc
            if (fallback)
            {
                var over = ImGui.IsMouseHoveringRect(origin, origin + total);
                if (ctrl && over && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) dragging = true;
                if (dragging)
                {
                    if (ImGui.IsMouseDown(ImGuiMouseButton.Left) && ctrl) { cfg.X += io.MouseDelta.X; cfg.Y += io.MouseDelta.Y; }
                    else { dragging = false; pi.SavePluginConfig(cfg); }
                }
            }
        }
        ImGui.End();
    }
}
