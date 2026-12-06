namespace ScreenChat.Chat;

public static class BotList
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "9kmmrbot", "blerp", "buttsbot", "creatisbot", "dr3ddbot", "kikettebot", "kofistreambot",
        "logiceftbot", "lolrankbot", "mikuia", "moobot", "mtgbot", "nightbot", "playwithviewersbot",
        "pokemoncommunitygame", "pretzelrocks", "restreambot", "sery_bot", "songlistbot",
        "soundalerts", "sport_scores_bot", "ssakdook", "streamelements", "streamholics",
        "streamlabs", "streamstickers", "vtuberplus", "wizebot", "wzbot"
    };

    public static bool Contains(string name) => Names.Contains(name);
}
