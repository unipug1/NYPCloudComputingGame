// SUMO (AI website builder) settings for the Harness game - edit here.
// HarnessMinigame uses this link when it hands the player over to SUMO.
public static class SumoSettings
{
    public const string Url = "https://sumo.nypcloud.com";

    // sumo.nypcloud.com currently refuses to be shown inside other sites (ERR_BLOCKED_BY_RESPONSE), so the game
    // shows its own SUMO card with an "Open SUMO" button (new tab). If SUMO's team allows the game's site
    // (CSP frame-ancestors / X-Frame-Options), set this to true and SUMO shows right inside the game panel.
    public const bool Embeddable = false;

    // SUMO opens INSIDE the game in the web build (SumoEmbed.cs + SumoEmbed.jslib in this folder), with the prompt
    // in the link (?prompt=...) and on the clipboard. If sumo.nypcloud.com blocks being framed
    // (X-Frame-Options / CSP frame-ancestors), allow the game's site there, or visitors use "Open in new tab".
}
