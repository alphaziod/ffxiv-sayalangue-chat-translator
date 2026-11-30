using SayaLangue;
using System.Text;

var fail = 0;
void Eq<T>(T actual, T expected, string name)
{
    if (EqualityComparer<T>.Default.Equals(actual, expected)) { Console.WriteLine("PASS " + name); return; }
    fail++; Console.WriteLine($"FAIL {name}: obtenu [{actual}] attendu [{expected}]");
}

// Découpe préfixe / texte
var r = Core.Split("/s bonjour tout le monde");
Eq((r.Kind, r.Prefix, r.Body), (MsgKind.Prefixed, "/s", "bonjour tout le monde"), "/s texte");
Eq(Core.Split("/linkshell3   salut").Prefix, "/linkshell3", "/linkshell3");
Eq(Core.Split("/cwl8 hi").Kind, MsgKind.Prefixed, "/cwl8");
Eq(Core.Split("/CWLINKSHELL2 hi").Kind, MsgKind.Prefixed, "/CWLINKSHELL2 majuscules");
Eq(Core.Split("/fc ça va ?").Body, "ça va ?", "/fc corps accentué");
Eq(Core.Split("/y  hello world ").Body, "hello world", "espaces");
Eq(Core.Split("bonjour").Kind, MsgKind.Plain, "texte simple");
Eq(Core.Split("  bonjour ").Body, "bonjour", "texte simple trim");

// Commandes laissées intactes
foreach (var c in new[] { "/t Nom Prenom salut", "/tell Nom salut", "/r ok", "/tl bonjour", "/em danse", "/macroicon x", "/s", "/s   ", "/l9 hi", "/cwl9 hi", "/shout", "/sayalangue e", "/p", "/slap", "/ecl1 salut", "" , "   "})
    Eq(Core.Split(c).Kind, MsgKind.Passthrough, "intact : [" + c + "]");
Eq(Core.Split("/sx salut").Kind, MsgKind.Passthrough, "/sx n'est pas /s");

// Faut-il traduire ?
Eq(Core.ShouldTranslate("bonjour"), true, "lettres");
Eq(Core.ShouldTranslate("こんにちは"), true, "japonais");
Eq(Core.ShouldTranslate("?!... 123"), false, "ponctuation/chiffres");
Eq(Core.ShouldTranslate("salut \u0002\u0013\u0006ö\u0003"), false, "payload 0x02");

// Réponse Google (JSON d'exemple)
const string sample = "[[[\"Hello everyone, \",\"bonjour tout le monde, \",null,null,10],[\"how are you?\",\"comment allez-vous ?\",null,null,10]],null,\"fr\",null,null,null,1,[],[[\"fr\"],null,[1],[\"fr\"]]]";
Eq(Core.ParseGoogle(sample), "Hello everyone, how are you?", "parse Google");
Eq(Core.ParseGoogle("[[[\"\\u3053\\u3093\\u306b\\u3061\\u306f\",\"bonjour\",null,null,1]],null,\"fr\"]"), "こんにちは", "parse Google unicode");
Eq(Core.ParseGoogle("pas du json"), null, "parse JSON invalide");
Eq(Core.ParseGoogle("[]"), null, "parse tableau vide");
Eq(Core.ParseGoogle("[null]"), null, "parse null");
Eq(Core.ParseGoogle("{\"error\":1}"), null, "parse objet");

// URL
Eq(Core.BuildUrl(OutLang.D, "a b&c"), "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=de&dt=t&q=a%20b%26c", "URL");

// Troncature 500 octets
var longAscii = new string('a', 700);
Eq(Encoding.UTF8.GetByteCount(Core.Truncate(longAscii, 500)), 500, "tronque ascii à 500");
var longJa = string.Concat(Enumerable.Repeat("あ", 300)); // 900 octets
var tj = Core.Truncate(longJa, 500);
Eq(Encoding.UTF8.GetByteCount(tj) <= 500 && tj.Length == 166, true, "tronque japonais sans couper un caractère");
var emoji = string.Concat(Enumerable.Repeat("😀", 200)); // paires de substitution
var te = Core.Truncate(emoji, 499);
Eq(Encoding.UTF8.GetByteCount(te) == 496 && !te.Any(char.IsLowSurrogate) || te.Length % 2 == 0, true, "tronque emoji sans couper la paire");
Eq(Core.Truncate("court", 500), "court", "court inchangé");
var comp = Core.Compose("/s", longAscii);
Eq(Encoding.UTF8.GetByteCount(comp) <= 500 && comp.StartsWith("/s a"), true, "compose préfixe + tronque (total <= 500)");
Eq(Encoding.UTF8.GetByteCount(Core.Compose("", longJa)) <= 500, true, "compose sans préfixe");

// Canal courant du jeu
Eq(Core.SimplePrefixOrNull("/s"), "/s", "canal /s");
Eq(Core.SimplePrefixOrNull(" /cwl3 "), "/cwl3", "canal /cwl3");
Eq(Core.SimplePrefixOrNull("/t Nom"), null, "canal tell -> null");
Eq(Core.SimplePrefixOrNull(""), null, "canal vide -> null");
Eq(Core.SimplePrefixOrNull("say"), null, "canal inconnu -> null");

// Lecture
Eq(Core.WorthReading("gg"), false, "lecture : gg ignoré");
Eq(Core.WorthReading("TY!"), false, "lecture : TY! ignoré");
Eq(Core.WorthReading("o/"), false, "lecture : o/ ignoré");
Eq(Core.WorthReading("Thanks for the run"), true, "lecture : phrase traduite");
Eq(Core.WorthReading("ありがとう"), true, "lecture : japonais traduit");
Eq(Core.WorthReading(":) :D"), false, "lecture : smileys ignorés");
Eq(Core.ParseGoogleSource("[[[\"Merci\",\"Thanks\",null,null,10]],null,\"en\",null]"), "en", "source en");
Eq(Core.ParseGoogleSource("[[[\"x\",\"y\"]]]"), null, "source absente -> null");
Eq(Core.ParseGoogleSource("pas du json"), null, "source json cassé -> null");
Eq(Core.Tag("zh-CN"), "ZH", "étiquette zh-CN");
Eq(Core.Tag(null), "??", "étiquette inconnue");

Console.WriteLine(fail == 0 ? "TOUS LES TESTS PASS" : $"{fail} ECHEC(S)");
return fail == 0 ? 0 : 1;
