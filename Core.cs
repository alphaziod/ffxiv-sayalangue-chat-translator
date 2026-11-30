using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SayaLangue;

public enum OutLang { F = 0, J = 1, E = 2, D = 3 }

public enum MsgKind { Passthrough, Plain, Prefixed }

public readonly record struct SplitResult(MsgKind Kind, string Prefix, string Body);

// Logique pure (sans Dalamud) : testée hors jeu par Tests/.
public static class Core
{
    public const int MaxBytes = 500;

    // Préfixes de canal simples uniquement. /t /tell /r /tl, emotes, macros... ne passent pas ici.
    private static readonly Regex PrefixRx = new(
        @"^(?<p>/(?:s|say|p|party|a|alliance|fc|freecompany|sh|shout|y|yell|l[1-8]|linkshell[1-8]|cwl[1-8]|cwlinkshell[1-8]))[ 　]+(?<b>\S.*)$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

    public static SplitResult Split(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new(MsgKind.Passthrough, "", text ?? "");
        var t = text.Trim();
        if (!t.StartsWith('/')) return new(MsgKind.Plain, "", t);
        var m = PrefixRx.Match(t);
        if (!m.Success) return new(MsgKind.Passthrough, "", text);
        return new(MsgKind.Prefixed, m.Groups["p"].Value, m.Groups["b"].Value.Trim());
    }

    // Texte sans rien à traduire : payloads spéciaux (0x02 = auto-traduction, objets liés...), pas une seule lettre/chiffre.
    public static bool ShouldTranslate(string body)
    {
        if (body.Contains('\u0002')) return false;
        foreach (var r in body.EnumerateRunes())
            if (Rune.IsLetter(r)) return true;
        return false;
    }

    public static string LangCode(OutLang l) => l switch { OutLang.J => "ja", OutLang.E => "en", OutLang.D => "de", _ => "fr" };

    public static string BuildUrl(OutLang l, string text) =>
        "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" + LangCode(l) + "&dt=t&q=" + Uri.EscapeDataString(text);

    // Réponse : [[["bonjour","hello",null,null,10],["...","...",...]],null,"en",...] -> concaténer [0][i][0].
    public static string? ParseGoogle(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return null;
            var seg = root[0];
            if (seg.ValueKind != JsonValueKind.Array) return null;
            var sb = new StringBuilder();
            foreach (var item in seg.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() > 0 && item[0].ValueKind == JsonValueKind.String)
                    sb.Append(item[0].GetString());
            var s = sb.ToString().Trim();
            return s.Length == 0 ? null : s;
        }
        catch (JsonException) { return null; }
    }

    // ---------- Lecture (messages reçus) ----------

    public static string BuildUrlTo(string target, string text) =>
        "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" + target + "&dt=t&q=" + Uri.EscapeDataString(text);

    // Langue détectée par Google : élément [2] de la réponse (« en », « de », « ja »…), ou null.
    public static string? ParseGoogleSource(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String
                ? root[2].GetString() : null;
        }
        catch (JsonException) { return null; }
    }

    private static readonly HashSet<string> Short = new(StringComparer.OrdinalIgnoreCase)
    {
        "gg", "ggs", "ggwp", "gl", "glhf", "hf", "ty", "tyvm", "tyfp", "thx", "thanks", "ok", "okay", "kk", "k", "np", "o/", "\\o", "o7",
        "lol", "lmao", "xd", "omg", "wtf", "afk", "brb", "bio", "gn", "gm", "hi", "hey", "yo", "yes", "no", "yep", "nope", "ah", "oh",
        "uwu", "owo", "rip", "ez", "nice", "wp", "ty all", "ty all!", "tyfp!", "gg!", "ty!", "thx!",
    };

    // Vaut la peine d'être traduit : au moins 4 lettres, pas un mot de jeu courant (gg, ty, o/...).
    public static bool WorthReading(string text)
    {
        var t = text.Trim();
        if (t.Length == 0 || Short.Contains(t)) return false;
        var letters = 0;
        foreach (var r in t.EnumerateRunes())
            if (Rune.IsLetter(r)) letters++;
        return letters >= 4;
    }

    // Étiquette de langue d'origine : « en » -> « EN », « zh-CN » -> « ZH ».
    public static string Tag(string? src) => string.IsNullOrEmpty(src) ? "??" : src.Split('-')[0].ToUpperInvariant();

    // Tronque à maxBytes octets UTF-8 sans couper un caractère (ni une paire de substitution).
    public static string Truncate(string s, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(s) <= maxBytes) return s;
        var sb = new StringBuilder();
        var used = 0;
        foreach (var r in s.EnumerateRunes())
        {
            var n = r.Utf8SequenceLength;
            if (used + n > maxBytes) break;
            sb.Append(r.ToString());
            used += n;
        }
        return sb.ToString().TrimEnd();
    }

    // Assemble prefixe + corps en respectant 500 octets au total (le préfixe est compté).
    public static string Compose(string prefix, string body)
    {
        if (prefix.Length == 0) return Truncate(body, MaxBytes);
        var room = MaxBytes - Encoding.UTF8.GetByteCount(prefix) - 1;
        return prefix + " " + Truncate(body, room);
    }

    // Canal courant du jeu (RaptureShellModule.CurrentChannel, un Utf8String) : n'est utilisé comme préfixe explicite
    // que s'il ressemble à un préfixe de canal simple (« /s », « /p »...). Sinon null : renvoi sans préfixe,
    // le jeu applique alors son canal courant lui-même.
    public static string? SimplePrefixOrNull(string? channel)
    {
        var c = channel?.Trim();
        if (string.IsNullOrEmpty(c)) return null;
        var m = PrefixRx.Match(c + " x");
        return m.Success && m.Groups["p"].Value.Length == c.Length ? c : null;
    }
}
