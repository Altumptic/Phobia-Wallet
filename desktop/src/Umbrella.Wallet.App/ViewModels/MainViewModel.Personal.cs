using System;
using System.Collections.Generic;
using System.Linq;

namespace Umbrella.Wallet.App.ViewModels;

/// <summary>What the user makes their own: the accent colour, the size of the interface, and on a phone
/// whether the wallet is hidden from screenshots and the recent-apps list.</summary>
public partial class MainViewModel
{
    public IReadOnlyList<Theming.ThemeOption> AccentOptions =>
        Theming.AccentIds.Select(id => new Theming.ThemeOption(id, Loc.Instance["accent." + id])).ToList();

    public string AccentId
    {
        get => _uiSettings.Accent;
        set
        {
            if (value is null || value == _uiSettings.Accent || !Theming.AccentIds.Contains(value)) return;
            _uiSettings.Accent = value;
            _uiSettings.Save();
            Theming.SetAccent(value);
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<string> UiScaleOptions { get; } = ["90%", "100%", "110%", "125%"];

    public string UiScaleChoice
    {
        get => $"{_uiSettings.UiScalePercent}%";
        set
        {
            if (value is null || !int.TryParse(value.TrimEnd('%'), out var percent)) return;
            percent = Math.Clamp(percent, 90, 125);
            if (percent == _uiSettings.UiScalePercent) return;
            _uiSettings.UiScalePercent = percent;
            _uiSettings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(UiScale));
        }
    }

    /// <summary>The factor the desktop window draws at.</summary>
    public double UiScale => Math.Clamp(_uiSettings.UiScalePercent, 90, 125) / 100.0;

    public bool IsPhone => OperatingSystem.IsAndroid();

    /// <summary>Phone only: while the wallet is open, no screenshots, no screen recording and a blank
    /// card in the recent apps. On by default; the phrase and keys are always protected.</summary>
    public bool ProtectPhoneScreen
    {
        get => _uiSettings.ProtectPhoneScreen;
        set
        {
            if (value == _uiSettings.ProtectPhoneScreen) return;
            _uiSettings.ProtectPhoneScreen = value;
            _uiSettings.Save();
            OnPropertyChanged();
        }
    }
}
