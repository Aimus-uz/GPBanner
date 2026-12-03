using System.Reflection;

namespace GPBanner;

// GP_Check ("check for cheats", capability "gpcheck:api") WITHOUT a reference to its DLL: the interface
// GP_Check.Api.IGpCheckApi is looked up by name among the loaded assemblies, its methods are bound once.
// No GP_Check on the server, GP_Check of another version, any error: Find returns null and the plugin works as before.
// (The same file is in GP_TeamLimit, with its tests.) Everything is called on the game thread, like GP_Check's own API.
internal sealed class GpCheckLink
{
    public const string InterfaceName = "GP_Check.Api.IGpCheckApi";

    private readonly object _api;
    private readonly Func<int, bool> _underCheck;
    private readonly Func<int, bool> _checkingAdmin;
    private readonly EventInfo? _changed;
    private Action<int, bool>? _handler;

    private GpCheckLink(object api, Func<int, bool> underCheck, Func<int, bool> checkingAdmin, EventInfo? changed)
    {
        _api = api;
        _underCheck = underCheck;
        _checkingAdmin = checkingAdmin;
        _changed = changed;
    }

    // The player in this slot is on a check (also while his ban is being issued): GP_Check keeps him a spectator
    public bool IsUnderCheck(int slot)
    {
        try { return _underCheck(slot); }
        catch { return false; }
    }

    // The player in this slot is an admin running a check right now
    public bool IsCheckingAdmin(int slot)
    {
        try { return _checkingAdmin(slot); }
        catch { return false; }
    }

    // GP_Check's event UnderCheckChanged(slot, onCheck). false: this GP_Check has no such event
    public bool Subscribe(Action<int, bool> handler)
    {
        if (_changed == null) return false;
        Unsubscribe();
        try
        {
            _changed.AddEventHandler(_api, handler);
            _handler = handler;
            return true;
        }
        catch
        {
            return false;
        }
    }

    // In Unload: GP_Check must not call into an unloaded plugin
    public void Unsubscribe()
    {
        if (_changed == null || _handler == null) return;
        try { _changed.RemoveEventHandler(_api, _handler); }
        catch { /* GP_Check is gone */ }
        _handler = null;
    }

    // GP_Check's API, or null with the reason in `why` (for the one info line in the log). Call in OnAllPluginsLoaded
    public static GpCheckLink? Find(out string why)
    {
        why = "not installed";
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type? type;
            try { type = assembly.GetType(InterfaceName, false); }
            catch { continue; }
            if (type is not { IsInterface: true }) continue;

            try
            {
                // IGpCheckApi.Capability (PluginCapability<IGpCheckApi>).Get(): throws when GP_Check did not register it
                var capability = type.GetProperty("Capability", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                var get = capability?.GetType().GetMethod("Get", Type.EmptyTypes);
                if (get == null)
                {
                    why = "unknown version of GP_Check.Api";
                    continue;
                }
                object? api;
                try { api = get.Invoke(capability, null); }
                catch
                {
                    why = "GP_Check.Api is there, but GP_Check did not register gpcheck:api";
                    continue;
                }
                if (api == null || !type.IsInstanceOfType(api))
                {
                    why = "gpcheck:api is empty";
                    continue;
                }

                var underCheck = Bind(type, api, "IsUnderCheck");
                var checkingAdmin = Bind(type, api, "IsCheckingAdmin");
                if (underCheck == null || checkingAdmin == null)
                {
                    why = "unknown version of GP_Check.Api (no IsUnderCheck / IsCheckingAdmin)";
                    continue;
                }
                var changed = type.GetEvent("UnderCheckChanged");
                if (changed?.EventHandlerType != typeof(Action<int, bool>)) changed = null;
                why = "";
                return new GpCheckLink(api, underCheck, checkingAdmin, changed);
            }
            catch (Exception e)
            {
                why = e.GetBaseException().Message;
            }
        }
        return null;
    }

    // bool Name(int slot) of the interface, bound to GP_Check's object (an explicit implementation too)
    private static Func<int, bool>? Bind(Type iface, object api, string name)
    {
        var method = iface.GetMethod(name, [typeof(int)]);
        if (method == null || method.ReturnType != typeof(bool)) return null;
        var map = api.GetType().GetInterfaceMap(iface);
        int i = Array.IndexOf(map.InterfaceMethods, method);
        var target = i >= 0 ? map.TargetMethods[i] : method;
        return (Func<int, bool>)Delegate.CreateDelegate(typeof(Func<int, bool>), api, target);
    }
}
