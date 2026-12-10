using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Umbrella.Wallet.App.Controls;

/// <summary>The route this wallet's requests take right now, and what that lets others see.</summary>
public partial class RouteLine : UserControl
{
    public RouteLine() => AvaloniaXamlLoader.Load(this);
}
