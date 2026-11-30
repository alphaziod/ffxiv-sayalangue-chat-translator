namespace SayaLangue;

// Le texte français sert de clé ; anglais, japonais, allemand à côté. Langue = celle de Dalamud (fr/de/ja, sinon en).
internal static class Loc
{
    public static string Lang { get; set; } = "en";

    private static readonly Dictionary<string, (string en, string ja, string de)> Texts = new()
    {
        ["Japonais"] = ("Japanese", "日本語", "Japanisch"),
        ["Anglais"] = ("English", "英語", "Englisch"),
        ["Allemand"] = ("German", "ドイツ語", "Deutsch"),
        ["Français, pas de traduction"] = ("French, no translation", "フランス語（翻訳なし）", "Französisch, keine Übersetzung"),
        ["Maintiens Ctrl et glisse pour déplacer"] = ("Hold Ctrl and drag to move", "Ctrlを押したままドラッグで移動", "Strg halten und ziehen zum Verschieben"),
        ["traduction impossible : message non envoyé"] = (
            "translation failed: message not sent",
            "翻訳できなかったため、メッセージは送信されていません",
            "Übersetzung fehlgeschlagen: Nachricht nicht gesendet"),
        ["SayaLangue : lecture activée"] = ("SayaLangue: reading on", "SayaLangue：受信翻訳オン", "SayaLangue: Lesen an"),
        ["SayaLangue : lecture coupée"] = ("SayaLangue: reading off", "SayaLangue：受信翻訳オフ", "SayaLangue: Lesen aus"),
        ["Non envoyé : {0}"] = ("Not sent: {0}", "未送信：{0}", "Nicht gesendet: {0}"),
        ["SayaLangue : langue de sortie = {0}"] = ("SayaLangue: output language = {0}", "SayaLangue：出力言語 = {0}", "SayaLangue: Ausgabesprache = {0}"),
        ["SayaLangue : traduit ce que tu envoies."] = ("SayaLangue: translates what you send.", "SayaLangue：送信するメッセージを自動翻訳します。", "SayaLangue: übersetzt, was du sendest."),
        ["/sayalangue j : japonais"] = ("/sayalangue j : Japanese", "/sayalangue j : 日本語", "/sayalangue j : Japanisch"),
        ["/sayalangue e : anglais"] = ("/sayalangue e : English", "/sayalangue e : 英語", "/sayalangue e : Englisch"),
        ["/sayalangue d : allemand"] = ("/sayalangue d : German", "/sayalangue d : ドイツ語", "/sayalangue d : Deutsch"),
        ["/sayalangue f (ou off) : français, aucune traduction"] = (
            "/sayalangue f (or off) : French, no translation",
            "/sayalangue f（または off）：フランス語、翻訳なし",
            "/sayalangue f (oder off) : Französisch, keine Übersetzung"),
        ["Les commandes (/t, /tl, emotes, macros...) ne sont jamais traduites."] = (
            "Commands (/t, /tl, emotes, macros...) are never translated.",
            "コマンド（/t、/tl、エモート、マクロなど）は翻訳されません。",
            "Befehle (/t, /tl, Emotes, Makros ...) werden nie übersetzt."),
        ["Boutons J / E / D / F de SayaLangue"] = ("SayaLangue J / E / D / F buttons", "SayaLangue の J / E / D / F ボタン", "SayaLangue J / E / D / F Schaltflächen"),
    };

    public static string T(string fr)
    {
        if (Lang == "fr" || !Texts.TryGetValue(fr, out var t)) return fr;
        return Lang switch { "ja" => t.ja, "de" => t.de, _ => t.en };
    }

    public static string F(string fr, params object[] args) => string.Format(T(fr), args);
}
