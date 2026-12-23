#nullable enable
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Navigation;
using NotEnoughExiles2.Overlay.Web;
using Buff = NotEnoughExiles2.Core.Game.Poe2Live.PlayerBuff;

internal static class CharacterTests
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        LowLife();
        Reader();
        Expiry();
        Settings();
    }

    private static Poe2Live.Vitals Life(int hp, int max = 1000) => new(hp, max, 100, 100, 0, 0);
    private static Poe2Live.Vitals Shield(int es, int max = 8000, int hp = 1) => new(hp, 1, 100, 100, es, max);

    private sealed class LifeSim
    {
        private readonly LowLifeWarning _warning = new();
        private GuidancePrompt? _last;
        public CharacterSettings Settings = new() { Enabled = true };
        public uint Area = 1;
        public bool Combat = true;
        public long Now = 50000;
        public long FirstWarningAt;

        /// <summary>Reads every 33 ms for the given time and returns how many warnings were raised.</summary>
        public int For(long ms, Poe2Live.Vitals? vitals)
        {
            var warnings = 0;
            for (var end = Now + ms; Now < end; Now += 33)
            {
                var prompt = _warning.Update(Area, Combat, Now, Settings, vitals);
                if (prompt != null && !ReferenceEquals(prompt, _last)) { warnings++; FirstWarningAt = Now; }
                _last = prompt;
            }
            return warnings;
        }

        public GuidancePrompt? Prompt => _last;
    }

    private static LifeSim Healthy()
    {
        var sim = new LifeSim();
        Check(sim.For(3000, Life(1000)) == 0, "Full life stays quiet");
        return sim;
    }

    private static void LowLife()
    {
        var sim = Healthy();
        var start = sim.Now;
        Check(sim.For(1000, Life(349)) == 1 && sim.FirstWarningAt - start <= 200, "A drop warns once within 200 ms");
        Check(sim.Prompt is { Kind: GuidancePromptKind.Danger, Text: LowLifeWarning.LifeText }, "The prompt is urgent");
        Check(sim.For(20000, Life(300)) == 0, "Staying low does not repeat");
        Check(sim.For(1000, Life(400)) == 0 && sim.For(1000, Life(300)) == 0, "A bounce inside the hysteresis stays quiet");
        Check(sim.For(500, Life(900)) == 0 && sim.For(500, Life(300)) == 1, "Recovery re-arms the warning");
        Check(sim.For(300, Life(900)) == 0 && sim.Prompt == null, "Recovery clears the prompt");
        Check(sim.For(500, Life(200)) == 0, "The cooldown holds back a quick second drop");
        Check(sim.For(8000, Life(200)) == 1, "Still low after the cooldown warns once");

        sim = Healthy();
        Check(sim.For(1000, Life(350)) == 0, "Exactly at the threshold is not below it");
        for (var i = 0; i < 20; i++)
            Check(sim.For(33, Life(i % 2 == 0 ? 1 : 0)) + sim.For(66, Life(1000)) == 0, "Single garbage reads stay quiet");
        Check(sim.For(66, Life(100)) == 0 && sim.For(500, null) == 0, "Failed reads do not confirm a drop");

        sim = Healthy();
        Check(sim.For(66, Life(100)) == 0 && sim.For(3000, Life(0)) == 0, "Dying at once stays quiet");
        Check(sim.For(1500, Life(200)) == 0 && sim.For(5000, Life(200)) == 0, "Respawning low stays quiet until life was healthy");
        Check(sim.For(500, Life(800)) == 0 && sim.For(500, Life(200)) == 1, "Works again after a respawn");

        sim = Healthy();
        sim.Area = 2;
        Check(sim.For(1000, Life(1000)) == 0 && sim.For(5000, Life(10)) == 0, "Area load values stay quiet");
        sim.Area = 0;
        Check(sim.For(1000, Life(10)) == 0, "An unknown area stays quiet");
        sim = Healthy();
        sim.Now += 5000;
        Check(sim.For(3000, Life(10)) == 0, "A long read gap counts as a load");
        sim = Healthy();
        sim.Combat = false;
        Check(sim.For(5000, Life(10)) == 0, "Town and hideout stay quiet");
        sim = Healthy();
        sim.Settings = new();
        Check(sim.For(5000, Life(10)) == 0, "The master switch silences the warning");
        sim = Healthy();
        sim.Settings = sim.Settings with { LowLife = false };
        Check(sim.For(5000, Life(10)) == 0, "Its own switch silences the warning");

        sim = new LifeSim();
        Check(sim.For(3000, Shield(8000)) == 0 && sim.For(500, Shield(2000)) == 1 &&
            sim.Prompt?.Text == LowLifeWarning.ShieldText, "One maximum life uses energy shield");
        Check(sim.For(9000, Shield(8000)) == 0 && sim.For(500, Shield(0)) == 1, "An empty shield while alive warns");
        Check(sim.For(9000, Shield(8000)) == 0 && sim.For(500, Shield(0, hp: 0)) == 0, "A dead shield character stays quiet");
        sim = new LifeSim();
        Check(sim.For(3000, new(1, 1, 0, 0, 0, 0)) == 0, "One life without a readable shield stays quiet");
        sim = new LifeSim();
        Check(sim.For(3000, new(1500, 1500, 0, 0, 3000, 3000)) == 0 && sim.For(500, new(1500, 1500, 0, 0, 0, 3000)) == 0,
            "A life character may lose its shield");
    }

    // The real reader reads only this test process's synthetic player.
    private static void Reader()
    {
        using var process = NotEnoughExiles2.Core.ProcessHandle.AttachToProcess(Environment.ProcessId);
        var live = new Poe2Live(new NotEnoughExiles2.Core.MemoryReader(process), 0);
        var buffer = GC.AllocateArray<byte>(0x8000, pinned: true);
        var player = Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0);
        nint details = player + 0x400, lookup = player + 0x800, bucket = player + 0xC00, name = player + 0xD00,
            list = player + 0xE00, component = player + 0x1000, vector = player + 0x2000, effects = player + 0x3000,
            rows = player + 0x4000, keys = player + 0x5000;
        static void Float(nint address, float value) => Marshal.WriteInt32(address, BitConverter.SingleToInt32Bits(value));
        void Count(int count)
        {
            Marshal.WriteIntPtr(component + Poe2.BuffsComponent.StatusEffects, vector);
            Marshal.WriteIntPtr(component + Poe2.BuffsComponent.StatusEffects + 8, vector + count * 8);
            Marshal.WriteIntPtr(component + Poe2.BuffsComponent.StatusEffects + 16, vector + 0x800);
        }
        void Effect(int i, string key, float total, float left, short charges)
        {
            var effect = effects + i * 0x80;
            Marshal.WriteIntPtr(vector + i * 8, effect);
            Marshal.WriteIntPtr(effect + Poe2.StatusEffect.Definition, rows + i * 0x80);
            Marshal.WriteIntPtr(rows + i * 0x80 + Poe2.StatusEffect.DefinitionKey, keys + i * 0x100);
            var text = Encoding.Unicode.GetBytes(key + "\0");
            Marshal.Copy(text, 0, keys + i * 0x100, text.Length);
            Float(effect + Poe2.StatusEffect.TotalTime, total);
            Float(effect + Poe2.StatusEffect.TimeLeft, left);
            Marshal.WriteInt16(effect + Poe2.StatusEffect.Charges, charges);
        }

        Check(live.PlayerBuffs(0) == null && live.PlayerBuffs(player) == null, "No component is unavailable");
        Marshal.WriteIntPtr(player + Poe2.Entity.EntityDetailsPtr, details);
        Marshal.WriteIntPtr(details + Poe2.EntityDetails.ComponentLookUpPtr, lookup);
        Marshal.WriteIntPtr(player + Poe2.Entity.ComponentList, list);
        Marshal.WriteIntPtr(player + Poe2.Entity.ComponentList + 8, list + 8);
        Marshal.WriteIntPtr(lookup + Poe2.ComponentLookUp.NameAndIndexBucket, bucket);
        Marshal.WriteIntPtr(lookup + Poe2.ComponentLookUp.NameAndIndexBucket + 8, bucket + Poe2.ComponentLookUp.EntryStride);
        Marshal.WriteIntPtr(bucket, name);
        Marshal.Copy("Buffs\0"u8.ToArray(), 0, name, 6);
        Marshal.WriteIntPtr(list, component);
        Check(live.PlayerBuffs(player) == null, "A component of another entity is unavailable");
        Marshal.WriteIntPtr(component + Poe2.BuffsComponent.Owner, player);
        Check(live.PlayerBuffs(player) is { Count: 0 }, "An empty vector means no buffs, and a missing component is retried");

        Effect(0, "flask_effect_life", 6, 2.5f, 0);
        Effect(1, "grace_aura", float.PositiveInfinity, float.PositiveInfinity, 0);
        Effect(2, "rage", 10, 4, 7);
        Effect(3, "rage", 10, 8, 2);
        Count(4);
        var buffs = live.PlayerBuffs(player)!;
        Check(buffs.SequenceEqual([new Buff("flask_effect_life", 2.5f, 6, 0), new Buff("grace_aura", null, null, 0), new Buff("rage", 8, 10, 9)]),
            "Timed, untimed and duplicate buffs parse");
        JsonSerializer.Serialize(buffs);

        Effect(3, "rage", 10, float.NaN, 2);
        Check(live.PlayerBuffs(player) is { Count: 3 }, "One bad entry does not hide the rest");
        for (var i = 0; i < 4; i++) Effect(i, "x", 1e20f, -5, 0);
        Check(live.PlayerBuffs(player) == null, "Nonsense times are unavailable");
        for (var i = 0; i < 4; i++) Marshal.WriteIntPtr(vector + i * 8, 0x1234);
        Check(live.PlayerBuffs(player) == null, "Bad effect pointers are unavailable");
        Count(-1);
        Check(live.PlayerBuffs(player) == null, "A reversed vector is unavailable");
        Marshal.WriteIntPtr(component + Poe2.BuffsComponent.StatusEffects + 16, vector + 0x100000);
        Marshal.WriteIntPtr(component + Poe2.BuffsComponent.StatusEffects + 8, vector + 0x10000);
        Check(live.PlayerBuffs(player) == null, "An oversized vector is unavailable");
        GC.KeepAlive(buffer);

        Check(!Poe2Live.IsBuffKey("\u4e00\u4e01") && !Poe2Live.IsBuffKey("a\u0001b") && !Poe2Live.IsBuffKey("123") && !Poe2Live.IsBuffKey(null),
            "Unprintable keys are rejected");
        Check(Poe2Live.TryBuffTimes(0, 0, out _, out var left) && left == null, "Zero times mean untimed");
        Check(!Poe2Live.TryBuffTimes(float.NaN, 1, out _, out _) && !Poe2Live.TryBuffTimes(-3, 1, out _, out _), "Bad totals are rejected");
    }

    private static void Expiry()
    {
        string[] watch = ["Haste", "grace_aura", "rage"];
        Buff haste = new("haste", 5, 8, 0), aura = new("grace_aura", null, null, 0), rage = new("rage", 1, 5, 3);
        var watcher = new BuffWatch();
        var now = 10000L;
        List<string> For(uint area, int reads, bool active, params Buff[]? buffs)
        {
            var said = new List<string>();
            for (var i = 0; i < reads; i++, now += 200) said.AddRange(watcher.Update(area, now, active, buffs, watch));
            return said;
        }

        Check(For(1, 20, true, haste, aura).Count == 0, "Active buffs stay quiet");
        Check(For(1, 2, true, aura).Count == 0 && For(1, 5, true, haste, aura).Count == 0, "A short gap is not an expiry");
        Check(For(1, 5, true, null).Count == 0, "Failed reads are not an expiry");
        Check(For(1, 20, true, aura).SequenceEqual(["Haste"]), "A timed buff expires once");
        Check(For(1, 20, true, rage).Count == 0, "Losing an aura is not an expiry");
        Check(For(1, 20, true).SequenceEqual(["rage"]), "The only buff can still run out");
        For(1, 5, true, haste, aura);
        Check(For(1, 10, true).Count == 0, "A list emptied by an unloading area is not an expiry");
        For(1, 5, true, haste, aura);
        Check(For(2, 40, true, aura).Count == 0, "A zone change is not an expiry");
        For(2, 5, true, haste, aura);
        Check(For(2, 5, false).Count == 0 && For(2, 20, true, aura).Count == 0, "Death or town is not an expiry");
        For(2, 15, true, haste, aura);
        watch = ["grace_aura"];
        Check(For(2, 20, true, aura).Count == 0, "Removing a buff from the list is not an expiry");

        var chips = BuffWatch.Chips([haste, aura, rage], ["rage", "GRACE_AURA", "missing"], 1000);
        Check(chips.Select(c => c.Text(1000)).SequenceEqual(["rage 1s x3", "grace aura ∞"]), "Chips follow the watchlist");
        Check(chips[0].Text(9000) == "rage 0s x3" && BuffWatch.Chips(null, ["rage"], 0).Count == 0, "Chip time stops at zero");
    }

    private static void Settings()
    {
        var defaults = new RadarSettings().Character;
        Check(defaults is { Enabled: false, LowLife: true, LowLifePercent: 35, BuffBar: false, BuffExpiry: false, Watchlist.Count: 0 }, "Defaults");
        var json = JsonSerializer.Deserialize<RadarSettings>("""{"Character":{"LowLifePercent":0,"Watchlist":null}}""")!.Character;
        Check(json is { LowLifePercent: 5, Watchlist.Count: 0, LowLife: true }, "Loaded settings are sanitized");

        static CharacterSettings Post(string body, CharacterSettings current)
        {
            using var doc = JsonDocument.Parse(body);
            return ApiServer.ReadCharacter(doc.RootElement, current);
        }
        var posted = Post("""{"enabled":true,"lowLifePercent":500,"watchlist":[" rage ","RAGE","",5,"\u0001x","grace_aura"]}""", defaults);
        Check(posted is { Enabled: true, LowLife: true, LowLifePercent: 90 } && posted.Watchlist.SequenceEqual(["rage", "grace_aura"]), "API values are clamped");
        Check(Post("""{"buffBar":true,"lowLifePercent":"x","watchlist":"x"}""", posted) is { Enabled: true, BuffBar: true, LowLifePercent: 90, Watchlist.Count: 2 },
            "Partial and malformed posts keep other values");
        var many = string.Join(",", Enumerable.Range(0, 50).Select(i => $"\"buff_{i}\""));
        Check(Post($"{{\"watchlist\":[{many}]}}", posted).Watchlist.Count == CharacterSettings.MaxWatched, "The watchlist is bounded");
    }
}
