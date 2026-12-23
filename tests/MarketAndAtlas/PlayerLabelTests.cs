#nullable enable
using NotEnoughExiles2.Core.Game;

internal static class PlayerLabelTests
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var pairs = new (string Dir, string Pair)[]
        {
            ("Str", "Marauder/Warrior"),
            ("Int", "Witch/Sorceress"),
            ("Dex", "Ranger/Huntress"),
            ("StrDex", "Duelist/Mercenary"),
            ("DexInt", "Shadow/Monk"),
            ("StrInt", "Templar/Druid"),
        };
        foreach (var (dir, pair) in pairs)
        {
            Check(Poe2Live.PlayerClassPair($"Metadata/Characters/{dir}/{dir}Four") == pair, $"{dir}Four class pair");
            Check(Poe2Live.PlayerClassPair($"Metadata/Characters/{dir}/{dir}Fourb") == pair, $"{dir}Fourb class pair");
        }
        Check(Poe2Live.PlayerClassPair("Metadata/Characters/Unknown/UnknownFour") == "", "Unknown directory has no class");
        Check(Poe2Live.PlayerClassPair("Metadata/Characters/Str/StrFive") == "", "Unexpected suffix has no class");
        Check(Poe2Live.PlayerClassPair("Metadata/Monsters/Test") == "", "Non-character path has no class");

        Check(Poe2Live.KnownPlayerClass("Monk") == "Monk" &&
              Poe2Live.KnownPlayerClass("Marauder/Warrior") == "" &&
              Poe2Live.KnownPlayerClass("Rogue") == "" &&
              Poe2Live.KnownPlayerClass("monk") == "", "Whitelist accepts only the 12 class names");

        Check(!Poe2Live.IsValidPlayerName("") &&
              !Poe2Live.IsValidPlayerName(new string('a', 33)) &&
              !Poe2Live.IsValidPlayerName("Bad\u0007Name") &&
              !Poe2Live.IsValidPlayerName("Bad\nName"), "Invalid names rejected");
        Check(Poe2Live.IsValidPlayerName("Alpha") && Poe2Live.IsValidPlayerName(new string('a', 32)),
            "Valid names accepted");

        Check(Poe2Live.PlayerLabel(new Poe2Live.PlayerInfo("Alpha", 0, "Monk")) == null &&
              Poe2Live.PlayerLabel(new Poe2Live.PlayerInfo("Alpha", 101, "Monk")) == null,
            "Out-of-range levels hidden");
        Check(Poe2Live.PlayerLabel(new Poe2Live.PlayerInfo("Alpha", 87, "Monk")) == "Alpha · 87 · Monk",
            "Label format");
        Check(Poe2Live.PlayerLabel(new Poe2Live.PlayerInfo("", 87, "Monk")) == "Monk" &&
              Poe2Live.PlayerLabel(new Poe2Live.PlayerInfo(new string('a', 33), 87, "Monk")) == "Monk" &&
              Poe2Live.PlayerLabel(new Poe2Live.PlayerInfo("Bad\u0001Name", 87, "Witch/Sorceress")) == "Witch/Sorceress",
            "Invalid name falls back to class only");
        Check(Poe2Live.PlayerLabel(new Poe2Live.PlayerInfo("Alpha", 87, "")) == "Alpha · 87",
            "Label without class");
        Check(Poe2Live.PlayerLabel(new Poe2Live.PlayerInfo("", 87, "")) == null,
            "No label without a valid name or class");
    }
}
