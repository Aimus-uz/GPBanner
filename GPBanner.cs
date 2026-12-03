using System.Text.Json.Serialization;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;
using Microsoft.Extensions.Logging;

namespace GPBanner;

public class GPBannerConfig : BasePluginConfig
{
    // 1 (1.0.x): the first version.
    // 2 (1.1.0): nothing changed in place — RespectGpCheck (true) is added to the file by ConfigFill.AddMissing
    public const int CurrentVersion = 2;

    [JsonPropertyName("ConfigVersion")]
    public override int Version { get; set; } = CurrentVersion;

    [JsonPropertyName("ImageUrls")]
    public List<string> ImageUrls { get; set; } = new()
    {
        "https://raw.githubusercontent.com/Aimus-uz/gamepoint-assets/main/banner_test_v5.png"
    };

    // {url} is replaced with the image link. Try width/height here to make it bigger.
    [JsonPropertyName("HtmlTemplate")]
    public string HtmlTemplate { get; set; } = "<img src='{url}'>";

    [JsonPropertyName("ShowToDead")]
    public bool ShowToDead { get; set; } = true;

    // Spectators and players waiting in the retake queue
    [JsonPropertyName("ShowToSpectators")]
    public bool ShowToSpectators { get; set; } = true;

    // With several images: switch every N seconds
    [JsonPropertyName("RotateSeconds")]
    public int RotateSeconds { get; set; } = 15;

    // Silence after round start so the A/B bombsite image is not overwritten
    [JsonPropertyName("PauseAfterRoundStart")]
    public float PauseAfterRoundStart { get; set; } = 8f;

    // GP_Check (check for cheats) on the server: no banner for a player on a check and the admin running it (their
    // centre of the screen belongs to the check), and 3 s after it ends. No GP_Check: nothing changes.
    // false = GP_Check is not asked at all (as in 1.0.x)
    [JsonPropertyName("RespectGpCheck")]
    public bool RespectGpCheck { get; set; } = true;

    // OnConfigParsed: the server's json gets the keys added by updates (only the missing ones, the owner's values stay)
    // and the new ConfigVersion. Only the file, no engine
    public static void Upgrade(GPBannerConfig config, string? configPath, Action<string> log)
    {
        int oldVersion = config.Version;
        if (oldVersion < CurrentVersion) config.Version = CurrentVersion;
        ConfigFill.AddMissing(configPath, config, log);
        if (oldVersion < CurrentVersion) ConfigFill.SetKey(configPath, "ConfigVersion", CurrentVersion, log);
    }
}

public class GPBanner : BasePlugin, IPluginConfig<GPBannerConfig>
{
    public override string ModuleName => "GPBanner";
    public override string ModuleVersion => "1.1.0";
    public override string ModuleAuthor => "GAMEPOINT";
    public override string ModuleDescription => "Banner for dead players and spectators";

    public GPBannerConfig Config { get; set; } = new();

    private float _roundStart;
    private string _html = "";

    // Recomputed every 0.5s; OnTick only walks this short list
    private readonly List<CCSPlayerController> _targets = new();

    // GP_Check (soft: null = not installed / RespectGpCheck false); 3 quiet seconds after a check for "check ended"
    private GpCheckLink? _gpCheck;
    private readonly CheckGuard _checkGuard = new(3);

    private static double Clock => Environment.TickCount64 / 1000.0;

    public void OnConfigParsed(GPBannerConfig config)
    {
        GPBannerConfig.Upgrade(config, ConfigFill.ConfigPath(ModuleDirectory), m => Logger.LogInformation("[GPBanner] {Message}", m));
        Config = config;
    }

    public override void Load(bool hotReload)
    {
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            _roundStart = 0f;
            _targets.Clear();
            _checkGuard.Clear();
        });

        RegisterEventHandler<EventRoundStart>((_, _) =>
        {
            _roundStart = Server.CurrentTime;
            _targets.Clear();
            return HookResult.Continue;
        });

        // Instantly stop on respawn
        RegisterEventHandler<EventPlayerSpawn>((ev, _) =>
        {
            if (ev.Userid is { IsValid: true } p)
                _targets.RemoveAll(t => t.Slot == p.Slot);
            return HookResult.Continue;
        });

        RegisterEventHandler<EventPlayerDisconnect>((ev, _) =>
        {
            if (ev.Userid is { IsValid: true } p)
                _targets.RemoveAll(t => t.Slot == p.Slot);
            return HookResult.Continue;
        });

        RegisterListener<Listeners.OnTick>(OnTick);
        AddTimer(0.5f, Refresh, TimerFlags.REPEAT);
    }

    public override void OnAllPluginsLoaded(bool hotReload)
    {
        // One info line in the log, no errors: GP_Check is optional. Only reflection here, no engine
        if (!Config.RespectGpCheck)
        {
            Logger.LogInformation("[GPBanner] RespectGpCheck: false — GP_Check is not asked");
            return;
        }
        _gpCheck = GpCheckLink.Find(out var why);
        if (_gpCheck == null)
        {
            Logger.LogInformation("[GPBanner] GP_Check not found ({Why}) — works as before", why);
            return;
        }
        _gpCheck.Subscribe(OnGpCheckChanged);
        Logger.LogInformation("[GPBanner] GP_Check found: no banner for players on a check and their admins");
    }

    public override void Unload(bool hotReload) => _gpCheck?.Unsubscribe();

    // GP_Check's UnderCheckChanged: true before it moves the two to the spectators, false when the check is closed
    private void OnGpCheckChanged(int slot, bool onCheck)
    {
        try
        {
            var target = Utilities.GetPlayerFromSlot(slot);
            ulong sid = target is { IsValid: true } ? target.SteamID : 0;
            if (onCheck)
            {
                var admins = Utilities.GetPlayers()
                    .Where(q => q.IsValid && !q.IsBot && !q.IsHLTV && q.Slot != slot && _gpCheck!.IsCheckingAdmin(q.Slot))
                    .Select(q => (q.Slot, q.SteamID))
                    .ToList();
                _checkGuard.Started(slot, sid, admins);
                // Off the screen at once, not at the next Refresh
                _targets.RemoveAll(t => t.Slot == slot || admins.Any(a => a.Slot == t.Slot));
            }
            else
            {
                _checkGuard.Ended(slot, sid, Clock);
            }
        }
        catch (Exception e)
        {
            Logger.LogWarning("[GPBanner] GP_Check event: {Error}", e.Message);
        }
    }

    // GP_Check owns this player's centre of the screen: on a check, running a check, or just after one
    private bool BusyWithGpCheck(CCSPlayerController p)
    {
        if (!Config.RespectGpCheck || _gpCheck == null) return false;
        return _gpCheck.IsUnderCheck(p.Slot) || _gpCheck.IsCheckingAdmin(p.Slot)
            || _checkGuard.IsKnownAdmin(p.Slot, p.SteamID) || _checkGuard.HasPass(p.Slot, p.SteamID, Clock);
    }

    private void Refresh()
    {
        _targets.Clear();

        if (Config.ImageUrls.Count == 0)
            return;

        float now = Server.CurrentTime;
        if (now - _roundStart < Config.PauseAfterRoundStart)
            return;

        int rotate = Math.Max(1, Config.RotateSeconds);
        int index = (int)(now / rotate) % Config.ImageUrls.Count;
        _html = Config.HtmlTemplate.Replace("{url}", Config.ImageUrls[index]);

        foreach (var p in Utilities.GetPlayers())
        {
            if (p is not { IsValid: true } || p.IsBot || p.IsHLTV)
                continue;

            bool spectator = p.Team == CsTeam.Spectator || p.Team == CsTeam.None;
            bool dead = !spectator && !p.PawnIsAlive;

            if (((spectator && Config.ShowToSpectators) || (dead && Config.ShowToDead)) && !BusyWithGpCheck(p))
                _targets.Add(p);
        }
    }

    private void OnTick()
    {
        if (_targets.Count == 0)
            return;

        for (int i = _targets.Count - 1; i >= 0; i--)
        {
            var p = _targets[i];
            if (!p.IsValid)
            {
                _targets.RemoveAt(i);
                continue;
            }
            p.PrintToCenterHtml(_html);
        }
    }
}
