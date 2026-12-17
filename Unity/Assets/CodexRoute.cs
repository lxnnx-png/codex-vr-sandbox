using System;
using System.Text.RegularExpressions;

// Only local input can choose the interactive CLI. World and network data are never commands.
public static class CodexRoute
{
    static bool Has(string s,string pattern) => Regex.IsMatch(s,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    public static bool NeedsComputer(string text)
    {
        if(string.IsNullOrWhiteSpace(text))return false;
        string s=text.Trim();
        if(s.StartsWith("PC:",StringComparison.OrdinalIgnoreCase))return true;
        if(s.StartsWith("Spiel:",StringComparison.OrdinalIgnoreCase))return false;

        // Explicit external tasks take priority, including mixed PC and world requests.
        if(Has(s,@"\b(?:installier\w*|deinstallier\w*|herunterladen|download\w*|powershell|cmd\.exe|terminal|taskmanager|task-manager|datei(?:en)?|ordner|dateisystem|dateiexplorer|explorer|skript|script|laufwerk|quellcode|programmier\w*|kompilier\w*)\b|[a-z]:[\\/]|\b\w+\.(?:exe|bat|ps1)\b"))return true;
        if(Has(s,@"\b(?:öffne|öffnen|starte|starten|beende|schließe|schliess\w*|launch|open|start|stop|close)\b.{0,65}\b(?:spotify|steam|discord|chrome|edge|firefox|notepad|editor|excel|word|outlook|teams|obs|blender|rechner|app|programm|anwendung|prozess)\b"))return true;
        if(Has(s,@"\b(?:außerhalb (?:des spiels|des games|von spatial)|im (?:echten|externen) browser|direkt (?:auf|am) (?:meinem |dem )?(?:pc|computer)|mit pc-codex)\b"))return true;

        // Monitor surfaces and hardware media buttons already work through Spatial MCP.
        if(Has(s,@"\b(?:spiegel\w*|spiegl\w*|übertrag\w*|projizier\w*|bildschirm\w*|monitor\w*|medientaste\w*|schalter\w*|knopf|button|würfel|decke|wand|fernseher|tv|objekt\w*|youtube|raum|szene|spatial|spielwelt)\b"))return false;
        return Has(s,@"\b(?:windows|desktop|computer|pc|spotify|discord|steam|programme?|apps?|betriebssystem|systemsteuerung|lautstärkemixer|taskleiste|zwischenablage|downloads|dokumente|kalender|e-?mails?|github)\b");
    }

    public static string Prompt(string text) => Regex.Replace(text.Trim(),@"^(?:PC|Spiel):\s*","",RegexOptions.IgnoreCase);
}
