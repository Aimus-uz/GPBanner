namespace GPBanner;

// Who GP_Check is busy with (pure logic; the same file with its tests is in GP_TeamLimit).
//
// GP_Check, when a check starts: says "on a check" (UnderCheckChanged true) and only then moves the player and the
// admin to the spectators. When it ends: closes the check FIRST (UnderCheckChanged false) and then shows both
// "check ended" in the centre for 3 s. GPBanner: the admin of a check is known from its start, and the end of a check
// gives the player and the admin a "pass" — here: a few quiet seconds without the banner, so that text is seen.
internal sealed class CheckGuard
{
    public const double DefaultPassSeconds = 10;

    private sealed record Check(ulong TargetSteamId, List<(int Slot, ulong SteamId)> Admins);

    private readonly double _passSeconds;
    // target slot -> the running check
    private readonly Dictionary<int, Check> _checks = [];
    // slot -> a pass after a check (the same person only)
    private readonly Dictionary<int, (ulong SteamId, double Until)> _passes = [];

    public CheckGuard(double passSeconds = DefaultPassSeconds) => _passSeconds = passSeconds;

    public int Running => _checks.Count;

    // A check started. checkingAdminsNow: everyone GP_Check calls "checking admin" at this moment; the admins of the
    // other checks already known here are not this check's admin (one check per admin in GP_Check)
    public void Started(int targetSlot, ulong targetSteamId, IEnumerable<(int Slot, ulong SteamId)> checkingAdminsNow)
    {
        _checks.Remove(targetSlot);
        _passes.Remove(targetSlot);
        var admins = checkingAdminsNow.Where(a => a.Slot != targetSlot && !IsKnownAdmin(a.Slot, a.SteamId)).Distinct().ToList();
        _checks[targetSlot] = new Check(targetSteamId, admins);
    }

    // A check ended: passes for the player and the admin. steamIdIfUnknown: the player in the slot now, for a check
    // started before this plugin was (re)loaded
    public void Ended(int targetSlot, ulong steamIdIfUnknown, double now)
    {
        if (_checks.Remove(targetSlot, out var check))
        {
            _passes[targetSlot] = (check.TargetSteamId, now + _passSeconds);
            foreach (var (slot, steamId) in check.Admins)
                _passes[slot] = (steamId, now + _passSeconds);
            return;
        }
        if (steamIdIfUnknown != 0) _passes[targetSlot] = (steamIdIfUnknown, now + _passSeconds);
    }

    // The admin of a running check (also while GP_Check is issuing the ban: then GP_Check no longer calls him
    // "checking admin", but may already put him back into his team)
    public bool IsKnownAdmin(int slot, ulong steamId) =>
        _checks.Values.Any(c => c.Admins.Any(a => a.Slot == slot && a.SteamId == steamId));

    // The pass is still valid (not used)
    public bool HasPass(int slot, ulong steamId, double now)
    {
        if (!_passes.TryGetValue(slot, out var pass)) return false;
        if (pass.Until < now)
        {
            _passes.Remove(slot);
            return false;
        }
        return pass.SteamId == steamId;
    }

    // Uses the pass (once)
    public bool TakePass(int slot, ulong steamId, double now)
    {
        if (!HasPass(slot, steamId, now)) return false;
        _passes.Remove(slot);
        return true;
    }

    public void Clear()
    {
        _checks.Clear();
        _passes.Clear();
    }
}
