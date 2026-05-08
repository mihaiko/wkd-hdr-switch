// Wraps RegisterHotKey / UnregisterHotKey. ApplyBindings diffs the desired
// set against what's already registered and only re-registers what changed,
// so editing one binding doesn't briefly drop the others.
//
// Hotkey IDs come from a free list to avoid exhausting the per-window
// 0x0000-0xBFFF range under heavy edit churn.

namespace WkdHdrSwitch;

public sealed class HotkeyManager : IDisposable
{
    private const int FirstHotkeyId = 0xB000;
    private const int LastHotkeyId  = 0xBFFF;

    private readonly MessageWindow _window;
    private readonly Dictionary<int, HotkeyBinding> _registered = new();
    private readonly Dictionary<Guid, int> _bindingIdToHotkeyId = new();
    private readonly Stack<int> _freeIds = new();
    private int _nextFreshId = FirstHotkeyId;

    public event Action<HotkeyBinding>? Triggered;
    public event Action<HotkeyBinding, string>? BindingFailed;

    public HotkeyManager(MessageWindow window)
    {
        _window = window;
        _window.HotkeyPressed += OnHotkeyPressed;
    }

    public void ApplyBindings(IReadOnlyList<HotkeyBinding> bindings)
    {
        var wanted = bindings
            .Where(b => b.IsValid)
            .ToDictionary(b => b.Id, b => b);

        // Drop registrations that are no longer wanted or whose shortcut
        // changed. Collect first then mutate; don't mutate _registered while
        // iterating it.
        var toRemove = new List<(int hkId, Guid bindingId)>();
        var toRefresh = new List<(int hkId, HotkeyBinding binding)>();
        foreach (var (hkId, oldBinding) in _registered)
        {
            if (!wanted.TryGetValue(oldBinding.Id, out var newBinding) ||
                newBinding.Modifiers != oldBinding.Modifiers ||
                newBinding.Key       != oldBinding.Key)
            {
                NativeMethods.UnregisterHotKey(_window.Handle, hkId);
                toRemove.Add((hkId, oldBinding.Id));
            }
            else
            {
                // Same shortcut, but action/targets/name may have changed.
                toRefresh.Add((hkId, newBinding));
            }
        }
        foreach (var (hkId, bindingId) in toRemove)
        {
            _registered.Remove(hkId);
            _bindingIdToHotkeyId.Remove(bindingId);
            ReleaseId(hkId);
        }
        foreach (var (hkId, b) in toRefresh)
        {
            _registered[hkId] = b;
        }

        foreach (var (_, b) in wanted)
        {
            if (_bindingIdToHotkeyId.ContainsKey(b.Id)) continue;

            if (!TryAllocateId(out int hkId))
            {
                BindingFailed?.Invoke(b, "Hotkey ID range exhausted; restart the app to reset.");
                continue;
            }
            uint mods = HotkeyShortcut.ToWin32Modifiers(b.Modifiers);
            uint vk   = (uint)b.Key;
            if (!NativeMethods.RegisterHotKey(_window.Handle, hkId, mods, vk))
            {
                ReleaseId(hkId);
                BindingFailed?.Invoke(b,
                    $"Couldn't register shortcut '{b.ShortcutDisplay}'. Likely already used by another app.");
                continue;
            }
            _registered[hkId] = b;
            _bindingIdToHotkeyId[b.Id] = hkId;
        }
    }

    private bool TryAllocateId(out int id)
    {
        if (_freeIds.Count > 0) { id = _freeIds.Pop(); return true; }
        if (_nextFreshId > LastHotkeyId) { id = 0; return false; }
        id = _nextFreshId++;
        return true;
    }

    private void ReleaseId(int id) => _freeIds.Push(id);

    private void OnHotkeyPressed(int id)
    {
        if (_registered.TryGetValue(id, out var binding))
            Triggered?.Invoke(binding);
    }

    public void Dispose()
    {
        foreach (var hkId in _registered.Keys)
            NativeMethods.UnregisterHotKey(_window.Handle, hkId);
        _registered.Clear();
        _bindingIdToHotkeyId.Clear();
        _freeIds.Clear();
        _window.HotkeyPressed -= OnHotkeyPressed;
    }
}
